using Godot;
using System.Collections.Generic;

/// <summary>
/// A geometria do mapa vista de cima: lida uma vez, desenhada por quadro.
///
/// Antes o minimapa procurava um nó chamado "Walls", que só existia na
/// caixa cinza antiga — no Hangar ele não desenhava nada. Agora qualquer
/// caixa do mapa entra, e um mapa novo não precisa de nada para aparecer.
///
/// Mapa feito de modelo pronto (o Armazém) não tem caixa desenhada: o que
/// se vê é um GLB, e as caixas são só colisão. Essas entram também, pela
/// forma de colisão, com a cor que o mapa gravou na caixa
/// (<c>metadata/mapa_cor</c>). Sem isso o minimapa do Armazém ficava vazio
/// (print do Jhon, 17/11).
///
/// **A planta é neutra (11/12).** As peças não saem mais na cor do
/// material: era um mosaico de laranja, vermelho e cinza em que o ponto do
/// inimigo sumia (relato do Jhon, 18/11). Elas saem em três tons de
/// ardósia — o do seu andar, um claro para o que está bem acima de você
/// (telhado, passarela) e um escuro para o que está abaixo (poço, andar de
/// baixo) — com um fio da cor original (<see cref="MaterialHint"/>), o
/// bastante para um contêiner vermelho ainda ser o contêiner vermelho. A
/// cor de verdade fica para quem anda no mapa e para as áreas dos times.
/// </summary>
public partial class Minimap
{
	/// <summary>Uma peça do mapa vista de cima: quatro cantos no mundo,
	/// a cor do material e a altura do topo.</summary>
	private struct Piece
	{
		public Vector3[] Corners;
		public Color Color;
		public float Top;

		/// <summary>Contorno escuro em volta: só nas peças grandes. Nas
		/// pequenas ele cobriria a cor.</summary>
		public bool Outline;
	}

	private readonly List<Piece> _pieces = new();

	/// <summary>O retângulo do mapa visto de cima (x, z), das peças lidas.</summary>
	private Rect2 _bounds;

	private readonly List<(Vector3 Position, string Text, Color Color)> _marks = new();

	[ExportGroup("Planta")]
	/// <summary>O tom das peças do seu andar.</summary>
	[Export] public Color LevelColor = new("8a95a3");

	/// <summary>O tom do que está bem acima de você (mais de
	/// <see cref="AboveMeters"/>): é o único jeito de um desenho plano dizer
	/// "isto é telhado".</summary>
	[Export] public Color AboveColor = new("bcc5d0");

	/// <summary>O tom do que está abaixo de você (o topo da peça mais de
	/// <see cref="BelowMeters"/> abaixo dos seus pés).</summary>
	[Export] public Color BelowColor = new("535d6a");

	[Export] public float AboveMeters = 2.5f;
	[Export] public float BelowMeters = 1.5f;

	/// <summary>Quanto da cor do material entra no tom da peça (0 a 1).</summary>
	[Export] public float MaterialHint = 0.22f;

	/// <summary>Opacidade das peças do mapa. Abaixo de 1 para os pontos
	/// dos jogadores sempre se destacarem por cima.</summary>
	[Export] public float MapAlpha = 0.92f;

	/// <summary>Menor área vista de cima que entra, em m²: garrafa, lata
	/// e ferramenta solta só sujariam um quadro de 240 px.</summary>
	[Export] public float SmallestPiece = 0.12f;

	/// <summary>Onde o mapa grava a cor da caixa só de colisão
	/// (<c>kit.caixa(..., cor=)</c> em tools/mapas).</summary>
	private const string ColorMeta = "mapa_cor";

	/// <summary>Caixa de colisão que o minimapa não desenha: a laje de um
	/// andar de cima e o teto, que tapariam as paredes de baixo (os mapas de
	/// kit; <c>metadata/mapa_fora</c>, posto pelo gerador).</summary>
	private const string OffMeta = "mapa_fora";

