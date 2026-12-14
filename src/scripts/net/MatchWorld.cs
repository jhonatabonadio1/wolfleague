using Godot;
using System.Collections.Generic;
using System.Diagnostics;

/// <summary>
/// O mundo de uma partida dentro do servidor de partida (modo
/// autoritativo, decisão 0011): o mapa e os corpos dos jogadores.
///
/// Cada partida tem o próprio mundo de física (um <see cref="SubViewport"/>
/// com mundo próprio): o servidor joga várias ao mesmo tempo, e um corpo
/// de uma não pode esbarrar no de outra. Nada se desenha
/// (<see cref="SubViewport.RenderTargetUpdateMode"/> desligado).
///
/// Do mapa fica só o que tem colisão: malhas, luzes, sondas, partículas,
/// sons, céu e marcadores saem antes de entrar na árvore. O Vila tem 1.600
/// malhas e 200 corpos sólidos — o servidor precisa só dos 200.
///
/// **Os bots moram aqui** (decisão 0022): o servidor de partida roda os
/// bots da sala dentro deste mundo, com o código de sempre
/// (<see cref="SpawnBot"/>). Para isso o mundo guarda, do mapa, as rotas de
/// ronda (<see cref="Routes"/>) e a malha de navegação — assada uma vez por
/// mapa e guardada em números (<see cref="NavData"/>), para a partida
/// seguinte não parar o processo assando de novo —, e diz a quem pergunta
/// (<see cref="Arena"/>) o que é desta partida: quem luta nela
/// (<see cref="Fighters"/>), se está valendo e se o fogo amigo vale.
/// </summary>
public partial class MatchWorld : SubViewport
{
	public string MapId { get; }
	public int StrippedNodes { get; private set; }

	/// <summary>Os pontos de nascimento do mapa, com o time de cada um (0:
	/// qualquer time), guardados antes de os marcadores saírem: o servidor
	/// confere onde o jogador diz que renasceu (decisão 0016).</summary>
	public List<(int Team, Vector3 Point)> Spawns { get; } = new();

	/// <summary>Quem luta nesta partida: os corpos dos jogadores e os bots
	/// (<see cref="Arena.Fighters"/>). No servidor eles não estão nos grupos do
	/// jogo — várias partidas dividem a mesma árvore.</summary>
	public List<Node> Fighters { get; } = new();

	/// <summary>A partida está valendo, ou acabou (quem diz é a partida, a
	/// cada passo): os bots só andam e atiram com ela valendo.</summary>
	public bool Live { get; set; }
	public bool Over { get; set; }

	/// <summary>Fogo amigo, pela regra da sala.</summary>
	public bool FriendlyFire { get; set; }

	/// <summary>As rotas de ronda do mapa, para os bots desta partida.</summary>
	public PatrolRoutes Routes { get; private set; }

	/// <summary>O mapa está montado (colisão, rotas e navegação): já dá para pôr bots.</summary>
	public bool MapReady { get; private set; }

	/// <summary>Polígonos da malha de navegação deste mundo (0 sem ela).</summary>
	public int NavPolygons { get; private set; }

	/// <summary>Monta a navegação e as rotas (só a partida com bots precisa).
	/// Quem cria o mundo diz antes de ele entrar na árvore.</summary>
	public bool WithBots { get; set; }

	public MatchWorld() : this(Maps.All[0].Id) { }

	public MatchWorld(string mapId)
	{
		MapId = mapId;
		Name = "Mundo";
		OwnWorld3D = true;
		Disable3D = false;
		Size = new Vector2I(2, 2);
		RenderTargetUpdateMode = UpdateMode.Disabled;
		AudioListenerEnable3D = false;
	}

	public override void _Ready()
	{
		MapInfo info = Maps.Get(MapId);
		var scene = ResourceLoader.Load<PackedScene>(info.Scene) ?? ResourceLoader.Load<PackedScene>(Maps.All[0].Scene);
		Node map = scene.Instantiate();
		CollectSpawns(map, Transform3D.Identity);
		List<List<Vector3>> routes = WithBots ? CollectRoutes(map, Transform3D.Identity) : null;
		NavSettings nav = WithBots ? NavSettings.From(map) : default;
		StrippedNodes = Strip(map);
		AddChild(map);
		if (WithBots) AddNavigation(map, nav, routes);
		MapReady = true;

		// O que o servidor tem para colidir. No servidor exportado (com a
		// arte trocada por cascas) os números têm de bater com os do jogo:
		// se a colisão tivesse sumido junto com o desenho, apareceria aqui.
		var (shapes, faces) = CountCollision(map);
		GD.Print($"World {MapId}: {shapes} collision shapes, {faces} triangles, {Spawns.Count} spawn points");
	}

