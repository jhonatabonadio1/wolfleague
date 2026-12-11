using System;
using System.Collections.Generic;
using System.Linq;

namespace Alcateia.Dominio.Loja;

/// <summary>O que pode sair de uma caixa.</summary>
public static class LootKinds
{
	public const string Cash = "cash", Xp = "xp", Item = "item";
}

/// <summary>Um item que pode sair da caixa, e por quantos dias (0 é para sempre).</summary>
public sealed record LootPoolEntry(string ItemId, int Days);

/// <summary>
/// A caixa de brinde (Jhon, 28/11: "selecionar alguns itens para dar de
/// brinde ao abrir o jogo, que são sorteados pela lootbox"): o painel
/// escolhe os itens; quem abre o jogo ganha uma caixa de brinde
/// (<see cref="LootRules.GiftId"/>), e abrir sorteia um deles.
///
/// <see cref="Daily"/>: uma por dia do jogo, na primeira entrada do dia.
/// Senão, uma só por conta enquanto a campanha (<see cref="Key"/>) tiver
/// este nome — mudar o nome dá de novo a todos.
/// </summary>
public sealed record LootGift
{
	public bool On { get; init; }
	public bool Daily { get; init; } = true;
	public string Key { get; init; } = "brinde";
	public IReadOnlyList<LootPoolEntry> Items { get; init; } = Array.Empty<LootPoolEntry>();

	/// <summary>A chave do período: quem já recebeu nesta não recebe de novo.</summary>
	public string Period(DateTime utc) => Daily ? "dia:" + GameClock.DayKey(utc) : "campanha:" + Key;
}

/// <summary>Um item do sorteio já conferido com o catálogo: a raridade e a
/// patente mínima são as do item.</summary>
public sealed record LootCandidate(string ItemId, int Rarity, int Days, int MinRank, bool Consumable);

/// <summary>
/// A tabela da caixa de recompensa: o que o painel regula (a configuração
/// <c>caixas</c>). Os pesos não precisam somar 100 — a chance de cada coisa
/// é o peso dela sobre a soma.
///
/// Os valores de fábrica (Jhon, 28/11: "o mais comum é vir itens simples e
/// dinheiro"; épico e lendário, "muito difícil"): 42% Cash, 18% XP, 18%
/// comum, 14% incomum, 6% raro, 1,7% épico e 0,3% lendário. Uma caixa vale,
/// em média, perto do Cash de uma partida e meia.
/// </summary>
public sealed record LootTable
{
	/// <summary>Caixas ganhas a cada nível alcançado e ao criar a conta.</summary>
	public int PerLevel { get; init; } = 1;
	public int OnSignup { get; init; } = 1;

	public double CashWeight { get; init; } = 42;
	public double XpWeight { get; init; } = 18;
	/// <summary>O peso de sair um item de cada raridade (0 comum … 4 lendário).</summary>
	public IReadOnlyList<double> RarityWeights { get; init; } = new[] { 18, 14, 6, 1.7, 0.3 };

	/// <summary>O prêmio em Cash e em XP vai do mínimo ao máximo, puxado
	/// para baixo (<see cref="LootRules.Skewed"/>): o valor alto é raro.</summary>
	public int CashMin { get; init; } = 50;
	public int CashMax { get; init; } = 600;
	public int XpMin { get; init; } = 25;
	public int XpMax { get; init; } = 250;

	/// <summary>O Cash que se leva no lugar do item, por raridade: quando o
	/// jogador já tem aquele item para sempre, ou quando não há item
	/// daquela raridade no sorteio.</summary>
	public IReadOnlyList<int> Compensation { get; init; } = new[] { 60, 150, 400, 1000, 2500 };

	/// <summary>Por quantos dias vem o item de cada raridade no sorteio
	/// automático (0 é para sempre).</summary>
	public IReadOnlyList<int> DefaultDays { get; init; } = new[] { 3, 3, 7, 15, 0 };

	/// <summary>A garantia: a caixa de número N sem épico (ou lendário) é um
	/// épico ou melhor; a de número N sem lendário é um lendário. 0 desliga.</summary>
	public int PityEpic { get; init; } = 40;
	public int PityLegendary { get; init; } = 200;

	/// <summary>Os itens do sorteio. Null é o automático: tudo o que a loja
	/// vende (<see cref="LootRules.Pool"/>).</summary>
	public IReadOnlyList<LootPoolEntry> Items { get; init; }

