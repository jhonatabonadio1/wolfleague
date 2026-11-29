using Godot;

/// <summary>
/// Os **níveis** (Jhon, 21/11: "ao invés de patentes, será níveis; cada
/// nível tem uma borda", no modelo do Overwatch). O nome da classe ficou
/// <c>Ranks</c> e o número continua sendo o "rank" no código, no servidor
/// e no banco: <c>rank</c> 0 é o **nível 1**. Mudou a regra, não o dado —
/// o XP de cada conta é o mesmo, só passa a ser lido como nível.
///
/// Como se lê um nível L (= rank + 1):
///
/// | L | metal | estrelas | número na placa |
/// |---|---|---|---|
/// | 1–99 | Bronze | 0 | L |
/// | 100–599 | Bronze | 1 a 5, uma a cada 100 | L % 100 |
/// | 600–1099 | Prata | 1 a 5 | L % 100 |
/// | 1100–1599 | Ouro | … | … |
/// | 1600–2099 | Platina | | |
/// | 2100–2599 | Diamante | | |
/// | 2600–2999 | Mestre | | |
/// | 3000 | **Coral** | 5 | 3000 |
///
/// Os níveis 1 a 99 eram "Iniciante" (ferro); saiu a pedido do Jhon (28/11:
/// "tire esse iniciante, começa a partir do bronze"). A faixa continua
/// existindo na conta (<see cref="Family"/> 0: sem estrela, prêmio menor
/// na promoção — o servidor faz a mesma conta), mas o que se vê é o
/// Bronze (<see cref="Metal"/>), como no Overwatch: a borda de bronze do 1
/// ao 599, a primeira estrela no 100.
///
/// O nível 520 aparece "20 ★★★★★" em bronze. A borda (assets/ui/bordas/)
/// muda a cada 10 níveis dentro do metal (placas, asas, presas, coroa) — 7
/// metais × 10 desenhos, gerados por tools/bordas.py, e as dez se repetem a
/// cada 100 níveis (a estrela conta as centenas).
///
/// **O nível 3000 tem uma borda só dele, a Coral** (Jhon, 28/11: "a moldura
/// do nível 3000 tem que ser algo único e chamativo, é a faixa coral do jiu
/// no meu game"): vermelho e preto com ouro, `coral.png`, com o brilho
/// animado próprio (<c>FrameShine</c>). Para a conta de Presas e de estrelas
/// ela continua Mestre (<see cref="Family"/> não muda: o servidor usa a
/// mesma); só o nome, a cor e a borda são da Coral. A lista de todas as
/// bordas é a tela <c>FramesScreen</c> (perfil → "Todas as bordas").
///
/// A curva: do nível L ao L+1 custa 100 + 10 × (L−1) XP, até o teto de
/// 1.000 (a partir do 91). Uma partida rende uns 70 a 100 XP
/// (<see cref="Rewards"/>): o nível 2 sai na primeira partida, o 10 em
/// umas 12, o 100 (bronze) em umas 600, e daí ~10 partidas por nível.
/// Sem rebaixamento.
///
/// <b>A mesma conta está no servidor</b> (RankRule.cs): mudou aqui, mude lá.
/// </summary>
public static class Ranks
{
	/// <summary>Nível máximo: 3000 (rank 2999).</summary>
	public const int Count = 3000;

	/// <summary>Sem nível: os bots. O bot aparece sem borda, só com "Bot".</summary>
	public const int None = -1;

	/// <summary>Custo de subir do nível L para o L+1 cresce até este teto.</summary>
	private const int CostStart = 100, CostStep = 10, CostCap = 1000;
	private const int Ramp = (CostCap - CostStart) / CostStep;   // 90 níveis até o teto

	/// <summary>Os metais que se veem, por <see cref="Metal"/> − 1: 1 Bronze … 6 Mestre.</summary>
	public static readonly string[] MetalNames = { "Bronze", "Prata", "Ouro", "Platina", "Diamante", "Mestre" };

	/// <summary>A cor de cada metal (por <see cref="Metal"/> − 1): a da borda,
	/// a da placa e a das estrelas (28/11: Platina é cromo branco-azulado,
	/// Diamante cristal ciano, Mestre ametista — as de `tools/bordas.py`).</summary>
	public static readonly Color[] MetalColors =
	{
		new("c98a5e"), new("cdd6e1"), new("f2c14e"), new("c6dbff"), new("7fe3ff"), new("b982ff")
	};

	/// <summary>O primeiro e o último metal que se veem.</summary>
	public const int FirstMetal = 1, LastMetal = 6;

	/// <summary>A Coral: o nome e a cor da borda do nível 3000. A borda é
	/// preta com ouro (Jhon, 28/11: "o último nível borda black"); a cor que
	/// a representa em texto, placa e estrelas é a das luzes dela, o
	/// vermelho-coral.</summary>
	public const string CoralName = "Coral";
	public static readonly Color CoralColor = new("ff4f55");

	/// <summary>Desenhos de borda por metal (um a cada 10 níveis).</summary>
	public const int TiersPerFamily = 10;

	public static int Clamp(int rank) => Mathf.Clamp(rank, 0, Count - 1);

	/// <summary>O nível que se mostra (1 a 3000).</summary>
	public static int LevelOf(int rank) => Clamp(rank) + 1;

	/// <summary>O nível máximo, 3000: a borda Coral.</summary>
	public static bool IsCoral(int rank) => rank >= Count - 1;

	/// <summary>A faixa da conta: 0 do 1 ao 99 (sem estrela), 1 Bronze com
	/// estrela ... 6 Mestre. É a conta do prêmio de promoção, a mesma do
	/// servidor (<c>RankRule.Family</c>); o que se mostra é <see cref="Metal"/>.</summary>
	public static int Family(int rank)
	{
		int level = LevelOf(rank);
		return level < 100 ? 0 : Mathf.Min(1 + (level - 100) / 500, LastMetal);
	}