	/// <summary>Quantas formas de colisão o mapa tem e quantos triângulos
	/// há nas que são malha.</summary>
	public static (int Shapes, int Faces) CountCollision(Node root)
	{
		int shapes = 0, faces = 0;
		foreach (Node node in root.FindChildren("*", nameof(CollisionShape3D), true, false))
		{
			if (node is not CollisionShape3D { Shape: Shape3D shape }) continue;
			shapes++;
			if (shape is ConcavePolygonShape3D concave) faces += concave.Data.Length / 3;
			else if (shape is ConvexPolygonShape3D convex) faces += convex.Points.Length;
		}
		return (shapes, faces);
	}

	/// <summary>Um corpo de jogador movido pela rede, ainda fora do mundo
	/// (sem colisão) até o jogador dizer onde nasceu.</summary>
	public Player SpawnBody(string name, int team)
	{
		var body = GD.Load<PackedScene>("res://src/scenes/player.tscn").Instantiate<Player>();
		body.Driven = true;
		body.Name = name;

		// A réplica automática do Godot não é usada: quem conta o estado é
		// o estado do mundo (SnapshotWire). Fora antes de entrar na árvore,
		// senão ela tenta replicar pela ligação do servidor de partida.
		body.GetNodeOrNull("MultiplayerSynchronizer")?.Free();
		body.RemoveFromGroup("player");
		// No par de colisão do time (TeamCollision): o aliado atravessa aqui
		// como no jogo. O passo de física deste corpo está desligado
		// (Player.ReadyDriven); quem refaz o par é o ServerBody.Step.
		body.AddToGroup(Groups.ServerBodies);
		body.GetNode<Health>("Health").Team = team;
		AddChild(body);
		body.GlobalPosition = new Vector3(0, -500, 0);
		Enlist(body);
		return body;
	}

	/// <summary>Um bot desta partida, no mundo dela (decisão 0022): o
	/// <see cref="Bot"/> de sempre, com cérebro, na base do time. Fora dos
	/// grupos do jogo (várias partidas na mesma árvore) e sem desenho nem som.</summary>
	public Bot SpawnBot(long id, string name, int team, Vector3 at, BotLevel level, FormController.RuleSourceHandler rule)
	{
		var bot = GD.Load<PackedScene>("res://src/scenes/bot.tscn").Instantiate<Bot>();
		bot.Name = $"Bot{-id}";
		bot.Team = team;
		bot.Callsign = name;
		bot.NetId = id;
		bot.Hosted = true;
		bot.Level = level;
		bot.Home = at;
		bot.PatrolCenter = Vector3.Zero;
		bot.PatrolRadius = 30f;
		bot.Position = at;
		// Olhando para o meio do mapa, como no jogo (MatchSetup.Place).
		bot.Rotation = new Vector3(0, team == Referee.Blue ? -Mathf.Pi / 2f : Mathf.Pi / 2f, 0);
		foreach (StringName group in bot.GetGroups()) bot.RemoveFromGroup(group);
		bot.AddToGroup(Groups.ServerBodies);
		bot.GetNode<FormController>("FormController").RuleSource = rule;
		AddChild(bot);
		Enlist(bot);
		return bot;
	}

	/// <summary>Um corpo entra na lista de quem luta aqui, e sai dela ao sair do mundo.</summary>
	private void Enlist(Node body)
	{
		Fighters.Add(body);
		body.TreeExiting += () => Fighters.Remove(body);
	}

	// ------------------------------------------------------------ navegação e rotas (os bots)

	/// <summary>Os números do assador de navegação do mapa (<see cref="NavBaker"/>),
	/// lidos antes de ele sair com o resto do que não colide.</summary>
	private readonly record struct NavSettings(float Radius, float Height, float Climb, float Slope, float Cell)
	{
		public static NavSettings From(Node map)
		{
			NavBaker baker = map as NavBaker ?? Find(map);
			return baker != null
				? new NavSettings(baker.AgentRadius, baker.AgentHeight, baker.AgentMaxClimb, baker.AgentMaxSlope, baker.CellSize)
				: new NavSettings(0.5f, 1.8f, 0.5f, 45f, 0.25f);
		}

		private static NavBaker Find(Node node)
		{
			foreach (Node child in node.GetChildren())
			{
				if (child is NavBaker baker) return baker;
				if (Find(child) is NavBaker inside) return inside;
			}
			return null;
		}
	}

