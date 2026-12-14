using Godot;

/// <summary>
/// O que faz o quadrado parecer deste jogo antes de se ler qualquer ponto:
/// o fundo azul-noite com a grade fraca, a moldura facetada do HUD (os
/// cantos de cima à esquerda e de baixo à direita cortados a 45°, como
/// toda placa do jogo) com os dois cantos inteiros marcados em ouro, a
/// escala no pé, e a moldura que fica laranja enquanto você é lobo — o
/// HUD troca de forma, e o mapa vai junto.
/// </summary>
public partial class Minimap
{
	[ExportGroup("Moldura")]
	[Export] public Color BackColor = new Color(0.04f, 0.055f, 0.085f, 0.86f);
	[Export] public Color EdgeColor = new Color(1f, 1f, 1f, 0.24f);
	[Export] public Color GridColor = new Color(1f, 1f, 1f, 0.05f);

	/// <summary>O passo da grade, em metros. É também a escala no pé.</summary>
	[Export] public float GridMeters = 5f;

	/// <summary>O corte dos cantos, em pixels.</summary>
	[Export] public int Cut = 12;

	/// <summary>O comprimento dos cantos de ouro, em pixels.</summary>
	[Export] public int Bracket = 16;

	/// <summary>O contorno facetado do quadrado, no sentido horário a
	/// partir do corte de cima à esquerda.</summary>
	private Vector2[] Facet() => new[]
	{
		new Vector2(Cut, 0), new Vector2(Side, 0), new Vector2(Side, Side - Cut),
		new Vector2(Side - Cut, Side), new Vector2(0, Side), new Vector2(0, Cut)
	};

	private void PaintBackground(Layer c) => c.DrawColoredPolygon(Facet(), BackColor);

	/// <summary>A sombra que entra pela beirada: uma faixa de
	/// <see cref="Vignette"/> px, escura na borda e nada por dentro. É o
	/// que dá fundo ao quadrado sem tirar nada do mapa.</summary>
	[Export] public int Vignette = 14;

	private void DrawVignette(Layer c)
	{
		if (Vignette <= 0) return;
		Vector2[] outer = Facet();
		var center = new Vector2(Side * 0.5f, Side * 0.5f);
		float k = 1f - Vignette / (Side * 0.5f);
		var dark = new Color(0, 0, 0, 0.45f);
		var clear = new Color(0, 0, 0, 0f);
		var quad = new Vector2[4];
		var tone = new[] { dark, dark, clear, clear };
		for (int i = 0; i < outer.Length; i++)
		{
			Vector2 a = outer[i], b = outer[(i + 1) % outer.Length];
			quad[0] = a; quad[1] = b;
			quad[2] = center + (b - center) * k; quad[3] = center + (a - center) * k;
			c.DrawPolygon(quad, tone);
		}
	}

	private void PaintFrame(Layer c)
	{
		bool wolf = _playerForm?.IsWolf ?? false;
		Color edge = wolf ? new Color(UiTokens.WolfOrange, 0.8f) : EdgeColor;
		Vector2[] facet = Facet();
		var loop = new Vector2[facet.Length + 1];
		facet.CopyTo(loop, 0);
		loop[^1] = facet[0];
		DrawVignette(c);
		c.DrawPolyline(loop, edge, wolf ? 2f : 1.5f, true);

		// Os cantos inteiros em ouro: a marca, nos dois cantos que a faceta
		// não corta.
		Color gold = UiTokens.Accent;
		const float w = 2.5f, inset = 1.25f;
		c.DrawLine(new Vector2(Side - inset - Bracket, inset), new Vector2(Side - inset, inset), gold, w);
		c.DrawLine(new Vector2(Side - inset, inset), new Vector2(Side - inset, inset + Bracket), gold, w);
		c.DrawLine(new Vector2(inset, Side - inset - Bracket), new Vector2(inset, Side - inset), gold, w);
		c.DrawLine(new Vector2(inset, Side - inset), new Vector2(inset + Bracket, Side - inset), gold, w);

		DrawScale(c);
	}

	/// <summary>A escala, no pé à esquerda: um traço de um passo da grade
	/// (dois, se couber) com o número de metros.</summary>
	private void DrawScale(Layer c)
	{
		if (_viewHalf <= 0f) return;
		float meters = GridMeters * 2f;
		float len = meters * Ppm;
		if (len > Side * 0.4f) { meters = GridMeters; len = meters * Ppm; }
		var color = new Color(1f, 1f, 1f, 0.6f);
		float x0 = Cut + 4f, y = Side - 10f;
		c.DrawLine(new Vector2(x0, y), new Vector2(x0 + len, y), color, 1.2f);
		c.DrawLine(new Vector2(x0, y - 3f), new Vector2(x0, y + 3f), color, 1.2f);
		c.DrawLine(new Vector2(x0 + len, y - 3f), new Vector2(x0 + len, y + 3f), color, 1.2f);
		string text = $"{meters:0} m";
		var pen = new Vector2(x0, y - 5f);
		c.DrawStringOutline(UiFonts.DisplaySemi, pen, text, HorizontalAlignment.Left, -1, 10, 3, new Color(0, 0, 0, 0.7f));
		c.DrawString(UiFonts.DisplaySemi, pen, text, HorizontalAlignment.Left, -1, 10, color);
	}

	/// <summary>A grade do mundo, de <see cref="GridMeters"/> em
	/// <see cref="GridMeters"/>: amarrada ao mapa, não à tela, então ela anda
	/// com a janela e gira com o time. Cada linha sai de dois pontos do
	/// mundo, para valer em qualquer giro.</summary>
	private void DrawGrid(Layer c)
	{
		float g = Mathf.Max(GridMeters, 1f);
		float reach = _viewHalf * 1.5f;
		float z0 = _viewCenter.Y;
		for (float x = Mathf.Floor((_viewCenter.X - reach) / g) * g; x <= _viewCenter.X + reach; x += g)
			GridLine(c, new Vector3(x, 0, z0), new Vector3(x, 0, z0 + 1f));
		float x0 = _viewCenter.X;
		for (float z = Mathf.Floor((_viewCenter.Y - reach) / g) * g; z <= _viewCenter.Y + reach; z += g)
			GridLine(c, new Vector3(x0, 0, z), new Vector3(x0 + 1f, 0, z));
	}

	private void GridLine(Layer c, Vector3 a, Vector3 b)
	{
		Vector2 p = ToMapUnclamped(a);
		Vector2 dir = (ToMapUnclamped(b) - p).Normalized();
		c.DrawLine(p - dir * Side * 1.5f, p + dir * Side * 1.5f, GridColor, 1f);
	}
}
