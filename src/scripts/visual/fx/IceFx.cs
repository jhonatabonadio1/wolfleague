using Godot;
using System.Collections.Generic;

/// <summary>
/// Os efeitos do poder de gelo (<see cref="IceRules"/>; Jhon, 07/12): a bola
/// que se forma entre as mãos, voa e estoura; o círculo da área no chão, com a
/// parede de frio e as lascas que saltam quando congela; a geada do uivo. A
/// crosta em quem foi pego é o <see cref="IceCrust"/>; os braços na mira, o
/// <see cref="IceAimPose"/>.
///
/// Montados em código, com os shaders <c>assets/efeitos/gelo_*.gdshader</c>
/// (cristal facetado, chão de gelo, brilho). A maquete que os desenha fora do
/// jogo, com as mesmas malhas e medidas, está em src/tools/lobo/gelo.
/// Cosméticos e locais: quem decide o gelo é a arma (Weapon.Ice).
/// </summary>
public static class IceFx
{
	public const string Folder = "res://src/assets/efeitos/";
	private static readonly Color BlueCore = new(0.78f, 0.93f, 1f), BlueGlow = new(0.3f, 0.7f, 1f);

	/// <summary>O branco e o azul do gelo — ou, enquanto se desenha o gelo de
	/// um inimigo, os avermelhados deles (<see cref="Enemy"/>).</summary>
	public static Color Core => _foe ? Enemy(BlueCore) : BlueCore;
	public static Color Glow => _foe ? Enemy(BlueGlow) : BlueGlow;

	// ------------------------------------------------------------ de quem é o gelo

	/// <summary>
	/// O gelo do inimigo é avermelhado (Jhon, 08/12: "se for inimigo, a
	/// coloração de tudo que é congelado, ult e etc. fica avermelhado,
	/// simbolizando que é do inimigo; mas o lobo continua com a coloração
	/// normal"): a bola, o estouro, o chão, a barreira, a neve, a crosta em
	/// quem foi pego. Quem decide é quem vê — o time de quem lançou contra o
	/// de quem joga nesta máquina (<see cref="IsFoe"/>) —, e cada efeito
	/// recebe isso ao nascer (o parâmetro <c>foe</c>).
	/// </summary>
	private static bool _foe;

	/// <summary>Só para o campo de teste (VitrineGelo): todo gelo sai como o
	/// de um inimigo, para ver a cor sem precisar de um lobo de gelo do outro lado.</summary>
	public static bool TestAsFoe { get; set; }

	/// <summary>A marca, no nó de um efeito, de que ele é de um inimigo: o que
	/// nasce dele mais tarde (o estouro da bola, a barreira da área) sai na mesma cor.</summary>
	private const string FoeMark = "gelo_inimigo";

	private readonly struct Paint : System.IDisposable
	{
		private readonly bool _before;
		public Paint(bool foe) { _before = _foe; _foe = foe; }
		public void Dispose() => _foe = _before;
	}

	/// <summary>A cor de gelo trocada pela do inimigo: o azul vira vermelho
	/// (os canais trocam de ponta e o verde cai), e o que é quase branco fica
	/// quase branco, puxado para o rosa.</summary>
	public static Color Enemy(Color ice) => new(ice.B, ice.G * Mathf.Lerp(0.2f, 0.9f, ice.R * ice.R), ice.R * Mathf.Lerp(0.55f, 0.95f, ice.R), ice.A);

	/// <summary>O time <paramref name="team"/> é inimigo de quem joga nesta máquina.</summary>
	public static bool IsFoe(Node context, int team)
	{
		if (TestAsFoe) return true;
		if (team == 0 || context == null || !GodotObject.IsInstanceValid(context) || !context.IsInsideTree()) return false;
		int mine = Groups.LocalPlayer(context.GetTree())?.GetNodeOrNull<Health>("Health")?.Team ?? 0;
		return mine != 0 && mine != team;
	}

	/// <summary>As cores de cada material de gelo (as do shader), para trocá-las pelas do inimigo.</summary>
	private static readonly Dictionary<string, (string Name, Color Ice)[]> Tints = new()
	{
		["gelo_brilho"] = new[] { ("cor", new Color(0.3f, 0.7f, 1f)) },
		["gelo_clarao"] = new[] { ("cor", new Color(0.3f, 0.7f, 1f)) },
		["gelo_floco"] = new[] { ("cor", new Color(0.86f, 0.95f, 1f)) },
		["gelo_tela"] = new[] { ("cor", new Color(0.78f, 0.92f, 1f)) },
		["gelo_chao"] = new[] { ("cor", new Color(0.55f, 0.85f, 1f)), ("fundo", new Color(0.12f, 0.45f, 0.95f)) },
		["gelo_cristal"] = new[] { ("cor", new Color(0.55f, 0.82f, 1f)), ("brilho", new Color(0.2f, 0.6f, 1f)) },
		["gelo_crosta"] = new[] { ("cor", new Color(0.62f, 0.86f, 1f)), ("brilho", new Color(0.2f, 0.6f, 1f)), ("lento", new Color(0.30f, 0.62f, 1f)) },
		["gelo_barreira"] = new[] { ("fundo", new Color(0.05f, 0.30f, 0.78f)), ("corpo", new Color(0.36f, 0.70f, 1f)), ("geada", new Color(0.90f, 0.97f, 1f)), ("brilho", new Color(0.15f, 0.62f, 1f)) },
	};

	/// <summary>Um material de gelo na cor de quem o lançou (para quem monta o dele fora daqui: a crosta).</summary>
	public static ShaderMaterial MaterialFor(bool foe, string shader, params (string Name, Variant Value)[] parameters)
	{
		using var paint = new Paint(foe);
		return Material(shader, parameters);
	}

	/// <summary>Até onde se ouve a bola, o estouro e a área (m).</summary>
	public const float ShotSound = 45f, BurstSound = 55f, AreaSound = 70f;

	private static bool Headless => DisplayServer.GetName() == "headless";

	private static bool Usable(Node world) => !Headless && world != null && GodotObject.IsInstanceValid(world) && world.IsInsideTree();