	private static readonly Color DefaultPiece = new Color(0.6f, 0.6f, 0.62f);

	/// <summary>Lê a geometria do mapa uma vez.</summary>
	private void Scan()
	{
		Node root = GetTree().CurrentScene?.GetNodeOrNull("Map") ?? GetTree().CurrentScene;
		if (root != null) Collect(root);

		// Mais baixo primeiro: o telhado pinta por cima do que está
		// embaixo dele, como visto do alto.
		_pieces.Sort((a, b) => a.Top.CompareTo(b.Top));

		bool first = true;
		foreach (Piece piece in _pieces)
			foreach (Vector3 c in piece.Corners)
			{
				var at = new Vector2(c.X, c.Z);
				_bounds = first ? new Rect2(at, Vector2.Zero) : _bounds.Expand(at);
				first = false;
			}
	}

	private void Collect(Node node)
	{
		// Corpo de gente não é mapa. Sem isto as garras do lobo, que
		// também são caixas, apareceriam como paredes andando.
		if (node is CharacterBody3D || node is RigidBody3D) return;

		if (node is MeshInstance3D mesh && mesh.Mesh is BoxMesh box)
			AddPiece(mesh.GlobalTransform, box.Size, mesh.MaterialOverride is BaseMaterial3D material
				? material.AlbedoColor
				: DefaultPiece);
		else if (node is CollisionShape3D { Shape: BoxShape3D shape } hidden && !hidden.Disabled
			&& hidden.GetParent() is StaticBody3D body && !HasDrawnBox(body) && !body.HasMeta(OffMeta))
			AddPiece(hidden.GlobalTransform, shape.Size, body.HasMeta(ColorMeta)
				? body.GetMeta(ColorMeta).AsColor()
				: DefaultPiece);
		// A peça fina com a forma exata (poste, banco, quiosque: colisao_exata.gd,
		// 24/11): entra pela caixa em volta da forma, com a cor da peça.
		else if (node is CollisionShape3D { Shape: ConcavePolygonShape3D exact } piece && !piece.Disabled
			&& piece.GetParent() is StaticBody3D owner && owner.HasMeta(ColorMeta) && !owner.HasMeta(OffMeta))
		{
			Aabb bounds = BoundsOf(exact);
			AddPiece(piece.GlobalTransform * new Transform3D(Basis.Identity, bounds.GetCenter()), bounds.Size, owner.GetMeta(ColorMeta).AsColor());
		}

		// Letras curtas no mapa viram marcas no minimapa: é assim que
		// "A" e "B" aparecem sem o minimapa saber o que é uma base.
		if (node is Label3D label && label.Text.Length <= 2)
			_marks.Add((label.GlobalPosition, label.Text, label.Modulate));

		foreach (Node child in node.GetChildren())
			Collect(child);
	}

	/// <summary>A caixa já tem malha de caixa ao lado da colisão? Então
	/// ela entrou pela malha, com a cor do material.</summary>
	private static bool HasDrawnBox(Node body)
	{
		foreach (Node child in body.GetChildren())
			if (child is MeshInstance3D { Mesh: BoxMesh }) return true;
		return false;
	}

	private static Aabb BoundsOf(ConcavePolygonShape3D shape)
	{
		Vector3[] faces = shape.GetFaces();
		if (faces.Length == 0) return new Aabb();
		var bounds = new Aabb(faces[0], Vector3.Zero);
		foreach (Vector3 p in faces) bounds = bounds.Expand(p);
		return bounds;
	}

