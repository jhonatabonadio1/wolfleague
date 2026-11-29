using Godot;

/// <summary>
/// O nível escrito como no Overwatch (Jhon, 21/11: "no header e em locais
/// onde eu mostro a patente, mostre assim"): uma ficha com o número da
/// placa e as estrelas, na cor do metal — o nível 520 é "20 ★★★★★" em
/// bronze; cada estrela é 100 níveis, a cor diz o metal. A caixa do número e
/// as estrelas são pintadas como metal (<see cref="MetalPaint"/>), com o
/// brilho que passa nos níveis altos.
/// </summary>
public partial class LevelChip : Control
{
	private int _rank;

	public int Rank
	{
		get => _rank;
		set
		{
			_rank = value < 0 ? Ranks.None : Ranks.Clamp(value);
			TooltipText = _rank < 0 ? "Bot" : $"{Ranks.NameOf(_rank)} · {Ranks.FamilyName(_rank)}";
			Material = MetalPaint.Sheen(_rank);   // o brilho que passa, nos níveis que brilham
			UpdateMinimumSize();
			QueueRedraw();
		}
	}

	/// <summary>Altura da ficha; a largura sai do número e das estrelas.</summary>
	public float Height { get; set; } = 20f;

	public static LevelChip Make(int rank, float height = 20f)
	{
		var chip = new LevelChip { Height = height, MouseFilter = MouseFilterEnum.Pass, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		chip.Rank = rank;
		return chip;
	}

	private Font Font => GetThemeFont("font", "Label");
	private int FontSize => Mathf.RoundToInt(Height * 0.72f);
	private float StarR => Height * 0.27f;

	private float NumberWidth => Font.GetStringSize(Ranks.ShownText(_rank), HorizontalAlignment.Left, -1, FontSize).X;

	public override Vector2 _GetMinimumSize()
	{
		if (_rank < 0) return new Vector2(0, Height);
		int stars = Ranks.Stars(_rank);
		float pad = Height * 0.35f;
		float numberBox = NumberWidth + pad * 2f;
		float starsBox = stars == 0 ? 0 : stars * StarR * 2.1f + pad * 1.4f;
		return new Vector2(numberBox + starsBox, Height);
	}

	public override void _Draw()
	{
		if (_rank < 0) return;
		Color metal = Ranks.ColorOf(_rank);
		float pad = Height * 0.35f;
		float numberBox = NumberWidth + pad * 2f;
		Vector2 size = _GetMinimumSize();

		// fundo escuro de vidro; o número numa caixa de metal; as estrelas de metal ao lado
		var bg = new StyleBoxFlat { BgColor = new Color(0.04f, 0.07f, 0.1f, 0.85f), BorderColor = new Color(metal.Darkened(0.25f), 0.8f) };
		bg.SetBorderWidthAll(1);
		bg.SetCornerRadiusAll(Mathf.RoundToInt(Height * 0.2f));
		DrawStyleBox(bg, new Rect2(Vector2.Zero, size));

		MetalPaint.Box(this, new Rect2(Vector2.Zero, new Vector2(numberBox, Height)), metal);
		string number = Ranks.ShownText(_rank);
		Vector2 at = new(0, Height / 2f + Font.GetAscent(FontSize) * 0.36f);
		DrawString(Font, at + new Vector2(0, 1), number, HorizontalAlignment.Center, numberBox, FontSize, new Color(0, 0, 0, 0.6f));
		DrawString(Font, at, number, HorizontalAlignment.Center, numberBox, FontSize, Colors.White);

		int stars = Ranks.Stars(_rank);
		float r = StarR;
		for (int i = 0; i < stars; i++)
			MetalPaint.Star(this, new Vector2(numberBox + pad * 0.7f + r + i * r * 2.1f, Height / 2f), r, metal);
	}
}