	/// <summary>O metal que se vê, 1 Bronze ... 6 Mestre: a faixa 0 (níveis 1 a 99) é Bronze.</summary>
	public static int Metal(int rank) => Mathf.Max(FirstMetal, Family(rank));

	/// <summary>Estrelas embaixo da borda: uma a cada 100 níveis, de 1 a 5 por metal.</summary>
	public static int Stars(int rank)
	{
		int level = LevelOf(rank);
		return level < 100 ? 0 : Mathf.Min((level - 100) % 500 / 100 + 1, 5);
	}

	/// <summary>O desenho da borda dentro do metal, 0 a 9: muda a cada 10 níveis.</summary>
	public static int Tier(int rank) => LevelOf(rank) % 100 / 10;

	/// <summary>O arquivo da borda em <c>assets/ui/bordas/</c>, sem o <c>.png</c>:
	/// "3_7" (metal_desenho), ou "coral" no nível 3000.</summary>
	public static string FrameId(int rank) => IsCoral(rank) ? "coral" : $"{Metal(rank)}_{Tier(rank)}";

	/// <summary>O primeiro rank que usa o desenho <paramref name="tier"/> do
	/// <paramref name="metal"/> (a lista de bordas mostra esse nível). No
	/// Bronze o desenho 0 vai do 1 ao 9 e o 1 começa no 10; nos outros metais
	/// o desenho 0 é a centena cheia (600, 1100...).</summary>
	public static int FirstRankOf(int metal, int tier)
	{
		int level = metal <= FirstMetal ? Mathf.Max(1, tier * 10) : 100 + (metal - 1) * 500 + tier * 10;
		return Clamp(level - 1);
	}

	/// <summary>Quanto a borda brilha (<c>FrameShine</c>: reflexo e estrelinhas),
	/// de 0 a 1. Nada no começo do Bronze; cresce com o metal e, dentro
	/// dele, com o desenho — a prata começa em 0,18, o ouro em 0,36, o
	/// Mestre e a Coral chegam a 1.</summary>
	public static float Shine(int rank)
	{
		if (IsCoral(rank)) return 1f;
		float shine = (Metal(rank) - 1) * 0.18f + Tier(rank) * 0.02f;
		return shine < 0.1f ? 0f : Mathf.Min(shine, 1f);
	}

	/// <summary>O número da placa: o nível sem as centenas (as estrelas contam
	/// elas). A Coral mostra o 3000 inteiro: é o número que importa.</summary>
	public static int Shown(int rank) => IsCoral(rank) ? Count : LevelOf(rank) < 100 ? LevelOf(rank) : LevelOf(rank) % 100;

	/// <summary>O número da placa escrito: a partir do 100 tem sempre dois
	/// dígitos ("00 ★★★★★" é o 2000, "07 ★" o 107), como um contador — o "0"
	/// sozinho nas centenas cheias parecia erro (Jhon, 28/11, print do chip).</summary>
	public static string ShownText(int rank) => IsCoral(rank) || LevelOf(rank) < 100 ? Shown(rank).ToString() : Shown(rank).ToString("00");

	// Já no idioma do jogo (Loc): quem usa só mostra.
	public static string NameOf(int rank) => rank < 0 ? Loc.T("Bot") : Loc.F("Nível {0}", LevelOf(rank));
	public static string FamilyName(int rank) => IsCoral(rank) ? Loc.T(CoralName) : Loc.T(MetalNames[Metal(rank) - 1]);
	public static Color ColorOf(int rank) => rank < 0 ? new Color("8a93a0") : IsCoral(rank) ? CoralColor : MetalColors[Metal(rank) - 1];

	/// <summary>A cor do metal para **texto**: um pouco mais clara.</summary>
	public static Color InkOf(int rank) => ColorOf(rank).Lightened(0.18f);

	/// <summary>XP acumulado necessário para chegar ao rank (nível rank + 1).</summary>
	public static long XpFor(int rank)
	{
		long r = Clamp(rank);
		if (r <= Ramp) return CostStart * r + CostStep * r * (r - 1) / 2;
		return XpFor(Ramp) + CostCap * (r - Ramp);
	}

	public static int RankFor(long xp)
	{
		int low = 0, high = Count - 1;   // o maior rank com XpFor(rank) <= xp
		while (low < high)
		{
			int mid = (low + high + 1) / 2;
			if (XpFor(mid) <= xp) low = mid; else high = mid - 1;
		}
		return low;
	}

	/// <summary>Quanto do nível atual já foi percorrido, de 0 a 1. No último, sempre 1.</summary>
	public static float Progress(long xp)
	{
		int rank = RankFor(xp);
		if (rank >= Count - 1) return 1f;
		long from = XpFor(rank), to = XpFor(rank + 1);
		return Mathf.Clamp((float)(xp - from) / (to - from), 0f, 1f);
	}

	/// <summary>Presas ao subir para o rank: 20 por nível; borda nova (a cada
	/// 10) vale mais, e estrela nova (a cada 100) mais ainda.</summary>
	public static int PromotionReward(int rank)
	{
		int level = LevelOf(rank);
		if (level % 100 == 0) return 500 + 100 * Family(rank);
		if (level % 10 == 0) return 100 + 25 * Family(rank);
		return 20;
	}

	/// <summary>A subida que merece a tela de promoção: borda ou estrela nova.
	/// Os outros níveis só aparecem na barra do resultado.</summary>
	public static bool IsMilestone(int rank) => LevelOf(rank) % 10 == 0;
}
