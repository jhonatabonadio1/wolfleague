using Godot;

/// <summary>
/// Os efeitos do poder de fogo (o lobo do Barut Darkness; <see cref="FireRules"/>; Jhon, 11/12: "capriche
/// nele"): a bola de fogo — a de gelo em chamas: se forma entre as mãos, voa com o cone de luz e estoura
/// na casca, na coroa de línguas de fogo e nas brasas, sem marca no chão —; as chamas em quem foi pego; o
/// chão de fogo da ultimate — o aviso, a brasa nas rachaduras e as labaredas da borda —; o fogo do uivo e
/// o golpe das garras no chão. Os braços em chamas do lobo são o <see cref="FireArms"/>.
///
/// Mesma conversa do <see cref="IceFx"/> (quem chama é o mesmo código do gesto: WolfFx, NetMatch), com os
/// shaders <c>assets/efeitos/fogo_*.gdshader</c>. <b>As chamas são fogo simulado</b> (Jhon, 12/12, das
/// desenhadas com ruído no shader: "parecem umas formas mexendo"): duas folhas de 64 quadros saídas de uma
/// simulação de gás do Blender (<c>fogo_folha_chama.png</c>, uma chama acesa em laço, e
/// <c>fogo_folha_estouro.png</c>, a bola de fogo que abre e vira fumaça; <c>tools/lobo/fogo/chamas.py</c>),
/// tocadas em cartões: a labareda (um cartão de pé num eixo: os braços, a bola, o círculo da ultimate), a
/// chama solta (uma partícula) e o estouro. O resto continua desenhado: a brasa (um risco para onde ela
/// vai), a fumaça, o miolo da bola e o chão em brasa. O fogo de um inimigo de quem joga nesta máquina sai
/// carmim (<c>foe</c>), como o gelo do inimigo sai avermelhado. Cosméticos e locais: quem decide o fogo é a
/// arma (Weapon.Fire) e, online, o servidor.
/// </summary>
public static class FireFx
{
	public const string Folder = "res://src/assets/efeitos/";

	/// <summary>A luz do fogo: o laranja do nosso, o vermelho do inimigo.</summary>
	public static Color Glow(bool foe) => foe ? new Color(1f, 0.18f, 0.1f) : new Color(1f, 0.46f, 0.1f);
	public static Color Core(bool foe) => foe ? new Color(1f, 0.55f, 0.45f) : new Color(1f, 0.82f, 0.5f);

	/// <summary>Até onde se ouve a bola, o estouro e a área (m): os do gelo.</summary>
	public const float ShotSound = IceFx.ShotSound, BurstSound = IceFx.BurstSound, AreaSound = IceFx.AreaSound;

	private static bool Headless => DisplayServer.GetName() == "headless";

	private static bool Usable(Node world) => !Headless && world != null && GodotObject.IsInstanceValid(world) && world.IsInsideTree();

	// ------------------------------------------------------------ as peças