	/// <summary>A caixa de brinde de quem abre o jogo.</summary>
	public LootGift Gift { get; init; } = new();

	public double TotalWeight => CashWeight + XpWeight + RarityWeights.Sum();
}

/// <summary>O que a conta tem na hora de abrir a caixa.</summary>
public sealed record LootContext(int Rank, int DryEpic, int DryLegendary, IReadOnlyDictionary<string, OwnedItem> Owned, DateTime Now);

/// <summary>
/// O que saiu. <see cref="Kind"/> diz o que é; <see cref="Rarity"/> pinta a
/// abertura. <see cref="Amount"/> é o Cash ou o XP — e, no item repetido
/// (<see cref="Duplicate"/>), o Cash que entrou no lugar dele.
/// </summary>
public sealed record LootPrize(string Kind, int Rarity, string ItemId, int Days, long Amount)
{
	/// <summary>O jogador já tinha o item para sempre: levou Cash.</summary>
	public bool Duplicate { get; init; }
	/// <summary>Saiu pela garantia, não pela sorte.</summary>
	public bool Pity { get; init; }
	/// <summary>Até quando o item vale (null: para sempre, ou não é item).</summary>
	public DateTime? ExpiresAt { get; init; }
	/// <summary>Usos a somar, se o item é consumível.</summary>
	public int Uses { get; init; }
	/// <summary>As contagens da garantia depois desta caixa.</summary>
	public int DryEpic { get; init; }
	public int DryLegendary { get; init; }

	/// <summary>O Cash que entra na carteira com este prêmio.</summary>
	public long Cash => Kind == LootKinds.Cash || Duplicate ? Amount : 0;
	public long Xp => Kind == LootKinds.Xp ? Amount : 0;
	public bool GrantsItem => Kind == LootKinds.Item && !Duplicate;
}

/// <summary>
/// As regras da caixa de recompensa (Jhon, 28/11). Tudo é do servidor: o
/// jogo só diz "abrir" — o sorteio, a garantia e o prêmio são daqui, e o
/// jogo fica sabendo do resultado depois de ele estar na conta.
///
/// O que mantém a caixa equilibrada:
/// - **o comum é Cash, XP e item simples**; épico e lendário somam 2%;
/// - **a garantia** (<see cref="LootTable.PityEpic"/>): ninguém fica
///   quarenta caixas sem um épico nem duzentas sem um lendário — a sorte
///   decide quando, não se;
/// - **o valor alto é raro dentro do próprio prêmio**: o Cash e o XP são
///   puxados para o mínimo (<see cref="Skewed"/>);
/// - **item repetido não se perde**: quem já tem o item para sempre leva
///   Cash, e quem tem por tempo ganha mais tempo;
/// - **só sai o que a patente usa**: item acima do nível do jogador não
///   entra no sorteio dele.
/// </summary>
public static class LootRules
{
	/// <summary>O item do catálogo que é a caixa (consumível: abrir gasta um uso).</summary>
	public const string BoxId = "caixa";

	/// <summary>A caixa de brinde: sorteia só entre os itens que o painel escolheu.</summary>
	public const string GiftId = "caixa_brinde";

	public const int Rarities = 5, Epic = 3, Legendary = 4;
	public const int MaxItems = 300, MaxDays = 3650, MaxBoxes = 10, MaxAmount = 1_000_000, MaxPity = 10_000;

	/// <summary>O menor prêmio em Cash ou XP: caixa nenhuma paga zero. O painel
	/// recusa menos que isto (<see cref="Check"/>), e o sorteio garante mesmo
	/// com uma tabela antiga guardada no banco (<see cref="Paid"/>).</summary>
	public const int MinAmount = 1;

	/// <summary>O Cash que entra no lugar de um item da raridade, nunca zero.</summary>
	private static long Paid(LootTable t, int tier) => Math.Max(MinAmount, t.Compensation[tier]);

	public static bool IsBox(string itemId) => itemId is BoxId or GiftId;

