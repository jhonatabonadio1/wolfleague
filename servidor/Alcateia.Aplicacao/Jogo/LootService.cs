using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Alcateia.Aplicacao.Portas;
using Alcateia.Dominio;
using Alcateia.Dominio.Contas;
using Alcateia.Dominio.Loja;

namespace Alcateia.Aplicacao.Jogo;

/// <summary>
/// A tabela da caixa como o painel a guarda (a configuração <c>caixas</c>) e
/// como o jogo a lê em <c>/v1/gamedata</c> — as chances são públicas: o jogo
/// mostra a quem vai abrir.
///
/// <code>
/// { "perLevel": 1, "signup": 1,
///   "weights": { "cash": 42, "xp": 18, "rarity": [18, 14, 6, 1.7, 0.3] },
///   "cash": [50, 600], "xp": [25, 250],
///   "compensation": [60, 150, 400, 1000, 2500],
///   "days": [3, 3, 7, 15, 0],
///   "pity": { "epic": 40, "legendary": 200 },
///   "items": null,             // ou [ { "id": "ak74", "days": 3 }, ... ]
///   "gift": { "on": false, "daily": true, "key": "brinde", "items": [] } }
/// </code>
/// </summary>
public static class LootConfig
{
	public static readonly string Default = ToJson(new LootTable()).ToJsonString();

	/// <summary>Lê a tabela. Campo que falta ou veio torto fica com o valor
	/// de fábrica: uma configuração velha no banco não derruba a caixa.</summary>
	public static LootTable Parse(JsonNode node)
	{
		var d = new LootTable();
		if (node is not JsonObject o) return d;

		return new LootTable
		{
			PerLevel = Int(o["perLevel"], d.PerLevel),
			OnSignup = Int(o["signup"], d.OnSignup),
			CashWeight = Number(o["weights"]?["cash"], d.CashWeight),
			XpWeight = Number(o["weights"]?["xp"], d.XpWeight),
			RarityWeights = List(o["weights"]?["rarity"], d.RarityWeights, Number),
			CashMin = Int(At(o["cash"], 0), d.CashMin),
			CashMax = Int(At(o["cash"], 1), d.CashMax),
			XpMin = Int(At(o["xp"], 0), d.XpMin),
			XpMax = Int(At(o["xp"], 1), d.XpMax),
			Compensation = List(o["compensation"], d.Compensation, Int),
			DefaultDays = List(o["days"], d.DefaultDays, Int),
			PityEpic = Int(o["pity"]?["epic"], d.PityEpic),
			PityLegendary = Int(o["pity"]?["legendary"], d.PityLegendary),
			Items = o["items"] is JsonArray items ? Entries(items) : null,
			Gift = o["gift"] is JsonObject g
				? new LootGift
				{
					On = g["on"] is JsonValue on && on.TryGetValue(out bool isOn) && isOn,
					Daily = g["daily"] is not JsonValue daily || !daily.TryGetValue(out bool isDaily) || isDaily,
					Key = Text(g["key"]).Trim() is { Length: > 0 } key ? key : d.Gift.Key,
					Items = g["items"] is JsonArray gifts ? Entries(gifts) : d.Gift.Items
				}
				: d.Gift
		};
	}

	private static List<LootPoolEntry> Entries(JsonArray list) =>
		list.OfType<JsonObject>().Select(i => new LootPoolEntry(Text(i["id"]), Int(i["days"], 0))).ToList();

	private static JsonArray Entries(IEnumerable<LootPoolEntry> list) =>
		new(list.Select(i => (JsonNode)new JsonObject { ["id"] = i.ItemId, ["days"] = i.Days }).ToArray());

	public static JsonObject ToJson(LootTable t) => new()
	{
		["perLevel"] = t.PerLevel,
		["signup"] = t.OnSignup,
		["weights"] = new JsonObject
		{
			["cash"] = t.CashWeight, ["xp"] = t.XpWeight,
			["rarity"] = new JsonArray(t.RarityWeights.Select(w => (JsonNode)w).ToArray())
		},
		["cash"] = new JsonArray(t.CashMin, t.CashMax),
		["xp"] = new JsonArray(t.XpMin, t.XpMax),
		["compensation"] = new JsonArray(t.Compensation.Select(c => (JsonNode)c).ToArray()),
		["days"] = new JsonArray(t.DefaultDays.Select(c => (JsonNode)c).ToArray()),
		["pity"] = new JsonObject { ["epic"] = t.PityEpic, ["legendary"] = t.PityLegendary },
		["items"] = t.Items == null ? null : Entries(t.Items),
		["gift"] = new JsonObject { ["on"] = t.Gift.On, ["daily"] = t.Gift.Daily, ["key"] = t.Gift.Key, ["items"] = Entries(t.Gift.Items) }
	};