	private static ShaderMaterial Material(string shader, bool foe, params (string Name, Variant Value)[] parameters)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>($"{Folder}{shader}.gdshader") };
		material.SetShaderParameter("inimigo", foe ? 1f : 0f);
		foreach ((string name, Variant value) in parameters) material.SetShaderParameter(name, value);
		return material;
	}

	/// <summary>O material com a folha de fogo simulado dele (<c>chama</c> ou <c>estouro</c>).</summary>
	private static ShaderMaterial Sheet(ShaderMaterial material, string sheet)
	{
		material.SetShaderParameter("folha", GD.Load<Texture2D>($"{Folder}fogo_folha_{sheet}.png"));
		return material;
	}

	/// <summary>O cartão de uma labareda: de pé a partir do pé da chama (y de 0 a 1), com fatias para a
	/// ponta poder entortar (o rastro).</summary>
	public static QuadMesh Card() => new() { Size = Vector2.One, CenterOffset = new Vector3(0f, 0.5f, 0f), SubdivideDepth = 5 };

	/// <summary>A largura de uma chama da folha, em vezes a altura (o quadro mostra 1 × 2 m de fogo).</summary>
	public const float FlameWidth = 0.5f;

	/// <summary>
	/// Uma labareda posta em <paramref name="parent"/>: o pé em <paramref name="foot"/>, de pé no
	/// <paramref name="axis"/>, com <paramref name="height"/> m (do cartão: a chama ocupa uns dois terços
	/// dele). Cada uma toca a folha a partir de um quadro seu (<paramref name="phase"/>).
	/// </summary>
	private static MeshInstance3D Flame(Node parent, Material material, Vector3 foot, Vector3 axis, float height, float phase, float width = FlameWidth)
	{
		// (do nó o shader só lê a direção e o tamanho do Y e o tamanho do X; os outros eixos só fecham a base)
		Vector3 up = axis.Normalized();
		Vector3 side = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
		var flame = new MeshInstance3D
		{
			Mesh = Card(), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			ExtraCullMargin = height + 0.5f,
			Transform = new Transform3D(new Basis(side * (height * width), up * height, side.Cross(up)), foot),
		};
		parent.AddChild(flame);
		flame.SetInstanceShaderParameter("fase", phase);
		return flame;
	}

	/// <summary>
	/// Uma língua de fogo solta no mundo, que apaga sozinha: o pé em <paramref name="foot"/> (no mundo), a
	/// ponta para <paramref name="axis"/>, <paramref name="length"/> m de cartão e <paramref name="width"/>
	/// vezes isso de largura (abaixo de <see cref="FlameWidth"/> o fogo sai esticado, como o de um jato). Em
	/// <paramref name="life"/> s ela esfria e some, e a ponta deriva <paramref name="drift"/> (m). São as do
	/// rastro da bola (<see cref="FireTrail"/>) e do sopro do disparo.
	/// </summary>
	internal static void Streak(Node world, Material material, Vector3 foot, Vector3 axis, float length, float width, float phase, float life, Vector3 drift)
	{
		MeshInstance3D flame = Flame(world, material, Vector3.Zero, axis, length, phase, width);
		flame.GlobalPosition = foot;
		Tween fade = flame.CreateTween();
		fade.TweenMethod(Callable.From<float>(left =>
		{
			flame.SetInstanceShaderParameter("nivel", left);
			flame.SetInstanceShaderParameter("puxa", drift * (1f - left));
		}), 1f, 0f, life).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Sine);
		fade.TweenCallback(Callable.From(flame.QueueFree));
	}

	/// <summary>O brilho do gelo (gelo_brilho, gelo_clarao) na cor do fogo: o halo, o anel, o clarão.</summary>
	private static ShaderMaterial Light(string shader, bool foe, params (string Name, Variant Value)[] parameters)
	{
		ShaderMaterial material = IceFx.Material(shader, parameters);
		material.SetShaderParameter("cor", Glow(foe));
		return material;
	}

	private static MeshInstance3D Shape(Mesh mesh, Material material, Node parent, Vector3 at = default) =>
		IceFx.Shape(mesh, material, parent, at);

	private static void Play(string sound, Vector3 at, float radius, float volumeDb = 0f)
	{
		if (Sfx.Has(sound)) Sfx.At(sound, at, radius, volumeDb, radius);
	}

	/// <summary>A curva do tamanho da chama na vida dela: nasce pequena, abre e afina até sumir.</summary>
	private static Curve Grow(float start = 0.45f, float end = 0.25f)
	{
		var curve = new Curve();
		curve.AddPoint(new Vector2(0f, start));
		curve.AddPoint(new Vector2(0.25f, 1f));
		curve.AddPoint(new Vector2(1f, end));
		return curve;
	}

	/// <summary>Chamas soltas (<c>fogo_chama</c>, o fogo simulado): os tamanhos são a altura do cartão, em
	/// metros (a chama ocupa uns dois terços dele). Sobem. Cada partícula é uma chama inteira: poucas
	/// bastam, e muitas uma em cima da outra viram uma massa clara.</summary>
	public static CpuParticles3D Flames(int amount, float life, float small, float big, bool foe, float force = 2.2f, float core = 0f) => new()
	{
		Amount = amount,
		Lifetime = life,
		Mesh = new QuadMesh { Size = Vector2.One },
		MaterialOverride = Sheet(Material("fogo_chama", foe, ("forca", force), ("miolo", core)), "chama"),
		ScaleAmountMin = small,
		ScaleAmountMax = big,
		ScaleAmountCurve = Grow(),
		AngleMin = -12f,
		AngleMax = 12f,
		Direction = Vector3.Up,
		Spread = 18f,
		InitialVelocityMin = 0.5f,
		InitialVelocityMax = 1.4f,
		Gravity = new Vector3(0f, 2.4f, 0f),
		DampingMin = 0.6f,
		DampingMax = 1.2f,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};

	/// <summary>Brasas (<c>fogo_brasa</c>): fagulhas que saltam, sobem e apagam. <paramref name="streak"/>
	/// é o comprimento do risco delas, em vezes a largura (1, um ponto): as que saltam depressa de um
	/// estouro são traços.</summary>
	public static CpuParticles3D Embers(int amount, float life, float size, bool foe, float force = 4f, float streak = 2.2f) => new()
	{
		Amount = amount,
		Lifetime = life,
		Mesh = new QuadMesh { Size = Vector2.One },
		MaterialOverride = Material("fogo_brasa", foe, ("forca", force), ("estica", streak)),
		// (o risco segue a velocidade: fogo_brasa lê o Y da partícula)
		ParticleFlagAlignY = true,
		ScaleAmountMin = size * 0.5f,
		ScaleAmountMax = size,
		Direction = Vector3.Up,
		Spread = 45f,
		InitialVelocityMin = 0.8f,
		InitialVelocityMax = 2.6f,
		Gravity = new Vector3(0f, 1.2f, 0f),
		DampingMin = 0.8f,
		DampingMax = 1.6f,
		TangentialAccelMin = -1.2f,
		TangentialAccelMax = 1.2f,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};

	/// <summary>Fumaça (<c>fogo_fumaca</c>): tufos escuros que sobem e crescem.</summary>
	public static CpuParticles3D Smoke(int amount, float life, float small, float big, float density = 0.55f)
	{
		var smoke = new CpuParticles3D
		{
			Amount = amount,
			Lifetime = life,
			Mesh = new QuadMesh { Size = Vector2.One },
			MaterialOverride = Material("fogo_fumaca", false, ("densidade", density)),
			ScaleAmountMin = small,
			ScaleAmountMax = big,
			ScaleAmountCurve = Grow(0.4f, 1.4f),
			AngleMin = 0f,
			AngleMax = 360f,
			AngularVelocityMin = -30f,
			AngularVelocityMax = 30f,
			Direction = Vector3.Up,
			Spread = 20f,
			InitialVelocityMin = 0.6f,
			InitialVelocityMax = 1.3f,
			Gravity = new Vector3(0f, 0.6f, 0f),
			DampingMin = 0.5f,
			DampingMax = 1f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		// (a fumaça é desenhada antes do fogo: o fogo soma luz por cima dela)
		smoke.SortingOffset = -1f;
		return smoke;
	}

	private static OmniLight3D Lamp(bool foe, float energy, float range, Vector3 at = default) => new()
	{
		LightColor = Glow(foe), LightEnergy = energy, OmniRange = range, ShadowEnabled = false, Position = at,
	};

	/// <summary>Uma leva de partículas que sai de uma vez e se apaga sozinha.</summary>
	private static T Once<T>(T particles, float explosiveness = 0.95f) where T : CpuParticles3D
	{
		particles.OneShot = true;
		particles.Explosiveness = explosiveness;
		particles.Emitting = true;
		return particles;
	}

	/// <summary>O chão logo abaixo de um ponto (até <paramref name="depth"/> m), se for chão mesmo.</summary>
	private static Vector3? Ground(Node3D near, Vector3 at, float depth) => IceFx.Ground(near, at, depth);

	// ------------------------------------------------------------ a bola

	/// <summary>
	/// A bola de fogo é a de gelo com chamas no lugar do gelo (Jhon, 11/12: "o tiro da bola de fogo deve ser
	/// o mesmo da winter, sem o círculo no chão, é praticamente os mesmos efeitos, porém de chamas"): as
	/// mesmas peças, tamanhos e tempos do <see cref="IceFx"/> — o miolo, o halo, o cone do rastro, os dois
	/// anéis girando na bola armada, o clarão —, com fogo no lugar do cristal. O fogo dela é o simulado
	/// (12/12; antes era uma casca de ruído fervendo em volta do miolo, uma das "formas mexendo"): o miolo
	/// claro, labaredas que sobem dele — de pé no cima do mundo: aparecem de qualquer lado, também para
	/// quem a lançou e a vê por trás — e, voando, labaredas compridas e estreitas deitadas para trás
	/// (<paramref name="tail"/>, a direção de onde ela veio): o jato que a empurra, que de lado faz dela um
	/// cometa. O que ela larga pelo caminho é o <see cref="FireTrail"/>.
	/// </summary>
	private static void BallBody(Node3D ball, bool foe, Vector3 tail = default)
	{
		Shape(new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 20, Rings = 10 },
			Material("fogo_bola", foe, ("forca", 2.2f), ("ferve", 0.05f)), ball);
		Shape(new SphereMesh { Radius = 0.36f, Height = 0.72f, RadialSegments = 16, Rings = 8 },
			Light("gelo_brilho", foe, ("modo", 3), ("potencia", 2f), ("forca", 0.45f)), ball);
		ball.AddChild(Lamp(foe, 2.5f, 5f));

		// (as labaredas se cruzam e encostam no miolo: macias contra ele, e cada uma tapa pouco)
		ShaderMaterial fire = Tongue(foe, 0.7f, 2.6f);
		fire.SetShaderParameter("macio", 0.1f);
		foreach ((Vector3 foot, float height, float phase) in BallFlames)
			Flame(ball, fire, foot, Vector3.Up, height, phase);
		if (tail.LengthSquared() < 1e-4f) return;
		Vector3 back = tail.Normalized();
		foreach ((float ahead, float length, float phase) in TailFlames)
			Flame(ball, fire, -back * ahead, back, length, phase, TailWidth);
	}

	/// <summary>As labaredas que sobem da bola: o pé (m, do centro dela), a altura do cartão e a fase.</summary>
	private static readonly (Vector3 Foot, float Height, float Phase)[] BallFlames =
	{
		(new Vector3(0f, -0.2f, 0f), 0.78f, 0.13f), (new Vector3(0.06f, -0.16f, 0.05f), 0.6f, 0.52f), (new Vector3(-0.05f, -0.15f, -0.06f), 0.5f, 0.81f),
	};

	/// <summary>As labaredas do jato da bola que voa: quanto à frente do centro o pé fica (m), o
	/// comprimento do cartão e a fase. E a largura delas, em vezes o comprimento: estreitas, o fogo esticado
	/// pela velocidade (com 0,5, a chama inteira da folha, eram fogueiras deitadas).</summary>
	private static readonly (float Ahead, float Length, float Phase)[] TailFlames =
	{
		(0.3f, 3.4f, 0.07f), (0.24f, 2.5f, 0.38f), (0.18f, 1.7f, 0.66f), (0.14f, 1.1f, 0.9f),
	};
	private const float TailWidth = 0.22f;

	/// <summary>
	/// A bola de fogo se formando entre as mãos (o lobo arma o hadouken, como o de gelo): o miolo e o halo
	/// da bola que voa, os dois anéis de luz girando em volta, brasas sendo puxadas para dentro, a luz e o
	/// clarão — de longe se vê o lobo armando. Quem a segura a põe no lugar e a anima
	/// (<see cref="AnimateOrb"/>).
	/// </summary>
	public static Node3D Orb(Node parent, bool foe = false)
	{
		if (!Usable(parent)) return null;
		var orb = new Node3D { Name = "FogoNasMaos", Visible = false };
		parent.AddChild(orb);
		BallBody(orb, foe);

		// (o clarão soma luz: num chão claro, com a força do de gelo, virava um disco branco)
		MeshInstance3D flare = Shape(new QuadMesh { Size = Vector2.One }, Light("gelo_clarao", foe, ("forca", 0.5f), ("raios", 0.7f)), orb);
		flare.Name = "Clarao";
		flare.Scale = Vector3.One * 2.4f;
		for (int k = 0; k < 2; k++)
		{
			MeshInstance3D ring = Shape(new TorusMesh { InnerRadius = 0.40f + 0.09f * k, OuterRadius = 0.425f + 0.09f * k, Rings = 48, RingSegments = 6 },
				Light("gelo_brilho", foe, ("modo", 3), ("potencia", 0.3f), ("forca", 2.2f)), orb);
			ring.Name = $"Anel{k}";
			ring.Rotation = new Vector3(0.9f + 1.1f * k, 0.4f * k, 0.5f - 1.3f * k);
		}

		// Brasas nascem em volta e são puxadas para a bola (os flocos da de gelo).
		CpuParticles3D pull = Embers(34, 0.4f, 0.06f, foe);
		pull.Spread = 180f;
		pull.InitialVelocityMin = 0f;
		pull.InitialVelocityMax = 0.2f;
		pull.Gravity = Vector3.Zero;
		pull.TangentialAccelMin = pull.TangentialAccelMax = 0f;
		pull.Emitting = true;
		IceFx.PullIn(pull, orb);
		return orb;
	}

	/// <summary>A bola armada, a cada quadro: o tamanho (0 a 1), os anéis girando e a luz pulsando — a
	/// mesma conta da bola de gelo.</summary>
	public static void AnimateOrb(Node3D orb, float size, float seconds) => IceFx.AnimateOrb(orb, size, seconds);

	/// <summary>A bola de fogo, de <paramref name="from"/> a <paramref name="to"/> em
	/// <paramref name="seconds"/>, com o cone de luz atrás e as labaredas e brasas que ela larga pelo caminho
	/// (a neve da de gelo). Estoura no fim do caminho — ou antes (<see cref="EndBall"/>).</summary>
	public static Node3D Ball(Node world, Vector3 from, Vector3 to, float seconds, bool foe = false)
	{
		if (!Usable(world)) return null;
		var ball = new Node3D { Name = "BolaDeFogo" };
		ball.SetMeta("inimigo", foe);
		world.AddChild(ball);
		ball.GlobalPosition = from;
		Vector3 way = to - from;
		BallBody(ball, foe, -way);

		IceFx.Tail(ball, way, Light("gelo_brilho", foe, ("modo", 2), ("altura", IceFx.TailLength), ("potencia", 1.6f), ("forca", 1.6f)));
		// O que ela larga pelo caminho fica no mundo: o rastro de fogo deitado no caminho, que escorre para
		// trás e apaga (FireTrail), e brasas. E no disparo o fogo sai num sopro para onde a bola vai.
		FireTrail.On(ball, way, foe);
		Launch(world, from, way, foe);
		CpuParticles3D sparks = Embers(36, 0.6f, 0.05f, foe);
		sparks.Spread = 180f;
		sparks.InitialVelocityMin = 0.3f;
		sparks.InitialVelocityMax = 1.2f;
		sparks.Emitting = true;
		ball.AddChild(sparks);
		Play("fogo_disparo", from, ShotSound);

		// No fim do caminho: se ele acaba em algo, estoura; se é o fim do alcance no ar, a bola se apaga.
		bool hits = IceRules.BallHits(way.Length());
		IceFx.Fly(ball, to, seconds, () =>
		{
			if (hits) EndBall(ball, to);
			else Fizzle(ball);
		});
		return ball;
	}

	/// <summary>
	/// O sopro do disparo: onde a bola sai, o fogo abre num leque curto para a frente — três línguas para
	/// onde ela vai, que apagam num instante — e brasas saltam junto. É o empurrão: a bola some em menos de
	/// meio segundo, e sem ele o tiro não tinha saída, só chegada.
	/// </summary>
	private static void Launch(Node world, Vector3 from, Vector3 way, bool foe)
	{
		if (way.LengthSquared() < 1e-4f) return;
		Vector3 ahead = way.Normalized();
		Vector3 side = ahead.Cross(Mathf.Abs(ahead.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
		Vector3 up = side.Cross(ahead);
		ShaderMaterial fire = Tongue(foe, 0.75f, 2.8f);
		fire.SetShaderParameter("macio", 0.2f);
		foreach ((float aside, float above, float length, float phase) in LaunchFlames)
			Streak(world, fire, from - ahead * 0.15f, (ahead + side * aside + up * above).Normalized(), length, 0.3f, phase, LaunchSeconds, ahead * 0.5f + Vector3.Up * 0.2f);

		var root = new Node3D { Name = "SoproDoDisparo" };
		world.AddChild(root);
		root.GlobalPosition = from;
		CpuParticles3D sparks = Once(Embers(22, 0.45f, 0.05f, foe, 5f, 4f), 1f);
		sparks.Direction = ahead;
		sparks.Spread = 28f;
		sparks.InitialVelocityMin = 4f;
		sparks.InitialVelocityMax = 11f;
		sparks.Gravity = new Vector3(0f, -3f, 0f);
		root.AddChild(sparks);
		sparks.Finished += root.QueueFree;
	}

	/// <summary>As línguas do sopro do disparo: o quanto abrem para o lado e para cima (a tangente), o
	/// comprimento do cartão (m) e a fase. E quanto o sopro dura (s).</summary>
	private static readonly (float Aside, float Above, float Length, float Phase)[] LaunchFlames =
	{
		(0f, 0.04f, 2.4f, 0.21f), (0.16f, 0.1f, 1.7f, 0.57f), (-0.15f, -0.02f, 1.5f, 0.83f),
	};
	private const float LaunchSeconds = 0.3f;

	/// <summary>A bola estoura em <paramref name="at"/> e some (uma vez só). Sem marca no chão: como na de
	/// gelo, o círculo é do uivo e da ultimate.</summary>
	public static void EndBall(Node3D ball, Vector3 at)
	{
		if (ball == null || !GodotObject.IsInstanceValid(ball) || ball.IsQueuedForDeletion()) return;
		bool foe = ball.HasMeta("inimigo") && ball.GetMeta("inimigo").AsBool();
		IceFx.StopFlight(ball);
		Burst(ball.GetParent(), at, IceRules.BallRadius, foe);
		ball.QueueFree();
	}

	/// <summary>A bola chegou ao fim do alcance sem bater: se apaga num sopro de brasas (o sopro de neve da
	/// de gelo).</summary>
	private static void Fizzle(Node3D ball)
	{
		if (ball == null || !GodotObject.IsInstanceValid(ball) || ball.IsQueuedForDeletion()) return;
		bool foe = ball.HasMeta("inimigo") && ball.GetMeta("inimigo").AsBool();
		if (Usable(ball.GetParent()))
		{
			CpuParticles3D puff = Once(Embers(18, 0.7f, 0.06f, foe), 0.9f);
			puff.Spread = 180f;
			puff.InitialVelocityMin = 0.5f;
			puff.InitialVelocityMax = 2f;
			ball.GetParent().AddChild(puff);
			puff.GlobalPosition = ball.GlobalPosition;
			puff.Finished += puff.QueueFree;
		}
		ball.QueueFree();
	}

	/// <summary>O material de uma labareda (<c>fogo_labareda</c>, o fogo simulado num cartão): as dos braços
	/// do lobo (<see cref="FireArms"/>), as da bola e as do círculo da ultimate. <paramref name="cover"/> é o
	/// quanto ela esconde o que está atrás.</summary>
	public static ShaderMaterial Tongue(bool foe, float cover = 0.9f, float force = 2.2f) =>
		Sheet(Material("fogo_labareda", foe, ("cobre", cover), ("forca", force)), "chama");

	/// <summary>
	/// Uma bola de fogo que abre, rola e vira fumaça (<c>fogo_estouro</c>: a folha do estouro simulado,
	/// tocada uma vez em <paramref name="seconds"/> s num cartão de frente para a câmera), de
	/// <paramref name="size"/> m de lado: o fogo ocupa pouco mais da metade dele. O tempo dela anda no
	/// <paramref name="tween"/> de quem estoura, a partir de <paramref name="after"/> s.
	/// </summary>
	private static void Blast(Node3D root, Tween tween, bool foe, Vector3 at, float size, float seconds, float after = 0f, float turn = 0f, bool mirror = false, float force = 3.2f)
	{
		ShaderMaterial fire = Sheet(Material("fogo_estouro", foe, ("tempo", 0f), ("forca", force), ("gira", turn), ("espelha", mirror ? 1f : 0f)), "estouro");
		MeshInstance3D puff = Shape(new QuadMesh { Size = Vector2.One }, fire, root, at);
		puff.Scale = Vector3.One * size;
		puff.ExtraCullMargin = size;
		tween.Parallel().TweenProperty(fire, "shader_parameter/tempo", 1f, seconds).SetDelay(after);
	}

	/// <summary>
	/// O estouro da bola: uma explosão simples (Jhon, 12/12: "esse efeito da bola de fogo, que é ao centro e
	/// depois queima os inimigos, pode ser um efeito explosão mais simplificado") — um clarão curto, a bola
	/// de fogo que abre até perto do raio, rola para cima e vira fumaça (o estouro simulado; antes era uma
	/// esfera de ruído inchando), e brasas saltando em riscos. Saíram a casca de luz, a coroa de línguas e o
	/// anel correndo, que vinham do estouro de gelo: quem foi pego já aparece em chamas
	/// (<see cref="Burning"/>), e é isso que diz quem a bola pegou. Sem marca no chão.
	/// </summary>
	public static void Burst(Node world, Vector3 at, float radius, bool foe = false, bool sound = true)
	{
		if (!Usable(world)) return;
		var root = new Node3D { Name = "EstouroDeFogo" };
		world.AddChild(root);
		root.GlobalPosition = at;
		if (sound) Play("fogo_estouro", at, BurstSound, 3f);

		// O tamanho de um estouro, não o da área toda.
		float core = Mathf.Min(radius, 2.2f);
		var light = Lamp(foe, 6f, radius * 3f, Vector3.Up * 0.4f);
		root.AddChild(light);

		ShaderMaterial flash = Light("gelo_clarao", foe, ("forca", 1.6f), ("raios", 0.6f));
		MeshInstance3D flare = Shape(new QuadMesh { Size = Vector2.One }, flash, root);
		flare.Scale = Vector3.One * core * 1.1f;

		CpuParticles3D sparks = Once(Embers(34, 0.8f, 0.07f, foe, 5f, 5f), 1f);
		sparks.Spread = 180f;
		sparks.InitialVelocityMin = 3f;
		sparks.InitialVelocityMax = 8f;
		sparks.Gravity = new Vector3(0f, -9.8f, 0f);
		root.AddChild(sparks);

		Tween tween = root.CreateTween();
		tween.TweenProperty(flare, "scale", Vector3.One * core * 2.2f, 0.2f).SetEase(Tween.EaseType.Out);
		tween.Parallel().TweenProperty(flash, "shader_parameter/forca", 0f, 0.26f);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.5f);
		// A bola de fogo e, um instante depois e de outro lado, uma segunda menor: dois estouros seguidos
		// não saem com o mesmo desenho (o giro vem do lugar).
		float turn = Mathf.PosMod(at.X * 1.7f + at.Z * 2.3f, 1f);
		Blast(root, tween, foe, Vector3.Up * core * BlastLift, core * BlastSize, BlastSeconds, 0f, (turn - 0.5f) * 0.7f, turn > 0.5f);
		Blast(root, tween, foe, new Vector3(0.3f - turn, BlastLift * 0.6f, turn * 0.4f) * core, core * BlastSize * 0.7f, BlastSeconds * 0.85f, 0.05f, 2.4f + turn, turn <= 0.5f);
		tween.TweenInterval(0.1f);
		tween.TweenCallback(Callable.From(root.QueueFree));
	}

	/// <summary>O cartão do estouro em vezes o tamanho dele (o fogo ocupa pouco mais da metade do quadro),
	/// quanto o centro do cartão fica acima do ponto do estouro (o fogo nasce abaixo do meio do quadro e
	/// sobe) e quanto a folha leva para tocar (s): o fogo é a primeira metade (fogo_estouro: parte_fogo), o
	/// resto é a fumaça.</summary>
	private const float BlastSize = 3.2f, BlastLift = 0.35f, BlastSeconds = 1.4f;

	// ------------------------------------------------------------ quem queima

	/// <summary>O nó das chamas num corpo (um por corpo: pegar fogo de novo só estica o tempo).</summary>
	private const string BurningName = "EmChamas";

	/// <summary>
	/// O corpo pega fogo por <paramref name="seconds"/> s: chamas lambendo o corpo inteiro e subindo (ficam no
	/// mundo: quem corre deixa um rastro de fogo), fumaça, brasas e a luz dele. Em quem joga nesta máquina,
	/// a tela também esquenta nas bordas (<c>fogo_tela</c>). Pegar fogo de novo só estica o tempo.
	/// </summary>
	public static void Burning(Node3D body, float seconds, bool foe = false)
	{
		if (body == null || !GodotObject.IsInstanceValid(body) || !Usable(body)) return;
		if (body.GetNodeOrNull<FireBurning>(BurningName) is FireBurning lit)
		{
			lit.Extend(seconds);
			return;
		}
		var burning = new FireBurning { Name = BurningName };
		body.AddChild(burning);
		burning.Build(body, seconds, foe);
		Play("fogo_pego", body.GlobalPosition, 30f);
	}

	// ------------------------------------------------------------ o chão de fogo

	/// <summary>
	/// O chão de fogo (a ultimate do lobo de fogo): no aviso, o anel da borda acende e uma luz fecha de fora
	/// para dentro, e a base das labaredas já arde fraca; no golpe, o chão vira brasa — rachaduras de lava
	/// entre placas queimadas —, as labaredas sobem na borda até 3,4 m, chamas e brasas saem do chão e a
	/// fumaça sobe, até apagar. Devolve o nó, para quem lançou poder cortar (<see cref="CancelArea"/>).
	/// </summary>
	public static Node3D Area(Node world, Vector3 center, float windup = IceRules.AreaWindup, float hold = IceRules.AreaSeconds, bool foe = false)
	{
		if (!Usable(world)) return null;
		float radius = IceRules.AreaRadius;
		var root = new Node3D { Name = "ChaoDeFogo" };
		world.AddChild(root);
		root.GlobalPosition = center;

		ShaderMaterial floor = Material("fogo_chao", foe, ("aviso", 0f), ("aceso", 0f), ("some", 0f), ("raio", radius));
		Shape(new PlaneMesh { Size = Vector2.One * radius * 2f }, floor, root, Vector3.Up * 0.05f);

		// As labaredas da borda (o fogo simulado; antes era a face de um cilindro com chamas de ruído): uma
		// roda de chamas de pé, e uma segunda um palmo para dentro, mais baixa — o fogo tem corpo, não é uma
		// folha. Cada uma tapa pouco: a borda não pode virar um muro que esconde quem está do outro lado.
		float height = IceRules.AreaWallHeight;
		ShaderMaterial wall = Tongue(foe, 0.55f, 2.0f), inner = Tongue(foe, 0.5f, 2.4f);
		foreach (ShaderMaterial ring in new[] { wall, inner })
		{
			ring.SetShaderParameter("apaga", 1f);
			ring.SetShaderParameter("macio", 0.3f);
		}
		FlameRing(root, wall, radius, height * WallCard, 46, 0.25f);
		FlameRing(root, inner, radius - 0.4f, height * WallCard * 0.72f, 34, 0.3f);

		var light = Lamp(foe, 0.8f, radius * 1.8f, Vector3.Up * 1.4f);
		root.AddChild(light);
		Play("fogo_area_aviso", center, AreaSound);

		Tween tween = root.CreateTween();
		// No aviso a borda já arde baixa (só o miolo das chamas, perto do chão); no golpe, sobe inteira.
		tween.TweenProperty(floor, "shader_parameter/aviso", 1f, windup);
		tween.Parallel().TweenProperty(wall, "shader_parameter/apaga", WallWarning, windup);
		tween.Parallel().TweenProperty(light, "light_energy", 2.5f, windup);
		tween.TweenCallback(Callable.From(() => Ignite(root, radius, hold, foe)));
		tween.TweenProperty(floor, "shader_parameter/aceso", 1f, 0.12f);
		tween.Parallel().TweenProperty(wall, "shader_parameter/apaga", 0f, 0.22f).SetEase(Tween.EaseType.Out);
		tween.Parallel().TweenProperty(inner, "shader_parameter/apaga", 0f, 0.3f).SetEase(Tween.EaseType.Out);
		tween.Parallel().TweenProperty(light, "light_energy", 7f, 0.12f);
		tween.TweenProperty(light, "light_energy", 3.6f, 0.5f);
		tween.TweenInterval(Mathf.Max(hold - 1.1f, 0.05f));
		tween.TweenProperty(floor, "shader_parameter/some", 1f, 0.6f);
		tween.Parallel().TweenProperty(wall, "shader_parameter/apaga", 1f, 0.5f);
		tween.Parallel().TweenProperty(inner, "shader_parameter/apaga", 1f, 0.45f);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.6f);
		tween.TweenInterval(1.6f);
		tween.TweenCallback(Callable.From(root.QueueFree));
		root.SetMeta("aviso", tween);
		return root;
	}

	/// <summary>A altura do cartão das labaredas da borda, em vezes a da parede de fogo (a chama ocupa uns
	/// dois terços do cartão, e as mais altas da folha passam disso), e o quanto a borda fica apagada no
	/// aviso (1 apagada de vez).</summary>
	private const float WallCard = 1.25f, WallWarning = 0.62f;

	/// <summary>Uma roda de labaredas de pé no chão (<c>fogo_labareda</c> num MultiMesh: cada cartão toca a
	/// folha no seu passo), <paramref name="count"/> delas em volta, com a altura variando
	/// <paramref name="vary"/> para mais e para menos.</summary>
	private static void FlameRing(Node3D root, ShaderMaterial material, float radius, float height, int count, float vary)
	{
		var flames = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Card(), InstanceCount = count };
		for (int k = 0; k < count; k++)
		{
			float turn = Mathf.Tau * (k + 0.37f * Mathf.Sin(k * 2.4f)) / count;
			float tall = height * (1f + vary * Mathf.Sin(k * 1.9f + radius));
			flames.SetInstanceTransform(k, new Transform3D(new Basis(Vector3.Right * (tall * FlameWidth), Vector3.Up * tall, Vector3.Back),
				new Vector3(Mathf.Cos(turn) * radius, 0f, Mathf.Sin(turn) * radius)));
		}
		root.AddChild(new MultiMeshInstance3D
		{
			Multimesh = flames, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			// (o cartão se monta no shader: a caixa da malha não diz onde ele está)
			ExtraCullMargin = height + 1f,
		});
	}

	/// <summary>O golpe acendeu o chão: as chamas lá dentro e as soltas da borda, as brasas, a fumaça e a
	/// luz que tremula até apagar.</summary>
	private static void Ignite(Node3D root, float radius, float hold, bool foe)
	{
		if (root == null || !GodotObject.IsInstanceValid(root)) return;
		Play("fogo_area_acende", root.GlobalPosition, AreaSound, 2f);

		var lit = new Node3D { Name = "Aceso" };
		root.AddChild(lit);
		// As chamas que se soltam da borda e sobem (as de pé são a roda da Area), e as do chão de dentro,
		// menores e espalhadas.
		CpuParticles3D rim = Flames(46, 0.9f, 1.4f, 2.6f, foe, 1.8f);
		rim.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		rim.EmissionRingAxis = Vector3.Up;
		rim.EmissionRingRadius = radius;
		rim.EmissionRingInnerRadius = radius - 0.6f;
		rim.EmissionRingHeight = 0.2f;
		rim.InitialVelocityMin = 1.2f;
		rim.InitialVelocityMax = 3f;
		rim.Gravity = new Vector3(0f, 3.5f, 0f);
		// Muitas línguas uma sobre a outra: cada uma cobre pouco, ou a borda vira um muro que esconde quem
		// está do outro lado.
		((ShaderMaterial)rim.MaterialOverride).SetShaderParameter("cobre", 0.3f);
		rim.Emitting = true;
		lit.AddChild(rim);

		CpuParticles3D patches = Flames(40, 0.9f, 0.7f, 1.5f, foe, 1.7f);
		patches.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		patches.EmissionRingAxis = Vector3.Up;
		patches.EmissionRingRadius = radius - 0.6f;
		patches.EmissionRingInnerRadius = 0.3f;
		patches.EmissionRingHeight = 0.1f;
		patches.Emitting = true;
		lit.AddChild(patches);

		CpuParticles3D sparks = Embers(90, 2f, 0.08f, foe, 4.5f);
		sparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		sparks.EmissionRingAxis = Vector3.Up;
		sparks.EmissionRingRadius = radius;
		sparks.EmissionRingInnerRadius = 0.2f;
		sparks.EmissionRingHeight = 0.3f;
		sparks.InitialVelocityMin = 1.5f;
		sparks.InitialVelocityMax = 4f;
		sparks.Emitting = true;
		lit.AddChild(sparks);

		CpuParticles3D smoke = Smoke(40, 3f, 1.2f, 2.6f, 0.45f);
		smoke.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
		smoke.EmissionRingAxis = Vector3.Up;
		smoke.EmissionRingRadius = radius;
		smoke.EmissionRingInnerRadius = radius - 1.2f;
		smoke.EmissionRingHeight = 0.2f;
		smoke.Position = Vector3.Up * 2.6f;
		smoke.Emitting = true;
		lit.AddChild(smoke);

		// Uma luz por lado, baixa: o fogo da borda acende as paredes em volta.
		for (int k = 0; k < 4; k++)
		{
			float turn = Mathf.Tau * k / 4f;
			lit.AddChild(Lamp(foe, 2.2f, radius * 1.1f, new Vector3(Mathf.Cos(turn) * radius * 0.8f, 1.2f, Mathf.Sin(turn) * radius * 0.8f)));
		}
		var flicker = new FireFlicker { Name = "Tremula" };
		lit.AddChild(flicker);

		Tween stop = lit.CreateTween();
		stop.TweenInterval(Mathf.Max(hold - 0.7f, 0.1f));
		stop.TweenCallback(Callable.From(() =>
		{
			foreach (Node child in lit.GetChildren())
			{
				if (child is CpuParticles3D p) p.Emitting = false;
				else if (child is OmniLight3D l) l.CreateTween().TweenProperty(l, "light_energy", 0f, 0.6f);
			}
		}));
	}

	/// <summary>O aviso foi cortado (quem lançou morreu, deixou de ser lobo): o chão apaga sem acender.</summary>
	public static void CancelArea(Node3D area) => IceFx.CancelArea(area);

	// ------------------------------------------------------------ o uivo

	/// <summary>
	/// O fogo do uivo: o do gelo com brasas no lugar da neve — centelhas subindo em volta do lobo num
	/// redemoinho, as maiores e as finas, umas poucas labaredas curtas entre elas e a luz quente dele. Nada
	/// que tape o corpo: a primeira versão era um muro de labaredas de 1 a 2 m que escondia o lobo e quem
	/// estava ao lado (11/12, nas fotos com o lobo de gelo ao lado). Quem ruge liga e desliga
	/// (<see cref="SetHowl"/>).
	/// </summary>
	public static Node3D Howl(Node3D body, float feet, bool foe = false)
	{
		if (Headless || body == null) return null;
		var root = new Node3D { Name = "UivoDeFogo" };
		body.AddChild(root);
		root.Position = new Vector3(0f, feet + 0.1f, 0f);
		// As brasas (os flocos e a neve fina do gelo, nos mesmos números) e, por último, as labaredas.
		var swirl = new[] { Embers(80, 1.5f, 0.11f, foe, 3.2f), Embers(130, 1.2f, 0.045f, foe, 3.2f), Flames(16, 0.8f, 0.3f, 0.5f, foe, 2.2f) };
		foreach (CpuParticles3D rising in swirl)
		{
			rising.Emitting = false;
			rising.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
			rising.EmissionRingAxis = Vector3.Up;
			rising.EmissionRingRadius = 1.25f;
			rising.EmissionRingInnerRadius = 0.45f;
			rising.EmissionRingHeight = 0.3f;
			rising.Direction = Vector3.Up;
			rising.Spread = 22f;
			rising.InitialVelocityMin = 0.9f;
			rising.InitialVelocityMax = 2.3f;
			rising.Gravity = new Vector3(0f, 0.35f, 0f);
			rising.DampingMin = rising.DampingMax = 0f;
			// O redemoinho: puxadas para o lado e um pouco para dentro.
			rising.TangentialAccelMin = 1.6f;
			rising.TangentialAccelMax = 3.4f;
			rising.RadialAccelMin = -1.2f;
			rising.RadialAccelMax = -0.3f;
			root.AddChild(rising);
		}
		root.AddChild(Lamp(foe, 0f, 6f, Vector3.Up * 1.1f));
		return root;
	}

	/// <summary>O fogo do uivo: aceso ou não, e a força da luz (0 a 1).</summary>
	public static void SetHowl(Node3D howl, bool on, float level)
	{
		if (howl == null || !GodotObject.IsInstanceValid(howl)) return;
		foreach (Node child in howl.GetChildren())
		{
			if (child is CpuParticles3D p) p.Emitting = on;
			else if (child is OmniLight3D light) light.LightEnergy = 1.5f * level * (0.88f + 0.12f * Mathf.Sin(Time.GetTicksMsec() * 0.021f));
		}
	}

	/// <summary>O uivo chegou ao fim (a bola acendeu nas mãos): as brasas saltam para fora, rente ao chão e
	/// para cima, com um clarão — o sopro de neve do uivo de gelo.</summary>
	public static void HowlBurst(Node world, Vector3 at, float reach = 1f, bool foe = false)
	{
		if (!Usable(world)) return;
		var root = new Node3D { Name = "FogoDoUivo" };
		world.AddChild(root);
		root.GlobalPosition = at;

		var wave = new (CpuParticles3D Particles, float Fast)[]
		{
			(Embers(70, 1.1f, 0.09f, foe, 4f, 4f), 7f), (Embers(110, 1.1f, 0.04f, foe, 4f, 4f), 9f), (Flames(20, 0.6f, 0.4f, 0.7f, foe, 2.4f), 6f),
		};
		foreach ((CpuParticles3D out_, float fast) in wave)
		{
			Once(out_);
			out_.Direction = Vector3.Right;
			out_.Spread = 180f;
			out_.Flatness = 0.7f;
			out_.InitialVelocityMin = fast * 0.4f * reach;
			out_.InitialVelocityMax = fast * reach;
			out_.DampingMin = out_.DampingMax = 6f;
			out_.Gravity = new Vector3(0f, 1.5f, 0f);
			out_.TangentialAccelMin = out_.TangentialAccelMax = 0f;
			out_.Position = Vector3.Up * 0.5f;
			root.AddChild(out_);
		}
		var light = Lamp(foe, 5f, 7f * reach, Vector3.Up * 0.8f);
		root.AddChild(light);
		Tween tween = root.CreateTween();
		tween.TweenProperty(light, "light_energy", 0f, 0.45f);
		tween.TweenInterval(1.0f);
		tween.TweenCallback(Callable.From(root.QueueFree));
	}

	/// <summary>O chão que esquenta em volta do lobo enquanto ele ruge (o disco do uivo, o mesmo do gelo:
	/// <see cref="HowlFrostDisc"/> o faz crescer com o uivo e o encerra).</summary>
	public static HowlFrostDisc HowlGround(Node world, Vector3 ground, bool foe = false)
	{
		if (!Usable(world)) return null;
		const float radius = 1.9f;
		var root = new HowlFrostDisc { Name = "BrasaDoUivo" };
		world.AddChild(root);
		root.GlobalPosition = ground;
		ShaderMaterial floor = Material("fogo_chao", foe, ("aviso", 1f), ("aceso", 0f), ("some", 0f), ("raio", radius));
		MeshInstance3D plane = Shape(new PlaneMesh { Size = Vector2.One * radius * 2f }, floor, root, Vector3.Up * 0.05f);
		root.Setup(floor, plane);
		return root;
	}

	// ------------------------------------------------------------ o golpe da ultimate

	/// <summary>As garras cravaram no chão (o chão acendeu): a terra estoura em fogo à frente das mãos, uma
	/// onda de chamas corre rente ao chão até a borda e a luz estoura. O chão e as labaredas são da
	/// <see cref="Area"/>.</summary>
	public static void Slam(Node world, Vector3 hands, Vector3 forward, Vector3 ground, float hold = IceRules.AreaSeconds, bool foe = false)
	{
		if (!Usable(world)) return;
		var root = new Node3D { Name = "GolpeDeFogo" };
		world.AddChild(root);
		root.GlobalPosition = ground;
		Play("fogo_golpe", ground, AreaSound, 2f);

		Vector3 origin = (hands - ground) with { Y = 0f };
		ShaderMaterial glow = Light("gelo_brilho", foe, ("modo", 3), ("potencia", 0.3f), ("forca", 3.4f));
		MeshInstance3D ring = Shape(new TorusMesh { InnerRadius = 0.92f, OuterRadius = 1f, Rings = 64, RingSegments = 6 }, glow, root, Vector3.Up * 0.12f);
		ring.Scale = new Vector3(0.6f, 0.25f, 0.6f);

		// A erupção: uma coluna de fogo que sobe das mãos e se abre.
		CpuParticles3D column = Once(Flames(34, 0.8f, 1.1f, 2.2f, foe, 2.6f), 0.9f);
		column.Position = origin + Vector3.Up * 0.2f;
		column.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
		column.EmissionSphereRadius = 0.5f;
		column.Spread = 35f;
		column.InitialVelocityMin = 4f;
		column.InitialVelocityMax = 9f;
		column.DampingMin = column.DampingMax = 4f;
		root.AddChild(column);
		CpuParticles3D sparks = Once(Embers(90, 1.6f, 0.07f, foe, 5f, 5f));
		sparks.Position = origin + Vector3.Up * 0.3f;
		sparks.Spread = 70f;
		sparks.InitialVelocityMin = 5f;
		sparks.InitialVelocityMax = 12f;
		sparks.Gravity = new Vector3(0f, -7f, 0f);
		root.AddChild(sparks);

		var light = Lamp(foe, 11f, IceRules.AreaRadius * 1.7f, origin + Vector3.Up * 0.9f);
		root.AddChild(light);
		HowlBurst(world, ground + origin, 1.5f, foe);

		Tween tween = root.CreateTween();
		tween.TweenProperty(ring, "scale", new Vector3(IceRules.AreaRadius, 0.25f, IceRules.AreaRadius), 0.3f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
		tween.Parallel().TweenProperty(glow, "shader_parameter/forca", 0f, 0.45f).SetEase(Tween.EaseType.In);
		tween.Parallel().TweenProperty(light, "light_energy", 0f, 0.7f);
		// (e a bola de fogo que abre onde as garras cravaram)
		Blast(root, tween, foe, origin + Vector3.Up * 0.9f, 5f, BlastSeconds);
		tween.TweenInterval(Mathf.Max(hold * 0.5f, 1.2f));
		tween.TweenCallback(Callable.From(root.QueueFree));
	}
}