	/// <summary>A malha de navegação de um mapa, em números: os vértices e os
	/// polígonos. Guardar a malha pronta (um recurso do Godot montado na hora)
	/// num estático derruba a saída do processo; números, não.</summary>
	public sealed record NavData(Vector3[] Vertices, int[][] Polygons);

	private static readonly Dictionary<string, NavData> BakedNav = new();

	/// <summary>A malha de navegação já assada deste mapa, se houver (para os testes).</summary>
	public static bool HasBakedNav(string mapId) => BakedNav.ContainsKey(mapId);

	/// <summary>
	/// A navegação e as rotas do mundo: a malha é assada do que colide no mapa
	/// (os mesmos números do jogo, <see cref="NavSettings"/>) na primeira
	/// partida do mapa — ou no aquecimento do servidor — e nas seguintes é só
	/// montada dos números guardados.
	/// </summary>
	private void AddNavigation(Node map, NavSettings settings, List<List<Vector3>> routes)
	{
		Routes = new PatrolRoutes { Name = "Rotas", Hosted = true, Debug = false };
		foreach (List<Vector3> route in routes) Routes.AddRoute(route);
		AddChild(Routes);

		var mesh = new NavigationMesh
		{
			AgentRadius = settings.Radius,
			AgentHeight = settings.Height,
			AgentMaxClimb = settings.Climb,
			AgentMaxSlope = settings.Slope,
			CellSize = settings.Cell,
			GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders
		};

		if (BakedNav.TryGetValue(MapId, out NavData data))
		{
			mesh.Vertices = data.Vertices;
			foreach (int[] polygon in data.Polygons) mesh.AddPolygon(polygon);
		}
		else
		{
			var watch = Stopwatch.StartNew();
			var source = new NavigationMeshSourceGeometryData3D();
			NavigationServer3D.ParseSourceGeometryData(mesh, source, map);
			NavigationServer3D.BakeFromSourceGeometryData(mesh, source);
			var polygons = new int[mesh.GetPolygonCount()][];
			for (int i = 0; i < polygons.Length; i++) polygons[i] = mesh.GetPolygon(i);
			BakedNav[MapId] = new NavData(mesh.Vertices, polygons);
			GD.Print($"World {MapId}: navigation baked in {watch.ElapsedMilliseconds} ms");
		}

		NavPolygons = mesh.GetPolygonCount();
		AddChild(new NavigationRegion3D { Name = "Navegacao", NavigationMesh = mesh });
		GD.Print($"World {MapId}: {NavPolygons} navigation polygons, {Routes.Count} patrol routes");
	}

	/// <summary>As rotas de ronda do mapa (<see cref="PatrolRoutes"/>: cada
	/// filho é uma rota, cada filho dela um ponto), no lugar do mundo.</summary>
	private static List<List<Vector3>> CollectRoutes(Node node, Transform3D parent)
	{
		var found = new List<List<Vector3>>();
		Transform3D here = node is Node3D n3 ? parent * n3.Transform : parent;
		if (node is PatrolRoutes)
		{
			foreach (Node route in node.GetChildren())
			{
				Transform3D at = route is Node3D r3 ? here * r3.Transform : here;
				var points = new List<Vector3>();
				foreach (Node point in route.GetChildren())
					if (point is Node3D marker) points.Add((at * marker.Transform).Origin);
				if (points.Count >= 2) found.Add(points);
			}
			return found;
		}
		foreach (Node child in node.GetChildren()) found.AddRange(CollectRoutes(child, here));
		return found;
	}

	/// <summary>Mantém carregados os mapas e o jogador depois do aquecimento:
	/// sem ninguém segurando, o Godot solta o recurso e a próxima partida
	/// carrega do disco de novo.</summary>
	private static readonly List<Resource> Warm = new();