	private static JsonNode At(JsonNode node, int index) => node is JsonArray list && index < list.Count ? list[index] : null;

	private static IReadOnlyList<T> List<T>(JsonNode node, IReadOnlyList<T> fallback, Func<JsonNode, T, T> read) =>
		node is JsonArray list && list.Count == fallback.Count ? list.Select((n, i) => read(n, fallback[i])).ToList() : fallback;

	private static string Text(JsonNode node) => node is JsonValue v && v.TryGetValue(out string text) ? text ?? "" : "";

	private static int Int(JsonNode node, int fallback) =>
		node is JsonValue v && v.TryGetValue(out double n) && !double.IsNaN(n) && Math.Abs(n) < int.MaxValue ? (int)Math.Round(n) : fallback;

	private static double Number(JsonNode node, double fallback) =>
		node is JsonValue v && v.TryGetValue(out double n) && !double.IsNaN(n) ? n : fallback;
}

/// <summary>O que o jogo recebe ao abrir uma caixa: o prêmio, já na conta,
/// e como ela ficou.</summary>
public sealed record LootReceipt(LootPrize Prize, long Presas, long Xp, int BoxesLeft);

/// <summary>Uma caixa aberta, para o painel.</summary>
public sealed record LootOpening(long Id, DateTime At, long AccountId, string AccountName, int AccountTag, LootPrize Prize);

/// <summary>Quantas caixas saíram com cada prêmio num período.</summary>
public sealed record LootCount(string Kind, int Rarity, int Count, long Amount);

/// <summary>O que o painel mostra das caixas: quantas esperam para ser
/// abertas, o que saiu no período e as últimas aberturas.</summary>
public sealed record LootReport(long Waiting, IReadOnlyList<LootCount> Counts, IReadOnlyList<LootOpening> Recent);

/// <summary>
/// A caixa de recompensa no servidor. O jogo só diz "abrir": o sorteio (com
/// o gerador de números do sistema, não um que o cliente conheça), a
/// garantia e a entrega acontecem aqui, numa transação que trava a conta —
/// dois pedidos ao mesmo tempo não abrem a mesma caixa duas vezes, e o
/// mesmo pedido repetido devolve o mesmo prêmio.
/// </summary>
public sealed class LootService
{
	private readonly IPlayerRepository _players;
	private readonly GameDataService _data;
	private readonly IClock _clock;

	public LootService(IPlayerRepository players, GameDataService data, IClock clock)
	{
		_players = players;
		_data = data;
		_clock = clock;
	}

	/// <summary>De onde vêm os números do sorteio (0 a 1). Os testes trocam.</summary>
	public Func<double> Random { get; set; } = () => RandomNumberGenerator.GetInt32(1 << 30) / (double)(1 << 30);

	/// <summary><paramref name="boxId"/>: a caixa de recompensa (o padrão) ou a de brinde.</summary>
	public Task<LootReceipt> Open(long accountId, string requestId = null, string boxId = null)
	{
		if (!ShopService.ValidRequestId(requestId))
			throw new Failure(FailureKind.Invalid, "pedido_invalido", "Número de pedido inválido.");
		boxId = string.IsNullOrEmpty(boxId) ? LootRules.BoxId : boxId;
		if (!LootRules.IsBox(boxId)) throw new Failure(FailureKind.Invalid, "caixa_invalida", "Isso não é uma caixa.");

		GameData data = _data.Current;
		LootTable table = data.Loot;
		bool gift = boxId == LootRules.GiftId;
		List<LootCandidate> pool = gift ? LootRules.GiftPool(table, data.Catalog) : LootRules.Pool(table, data.Catalog);
		DateTime now = _clock.UtcNow;

		return _players.OpenBox(accountId, boxId, string.IsNullOrEmpty(requestId) ? null : requestId, box =>
		{
			var ctx = new LootContext(RankRule.RankFor(box.Xp), box.DryEpic, box.DryLegendary, box.Owned, now);
			return gift ? LootRules.RollGift(table, pool, ctx, Random) : LootRules.Roll(table, pool, ctx, Random);
		});
	}

	/// <summary>
	/// O jogo abriu: se o brinde está ligado e a conta ainda não recebeu o
	/// deste período (o dia, ou a campanha), ganha uma caixa de brinde.
	/// Devolve quantas ganhou agora (0 ou 1). Chamar de novo não dá outra.
	/// </summary>
	public async Task<int> ClaimGift(long accountId)
	{
		GameData data = _data.Current;
		LootGift gift = data.Loot.Gift;
		if (!gift.On || LootRules.GiftPool(data.Loot, data.Catalog).Count == 0) return 0;
		return await _players.GrantOnce(accountId, gift.Period(_clock.UtcNow), LootRules.GiftId, 1) ? 1 : 0;
	}

	public Task<LootReport> Report(int days) => _players.LootReport(Math.Clamp(days, 1, 365), 60);
}