/// <summary>As chamas num corpo que pegou fogo (<see cref="FireFx.Burning"/>): ficam no corpo e
/// acompanham, e a tela de quem joga nesta máquina esquenta junto. Apagam sozinhas no fim do tempo.</summary>
public partial class FireBurning : Node3D
{
	private double _left;
	private bool _out;
	private CanvasLayer _screen;
	private ShaderMaterial _heat;
	private OmniLight3D _light;

	public void Build(Node3D body, float seconds, bool foe)
	{
		_left = seconds;
		Position = Vector3.Zero;

		// O corpo em pé, do meio dele: uma caixa de 0,5 × 1,6 m (as chamas sobem dela e ficam no mundo).
		// (cada partícula é uma chama inteira: poucas, ou o corpo some numa massa clara)
		CpuParticles3D flames = FireFx.Flames(20, 0.7f, 0.6f, 1.05f, foe, 2.2f);
		flames.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
		flames.EmissionBoxExtents = new Vector3(0.22f, 0.75f, 0.22f);
		flames.Emitting = true;
		AddChild(flames);
		CpuParticles3D sparks = FireFx.Embers(24, 1.1f, 0.06f, foe);
		sparks.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
		sparks.EmissionBoxExtents = new Vector3(0.25f, 0.8f, 0.25f);
		sparks.Emitting = true;
		AddChild(sparks);
		CpuParticles3D smoke = FireFx.Smoke(14, 1.6f, 0.4f, 0.9f, 0.4f);
		smoke.Position = Vector3.Up * 0.8f;
		smoke.Emitting = true;
		AddChild(smoke);
		_light = new OmniLight3D { LightColor = FireFx.Glow(foe), LightEnergy = 2.2f, OmniRange = 4f, ShadowEnabled = false, Position = Vector3.Up * 0.2f };
		AddChild(_light);

		// Na tela de quem queima.
		if (body == Groups.LocalPlayer(body.GetTree()))
		{
			_heat = new ShaderMaterial { Shader = GD.Load<Shader>($"{FireFx.Folder}fogo_tela.gdshader") };
			_heat.SetShaderParameter("forca", 0f);
			_heat.SetShaderParameter("inimigo", foe ? 1f : 0f);
			_screen = new CanvasLayer { Layer = 2, Name = "FogoNaTela" };
			var rect = new ColorRect { Material = _heat, MouseFilter = Control.MouseFilterEnum.Ignore };
			rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			_screen.AddChild(rect);
			AddChild(_screen);
		}
	}