	private void AddPiece(Transform3D xform, Vector3 size, Color color)
	{
		// O chão cobre o mapa inteiro; desenhá-lo só escureceria tudo.
		if (size.X * size.Z > 1200f) return;

		Vector3 half = size * 0.5f;

		var corners = new Vector3[]
		{
			xform * new Vector3(-half.X, half.Y, -half.Z),
			xform * new Vector3(half.X, half.Y, -half.Z),
			xform * new Vector3(half.X, half.Y, half.Z),
			xform * new Vector3(-half.X, half.Y, half.Z)
		};

		float top = Mathf.Max(Mathf.Max(corners[0].Y, corners[1].Y), Mathf.Max(corners[2].Y, corners[3].Y));

		// Caixa deitada de lado ou em pé (uma tábua encostada, uma porta
		// aberta): o que conta é a sombra dela no chão, não o tamanho.
		Vector2 a = new Vector2(corners[1].X - corners[0].X, corners[1].Z - corners[0].Z);
		Vector2 b = new Vector2(corners[3].X - corners[0].X, corners[3].Z - corners[0].Z);
		float footprint = Mathf.Abs(a.Cross(b));
		if (footprint < SmallestPiece) return;

		_pieces.Add(new Piece { Corners = corners, Color = color, Top = top, Outline = footprint >= 0.6f });
	}

	private readonly Vector2[] _quad = new Vector2[4];
	private readonly Vector2[] _loop = new Vector2[5];
	private readonly Color[] _fill = new Color[1];
	private static readonly Vector2[] _noUv = System.Array.Empty<Vector2>();

	/// <summary>O tom de uma peça pela altura do topo dela em relação a você.</summary>
	private Color PieceTone(in Piece piece)
	{
		float above = piece.Top - _player.GlobalPosition.Y;
		Color tone = above > AboveMeters ? AboveColor : above < -BelowMeters ? BelowColor : LevelColor;
		Color hinted = tone.Lerp(piece.Color, MaterialHint);
		return new Color(hinted, MapAlpha);
	}

	private void DrawWalls(Layer c)
	{
		float reach = _viewHalf * 1.6f;
		var view = new Vector3(_viewCenter.X, _player.GlobalPosition.Y, _viewCenter.Y);
		var outline = new Color(0.02f, 0.03f, 0.05f, 0.5f);

		foreach (Piece piece in _pieces)
		{
			// Peça inteira longe demais não entra. Perto, entra mesmo com
			// cantos fora do quadro — o recorte do controle corta a sobra.
			Vector3 mid = (piece.Corners[0] + piece.Corners[2]) * 0.5f;
			Vector3 gap = mid - view;
			if (new Vector2(gap.X, gap.Z).Length() > reach + 30f) continue;

			// Os mesmos dois vetores para todas as peças: o Armazém tem
			// centenas, e um par novo por peça por quadro era lixo para o
			// coletor. O desenho copia os pontos na chamada.
			Vector2[] points = _quad;
			bool inside = false;
			for (int i = 0; i < 4; i++)
			{
				points[i] = ToMapUnclamped(piece.Corners[i]);
				inside |= points[i].X > -Side && points[i].X < Side * 2f && points[i].Y > -Side && points[i].Y < Side * 2f;
			}
			if (!inside) continue;

			// Quadrilátero direto, sem triangulação: uma tábua vista de
			// quina vira um risco de área quase zero, e o polígono comum
			// falharia nela com um erro por quadro.
			_fill[0] = PieceTone(piece);
			c.DrawPrimitive(points, _fill, _noUv);
			if (!piece.Outline) continue;

			for (int i = 0; i < 4; i++) _loop[i] = points[i];
			_loop[4] = points[0];
			c.DrawPolyline(_loop, outline, 1f);
		}

		// As letras do mapa ("A", "B"): na condensada do HUD, com contorno.
		Font font = UiFonts.DisplaySemi;
		foreach (var mark in _marks)
		{
			Vector2 at = ToMapUnclamped(mark.Position);
			if (at.X < -10 || at.Y < -10 || at.X > Side + 10 || at.Y > Side + 10) continue;
			Vector2 pen = at + new Vector2(-16, 7);
			c.DrawStringOutline(font, pen, mark.Text, HorizontalAlignment.Center, 32, 20, 4, new Color(0, 0, 0, 0.7f));
			c.DrawString(font, pen, mark.Text, HorizontalAlignment.Center, 32, 20, new Color(1, 1, 1, 0.95f));
		}
	}
}