	/// <summary>
	/// Aquece o servidor de partida antes de ele se oferecer à frota (Jhon,
	/// 22/11: "ao ficar muito tempo sem partidas, entra na partida e logo
	/// depois a partida cai, somente na segunda fica estável"). O primeiro
	/// mundo e o primeiro corpo de um processo novo carregam o mapa e o
	/// jogador do disco e compilam o C# na hora: medido aqui (jogo com a arte
	/// inteira), 4,8 s o mundo e 36,7 s o primeiro corpo, contra 0,07 s e
	/// 0,14 s da segunda vez. Nesse tempo o servidor inteiro para (a rede
	/// não responde e o relógio da partida dá um salto): quem entrou cai.
	/// Aqui isso acontece uma vez, antes da primeira batida: carrega todos
	/// os mapas e o jogador (e os mantém), monta um mundo e um corpo e joga
	/// fora. Devolve quanto levou (ms).
	/// </summary>
	/// <param name="bots">O servidor roda os bots (decisão 0022): aquece
	/// também o bot e a navegação de cada mapa.</param>
	public static long Warmup(Node host, bool bots = false)
	{
		var watch = Stopwatch.StartNew();
		foreach (MapInfo info in Maps.All)
			if (ResourceLoader.Load<PackedScene>(info.Scene) is PackedScene map) Warm.Add(map);
		if (GD.Load<PackedScene>("res://src/scenes/player.tscn") is PackedScene player) Warm.Add(player);
		if (GD.Load<PackedScene>("res://src/scenes/bot.tscn") is PackedScene botScene) Warm.Add(botScene);

		// Um mundo por mapa, com bots: a malha de navegação de cada um fica
		// assada (NavData) e a primeira partida com bots não para o servidor.
		// No primeiro, um corpo e um bot: o C# dos dois compila aqui.
		bool first = true;
		foreach (MapInfo info in Maps.All)
		{
			var world = new MatchWorld(info.Id) { Name = "Aquecimento", WithBots = bots };
			host.AddChild(world);
			if (first)
			{
				world.SpawnBody("Aquecimento", Referee.Blue);
				if (bots) world.SpawnBot(-1, "Aquecimento", Referee.Blue, new Vector3(0, -400, 0), BotLevel.Medium, null);
			}
			first = false;
			host.RemoveChild(world);
			world.QueueFree();
			if (!bots) break;
		}
		return watch.ElapsedMilliseconds;
	}

	/// <summary>Os pontos que servem a um time (os do time e os de qualquer um).</summary>
	public IEnumerable<Vector3> SpawnsFor(int team)
	{
		foreach (var (t, point) in Spawns)
			if (t == 0 || t == team) yield return point;
	}

	/// <summary>O espaço de física desta partida (só o que colide: o mapa e os corpos).</summary>
	public PhysicsDirectSpaceState3D Space => FindWorld3D()?.DirectSpaceState;

	private void CollectSpawns(Node node, Transform3D parent)
	{
		Transform3D here = node is Node3D n3 ? parent * n3.Transform : parent;
		if (node is SpawnPoints set)
		{
			foreach (Node child in set.GetChildren())
				if (child is Node3D marker) Spawns.Add((set.Team, (here * marker.Transform).Origin));
			return;
		}
		foreach (Node child in node.GetChildren()) CollectSpawns(child, here);
	}

	/// <summary>Tira do mapa tudo o que não colide. Devolve quantos nós saíram.</summary>
	public static int Strip(Node root)
	{
		int removed = 0;
		var doomed = new List<Node>();
		Collect(root, doomed);
		foreach (Node node in doomed)
		{
			node.GetParent()?.RemoveChild(node);
			node.Free();
			removed++;
		}
		return removed;
	}

	private static void Collect(Node node, List<Node> doomed)
	{
		foreach (Node child in node.GetChildren())
		{
			// Sem nada sólido dentro: não serve ao servidor.
			if (!HoldsCollision(child))
			{
				doomed.Add(child);
				continue;
			}

			// Malha com corpo sólido dentro: fica a malha (vazia), some o desenho.
			if (child is MeshInstance3D mesh)
			{
				mesh.Mesh = null;
				mesh.Visible = false;
			}
			Collect(child, doomed);
		}
	}

	private static bool HoldsCollision(Node n)
	{
		if (n is CollisionObject3D or CollisionShape3D or CollisionPolygon3D) return true;
		foreach (Node child in n.GetChildren())
			if (HoldsCollision(child)) return true;
		return false;
	}
}