	/// <summary>Pegou fogo de novo: queima até o mais longo dos dois tempos.</summary>
	public void Extend(float seconds)
	{
		if (_out) return;
		_left = Mathf.Max(_left, seconds);
	}

	public override void _Process(double delta)
	{
		_left -= delta;
		float flicker = 0.85f + 0.15f * Mathf.Sin(Time.GetTicksMsec() * 0.023f) + 0.08f * Mathf.Sin(Time.GetTicksMsec() * 0.061f);
		bool dead = GetParent()?.GetNodeOrNull<Health>("Health") is { IsDead: true };
		if (!_out && (_left <= 0 || dead))
		{
			_out = true;
			foreach (Node child in GetChildren())
				if (child is CpuParticles3D p) p.Emitting = false;
			_left = 1.6;
		}
		float on = _out ? Mathf.Clamp((float)_left / 1.6f, 0f, 1f) : 1f;
		if (_light != null) _light.LightEnergy = 2.2f * flicker * on;
		_heat?.SetShaderParameter("forca", on * (_out ? 1f : Mathf.Min(1f, 0.6f + 0.4f * flicker)));
		if (_out && _left <= 0) QueueFree();
	}
}

/// <summary>As luzes de um fogo aceso tremulando (cada uma no seu ritmo), filhas do mesmo nó.</summary>
public partial class FireFlicker : Node
{
	private readonly System.Collections.Generic.Dictionary<ulong, float> _base = new();

	public override void _Process(double delta)
	{
		float t = Time.GetTicksMsec() * 0.001f;
		foreach (Node sibling in GetParent().GetChildren())
		{
			if (sibling is not OmniLight3D light) continue;
			ulong id = light.GetInstanceId();
			if (!_base.TryGetValue(id, out float b)) _base[id] = b = light.LightEnergy;
			// Quem está apagando (um Tween baixando a luz) manda: a base acompanha.
			if (light.LightEnergy < b * 0.6f) _base[id] = b = light.LightEnergy;
			float k = (id % 7) * 0.9f;
			light.LightEnergy = b * (0.82f + 0.12f * Mathf.Sin(t * 13f + k) + 0.08f * Mathf.Sin(t * 31f + k * 2f));
		}
	}
}