	public static void Check(LootTable t, IReadOnlyDictionary<string, CatalogEntry> catalog)
	{
		if (t.PerLevel is < 0 or > MaxBoxes || t.OnSignup is < 0 or > MaxBoxes)
			throw Invalid("quantidade_invalida", $"De 0 a {MaxBoxes} caixas por vez.");
		if (t.RarityWeights.Count != Rarities || t.Compensation.Count != Rarities || t.DefaultDays.Count != Rarities)
			throw Invalid("tabela_invalida", "A tabela tem cinco raridades: comum, incomum, raro, épico e lendário.");
		if (t.RarityWeights.Append(t.CashWeight).Append(t.XpWeight).Any(w => double.IsNaN(w) || w < 0 || w > 1_000_000))
			throw Invalid("peso_invalido", "Peso inválido: de 0 para cima.");
		if (t.TotalWeight <= 0) throw Invalid("peso_invalido", "Pelo menos um prêmio precisa de peso.");
		// Nenhum prêmio vale zero (Jhon, 11/12: jogadores viram "0 Cash" numa
		// caixa; "isso não pode acontecer nunca"): o mínimo de tudo é 1.
		if (t.CashMin < MinAmount || t.CashMax < t.CashMin || t.CashMax > MaxAmount) throw Invalid("cash_invalido", "O Cash vai do mínimo (pelo menos 1) ao máximo, e o máximo não passa de um milhão.");
		if (t.XpMin < MinAmount || t.XpMax < t.XpMin || t.XpMax > MaxAmount) throw Invalid("xp_invalido", "O XP vai do mínimo (pelo menos 1) ao máximo, e o máximo não passa de um milhão.");
		if (t.Compensation.Any(c => c is < MinAmount or > MaxAmount)) throw Invalid("cash_invalido", "O Cash de item repetido vai de 1 a um milhão.");
		if (t.DefaultDays.Any(d => d is < 0 or > MaxDays)) throw Invalid("prazo_invalido", "Prazo inválido.");
		if (t.PityEpic is < 0 or > MaxPity || t.PityLegendary is < 0 or > MaxPity) throw Invalid("garantia_invalida", "Garantia inválida.");

		if (string.IsNullOrWhiteSpace(t.Gift.Key) || t.Gift.Key.Length > 40) throw Invalid("campanha_invalida", "O nome da campanha do brinde tem de 1 a 40 letras.");
		if (t.Gift.On && t.Gift.Items.Count == 0) throw Invalid("brinde_sem_itens", "Escolha pelo menos um item para o brinde antes de ligar.");
		CheckItems(t.Gift.Items, catalog);
		if (t.Items != null) CheckItems(t.Items, catalog);
	}

	private static void CheckItems(IReadOnlyList<LootPoolEntry> entries, IReadOnlyDictionary<string, CatalogEntry> catalog)
	{
		if (entries.Count > MaxItems) throw Invalid("itens_demais", $"No máximo {MaxItems} itens no sorteio.");
		var seen = new HashSet<string>();
		foreach (LootPoolEntry e in entries)
		{
			if (!catalog.TryGetValue(e.ItemId ?? "", out CatalogEntry item)) throw Invalid("item_inexistente", $"O item '{e.ItemId}' não existe no catálogo.");
			if (IsBox(item.Id)) throw Invalid("item_invalido", "A caixa não sai de dentro da caixa.");
			if (item.Starter) throw Invalid("item_de_serie", $"{item.Name} já vem com a conta: não faz sentido no sorteio.");
			if (e.Days is < 0 or > MaxDays) throw Invalid("prazo_invalido", $"Prazo inválido em {item.Name}.");
			if (!seen.Add(item.Id)) throw Invalid("item_repetido", $"{item.Name} está duas vezes no sorteio.");
		}
	}

	/// <summary>
	/// Os itens que podem sair, conferidos com o catálogo de agora: item
	/// desligado, de série ou que saiu do catálogo não sai da caixa.
	///
	/// No automático (<see cref="LootTable.Items"/> nulo) entra o que a loja
	/// vende de arma, granada, melhoria de lobo, personagem e foto, pelo prazo da raridade — e para sempre
	/// se a loja só vende aquele item para sempre (as fotos de perfil).
	/// </summary>
	public static List<LootCandidate> Pool(LootTable t, IEnumerable<CatalogEntry> catalog)
	{
		var items = catalog.Where(i => i.Enabled && !i.Starter && !IsBox(i.Id)).ToDictionary(i => i.Id);
		var pool = new List<LootCandidate>();

		if (t.Items != null) return Listed(t.Items, items);

		foreach (CatalogEntry item in items.Values.Where(i => i.ForSale && !i.Consumable && AutoKinds.Contains(i.Kind)).OrderBy(i => i.Sort).ThenBy(i => i.Id))
		{
			bool onlyForever = item.Prices.Count == Shop.DurationDays.Length && item.Prices.Take(Shop.DurationDays.Length - 1).All(p => p < 0);
			pool.Add(new LootCandidate(item.Id, Tier(item.Rarity), onlyForever ? 0 : t.DefaultDays[Tier(item.Rarity)], item.MinRank, false));
		}
		return pool;
	}

