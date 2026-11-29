using Godot;

/// <summary>
/// Pintura de metal para as peças de nível desenhadas por código — o chip
/// (<see cref="LevelChip"/>) e a placa com as estrelas (<see cref="LevelPlate"/>)
/// — para casarem com as bordas de <c>tools/bordas.py</c> (Jhon, 28/11,
/// com o print do chip: "melhore também essa textura do metal e o brilho").
///
/// O truque é o mesmo das bordas: um degradê com linha de horizonte (claro
/// em cima, escuro no meio, uma faixa clara embaixo), o chanfro aceso em
/// cima e sombreado embaixo, e um brilho que passa de tempos em tempos
/// (<see cref="Sheen"/>, um shader que soma uma faixa de luz na tela).
/// </summary>
public static class MetalPaint
{
	/// <summary>As três cores do degradê de um metal: topo, meio e base.</summary>
	private static (Color top, Color mid, Color low) Tones(Color metal) =>
		(metal.Lightened(0.42f), metal.Darkened(0.38f), metal.Lightened(0.08f));

	/// <summary>Caixa de metal com os cantos cortados: o degradê em duas
	/// metades (o horizonte no meio), o fio de luz em cima e a sombra embaixo.</summary>
	public static void Box(CanvasItem on, Rect2 r, Color metal, float cut = -1f)
	{
		if (cut < 0f) cut = Mathf.Clamp(r.Size.Y * 0.22f, 2f, 6f);
		(Color top, Color mid, Color low) = Tones(metal);
		float x0 = r.Position.X, x1 = r.End.X, y0 = r.Position.Y, y1 = r.End.Y, ym = (y0 + y1) / 2f;

		// a metade de cima: claro → escuro (o céu até o horizonte)
		on.DrawPolygon(
			new[] { new Vector2(x0 + cut, y0), new Vector2(x1 - cut, y0), new Vector2(x1, y0 + cut), new Vector2(x1, ym), new Vector2(x0, ym), new Vector2(x0, y0 + cut) },
			new[] { top, top, top.Lerp(mid, 0.4f), mid, mid, top.Lerp(mid, 0.4f) });
		// a de baixo: escuro → a faixa do piso
		on.DrawPolygon(
			new[] { new Vector2(x0, ym), new Vector2(x1, ym), new Vector2(x1, y1 - cut), new Vector2(x1 - cut, y1), new Vector2(x0 + cut, y1), new Vector2(x0, y1 - cut) },
			new[] { mid, mid, low.Lerp(mid, 0.3f), low, low, low.Lerp(mid, 0.3f) });

		// o chanfro: luz em cima, sombra embaixo, o filete escuro em volta
		var outline = new[]
		{
			new Vector2(x0 + cut, y0 + 0.5f), new Vector2(x1 - cut, y0 + 0.5f), new Vector2(x1 - 0.5f, y0 + cut), new Vector2(x1 - 0.5f, y1 - cut),
			new Vector2(x1 - cut, y1 - 0.5f), new Vector2(x0 + cut, y1 - 0.5f), new Vector2(x0 + 0.5f, y1 - cut), new Vector2(x0 + 0.5f, y0 + cut), new Vector2(x0 + cut, y0 + 0.5f)
		};
		on.DrawPolyline(outline, new Color(metal.Darkened(0.7f), 0.9f), 1f, true);
		on.DrawLine(new Vector2(x0 + cut + 1, y0 + 1.5f), new Vector2(x1 - cut - 1, y0 + 1.5f), new Color(1, 1, 1, 0.55f), 1f, true);
		on.DrawLine(new Vector2(x0 + cut + 1, y1 - 1.5f), new Vector2(x1 - cut - 1, y1 - 1.5f), new Color(0, 0, 0, 0.45f), 1f, true);
	}

	/// <summary>Estrela de metal: a sombra atrás, o filete escuro, o corpo com
	/// o degradê (as pontas de cima claras, as de baixo escuras) e o ponto de luz.</summary>
	public static void Star(CanvasItem on, Vector2 c, float r, Color metal)
	{
		(Color top, Color mid, Color low) = Tones(metal);
		Vector2[] pts = RankBadge.Star(c, r);
		on.DrawColoredPolygon(RankBadge.Star(c + new Vector2(0, r * 0.14f), r * 1.16f), new Color(0, 0, 0, 0.55f));
		on.DrawColoredPolygon(RankBadge.Star(c, r * 1.12f), metal.Darkened(0.7f));
		var colors = new Color[pts.Length];
		for (int i = 0; i < pts.Length; i++)
		{
			float k = Mathf.Clamp((pts[i].Y - (c.Y - r)) / (2f * r), 0f, 1f);   // 0 em cima, 1 embaixo
			colors[i] = k < 0.55f ? top.Lerp(mid, k / 0.55f) : mid.Lerp(low, (k - 0.55f) / 0.45f);
		}
		on.DrawPolygon(pts, colors);
		on.DrawCircle(c + new Vector2(-r * 0.18f, -r * 0.28f), r * 0.16f, new Color(1, 1, 1, 0.75f));
	}

	// ------------------------------------------------------------------ o brilho que passa

	private const string Code = @"
shader_type canvas_item;

// Um brilho que varre a peça em diagonal de tempos em tempos, por cima do
// que ela desenhou (o chip e a placa do nível). Posição pela tela
// (FRAGCOORD): não depende de UV, que o desenho por código não tem.
uniform float strength = 0.6;
uniform float period = 4.5;
uniform float seed = 0.0;

void fragment() {
	float ph = fract(TIME / period + seed);
	float d = (FRAGCOORD.x + FRAGCOORD.y * 0.6) / 90.0 - (ph * 14.0 - 3.0);
	float sweep = exp(-d * d * 2.5) + 0.45 * exp(-(d + 0.7) * (d + 0.7) * 9.0);
	COLOR.rgb += vec3(1.0, 0.98, 0.92) * sweep * strength * COLOR.a;
}
";

	private static Shader _shader;

	/// <summary>O material do brilho, com a força e a hora de cada peça;
	/// nulo quando o nível não brilha (<see cref="Ranks.Shine"/>).</summary>
	public static ShaderMaterial Sheen(int rank)
	{
		float strength = rank < 0 ? 0f : Ranks.Shine(rank);
		if (strength <= 0f) return null;
		_shader ??= new Shader { Code = Code };
		var material = new ShaderMaterial { Shader = _shader };
		material.SetShaderParameter("strength", 0.35f + 0.45f * strength);
		material.SetShaderParameter("period", Mathf.Lerp(6f, 3.2f, strength));
		material.SetShaderParameter("seed", GD.Randf());
		return material;
	}
}
