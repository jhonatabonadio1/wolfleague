using System.Collections.Generic;

/// <summary>
/// Um conjunto de equipamento: primária, secundária (a pistola), a segunda
/// primária quando liberada, e até dois utilitários. É a unidade de compra — paga-se o conjunto, não a arma
/// (docs/CONJUNTOS.md).
///
/// Guarda só ids. O custo nunca é salvo: é sempre somado a partir do
/// <see cref="Arsenal"/>, então um ajuste de preço chega a todos os
/// conjuntos de todo mundo sem migração.
///
/// Classe simples e não Resource porque vive num arquivo de perfil em
/// JSON, fora do projeto, e não precisa de Inspector.
/// </summary>
public sealed class LoadoutSet
{
	public const int MaxNameLength = 16;
	public const int MaxUtilities = 2;

	public string Name { get; set; } = "Novo conjunto";
	public bool IsDefault { get; set; }
	public string Primary { get; set; } = Arsenal.DefaultPrimary;
	public string Secondary { get; set; } = Arsenal.DefaultSecondary;
	/// <summary>A segunda primária (Jhon, 28/11: "caso compre, abrirá outro slot
	/// de arma primária, mantendo o da pistola; para selecionar a outra arma no
	/// jogo aperto 1 para trocar entre elas"). Vazia sem o item do conjunto. Não
	/// paga KP ("a arma primária 2 do conjunto não tem cobrança do KP"): quem
	/// paga é o item, na loja.</summary>
	public string Primary2 { get; set; } = "";
	/// <summary>A faca do conjunto (19/11: as versões da faca). A comum é de todo mundo.</summary>
	public string Melee { get; set; } = Arsenal.KnifeId;
	public List<string> Utilities { get; set; } = new();

	/// <summary>Qual dos quatro conjuntos este é (0 a 3), posto pelo perfil a
	/// cada leitura: a segunda primária é liberada por conjunto (<see cref="Catalog.SecondPrimaryId"/>).
	/// Não vai para o arquivo — é a posição na lista.</summary>
	[System.Text.Json.Serialization.JsonIgnore]
	public int Index { get; set; }

	/// <summary>O conjunto tem o espaço da segunda primária: o jogador tem o
	/// item Segunda primária dele (Jhon, 28/11).</summary>
	public bool SecondPrimaryUnlocked => Profile.Owns(Catalog.SecondPrimaryId(Index));

	/// <summary>Leva uma segunda primária.</summary>
	public bool HasSecondPrimary => !string.IsNullOrEmpty(Primary2);

	/// <summary>Arma de fogo que não é do espaço da pistola.</summary>
	public static bool IsPrimaryWeapon(string id) => Arsenal.Get(id) != null && !Arsenal.IsSecondary(id);

	/// <summary>Soma simples dos itens — sem desconto nem bônus de
	/// combinação. O jogador tem que conseguir somar de cabeça olhando a
	/// tela. O padrão custa zero sempre.</summary>
	public int TotalCost()
	{
		if (IsDefault) return 0;

		int cost = Arsenal.CostOf(Primary) + Arsenal.CostOf(Secondary);
		foreach (string id in Utilities)
			cost += Arsenal.CostOf(id);

		return cost;
	}

	public bool IsAffordable(float wp) => TotalCost() <= wp;

	/// <summary>Os itens que se pagam com WP (a primária, a secundária e
	/// os utilitários; a segunda primária é de graça). O padrão não tem nenhum: é de graça.</summary>
	public IEnumerable<string> PaidItems()
	{
		if (IsDefault) yield break;
		yield return Primary;
		yield return Secondary;
		foreach (string id in Utilities) yield return id;
	}

	/// <summary>O que falta pagar nesta partida: só os itens que ainda não
	/// foram pagos nela (Jhon, 26/11: morrer não tira KP — a arma paga fica
	/// desbloqueada até o fim da partida; <see cref="MatchKp"/>).</summary>
	public int CostIn(MatchKp kp) => kp == null ? TotalCost() : kp.CostOf(PaidItems(), Arsenal.CostOf);

	public int GrenadeCount()
	{
		int count = 0;
		foreach (string id in Utilities)
			count += Arsenal.GetUtility(id)?.Count ?? 0;

		return count;
	}