	/// <summary>Os itens da caixa de brinde, conferidos com o catálogo de agora.</summary>
	public static List<LootCandidate> GiftPool(LootTable t, IEnumerable<CatalogEntry> catalog) =>
		Listed(t.Gift.Items, catalog.Where(i => i.Enabled && !i.Starter && !IsBox(i.Id)).ToDictionary(i => i.Id));

	private static List<LootCandidate> Listed(IEnumerable<LootPoolEntry> entries, Dictionary<string, CatalogEntry> items)
	{
		var pool = new List<LootCandidate>();
		foreach (LootPoolEntry e in entries)
			if (items.TryGetValue(e.ItemId ?? "", out CatalogEntry item))
				pool.Add(new LootCandidate(item.Id, Tier(item.Rarity), e.Days, item.MinRank, item.Consumable));
		return pool;
	}

	/// <summary>O que entra no sorteio automático: equipamento e aparência.
	/// Serviço e espaço de conjunto só saem da caixa se o painel puser na lista.</summary>
	private static readonly string[] AutoKinds = { ItemKinds.Weapon, ItemKinds.Utility, ItemKinds.WolfUpgrade, ItemKinds.Character, ItemKinds.Photo };

	private static int Tier(int rarity) => Math.Clamp(rarity, 0, Rarities - 1);

	/// <summary>Um valor do mínimo ao máximo puxado para baixo: o cubo de um
	/// número de 0 a 1. Metade das vezes fica no primeiro oitavo da faixa; só
	/// uma em vinte passa de 86% dela.</summary>
	public static long Skewed(int min, int max, double u) => Math.Max(MinAmount, min + (long)Math.Round((max - min) * u * u * u));

	/// <summary>A cor do prêmio em Cash ou XP: comum, incomum ou raro, pelo
	/// quanto de sorte foi (o roxo e o dourado ficam para os itens).</summary>
	public static int AmountRarity(double u) => u < 0.70 ? 0 : u < 0.93 ? 1 : 2;

	/// <summary>
	/// Abre uma caixa. <paramref name="next"/> dá números de 0 a 1 (do
	/// gerador do servidor; nos testes, os que o teste quiser).
	/// </summary>
	public static LootPrize Roll(LootTable t, IReadOnlyList<LootCandidate> pool, LootContext ctx, Func<double> next)
	{
		// A garantia vem antes da sorte: a caixa de número N sem lendário é
		// lendária; a de número N sem épico é épica (ou lendária, na
		// proporção dos pesos das duas).
		bool pity = false;
		int tier;
		if (t.PityLegendary > 0 && ctx.DryLegendary + 1 >= t.PityLegendary)
		{
			tier = Legendary;
			pity = true;
		}
		else if (t.PityEpic > 0 && ctx.DryEpic + 1 >= t.PityEpic)
		{
			double epic = t.RarityWeights[Epic], legendary = t.RarityWeights[Legendary];
			tier = epic + legendary > 0 && next() * (epic + legendary) >= epic ? Legendary : Epic;
			pity = true;
		}
		else
		{
			double roll = next() * t.TotalWeight;
			if ((roll -= t.CashWeight) < 0) return Amount(LootKinds.Cash, t.CashMin, t.CashMax, ctx, next);
			if ((roll -= t.XpWeight) < 0) return Amount(LootKinds.Xp, t.XpMin, t.XpMax, ctx, next);
			tier = 0;
			while (tier < Rarities - 1 && (roll -= t.RarityWeights[tier]) >= 0) tier++;
		}

		int dryEpic = tier >= Epic ? 0 : ctx.DryEpic + 1, dryLegendary = tier >= Legendary ? 0 : ctx.DryLegendary + 1;

		// Só o que a patente do jogador usa. Sem item nessa raridade, o Cash dela.
		var fits = pool.Where(c => c.Rarity == tier && c.MinRank <= ctx.Rank).ToList();
		if (fits.Count == 0)
			return new LootPrize(LootKinds.Cash, tier, null, 0, Paid(t, tier)) { Pity = pity, DryEpic = dryEpic, DryLegendary = dryLegendary };

		// Primeiro o que ele ainda não tem para sempre; se já tem todos, sai
		// um repetido, que vira Cash.
		var fresh = fits.Where(c => c.Consumable || !OwnedForever(ctx, c.ItemId)).ToList();
		bool duplicate = fresh.Count == 0;
		var from = duplicate ? fits : fresh;
		LootCandidate won = from[Math.Min((int)(next() * from.Count), from.Count - 1)];

		if (duplicate)
			return new LootPrize(LootKinds.Item, tier, won.ItemId, won.Days, Paid(t, tier))
				{ Duplicate = true, Pity = pity, DryEpic = dryEpic, DryLegendary = dryLegendary };

		return new LootPrize(LootKinds.Item, tier, won.ItemId, won.Consumable ? 0 : won.Days, 0)
		{
			Pity = pity, DryEpic = dryEpic, DryLegendary = dryLegendary,
			Uses = won.Consumable ? 1 : 0,
			ExpiresAt = won.Consumable ? null : Expiry(ctx, won)
		};
	}

