using System;
using System.Globalization;
using System.Text.Json.Nodes;

/// <summary>O que saiu de uma caixa de recompensa, como o servidor disse.</summary>
public sealed class LootPrize
{
	public const string Cash = "cash", Xp = "xp", Item = "item";

	public string Kind = Cash;
	/// <summary>0 comum … 4 lendário: a cor da abertura.</summary>
	public int Rarity;
	public string ItemId;
	/// <summary>Por quantos dias vem o item (0: para sempre).</summary>
	public int Days;
	/// <summary>O Cash ou o XP — e, no item repetido, o Cash que entrou no lugar dele.</summary>
	public long Amount;
	/// <summary>O jogador já tinha o item para sempre: levou Cash.</summary>
	public bool Duplicate;
	/// <summary>Saiu pela garantia.</summary>
	public bool Pity;
	/// <summary>Quantas caixas a conta ainda tem depois desta.</summary>
	public int BoxesLeft;

	/// <summary>O nome e o tipo do item, como o servidor os tem: para mostrar
	/// um item que este jogo ainda não conhece (<see cref="Unknown"/>).</summary>
	public string ItemName, ItemType;

	public bool IsItem => Kind == Item;
	public CatalogItem Catalogued => IsItem ? Catalog.Get(ItemId) : null;

	/// <summary>Saiu um item que este jogo não tem no catálogo: uma versão
	/// antiga do jogo, ou um item que o painel criou. Está na conta, mas não
	/// há foto nem como usar até o jogo atualizar. (Até 11/12 a tela mostrava
	/// isto como "+0 Cash".)</summary>
	public bool Unknown => IsItem && Catalogued == null;

	/// <summary>O nome do item que saiu, mesmo que o jogo não o conheça.</summary>
	public string ShownName => Catalogued?.Name ?? (string.IsNullOrWhiteSpace(ItemName) ? Loc.T("Item novo") : ItemName);

	public static LootPrize From(JsonObject body)
	{
		JsonNode p = body?["prize"];
		return new LootPrize
		{
			Kind = p?["kind"]?.GetValue<string>() ?? Cash,
			Rarity = Math.Clamp(p?["rarity"]?.GetValue<int>() ?? 0, 0, 4),
			ItemId = p?["itemId"]?.GetValue<string>(),
			ItemName = p?["itemName"]?.GetValue<string>(),
			ItemType = p?["itemType"]?.GetValue<string>(),
			Days = p?["days"]?.GetValue<int>() ?? 0,
			Amount = p?["amount"]?.GetValue<long>() ?? 0,
			Duplicate = p?["duplicate"]?.GetValue<bool>() ?? false,
			Pity = p?["pity"]?.GetValue<bool>() ?? false,
			BoxesLeft = body?["boxes"]?.GetValue<int>() ?? 0
		};
	}
}

/// <summary>
/// A caixa de recompensa, do lado do jogo (Jhon, 28/11). A caixa é um item
/// consumível do inventário (<see cref="BoxId"/>): ganha-se uma ao criar a
/// conta e uma a cada nível, e abrir gasta uma. **O sorteio é do servidor**
/// (<c>LootRules</c>): o jogo pede, mostra a abertura
/// (<see cref="LootboxOverlay"/>) e revela o que o servidor já entregou.
///
/// As chances que o painel regula vêm com os dados do jogo
/// (<see cref="ServerData.Loot"/>) e a tela as mostra a quem vai abrir.
/// </summary>
public static class Loot
{
	public const string BoxId = "caixa";

	/// <summary>A caixa de brinde: quem abre o jogo ganha uma, e ela sorteia
	/// um dos itens que o painel escolheu (<see cref="GiftItems"/>).</summary>
	public const string GiftId = "caixa_brinde";

	public static bool IsBox(CatalogItem item) => item?.Id is BoxId or GiftId;

	/// <summary>Quantas caixas deste tipo a conta tem para abrir.</summary>
	public static int BoxesOf(string boxId) => Profile.Find(boxId)?.Uses ?? 0;

	/// <summary>Quantas caixas a conta tem para abrir, das duas.</summary>
	public static int Boxes => BoxesOf(BoxId) + BoxesOf(GiftId);

	/// <summary>A que se abre primeiro: o brinde, se houver.</summary>
	public static string NextBox => BoxesOf(GiftId) > 0 ? GiftId : BoxId;

	/// <summary>Os itens que podem sair da caixa de brinde, como o painel os escolheu.</summary>
	public static System.Collections.Generic.List<(CatalogItem Item, int Days)> GiftItems()
	{
		var list = new System.Collections.Generic.List<(CatalogItem, int)>();
		if (ServerData.Loot?["gift"]?["items"] is not JsonArray items) return list;
		foreach (JsonNode entry in items)
			if (Catalog.Get(entry?["id"]?.GetValue<string>()) is CatalogItem item)
				list.Add((item, (int)Number(entry["days"], 0)));
		return list;
	}

	/// <summary>Os nomes das linhas de <see cref="Chances"/>.</summary>
	public static readonly string[] ChanceNames = { "Cash", "XP", "Item comum", "Item incomum", "Item raro", "Item épico", "Item lendário" };

	/// <summary>A raridade de cada linha de <see cref="Chances"/> (−1: Cash e XP).</summary>
	public static readonly int[] ChanceRarity = { -1, -1, 0, 1, 2, 3, 4 };

	// Os pesos de fábrica (os mesmos do servidor), para a tela antes de o servidor responder.
	private static readonly double[] BuiltIn = { 42, 18, 18, 14, 6, 1.7, 0.3 };

	/// <summary>A chance de cada prêmio, de 0 a 1: Cash, XP e item comum,
	/// incomum, raro, épico e lendário.</summary>
	public static double[] Chances()
	{
		double[] weights = (double[])BuiltIn.Clone();
		JsonNode w = ServerData.Loot?["weights"];
		if (w != null)
		{
			weights[0] = Number(w["cash"], weights[0]);
			weights[1] = Number(w["xp"], weights[1]);
			if (w["rarity"] is JsonArray rarity)
				for (int i = 0; i < 5 && i < rarity.Count; i++) weights[2 + i] = Number(rarity[i], weights[2 + i]);
		}

		double total = 0;
		foreach (double x in weights) total += x;
		for (int i = 0; i < weights.Length; i++) weights[i] = total <= 0 ? 0 : weights[i] / total;
		return weights;
	}

	/// <summary>De quantas em quantas caixas o servidor garante um épico e um
	/// lendário (0: sem garantia).</summary>
	public static (int Epic, int Legendary) Pity()
	{
		JsonNode p = ServerData.Loot?["pity"];
		return ((int)Number(p?["epic"], 40), (int)Number(p?["legendary"], 200));
	}

	/// <summary>"12,5%", "0,3%": uma casa quando a chance é pequena.</summary>
	public static string Percent(double chance)
	{
		double percent = chance * 100;
		return percent.ToString(percent >= 10 || percent == Math.Floor(percent) ? "0" : percent >= 1 ? "0.#" : "0.##", CultureInfo.CurrentCulture) + "%";
	}

	/// <summary>Por quanto tempo vem o item: "3 dias", "Para sempre".</summary>
	public static string Term(int days) => days <= 0 ? Loc.T("Para sempre") : days == 1 ? Loc.T("1 dia") : Loc.F("{0} dias", days);

	private static double Number(JsonNode node, double fallback)
	{
		try { return node == null ? fallback : Math.Max(0, node.GetValue<double>()); }
		catch (Exception e) when (e is InvalidOperationException or FormatException) { return fallback; }
	}
}
