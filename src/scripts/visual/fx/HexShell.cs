using Godot;
using System.Collections.Generic;

/// <summary>
/// A malha da casca do escudo (<see cref="RoarBurst"/>): uma esfera de raio 1
/// coberta de hexágonos do mesmo tamanho em toda a volta, do topo à base
/// (Jhon, 08/12: "mais desenhos hexagonais, mais cara de escudo esférico").
///
/// Até aqui os hexágonos saíam de uma conta no shader sobre o ângulo em volta
/// e a altura de uma esfera comum: esticavam perto do topo e da base, e lá a
/// malha tinha de sumir. Agora a casca é o favo de verdade, o dual de um
/// icosaedro geodésico: cada vértice do icosaedro dividido vira o meio de uma
/// célula (hexágonos, e 12 pentágonos que não se notam), e os cantos dela são
/// os meios dos triângulos em volta.
///
/// Cada célula é um leque de triângulos do meio aos cantos, e a malha leva ao
/// shader (<c>rugido_escudo.gdshader</c>), no UV:
/// - <c>x</c>: 1 no meio da célula e 0 na borda dela (a conta interpola reto:
///   é a distância até a borda) — de onde sai a linha do hexágono;
/// - <c>y</c>: um número da célula, de 0 a 1, para cada uma brilhar na sua hora.
///
/// A normal é a da esfera (lisa). Montada por casca, não guardada em estático
/// (CLAUDE.md: recurso montado em runtime não fica em cache estático).
/// </summary>
public static class HexShell
{
	/// <summary>Em quantos pedaços cada aresta do icosaedro se divide: 5 dá
	/// 252 células, umas 25 numa volta.</summary>
	public const int DefaultFrequency = 5;

	public static ArrayMesh Build(int frequency = DefaultFrequency)
	{
		(List<Vector3> points, List<int[]> triangles) = Geodesic(Mathf.Max(frequency, 1));

		// Os triângulos de cada vértice, e o meio de cada triângulo (na esfera).
		var around = new List<int>[points.Count];
		for (int i = 0; i < points.Count; i++) around[i] = new List<int>(6);
		var centers = new Vector3[triangles.Count];
		for (int t = 0; t < triangles.Count; t++)
		{
			int[] tri = triangles[t];
			centers[t] = (points[tri[0]] + points[tri[1]] + points[tri[2]]).Normalized();
			foreach (int v in tri) around[v].Add(t);
		}

		var st = new SurfaceTool();
		st.Begin(Mesh.PrimitiveType.Triangles);
		var rng = new RandomNumberGenerator { Seed = 20261208 };
		var corners = new List<(float Angle, Vector3 At)>(6);
		for (int v = 0; v < points.Count; v++)
		{
			Vector3 middle = points[v];
			// Os cantos em volta do meio, em ordem de ângulo (vistos de fora).
			Vector3 side = Mathf.Abs(middle.Y) < 0.9f ? Vector3.Up : Vector3.Right;
			Vector3 u = side.Cross(middle).Normalized();
			Vector3 w = middle.Cross(u);
			corners.Clear();
			foreach (int t in around[v])
			{
				Vector3 d = centers[t] - middle;
				corners.Add((Mathf.Atan2(d.Dot(w), d.Dot(u)), centers[t]));
			}
			corners.Sort((a, b) => a.Angle.CompareTo(b.Angle));

			float cell = rng.Randf();
			for (int k = 0; k < corners.Count; k++)
			{
				Vector3 a = corners[k].At, b = corners[(k + 1) % corners.Count].At;
				// Godot desenha a frente no sentido horário: meio, b, a (vistos de fora).
				Vertex(st, middle, 1f, cell);
				Vertex(st, b, 0f, cell);
				Vertex(st, a, 0f, cell);
			}
		}
		return st.Commit();
	}

	private static void Vertex(SurfaceTool st, Vector3 at, float inside, float cell)
	{
		st.SetNormal(at);
		st.SetUV(new Vector2(inside, cell));
		st.AddVertex(at);
	}

	/// <summary>O icosaedro com cada aresta dividida em <paramref name="n"/>, na
	/// esfera de raio 1: os pontos (sem repetir os das arestas e cantos que as
	/// faces dividem) e os triângulos.</summary>
	private static (List<Vector3>, List<int[]>) Geodesic(int n)
	{
		float g = (1f + Mathf.Sqrt(5f)) / 2f;
		Vector3[] ico =
		{
			new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0),
			new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g),
			new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1),
		};
		int[,] faces =
		{
			{ 0, 11, 5 }, { 0, 5, 1 }, { 0, 1, 7 }, { 0, 7, 10 }, { 0, 10, 11 },
			{ 1, 5, 9 }, { 5, 11, 4 }, { 11, 10, 2 }, { 10, 7, 6 }, { 7, 1, 8 },
			{ 3, 9, 4 }, { 3, 4, 2 }, { 3, 2, 6 }, { 3, 6, 8 }, { 3, 8, 9 },
			{ 4, 9, 5 }, { 2, 4, 11 }, { 6, 2, 10 }, { 8, 6, 7 }, { 9, 8, 1 },
		};

		var points = new List<Vector3>();
		var index = new Dictionary<(int, int, int), int>();
		var triangles = new List<int[]>();
		int Point(Vector3 p)
		{
			p = p.Normalized();
			var key = (Mathf.RoundToInt(p.X * 10000f), Mathf.RoundToInt(p.Y * 10000f), Mathf.RoundToInt(p.Z * 10000f));
			if (index.TryGetValue(key, out int at)) return at;
			index[key] = points.Count;
			points.Add(p);
			return points.Count - 1;
		}

		var grid = new int[n + 1, n + 1];
		for (int f = 0; f < faces.GetLength(0); f++)
		{
			Vector3 a = ico[faces[f, 0]], b = ico[faces[f, 1]], c = ico[faces[f, 2]];
			for (int i = 0; i <= n; i++)
				for (int j = 0; i + j <= n; j++)
					grid[i, j] = Point(a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n));
			for (int i = 0; i < n; i++)
				for (int j = 0; i + j < n; j++)
				{
					triangles.Add(new[] { grid[i, j], grid[i + 1, j], grid[i, j + 1] });
					if (i + j < n - 1) triangles.Add(new[] { grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1] });
				}
		}
		return (points, triangles);
	}
}