	/// <summary>
	/// Abre uma caixa de brinde: um dos itens escolhidos, com a mesma chance
	/// cada um, entre os que a patente usa e o jogador ainda não tem para
	/// sempre. Já tem todos? Sai um repetido, que vira o Cash da raridade.
	/// Nenhum serve (ou o painel esvaziou a lista)? Cash. Não mexe na
	/// contagem da garantia: brinde não é sorte.
	/// </summary>
	public static LootPrize RollGift(LootTable t, IReadOnlyList<LootCandidate> pool, LootContext ctx, Func<double> next)
	{
		var fits = pool.Where(c => c.MinRank <= ctx.Rank).ToList();
		if (fits.Count == 0)
		{
			double u = next();
			return new LootPrize(LootKinds.Cash, AmountRarity(u), null, 0, Skewed(t.CashMin, t.CashMax, u)) { DryEpic = ctx.DryEpic, DryLegendary = ctx.DryLegendary };
		}

		var fresh = fits.Where(c => c.Consumable || !OwnedForever(ctx, c.ItemId)).ToList();
		bool duplicate = fresh.Count == 0;
		var from = duplicate ? fits : fresh;
		LootCandidate won = from[Math.Min((int)(next() * from.Count), from.Count - 1)];

		if (duplicate)
			return new LootPrize(LootKinds.Item, won.Rarity, won.ItemId, won.Days, Paid(t, won.Rarity))
				{ Duplicate = true, DryEpic = ctx.DryEpic, DryLegendary = ctx.DryLegendary };

		return new LootPrize(LootKinds.Item, won.Rarity, won.ItemId, won.Consumable ? 0 : won.Days, 0)
		{
			DryEpic = ctx.DryEpic, DryLegendary = ctx.DryLegendary,
			Uses = won.Consumable ? 1 : 0,
			ExpiresAt = won.Consumable ? null : Expiry(ctx, won)
		};
	}

	private static LootPrize Amount(string kind, int min, int max, LootContext ctx, Func<double> next)
	{
		double u = next();
		return new LootPrize(kind, AmountRarity(u), null, 0, Skewed(min, max, u)) { DryEpic = ctx.DryEpic + 1, DryLegendary = ctx.DryLegendary + 1 };
	}

	private static bool OwnedForever(LootContext ctx, string itemId) =>
		ctx.Owned.TryGetValue(itemId, out OwnedItem owned) && owned.ExpiresAt == null;

	/// <summary>Até quando vale o item que saiu: soma ao tempo que o jogador
	/// ainda tinha dele, como na loja.</summary>
	private static DateTime? Expiry(LootContext ctx, LootCandidate won)
	{
		if (won.Days == 0) return null;
		ctx.Owned.TryGetValue(won.ItemId, out OwnedItem owned);
		DateTime from = owned?.ExpiresAt != null && owned.ExpiresAt > ctx.Now ? owned.ExpiresAt.Value : ctx.Now;
		return from.AddDays(won.Days);
	}

	/// <summary>A chance de cada coisa, de 0 a 1, na ordem: Cash, XP, comum … lendário.</summary>
	public static double[] Chances(LootTable t)
	{
		double total = t.TotalWeight;
		return new[] { t.CashWeight, t.XpWeight }.Concat(t.RarityWeights).Select(w => total <= 0 ? 0 : w / total).ToArray();
	}

	private static Failure Invalid(string code, string message) => new(FailureKind.Invalid, code, message);
}
