using Godot;
using System.Collections.Generic;

/// <summary>
/// Rotas de ronda do mapa.
///
/// Antes a patrulha era um ponto aleatório dentro de um raio. Isso
/// produz bot que anda em linha reta para o meio de um prédio e fica
/// raspando a parede, porque o destino não tem relação nenhuma com a
/// forma do mapa — é só um número dentro de um círculo.
///
/// Rota é diferente: é um caminho que alguém já sabe que existe. O bot
/// escolhe uma ao acaso, percorre, e escolhe outra. O resultado é que
/// ele aparece onde um jogador apareceria, e some pelos mesmos lugares.
///
/// Cada filho deste nó é uma rota; cada filho da rota é um ponto, na
/// ordem. Mapa novo traz as suas, e sem nenhuma o bot volta a vagar no
/// raio — a ronda nunca depende disto existir.
/// </summary>
public partial class PatrolRoutes : Node3D
{
	[Export] public bool Debug = true;

	private static PatrolRoutes _instance;

	private readonly List<List<Vector3>> _routes = new();

	/// <summary>As rotas de um mundo do servidor de partida (decisão 0022):
	/// não são "as rotas do jogo" (<see cref="_instance"/>) — cada partida do
	/// servidor tem as suas, e quem as enche é o <see cref="MatchWorld"/>
	/// (<see cref="AddRoute"/>).</summary>
	public bool Hosted { get; set; }

	/// <summary>As rotas de quem pergunta: as do mundo dele no servidor, as
	/// do mapa no jogo. Nulo sem nenhuma.</summary>
	public static PatrolRoutes For(Node asker) => Arena.Of(asker) is MatchWorld world ? world.Routes : _instance;

	public static int RouteCount => _instance?.Count ?? 0;

	public override void _Ready()
	{
		if (Hosted) return;
		_instance = this;

		foreach (Node child in GetChildren())
		{
			var points = new List<Vector3>();

			foreach (Node point in child.GetChildren())
				if (point is Node3D marker)
					points.Add(marker.GlobalPosition);

			if (points.Count >= 2) _routes.Add(points);
		}

		if (Debug)
			GD.Print($"PatrolRoutes: {_routes.Count} routes");
	}

	public override void _ExitTree()
	{
		if (_instance == this) _instance = null;
	}

	/// <summary>Uma rota a mais nestas rotas (com menos de dois pontos é um
	/// destino, não um caminho: ignorada).</summary>
	public void AddRoute(List<Vector3> points)
	{
		if (points != null && points.Count >= 2) _routes.Add(points);
	}

	/// <summary>
	/// Registra uma rota vinda de fora da cena — do .glb do mapa, por
	/// exemplo. Rotas com menos de dois pontos são ignoradas: uma
	/// rota de um ponto é um destino, não um caminho.
	/// </summary>
	public static void Register(List<Vector3> points) => _instance?.AddRoute(points);

	/// <summary>Quantos pontos tem a rota. Zero se ela não existe.</summary>
	public static int Length(int route) => _instance?.LengthOf(route) ?? 0;

	public static Vector3 Point(int route, int index) => _instance.PointAt(route, index);

	/// <summary>Quantas rotas há aqui.</summary>
	public int Count => _routes.Count;

	/// <summary>Quantos pontos tem a rota. Zero se ela não existe.</summary>
	public int LengthOf(int route) => route >= 0 && route < _routes.Count ? _routes[route].Count : 0;

	public Vector3 PointAt(int route, int index) => _routes[route][index];

	/// <summary>
	/// A rota que começa mais perto de quem pergunta, entre algumas
	/// sorteadas.
	///
	/// Sorteio puro manda o bot atravessar o mapa até o começo de uma
	/// rota do outro lado, o que é uma caminhada sem propósito que o
	/// jogador vê. Sortear poucas e ficar com a mais próxima mantém o
	/// acaso e tira a travessia boba.
	/// </summary>
	public static int Nearest(Vector3 from, int samples = 3)
	{
		if (RouteCount == 0) return -1;

		int best = -1;
		float bestDistance = float.MaxValue;

		for (int i = 0; i < samples; i++)
		{
			int route = MatchRandom.For("rotas").Index(RouteCount);
			float distance = _instance.Closest(route, from, out _);

			if (distance >= bestDistance) continue;

			bestDistance = distance;
			best = route;
		}

		return best;
	}

	/// <summary>Quantos metros vale cada bot que já está numa rota, na
	/// conta de <see cref="SpreadFrom"/>: uma rota ocupada só ganha de uma
	/// vazia se estiver isto mais perto.</summary>
	public const float CrowdCost = 18f;

	/// <summary>Acaso da escolha, em metros: sem ele o mesmo bot, no mesmo
	/// lugar, pegaria sempre a mesma rota.</summary>
	public const float SpreadJitter = 10f;

	private readonly Dictionary<int, int> _load = new();

	/// <summary>
	/// A rota para quem vai começar uma ronda, espalhando o time.
	///
	/// <see cref="Nearest"/> sozinha manda todo mundo que nasceu junto
	/// para a mesma rota — a mais perto é a mesma para os quatro —, e o
	/// time anda em fila pelo mapa. Aqui cada bot que já está numa rota
	/// a encarece (<see cref="CrowdCost"/>), então o segundo pega outra.
	/// Quem escolhe avisa com <see cref="TakeRoute"/> e devolve com
	/// <see cref="LeaveRoute"/>.
	/// </summary>
	public int SpreadFrom(Vector3 from, GameRandom rng)
	{
		if (Count == 0) return -1;

		int best = -1;
		float bestScore = float.MaxValue;

		for (int route = 0; route < Count; route++)
		{
			float score = Closest(route, from, out _)
				+ LoadOf(route) * CrowdCost
				+ rng.Range(0f, SpreadJitter);

			if (score >= bestScore) continue;

			bestScore = score;
			best = route;
		}

		return best;
	}

	public static int Spread(Vector3 from, GameRandom rng) => _instance?.SpreadFrom(from, rng) ?? -1;

	/// <summary>Quantos bots estão na rota agora.</summary>
	public int LoadOf(int route) => _load.TryGetValue(route, out int load) ? load : 0;

	public static int Load(int route) => _instance?.LoadOf(route) ?? 0;

	public void TakeRoute(int route)
	{
		if (route >= 0) _load[route] = LoadOf(route) + 1;
	}

	public void LeaveRoute(int route)
	{
		if (route >= 0) _load[route] = Mathf.Max(LoadOf(route) - 1, 0);
	}

	public static void Take(int route) => _instance?.TakeRoute(route);

	public static void Leave(int route) => _instance?.LeaveRoute(route);

	/// <summary>Distância até o ponto mais próximo da rota, e qual é.</summary>
	public float Closest(int route, Vector3 from, out int index)
	{
		index = 0;
		float best = float.MaxValue;

		List<Vector3> points = _routes[route];

		for (int i = 0; i < points.Count; i++)
		{
			float distance = points[i].DistanceTo(from);
			if (distance >= best) continue;

			best = distance;
			index = i;
		}

		return best;
	}

	public static float ClosestPoint(int route, Vector3 from, out int index) => _instance.Closest(route, from, out index);
}