	/// <summary>
	/// As regras do editor. Note o que NÃO está aqui: teto de custo.
	/// Um conjunto de 2000 WP que raramente se consegue pagar é uma
	/// meta, não um erro — o documento avisa que essa é a primeira regra
	/// que alguém tenta "consertar".
	/// </summary>
	public bool Validate(out string error)
	{
		error = null;

		if (string.IsNullOrEmpty(Primary) || Arsenal.Get(Primary) == null)
			error = "Primária obrigatória";
		else if (string.IsNullOrEmpty(Secondary) || Arsenal.Get(Secondary) == null)
			error = "Secundária obrigatória";
		else if (!IsPrimaryWeapon(Primary) || !Arsenal.IsSecondary(Secondary))
			error = "Arma no espaço errado";
		else if (HasSecondPrimary && !IsPrimaryWeapon(Primary2))
			error = "A segunda primária precisa ser uma primária";
		else if (Utilities.Count > MaxUtilities)
			error = Loc.F("Máximo {0} utilitários", MaxUtilities);
		else if (HasDuplicates())
			error = "Item repetido no mesmo conjunto";
		else if (HasSecondPrimary && !SecondPrimaryUnlocked)
			error = "Este conjunto não tem o espaço da segunda primária: libere-o na loja";
		else if (Utilities.Count == MaxUtilities && Arsenal.GetUtility(Utilities[1]) is UtilityInfo second
				 && !second.AllowedInSecondSlot)
			error = "O segundo utilitário só aceita granada de luz ou de fumaça";
		else if (IsDefault && !DefaultAllows())
			error = "Este item não pode ir no conjunto padrão";
		else if (MissingItem() is string missing)
			// (diz qual: "Item fora do inventário" sozinho mandava procurar a arma que se
			// acabou de comprar, e o que faltava era outro item do conjunto — Jhon, 07/12)
			error = Loc.F("{0} fora do inventário ou vencido", Catalog.Get(missing)?.Name is string name ? Loc.T(name) : Arsenal.NameOf(missing));

		return error == null;
	}

	/// <summary>
	/// O que pode ir no conjunto padrão. Arma: só as comuns (pedido do Jhon,
	/// 19/11: "a AR-15 não pode ser definida como padrão, somente arma comum
	/// pode") — e de graça, como todo o padrão (<see cref="TotalCost"/>).
	/// Utilitário: o que é gratuito ou o que o catálogo libera para ele
	/// (<see cref="CatalogItem.DefaultOk"/>, a granada de choque).
	/// </summary>
	public static bool AllowedInDefault(string id)
	{
		if (string.IsNullOrEmpty(id) || Arsenal.IsStock(id)) return true;
		if (Arsenal.Get(id) != null || Arsenal.IsKnife(id)) return Catalog.Get(id)?.Rarity == 0;
		return Arsenal.CostOf(id) <= 0 || Catalog.Get(id)?.DefaultOk == true;
	}

	private bool DefaultAllows()
	{
		if (!AllowedInDefault(Primary) || !AllowedInDefault(Secondary) || !AllowedInDefault(Melee)) return false;
		if (HasSecondPrimary && !AllowedInDefault(Primary2)) return false;
		foreach (string id in Utilities)
			if (!AllowedInDefault(id)) return false;
		return true;
	}

	private int RawCost()
	{
		int cost = Arsenal.CostOf(Primary) + Arsenal.CostOf(Secondary);
		foreach (string id in Utilities) cost += Arsenal.CostOf(id);
		return cost;
	}

	private bool HasDuplicates()
	{
		// A mesma arma nas duas primárias.
		if (HasSecondPrimary && Primary2 == Primary) return true;

		var seen = new HashSet<string>();
		foreach (string id in Utilities)
			if (!seen.Add(id)) return true;

		return false;
	}

	/// <summary>O primeiro item do conjunto que o jogador não tem (ou que
	/// venceu); nulo se tem todos.</summary>
	public string MissingItem()
	{
		if (!Profile.Owns(Primary)) return Primary;
		if (HasSecondPrimary && !Profile.Owns(Primary2)) return Primary2;
		if (!Profile.Owns(Secondary)) return Secondary;
		if (!Profile.Owns(Melee ?? Arsenal.KnifeId)) return Melee;

		foreach (string id in Utilities)
			if (!Profile.Owns(id)) return id;

		return null;
	}

	/// <summary>Itens do conjunto em texto, um por linha.</summary>
	public string Describe()
	{
		var lines = new List<string> { Arsenal.NameOf(Primary) };
		if (HasSecondPrimary) lines.Add(Arsenal.NameOf(Primary2));
		lines.Add(Arsenal.NameOf(Secondary));
		foreach (string id in Utilities) lines.Add(Arsenal.NameOf(id));
		return string.Join("\n", lines);
	}

	public LoadoutSet Clone() => new LoadoutSet
	{
		Name = Name,
		IsDefault = IsDefault,
		Primary = Primary,
		Secondary = Secondary,
		Primary2 = Primary2,
		Melee = Melee,
		Index = Index,
		Utilities = new List<string>(Utilities)
	};
}