	/// <summary>Um material com um dos shaders de gelo e os parâmetros dados.</summary>
	public static ShaderMaterial Material(string shader, params (string Name, Variant Value)[] parameters)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>($"{Folder}{shader}.gdshader") };
		foreach ((string name, Variant value) in parameters) material.SetShaderParameter(name, value);
		if (_foe && Tints.TryGetValue(shader, out var tints))
			foreach ((string name, Color ice) in tints) material.SetShaderParameter(name, Enemy(ice));
		return material;
	}

	/// <summary>Uma malha sem sombra posta no pai (também a do fogo, <see cref="FireFx"/>).</summary>
	internal static MeshInstance3D Shape(Mesh mesh, Material material, Node parent, Vector3 at = default)
	{
		var shape = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		parent.AddChild(shape);
		shape.Position = at;
		return shape;
	}

	private static void Play(string sound, Vector3 at, float radius, float volumeDb = 0f)
	{
		if (Sfx.Has(sound)) Sfx.At(sound, at, radius, volumeDb, radius);
	}

	/// <summary>Estilhaços de gelo: de uma vez (estouro) ou sem parar (rastro, flocos).</summary>
	private static CpuParticles3D Shards(int amount, float life, float slow, float fast, float spread, Vector3 gravity, bool burst, float size = 1f)
	{
		// Flocos de neve, sempre (Jhon, 08/12: "na bola de gelo tem algumas
		// partículas de gelo triangulares, tire elas, deixe os flocos de neve,
		// sempre"): eram prismas de cristal. O movimento é o mesmo.
		CpuParticles3D flakes = Flakes(amount, life, 0.07f * size, 0.17f * size, 0f, 2.2f);
		flakes.OneShot = burst;
		flakes.Explosiveness = burst ? 1f : 0f;
		flakes.Emitting = true;
		flakes.Direction = Vector3.Up;
		flakes.Spread = spread;
		flakes.InitialVelocityMin = slow;
		flakes.InitialVelocityMax = fast;
		flakes.Gravity = gravity;
		flakes.AngularVelocityMin = -360f;
		flakes.AngularVelocityMax = 360f;
		return flakes;
	}

	/// <summary>
	/// Flocos de neve (<c>gelo_floco.gdshader</c>: o cristal de seis braços,
	/// sempre de frente para a câmera, girando), no lugar dos estilhaços onde
	/// é neve e não gelo quebrando. <paramref name="grain"/> 1 dá a neve fina,
	/// só o grão. Os tamanhos são o lado do floco, em metros.
	/// </summary>
	private static CpuParticles3D Flakes(int amount, float life, float small, float big, float grain = 0f, float glow = 1.8f) => new()
	{
		Amount = amount,
		Lifetime = life,
		Mesh = new QuadMesh { Size = Vector2.One },
		MaterialOverride = Material("gelo_floco", ("grao", grain), ("forca", glow)),
		ScaleAmountMin = small,
		ScaleAmountMax = big,
		AngleMin = 0f,
		AngleMax = 360f,
		AngularVelocityMin = -140f,
		AngularVelocityMax = 140f,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};

	// ------------------------------------------------------------ a bola

	/// <summary>
	/// A bola que se forma entre as mãos enquanto o lobo arma (Jhon, 07/12: "o
	/// poder sai do centro das duas mãos"; "a bola deve ter efeitos especiais
	/// ao redor, brilho, para mostrar de longe que o lobo está armando"): o
	/// miolo de cristal e o halo da bola que voa, mais dois anéis de luz girando
	/// em volta, estilhaços sendo puxados para dentro, uma luz forte e o clarão
	/// (<c>gelo_clarao.gdshader</c>) — pequeno na tela de quem arma, grande para
	/// quem vê de longe. Quem a segura a põe no lugar e a anima a cada quadro
	/// (<see cref="AnimateOrb"/>).
	/// </summary>
	public static Node3D Orb(Node parent, bool foe = false)
	{
		using var paint = new Paint(foe);
		if (!Usable(parent)) return null;
		var orb = new Node3D { Name = "BolaNasMaos", Visible = false };
		parent.AddChild(orb);
		BallBody(orb);

		MeshInstance3D flare = Shape(new QuadMesh { Size = Vector2.One }, Material("gelo_clarao", ("forca", 1.5f), ("raios", 0.7f)), orb);
		flare.Name = "Clarao";
		flare.Scale = Vector3.One * 2.4f;
		for (int k = 0; k < 2; k++)
		{
			MeshInstance3D ring = Shape(new TorusMesh { InnerRadius = 0.40f + 0.09f * k, OuterRadius = 0.425f + 0.09f * k, Rings = 48, RingSegments = 6 },
				Material("gelo_brilho", ("modo", 3), ("potencia", 0.3f), ("forca", 2.2f)), orb);
			ring.Name = $"Anel{k}";
			ring.Rotation = new Vector3(0.9f + 1.1f * k, 0.4f * k, 0.5f - 1.3f * k);
		}

		// Flocos nascem em volta e são puxados para a bola.
		CpuParticles3D pull = Shards(34, 0.4f, 0f, 0.2f, 180f, Vector3.Zero, burst: false, size: 0.7f);
		PullIn(pull, orb);
		return orb;
	}

	/// <summary>O que nasce em volta da bola armada e é puxado para dentro dela (os flocos; as brasas da
	/// bola de fogo, <see cref="FireFx.Orb"/>).</summary>
	internal static void PullIn(CpuParticles3D pull, Node3D orb)
	{
		pull.Name = "Puxados";
		pull.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
		pull.EmissionSphereRadius = 1.0f;
		pull.RadialAccelMin = -16f;
		pull.RadialAccelMax = -11f;
		pull.LocalCoords = true;
		orb.AddChild(pull);
	}

	/// <summary>A bola armada, a cada quadro: o tamanho (0 a 1), os anéis
	/// girando e a luz pulsando.</summary>
	public static void AnimateOrb(Node3D orb, float size, float seconds)
	{
		if (orb == null || !GodotObject.IsInstanceValid(orb)) return;
		float pulse = 1f + 0.08f * Mathf.Sin(seconds * 12f);
		orb.Scale = Vector3.One * Mathf.Max(size * size * pulse, 0.05f);
		foreach (Node child in orb.GetChildren())
		{
			if (child is MeshInstance3D ring && ring.Name.ToString().StartsWith("Anel"))
			{
				float turn = ring.Name == "Anel0" ? 2.6f : -1.9f;
				ring.Rotation = new Vector3(0.9f + seconds * turn, seconds * turn * 0.7f, 0.5f + seconds * turn * 0.4f);
			}
			else if (child is OmniLight3D light) light.LightEnergy = (3.2f + 1.4f * Mathf.Sin(seconds * 9f)) * size;
		}
	}

	private static void BallBody(Node3D ball)
	{
		Shape(new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 16, Rings = 8 },
			Material("gelo_cristal", ("luz", 3.5f), ("opaco", 1f), ("escala", 14f)), ball);
		Shape(new SphereMesh { Radius = 0.36f, Height = 0.72f, RadialSegments = 16, Rings = 8 },
			Material("gelo_brilho", ("modo", 3), ("potencia", 2f), ("forca", 1.3f)), ball);
		ball.AddChild(new OmniLight3D { LightColor = Glow, LightEnergy = 2.5f, OmniRange = 5f, ShadowEnabled = false });
	}

	/// <summary>A bola de gelo, de <paramref name="from"/> a <paramref name="to"/>
	/// em <paramref name="seconds"/>, com o rastro atrás. Estoura no fim do
	/// caminho — ou antes, onde quem a lançou disser (<see cref="EndBall"/>:
	/// ela passou perto de alguém).</summary>
	public static Node3D Ball(Node world, Vector3 from, Vector3 to, float seconds, bool foe = false)
	{
		if (!Usable(world)) return null;
		using var paint = new Paint(foe);

		var ball = new Node3D { Name = "BolaDeGelo" };
		if (foe) ball.SetMeta(FoeMark, true);
		world.AddChild(ball);
		ball.GlobalPosition = from;
		BallBody(ball);

		Vector3 way = to - from;
		Tail(ball, way, Material("gelo_brilho", ("modo", 2), ("altura", TailLength), ("potencia", 1.6f), ("forca", 1.6f)));
		// A neve que ela larga pelo caminho.
		CpuParticles3D trail = Flakes(26, 0.6f, 0.05f, 0.13f);
		trail.Direction = Vector3.Up;
		trail.Spread = 180f;
		trail.InitialVelocityMin = 0.3f;
		trail.InitialVelocityMax = 1.2f;
		trail.Gravity = new Vector3(0f, -1.2f, 0f);
		ball.AddChild(trail);
		Play("gelo_disparo", from, ShotSound);

		// No fim do caminho: se ele acaba em algo, estoura; se é o fim do
		// alcance no ar, a bola se desfaz num sopro de neve.
		bool hits = IceRules.BallHits(way.Length());
		Fly(ball, to, seconds, () =>
		{
			if (hits) EndBall(ball, to);
			else Fade(ball);
		});
		return ball;
	}

	/// <summary>O comprimento do rastro da bola (m).</summary>
	internal const float TailLength = 2.6f;

	/// <summary>O rastro: um cone de luz atrás da bola (o +Y da malha aponta para onde ela vai). O da bola
	/// de fogo é o mesmo, com o material na cor dela (<see cref="FireFx.Ball"/>).</summary>
	internal static void Tail(Node3D ball, Vector3 way, Material material)
	{
		if (way.LengthSquared() <= 0.01f) return;
		Vector3 heading = way.Normalized();
		MeshInstance3D tail = Shape(new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0f, Height = TailLength, RadialSegments = 12, CapTop = false, CapBottom = false }, material, ball);
		tail.Basis = heading.Dot(Vector3.Up) > -0.999f ? new Basis(new Quaternion(Vector3.Up, heading)) : new Basis(Vector3.Right, Mathf.Pi);
		tail.Position = -heading * TailLength * 0.5f;
	}

	/// <summary>O voo da bola até <paramref name="to"/>, no passo da física, e o que acontece no fim do
	/// caminho. Quem a estoura antes corta o voo (a marca "voo" no nó).</summary>
	internal static void Fly(Node3D ball, Vector3 to, float seconds, System.Action arrived)
	{
		Tween fly = ball.CreateTween().SetProcessMode(Tween.TweenProcessMode.Physics);
		fly.TweenProperty(ball, "global_position", to, Mathf.Max(seconds, 0.03f));
		fly.TweenCallback(Callable.From(arrived));
		ball.SetMeta("voo", fly);
	}

	/// <summary>Corta o voo de uma bola que vai estourar ou sumir antes do fim do caminho.</summary>
	internal static void StopFlight(Node3D ball)
	{
		if (ball.HasMeta("voo") && ball.GetMeta("voo").As<Tween>() is Tween fly && fly.IsValid()) fly.Kill();
	}

	/// <summary>A bola estoura em <paramref name="at"/> e some. Vale uma vez:
	/// a segunda chamada (o fim do caminho depois de um estouro no meio dele,
	/// ou o contrário) não faz nada.</summary>
	public static void EndBall(Node3D ball, Vector3 at)
	{
		if (ball == null || !GodotObject.IsInstanceValid(ball) || ball.IsQueuedForDeletion()) return;
		using var paint = new Paint(ball.HasMeta(FoeMark));
		StopFlight(ball);
		// Sem marca no chão: o círculo é do uivo e da ultimate (Jhon, 08/12).
		Burst(ball.GetParent(), at, IceRules.BallRadius, foe: _foe);
		ball.QueueFree();
	}

	/// <summary>A bola chegou ao fim do alcance sem bater em nada: some num sopro de neve.</summary>
	private static void Fade(Node3D ball)
	{
		if (ball == null || !GodotObject.IsInstanceValid(ball) || ball.IsQueuedForDeletion()) return;
		using var paint = new Paint(ball.HasMeta(FoeMark));
		if (Usable(ball.GetParent()))
		{
			CpuParticles3D puff = Flakes(18, 0.7f, 0.04f, 0.11f);
			puff.OneShot = true;
			puff.Explosiveness = 0.9f;
			puff.Direction = Vector3.Up;
			puff.Spread = 180f;
			puff.InitialVelocityMin = 0.5f;
			puff.InitialVelocityMax = 2f;
			puff.Gravity = new Vector3(0f, -1.5f, 0f);
			ball.GetParent().AddChild(puff);
			puff.GlobalPosition = ball.GlobalPosition;
			puff.Finished += puff.QueueFree;
		}
		ball.QueueFree();
	}

	/// <summary>
	/// O estouro: um clarão, uma casca de luz que abre até o raio, uma coroa de
	/// lanças de gelo que salta do ponto para todo lado, um anel correndo,
	/// estilhaços, neve e, se há chão embaixo, a marca de gelo — que fica
	/// <paramref name="mark"/> segundos (o tempo em que quem foi pego segue
	/// lento) e derrete. (Jhon, 08/12: "a explosão dele no inimigo precisa ser
	/// mais impactante" — eram só a casca, os estilhaços e a marca.)
	/// </summary>
	public static void Burst(Node world, Vector3 at, float radius, float mark = 0f, bool sound = true, bool foe = false)
	{
		if (!Usable(world)) return;
		using var paint = new Paint(foe);

		var root = new Node3D { Name = "EstouroDeGelo" };
		world.AddChild(root);
		root.GlobalPosition = at;

		ShaderMaterial rim = Material("gelo_brilho", ("modo", 0), ("potencia", 2.5f), ("forca", 2.2f));
		MeshInstance3D shell = Shape(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 24, Rings = 12 }, rim, root);
		shell.Scale = Vector3.One * radius * 0.25f;
		var light = new OmniLight3D { LightColor = Core, LightEnergy = 9f, OmniRange = radius * 3.5f, ShadowEnabled = false, Position = Vector3.Up * 0.4f };
		root.AddChild(light);
		CpuParticles3D shards = Shards(36, 0.9f, 3.5f, 9f, 110f, new Vector3(0f, -9.8f, 0f), burst: true);
		shards.Position = Vector3.Up * 0.2f;
		root.AddChild(shards);
		if (sound) Play("gelo_estouro", at, BurstSound, 3f);

		// O clarão, de frente para quem olha.
		ShaderMaterial flash = Material("gelo_clarao", ("forca", 2.6f), ("raios", 1f));
		MeshInstance3D flare = Shape(new QuadMesh { Size = Vector2.One }, flash, root);
		// O clarão e as lanças têm o tamanho de um estouro, não da área toda
		// (a casca e o anel é que mostram até onde ele pega).
		float core = Mathf.Min(radius, 2.2f);
		flare.Scale = Vector3.One * core * 1.2f;

		// A coroa de lanças: saltam do ponto para todo lado (mais para cima e
		// para os lados que para baixo), ficam um instante e encolhem.
		var rng = new RandomNumberGenerator { Seed = (ulong)root.GetInstanceId() };
		ShaderMaterial crystal = Material("gelo_cristal", ("luz", 2.2f), ("opaco", 0.9f));
		Tween crown = root.CreateTween().SetParallel();
		const int spikes = 14;
		for (int k = 0; k < spikes; k++)
		{
			float turn = Mathf.Tau * k / spikes + rng.RandfRange(-0.2f, 0.2f);
			float rise = rng.RandfRange(-0.15f, 0.95f);
			Vector3 out_ = new Vector3(Mathf.Cos(turn), rise, Mathf.Sin(turn)).Normalized();
			float length = core * rng.RandfRange(0.42f, 0.78f);
			MeshInstance3D spike = Shape(new CylinderMesh { TopRadius = 0f, BottomRadius = length * rng.RandfRange(0.09f, 0.14f), Height = length, RadialSegments = 5, Rings = 1 }, crystal, root);
			spike.Basis = (out_.Dot(Vector3.Up) > -0.999f ? new Basis(new Quaternion(Vector3.Up, out_)) : new Basis(Vector3.Right, Mathf.Pi)) * new Basis(Vector3.Up, rng.Randf() * Mathf.Tau);
			spike.Position = out_ * length * 0.5f;
			Vector3 full = spike.Scale;
			spike.Scale = new Vector3(0.6f, 0.02f, 0.6f);
			crown.TweenProperty(spike, "scale", full, 0.09f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			crown.TweenProperty(spike, "scale", new Vector3(0.3f, 0.01f, 0.3f), 0.3f).SetDelay(0.32f + rng.RandfRange(0f, 0.12f));
			crown.TweenProperty(spike, "visible", false, 0f).SetDelay(0.75f);
		}

		// O anel, deitado, correndo até um pouco além do raio.
		ShaderMaterial wave = Material("gelo_brilho", ("modo", 3), ("potencia", 0.3f), ("forca", 3f));
		MeshInstance3D ring = Shape(new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1f, Rings = 48, RingSegments = 6 }, wave, root);
		ring.Scale = new Vector3(0.3f, 0.2f, 0.3f);

		// A neve que salta.
		CpuParticles3D snow = Flakes(46, 0.9f, 0.05f, 0.16f, 0f, 2.4f);
		snow.OneShot = true;
		snow.Explosiveness = 0.95f;
		snow.Direction = Vector3.Up;
		snow.Spread = 180f;
		snow.InitialVelocityMin = 2f;
		snow.InitialVelocityMax = 7f;
		snow.DampingMin = 5f;
		snow.DampingMax = 5f;
		snow.Gravity = new Vector3(0f, -2f, 0f);
		root.AddChild(snow);

		ShaderMaterial floor = null;
		if (mark > 0f && Ground(root, at, 2.5f) is Vector3 ground)
		{
			floor = Material("gelo_chao", ("aviso", 1f), ("congelado", 1f), ("some", 0f), ("raio", radius));
			MeshInstance3D plane = Shape(new PlaneMesh { Size = Vector2.One * radius * 2f }, floor, root);
			plane.GlobalPosition = ground + Vector3.Up * 0.05f;
		}

		Tween tween = root.CreateTween();
		tween.TweenProperty(shell, "scale", Vector3.One * radius, 0.25f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
		tween.Parallel().TweenProperty(rim, "shader_parameter/forca", 0f, 0.5f);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.55f);
		tween.Parallel().TweenProperty(flare, "scale", Vector3.One * core * 2.6f, 0.22f).SetEase(Tween.EaseType.Out);
		tween.Parallel().TweenProperty(flash, "shader_parameter/forca", 0f, 0.3f);
		tween.Parallel().TweenProperty(ring, "scale", new Vector3(radius * 1.2f, 0.2f, radius * 1.2f), 0.3f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		tween.Parallel().TweenProperty(wave, "shader_parameter/forca", 0f, 0.38f).SetEase(Tween.EaseType.In);
		if (floor != null)
		{
			tween.TweenInterval(Mathf.Max(mark - 1.1f, 0.1f));
			tween.TweenProperty(floor, "shader_parameter/some", 1f, 0.6f);
		}
		else tween.TweenInterval(0.5f);
		tween.TweenCallback(Callable.From(root.QueueFree));
	}

	/// <summary>
	/// O gelo nos pés de quem foi pego: lascas que saltam do chão em volta
	/// dele no instante em que o gelo pega, com um sopro de neve. Em quem só
	/// ficou lento elas somem logo (ele sai andando); em quem ficou parado de
	/// vez, ficam enquanto ele está preso.
	/// </summary>
	public static void Caught(Node3D body, bool frozen, float seconds, bool foe = false)
	{
		if (body == null || !GodotObject.IsInstanceValid(body) || !Usable(body.GetParent())) return;
		using var paint = new Paint(foe);
		Vector3 at = body.GlobalPosition;
		if (Ground(body, at, 2.2f) is not Vector3 ground) return;

		var root = new Node3D { Name = "GeloNosPes" };
		body.GetParent().AddChild(root);
		root.GlobalPosition = ground;
		var rng = new RandomNumberGenerator { Seed = (ulong)root.GetInstanceId() };
		ShaderMaterial crystal = Material("gelo_cristal", ("luz", 1.8f), ("opaco", 0.88f));
		float stay = frozen ? Mathf.Max(seconds - 0.4f, 0.3f) : 0.55f;
		Tween grow = root.CreateTween().SetParallel();
		const int spikes = 7;
		for (int k = 0; k < spikes; k++)
		{
			float turn = Mathf.Tau * k / spikes + rng.RandfRange(-0.25f, 0.25f);
			Vector3 away = new(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
			float height = (frozen ? rng.RandfRange(0.55f, 1.05f) : rng.RandfRange(0.4f, 0.75f));
			Vector3 axis = (Vector3.Up + away * 0.45f).Normalized();
			MeshInstance3D spike = Shape(new CylinderMesh { TopRadius = 0f, BottomRadius = height * rng.RandfRange(0.13f, 0.18f), Height = height, RadialSegments = 5, Rings = 1 }, crystal, root);
			spike.Basis = new Basis(new Quaternion(Vector3.Up, axis)) * new Basis(Vector3.Up, rng.Randf() * Mathf.Tau);
			spike.Position = away * rng.RandfRange(0.38f, 0.55f) + axis * (height * 0.5f - 0.08f);
			spike.Scale = new Vector3(1f, 0.02f, 1f);
			grow.TweenProperty(spike, "scale", Vector3.One, 0.12f).SetDelay(rng.RandfRange(0f, 0.06f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			grow.TweenProperty(spike, "scale", new Vector3(0.5f, 0.01f, 0.5f), 0.35f).SetDelay(stay);
		}
		CpuParticles3D puff = Flakes(24, 0.8f, 0.04f, 0.12f, 0f, 2.2f);
		puff.OneShot = true;
		puff.Explosiveness = 0.9f;
		puff.Direction = Vector3.Up;
		puff.Spread = 70f;
		puff.InitialVelocityMin = 1.5f;
		puff.InitialVelocityMax = 4f;
		puff.DampingMin = 4f;
		puff.DampingMax = 4f;
		puff.Gravity = new Vector3(0f, -2f, 0f);
		puff.Position = Vector3.Up * 0.6f;
		root.AddChild(puff);

		Tween end = root.CreateTween();
		end.TweenInterval(stay + 0.9f);
		end.TweenCallback(Callable.From(root.QueueFree));
	}

	/// <summary>O chão logo abaixo de um ponto (até <paramref name="depth"/> m),
	/// se for chão mesmo e não parede.</summary>
	internal static Vector3? Ground(Node3D near, Vector3 at, float depth)
	{
		PhysicsDirectSpaceState3D space = near.GetWorld3D()?.DirectSpaceState;
		if (space == null) return null;
		var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.4f, at + Vector3.Down * depth, 1);
		var hit = space.IntersectRay(query);
		return hit.Count > 0 && ((Vector3)hit["normal"]).Y > 0.6f ? (Vector3)hit["position"] : null;
	}

	// ------------------------------------------------------------ a área

	/// <summary>
	/// A área de gelo no chão (Jhon: "deve exibir uma área circular onde está
	/// congelado, igual a Mei", "demora uns 2 segundos, para dar tempo do
	/// inimigo ver e fugir"). No aviso, a borda acesa gira, a parede de frio
	/// sobe em volta e a geada fecha de fora para dentro — quando ela chega no
	/// meio, congela: o chão vira gelo, lascas saltam em volta e a neve cai até
	/// o gelo passar. Devolve o nó, para quem lançou poder cortar
	/// (<see cref="CancelArea"/>).
	/// </summary>
	public static Node3D Area(Node world, Vector3 center, float windup = IceRules.AreaWindup, float hold = IceRules.AreaSeconds, bool foe = false)
	{
		if (!Usable(world)) return null;
		using var paint = new Paint(foe);

		float radius = IceRules.AreaRadius;
		var root = new Node3D { Name = "AreaDeGelo" };
		if (foe) root.SetMeta(FoeMark, true);
		world.AddChild(root);
		root.GlobalPosition = center;

		ShaderMaterial floor = Material("gelo_chao", ("aviso", 0f), ("congelado", 0f), ("some", 0f), ("raio", radius));
		Shape(new PlaneMesh { Size = Vector2.One * radius * 2f }, floor, root, Vector3.Up * 0.05f);

		const float wallHeight = 2.6f;
		ShaderMaterial wall = Material("gelo_brilho", ("modo", 1), ("altura", wallHeight), ("potencia", 2.2f), ("forca", 0.3f));
		Shape(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = wallHeight, RadialSegments = 64, CapTop = false, CapBottom = false },
			wall, root, Vector3.Up * wallHeight * 0.5f);

		var light = new OmniLight3D { LightColor = Glow, LightEnergy = 0.6f, OmniRange = radius * 1.5f, ShadowEnabled = false, Position = Vector3.Up * 1.5f };
		root.AddChild(light);
		Play("gelo_area_aviso", center, AreaSound);

		Tween tween = root.CreateTween();
		tween.TweenProperty(floor, "shader_parameter/aviso", 1f, windup);
		tween.Parallel().TweenProperty(wall, "shader_parameter/forca", 0.9f, windup);
		tween.Parallel().TweenProperty(light, "light_energy", 2.2f, windup);
		tween.TweenCallback(Callable.From(() => Freeze(root, floor, wall, radius, hold)));
		tween.TweenProperty(floor, "shader_parameter/congelado", 1f, 0.12f);
		tween.Parallel().TweenProperty(wall, "shader_parameter/forca", 1.6f, 0.12f);
		tween.Parallel().TweenProperty(light, "light_energy", 5f, 0.12f);
		// A parede de luz do aviso dá lugar à barreira de cristal.
		tween.TweenProperty(wall, "shader_parameter/forca", 0f, 0.3f);
		tween.Parallel().TweenProperty(light, "light_energy", 1.6f, 0.5f);
		tween.TweenInterval(Mathf.Max(hold - 0.9f, 0.05f));
		tween.TweenProperty(floor, "shader_parameter/some", 1f, 0.5f);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.5f);
		tween.TweenCallback(Callable.From(root.QueueFree));
		root.SetMeta("aviso", tween);
		return root;
	}

	/// <summary>Congelou: as lascas saltam do chão (na borda e algumas dentro)
	/// e a neve cai dentro do círculo.</summary>
	// ------------------------------------------------------------ a barreira

	private static ArrayMesh _crystal;

	/// <summary>Um triângulo sombreado por face, com a frente para fora de
	/// <paramref name="inside"/> (o Godot vê a frente no sentido horário).</summary>
	private static void Face(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
	{
		Vector3 normal = (b - a).Cross(c - a).Normalized();
		if (normal.Dot((a + b + c) / 3f - inside) < 0f)
		{
			normal = -normal;
			(b, c) = (c, b);
		}
		foreach (Vector3 point in new[] { a, c, b })
		{
			tool.SetNormal(normal);
			tool.AddVertex(point);
		}
	}

	/// <summary>O cristal da barreira: um prisma de seis lados com ponta, de
	/// raio 1 e de y 0 (a base) a y 1 (a ponta, um pouco fora do meio). Quem
	/// usa estica para o tamanho que quer.</summary>
	private static ArrayMesh Crystal()
	{
		if (_crystal != null) return _crystal;
		var tool = new SurfaceTool();
		tool.Begin(Mesh.PrimitiveType.Triangles);
		var tip = new Vector3(0.14f, 1f, 0.06f);
		var inside = new Vector3(0f, 0.5f, 0f);
		for (int k = 0; k < 6; k++)
		{
			float a0 = Mathf.Tau * k / 6f, a1 = Mathf.Tau * (k + 1) / 6f;
			Vector3 b0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), b1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
			Vector3 s0 = new(Mathf.Cos(a0) * 0.84f, 0.70f + 0.05f * Mathf.Sin(k * 2.1f), Mathf.Sin(a0) * 0.84f);
			Vector3 s1 = new(Mathf.Cos(a1) * 0.84f, 0.70f + 0.05f * Mathf.Sin((k + 1) * 2.1f), Mathf.Sin(a1) * 0.84f);
			Face(tool, b0, s0, s1, inside);
			Face(tool, b0, s1, b1, inside);
			Face(tool, s0, tip, s1, inside);
		}
		return _crystal = tool.Commit();
	}

	/// <summary>O pé da barreira: um anel inteiro de gelo, de crista
	/// serrilhada (y de 0 a 1), por trás dos cristais. É o que fecha: sem ele
	/// dava para ver o chão entre um cristal e outro.</summary>
	private static ArrayMesh Foot(float radius, RandomNumberGenerator rng)
	{
		var tool = new SurfaceTool();
		tool.Begin(Mesh.PrimitiveType.Triangles);
		const int steps = 84;
		var profiles = new Vector3[steps][];
		for (int i = 0; i < steps; i++)
		{
			float angle = Mathf.Tau * i / steps;
			var away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
			float crest = rng.RandfRange(0.62f, 1f) * (i % 2 == 0 ? 1f : 0.8f);
			profiles[i] = new[]
			{
				away * (radius - 0.46f),
				away * (radius - 0.26f) + Vector3.Up * crest * rng.RandfRange(0.5f, 0.72f),
				away * (radius + rng.RandfRange(-0.08f, 0.08f)) + Vector3.Up * crest,
				away * (radius + 0.26f) + Vector3.Up * crest * rng.RandfRange(0.5f, 0.72f),
				away * (radius + 0.46f),
			};
		}
		for (int i = 0; i < steps; i++)
		{
			Vector3[] p = profiles[i], q = profiles[(i + 1) % steps];
			for (int k = 0; k < 4; k++)
			{
				Vector3 middle = (p[k] + q[k + 1]) * 0.5f;
				Vector3 inside = new Vector3(middle.X, 0f, middle.Z).Normalized() * radius + Vector3.Up * 0.3f;
				Face(tool, p[k], p[k + 1], q[k + 1], inside);
				Face(tool, p[k], q[k + 1], q[k], inside);
			}
		}
		return tool.Commit();
	}

	/// <summary>
	/// A barreira de cristal em volta da área congelada (Jhon, 08/12:
	/// "capriche nessa barreira, quero algo AAA+, mais detalhes, mais fechada,
	/// sem pontas em locais que não fazem sentido" e "não pode ver esses
	/// espaços do chão"). Vinte e seis grupos em volta do círculo: em cada um,
	/// um cristal alto quase a prumo, dois menores que se abrem dele para os
	/// lados e o entulho de gelo no pé; por trás de todos, um anel inteiro de
	/// gelo que não deixa fresta. Nenhuma ponta cruza a outra: cada cristal
	/// tomba pouco, para fora e para o lado do grupo dele, e todos nascem de
	/// dentro do chão. Ela salta do chão numa onda, acende ao nascer, e no fim
	/// racha e afunda. Quem barra é o <c>IceWall</c>; isto é o que se vê.
	/// </summary>
	private static void Barrier(Node3D root, float radius, float hold)
	{
		var rng = new RandomNumberGenerator { Seed = (ulong)root.GetInstanceId() };
		ShaderMaterial ice = Material("gelo_barreira", ("luz", 1f), ("nasce", 1f), ("some", 0f));
		ArrayMesh crystal = Crystal();
		const float sunk = 0.35f;
		float fall = Mathf.Max(hold - 0.5f, 0.3f);
		Tween grow = root.CreateTween().SetParallel();

		var foot = new MeshInstance3D { Mesh = Foot(radius, rng), MaterialOverride = ice, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = Vector3.Down * 0.3f };
		root.AddChild(foot);
		foot.Scale = new Vector3(1f, 0.02f, 1f);
		grow.TweenProperty(foot, "scale", new Vector3(1f, 1.9f, 1f), 0.16f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		grow.TweenProperty(foot, "scale", new Vector3(1f, 0.02f, 1f), 0.4f).SetDelay(fall);

		const int groups = 26;
		for (int g = 0; g < groups; g++)
		{
			float angle = Mathf.Tau * g / groups + rng.RandfRange(-0.03f, 0.03f);
			var away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
			var side = new Vector3(-away.Z, 0f, away.X);
			var sector = new Node3D();
			root.AddChild(sector);

			float tall = g % 2 == 0 ? rng.RandfRange(2.9f, 4.3f) : rng.RandfRange(2.3f, 3.3f);
			// (de lado, para fora, altura, raio, tomba para fora, tomba de lado): metros e graus.
			var pieces = new List<(float Aside, float Out, float Height, float Girth, float LeanOut, float LeanSide)>
			{
				(0f, 0f, tall, rng.RandfRange(0.46f, 0.6f), rng.RandfRange(3f, 9f), rng.RandfRange(-4f, 4f)),
			};
			foreach (float sign in new[] { -1f, 1f })
				pieces.Add((sign * rng.RandfRange(0.40f, 0.52f), rng.RandfRange(-0.15f, 0.2f), tall * rng.RandfRange(0.5f, 0.72f), rng.RandfRange(0.36f, 0.48f),
					rng.RandfRange(6f, 13f), sign * rng.RandfRange(9f, 17f)));
			for (int q = 0; q < 4; q++)
				pieces.Add((rng.RandfRange(-0.72f, 0.72f), rng.RandfRange(-0.4f, 0.5f), rng.RandfRange(0.75f, 1.45f), rng.RandfRange(0.38f, 0.55f),
					rng.RandfRange(-6f, 20f), rng.RandfRange(-14f, 14f)));

			foreach (var piece in pieces)
			{
				Vector3 axis = (Vector3.Up + away * Mathf.Tan(Mathf.DegToRad(piece.LeanOut)) + side * Mathf.Tan(Mathf.DegToRad(piece.LeanSide))).Normalized();
				var shard = new MeshInstance3D { Mesh = crystal, MaterialOverride = ice, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
				sector.AddChild(shard);
				shard.Basis = (new Basis(new Quaternion(Vector3.Up, axis)) * new Basis(Vector3.Up, rng.Randf() * Mathf.Tau)).ScaledLocal(new Vector3(piece.Girth, piece.Height + sunk, piece.Girth));
				shard.Position = away * (radius + piece.Out) + side * piece.Aside - axis * sunk;
			}

			// Salta do chão numa onda que corre pelos dois lados do círculo.
			sector.Scale = new Vector3(1f, 0.02f, 1f);
			float wait = 0.14f * Mathf.Abs(Mathf.Sin(angle * 0.5f));
			grow.TweenProperty(sector, "scale", Vector3.One, 0.2f).SetDelay(wait).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
			grow.TweenProperty(sector, "scale", new Vector3(1f, 0.02f, 1f), 0.4f).SetDelay(fall + 0.05f * rng.Randf()).SetEase(Tween.EaseType.In);
		}

		// O clarão de quando nasce; no fim, as rachaduras acendem antes de ela afundar.
		grow.TweenProperty(ice, "shader_parameter/nasce", 0f, 0.5f).SetEase(Tween.EaseType.Out);
		grow.TweenProperty(ice, "shader_parameter/some", 1f, 0.45f).SetDelay(Mathf.Max(fall - 0.3f, 0.1f));

		// O frio no pé dela: neve fina subindo dos dois lados, e a luz do gelo no chão em volta.
		CpuParticles3D mist = Flakes(120, 1.4f, 0.03f, 0.08f, 1f, 1.6f);
		mist.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		mist.EmissionRingAxis = Vector3.Up;
		mist.EmissionRingRadius = radius + 0.9f;
		mist.EmissionRingInnerRadius = radius - 0.9f;
		mist.EmissionRingHeight = 0.3f;
		mist.Direction = Vector3.Up;
		mist.Spread = 35f;
		mist.InitialVelocityMin = 0.3f;
		mist.InitialVelocityMax = 1.1f;
		mist.Gravity = new Vector3(0f, 0.2f, 0f);
		mist.Position = Vector3.Up * 0.2f;
		root.AddChild(mist);
		for (int k = 0; k < 4; k++)
		{
			float angle = Mathf.Tau * (k + 0.5f) / 4f;
			var glow = new OmniLight3D { LightColor = Glow, LightEnergy = 0f, OmniRange = 5.5f, ShadowEnabled = false, Position = new Vector3(Mathf.Cos(angle) * radius, 0.9f, Mathf.Sin(angle) * radius) };
			root.AddChild(glow);
			grow.TweenProperty(glow, "light_energy", 1.5f, 0.2f);
			grow.TweenProperty(glow, "light_energy", 0f, 0.4f).SetDelay(fall);
		}
		root.GetTree().CreateTimer(fall).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(mist)) mist.Emitting = false;
		};
	}

	private static void Freeze(Node3D root, ShaderMaterial floor, ShaderMaterial wall, float radius, float hold)
	{
		if (!GodotObject.IsInstanceValid(root)) return;
		using var paint = new Paint(root.HasMeta(FoeMark));
		Play("gelo_area_congela", root.GlobalPosition, AreaSound, 2f);

		Barrier(root, radius, hold);

		// Um estouro de estilhaços na borda e a neve caindo dentro.
		CpuParticles3D ring = Shards(48, 0.9f, 2f, 5f, 35f, new Vector3(0f, -9.8f, 0f), burst: true);
		ring.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		ring.EmissionRingAxis = Vector3.Up;
		ring.EmissionRingRadius = radius;
		ring.EmissionRingInnerRadius = radius * 0.85f;
		ring.EmissionRingHeight = 0.1f;
		ring.Position = Vector3.Up * 0.1f;
		root.AddChild(ring);

		var snow = new CpuParticles3D
		{
			Amount = 160,
			Lifetime = 1.6f,
			Mesh = new BoxMesh { Size = Vector3.One * 0.035f },
			MaterialOverride = Material("gelo_brilho", ("modo", 3), ("potencia", 0.2f), ("forca", 1.4f)),
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring,
			EmissionRingAxis = Vector3.Up,
			EmissionRingRadius = radius * 0.95f,
			EmissionRingInnerRadius = 0f,
			EmissionRingHeight = 0.2f,
			Direction = Vector3.Down,
			Spread = 20f,
			InitialVelocityMin = 0.8f,
			InitialVelocityMax = 1.8f,
			Gravity = new Vector3(0.3f, -1.2f, 0f),
			Position = Vector3.Up * 2.4f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		root.AddChild(snow);
		root.GetTree().CreateTimer(Mathf.Max(hold - 1.2f, 0.1f)).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(snow)) snow.Emitting = false;
		};
	}

	/// <summary>Quem lançou morreu (ou deixou de ser lobo) no aviso: o círculo
	/// some sem congelar.</summary>
	public static void CancelArea(Node3D area)
	{
		if (area == null || !GodotObject.IsInstanceValid(area) || area.IsQueuedForDeletion()) return;
		// O aviso em curso para aqui: sem isto ele congelaria o chão mesmo assim.
		if (area.HasMeta("aviso") && area.GetMeta("aviso").As<Tween>() is Tween warning && warning.IsValid()) warning.Kill();
		Tween fade = area.CreateTween();
		fade.TweenProperty(area, "scale", new Vector3(1f, 0.001f, 1f), 0.2f);
		fade.TweenCallback(Callable.From(area.QueueFree));
	}

	// ------------------------------------------------------------ o uivo

	/// <summary>
	/// A neve do uivo de gelo (Jhon, 07/12: "essas partículas de gelo não
	/// ficaram boas, coloque flocos de neve"): flocos subindo em volta do lobo
	/// num redemoinho, com a neve fina no meio deles e uma luz fria. Nada em
	/// volta do corpo que pareça escudo. Quem ruge liga e desliga
	/// (<see cref="SetFlurry"/>).
	/// </summary>
	public static Node3D Flurry(Node3D body, float feet, bool foe = false)
	{
		if (Headless || body == null) return null;
		using var paint = new Paint(foe);
		var root = new Node3D { Name = "UivoDeGelo" };
		body.AddChild(root);
		root.Position = new Vector3(0f, feet + 0.1f, 0f);
		foreach ((int amount, float life, float small, float big, float grain) in new[] { (80, 1.5f, 0.06f, 0.15f, 0f), (130, 1.2f, 0.015f, 0.04f, 1f) })
		{
			CpuParticles3D flakes = Flakes(amount, life, small, big, grain);
			flakes.Emitting = false;
			flakes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
			flakes.EmissionRingAxis = Vector3.Up;
			flakes.EmissionRingRadius = 1.25f;
			flakes.EmissionRingInnerRadius = 0.45f;
			flakes.EmissionRingHeight = 0.3f;
			flakes.Direction = Vector3.Up;
			flakes.Spread = 22f;
			flakes.InitialVelocityMin = 0.9f;
			flakes.InitialVelocityMax = 2.3f;
			flakes.Gravity = new Vector3(0f, -0.35f, 0f);
			// O redemoinho: puxados para o lado e um pouco para dentro.
			flakes.TangentialAccelMin = 1.6f;
			flakes.TangentialAccelMax = 3.4f;
			flakes.RadialAccelMin = -1.2f;
			flakes.RadialAccelMax = -0.3f;
			root.AddChild(flakes);
		}
		root.AddChild(new OmniLight3D { LightColor = Glow, LightEnergy = 0f, OmniRange = 6f, ShadowEnabled = false, Position = Vector3.Up * 1.1f });
		return root;
	}

	/// <summary>A neve do uivo: caindo ou não, e a força da luz (0 a 1).</summary>
	public static void SetFlurry(Node3D flurry, bool on, float level)
	{
		if (flurry == null || !GodotObject.IsInstanceValid(flurry)) return;
		foreach (Node child in flurry.GetChildren())
		{
			if (child is CpuParticles3D flakes) flakes.Emitting = on;
			else if (child is OmniLight3D light) light.LightEnergy = 1.5f * level;
		}
	}

	/// <summary>O uivo chegou ao fim (o escudo encheu): a neve salta para
	/// fora, rente ao chão e para cima, com um clarão.</summary>
	public static void SnowBurst(Node world, Vector3 at, float reach = 1f, bool foe = false)
	{
		if (!Usable(world)) return;
		using var paint = new Paint(foe);
		var root = new Node3D { Name = "NeveDoUivo" };
		world.AddChild(root);
		root.GlobalPosition = at;

		foreach ((int amount, float small, float big, float grain, float fast) in new[] { (70, 0.07f, 0.2f, 0f, 7f), (110, 0.02f, 0.05f, 1f, 9f) })
		{
			CpuParticles3D flakes = Flakes(amount, 1.1f, small, big, grain, 2.4f);
			flakes.OneShot = true;
			flakes.Explosiveness = 0.95f;
			flakes.Direction = Vector3.Right;
			flakes.Spread = 180f;
			flakes.Flatness = 0.7f;
			flakes.InitialVelocityMin = fast * 0.4f * reach;
			flakes.InitialVelocityMax = fast * reach;
			flakes.DampingMin = 6f;
			flakes.DampingMax = 6f;
			flakes.Gravity = new Vector3(0f, -1.5f, 0f);
			flakes.Position = Vector3.Up * 0.5f;
			root.AddChild(flakes);
		}
		var light = new OmniLight3D { LightColor = Core, LightEnergy = 5f, OmniRange = 7f * reach, ShadowEnabled = false, Position = Vector3.Up * 0.8f };
		root.AddChild(light);
		Tween tween = root.CreateTween();
		tween.TweenProperty(light, "light_energy", 0f, 0.45f);
		tween.TweenInterval(1.0f);
		tween.TweenCallback(Callable.From(root.QueueFree));
	}

	// ------------------------------------------------------------ a ultimate

	/// <summary>
	/// As garras do lobo cravaram no chão (a área congelou; Jhon, 07/12: "tem
	/// que ser mais impactante"): um anel de luz corre rente ao chão do lobo
	/// até a borda do círculo, a neve salta e a luz estoura. O chão congelado,
	/// a barreira de lanças na borda e a neve caindo são da <see cref="Area"/>.
	/// </summary>
	public static void Slam(Node world, Vector3 hands, Vector3 forward, Vector3 ground, float hold = IceRules.AreaSeconds, bool foe = false)
	{
		if (!Usable(world)) return;
		using var paint = new Paint(foe);
		var root = new Node3D { Name = "GolpeDeGelo" };
		world.AddChild(root);
		root.GlobalPosition = ground;
		Play("gelo_golpe", ground, AreaSound, 2f);

		// O anel, rente ao chão.
		ShaderMaterial glow = Material("gelo_brilho", ("modo", 3), ("potencia", 0.3f), ("forca", 3f));
		MeshInstance3D ring = Shape(new TorusMesh { InnerRadius = 0.93f, OuterRadius = 1f, Rings = 64, RingSegments = 6 }, glow, root, Vector3.Up * 0.12f);
		ring.Scale = new Vector3(0.6f, 0.25f, 0.6f);

		forward = (forward with { Y = 0f }).Normalized();
		Vector3 origin = (hands - ground) with { Y = 0f };

		var light = new OmniLight3D { LightColor = Core, LightEnergy = 9f, OmniRange = IceRules.AreaRadius * 1.6f, ShadowEnabled = false, Position = origin + Vector3.Up * 0.8f };
		root.AddChild(light);
		SnowBurst(world, ground + origin, 1.4f, foe);

		Tween tween = root.CreateTween();
		tween.TweenProperty(ring, "scale", new Vector3(IceRules.AreaRadius, 0.25f, IceRules.AreaRadius), 0.32f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		tween.Parallel().TweenProperty(glow, "shader_parameter/forca", 0f, 0.42f).SetEase(Tween.EaseType.In);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.6f);
		tween.TweenInterval(Mathf.Max(hold, 0.6f));
		tween.TweenCallback(Callable.From(root.QueueFree));
	}

	/// <summary>A geada que abre no chão em volta do lobo enquanto ele ruge.
	/// Quem a pediu a faz crescer com o uivo e a encerra
	/// (<see cref="HowlFrostDisc"/>): ela não cresce sozinha.</summary>
	public static HowlFrostDisc HowlFrost(Node world, Vector3 ground, bool foe = false)
	{
		if (!Usable(world)) return null;
		using var paint = new Paint(foe);
		const float radius = 1.9f;
		var root = new HowlFrostDisc { Name = "GeadaDoUivo" };
		world.AddChild(root);
		root.GlobalPosition = ground;
		ShaderMaterial floor = Material("gelo_chao", ("aviso", 1f), ("congelado", 0f), ("some", 0f), ("raio", radius));
		MeshInstance3D plane = Shape(new PlaneMesh { Size = Vector2.One * radius * 2f }, floor, root, Vector3.Up * 0.05f);
		root.Setup(floor, plane);
		return root;
	}
}
