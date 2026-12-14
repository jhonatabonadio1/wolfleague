using Godot;

/// <summary>
/// O que o tiro faz no mundo além do furo (Jhon, 11/12: "melhore os efeitos de
/// tiro das armas, de sangue, iluminação dos tiros... mais padrão AAA"). Até
/// 11/12 a bala na parede deixava só a marca (<see cref="BulletMarks"/>) e o
/// estalo; o cano de quem se vê de fora, só a estrela do traçante, sem luz.
///
/// - **a bala no mapa**: faíscas quentes que saltam da superfície, caem e
///   quicam; a poeira do material, que abre e se desfaz; lascas que voam; um
///   clarão no ponto e, no metal, a luz dele nas paredes em volta. Cada
///   material responde do seu jeito (<see cref="Surfaces"/>): o metal é quase
///   só faísca e luz, o concreto é poeira com alguma faísca, a madeira solta
///   lasca, a terra e a neve levantam uma nuvem e nenhuma faísca;
/// - **o cano de quem atira**, visto de fora: a luz do disparo no lugar (com
///   teto de <see cref="MaxLights"/> ao mesmo tempo), o brilho na boca da
///   arma, duas ou três faíscas e a fumaça que fica;
/// - **a fumaça do cano** de quem joga, que se junta na rajada.
///
/// Um conjunto só por cena, montado uma vez e reaproveitado: nada de nó,
/// malha ou material novo por disparo (um material novo por tiro travava o
/// quadro montando o desenho dele). As partículas são contas simples feitas
/// aqui e desenhadas de uma vez (<see cref="FxQuads"/>, <see cref="FxRibbon"/>);
/// quando o conjunto enche, a mais velha dá lugar. Sem tela (o servidor, a
/// bancada) nada disto existe. É só enfeite, com sorteio próprio: nada aqui
/// mexe no sorteio do jogo.
/// </summary>
public partial class ImpactFx : Node3D
{
	public const string NodeName = "EfeitosDeImpacto";

	/// <summary>Quantas de cada ao mesmo tempo, na cena inteira.</summary>
	public const int MaxSparks = 160, MaxMotes = 128, MaxChips = 96, MaxGlows = 24, MaxLights = 6;

	/// <summary>Além disto da câmera, em metros, o impacto não desenha nada.</summary>
	public const float MaxDistance = 70f;

	/// <summary>A luz do disparo visto de fora: força, alcance (m) e duração (s).</summary>
	public const float MuzzleLightEnergy = 2.6f, MuzzleLightRange = 7.5f, MuzzleLightLife = 0.075f;

	/// <summary>A luz da bala no metal: força, alcance (m) e duração (s).</summary>
	public const float HitLightEnergy = 1.5f, HitLightRange = 3.2f, HitLightLife = 0.06f;

	/// <summary>Quanto a faísca passa do branco da tela (1 = não passa).</summary>
	public const float SparkGlow = 3.2f;

	/// <summary>A cor do que queima: a faísca, o clarão do impacto e a luz dele.</summary>
	private static readonly Color Hot = new(1f, 0.74f, 0.36f);

	private struct Spark
	{
		public Vector3 At, Velocity, PlaneNormal;
		public float PlaneAt, Age, Life, Width, Heat;
		public bool Bounced;
	}

	/// <summary>Poeira, fumaça e lasca: um quadradinho de frente para a câmera.</summary>
	private struct Mote
	{
		public Vector3 At, Velocity, PlaneNormal;
		public float PlaneAt, Age, Life, Size, Grow, Alpha, Drag, Gravity;
		public Color Tint;
		public bool Solid;
	}

	private struct Glow
	{
		public Vector3 At;
		public float Age, Life, Size;
		public Color Tint;
	}

	private struct Lamp
	{
		public OmniLight3D Light;
		public float Age, Life, Energy;
	}

	/// <summary>Como um material responde à bala.</summary>
	private readonly record struct Look(int Sparks, float SparkSpeed, float Heat, int Dust, float DustSize,
		Color DustTint, float DustAlpha, int Chips, Color ChipTint, float Flash, float Light);

	private static Look LookOf(string surface) => surface switch
	{
		"metal" => new Look(14, 9.5f, 1f, 3, 0.2f, new Color(0.30f, 0.30f, 0.32f), 0.4f, 2, new Color(0.18f, 0.18f, 0.2f), 1f, 1f),
		"madeira" => new Look(1, 4f, 0.5f, 5, 0.26f, new Color(0.52f, 0.42f, 0.29f), 0.55f, 9, new Color(0.40f, 0.29f, 0.17f), 0.2f, 0f),
		"terra" => new Look(0, 0f, 0f, 7, 0.36f, new Color(0.38f, 0.31f, 0.23f), 0.65f, 9, new Color(0.24f, 0.18f, 0.12f), 0f, 0f),
		"neve" => new Look(0, 0f, 0f, 7, 0.36f, new Color(0.90f, 0.93f, 0.98f), 0.7f, 8, new Color(0.94f, 0.96f, 1f), 0f, 0f),
		// o jato da pistola d'água (11/12): a névoa fina e as gotas que saltam e caem; nada queima
		"agua" => new Look(0, 0f, 0f, 5, 0.22f, new Color(0.78f, 0.88f, 1f), 0.45f, 12, new Color(0.72f, 0.86f, 1f), 0f, 0f),
		_ => new Look(5, 6.5f, 0.75f, 6, 0.3f, new Color(0.58f, 0.56f, 0.53f), 0.6f, 7, new Color(0.42f, 0.41f, 0.39f), 0.45f, 0.3f),
	};

	private readonly Spark[] _sparks = new Spark[MaxSparks];
	private readonly Mote[] _motes = new Mote[MaxMotes];
	private readonly Mote[] _chips = new Mote[MaxChips];
	private readonly Glow[] _glows = new Glow[MaxGlows];
	private readonly Lamp[] _lamps = new Lamp[MaxLights];
	private int _nextSpark, _nextMote, _nextChip, _nextGlow;
	private bool _busy;

	private ImmediateMesh _sparkMesh;
	private MultiMesh _moteMesh, _chipMesh, _glowMesh;
	private readonly RandomNumberGenerator _rng = new();

	// ------------------------------------------------------------------ entradas

	/// <summary>A bala bateu no mapa em <paramref name="point"/>, vinda no sentido
	/// <paramref name="incoming"/>. <paramref name="scale"/> abaixo de 1 é o
	/// chumbo da escopeta: cada um faz menos.</summary>
	public static void Bullet(Node world, Vector3 point, Vector3 normal, Vector3 incoming, Node collider, float scale = 1f)
	{
		// Gente tem o sangue dela; a parede invisível do limite não solta nada.
		if (collider is CharacterBody3D || Player.IsInvisibleLimit(collider)) return;
		if (normal.LengthSquared() < 1e-6f) return;
		For(world)?.Hit(point, normal.Normalized(), incoming, Surfaces.Of(collider), scale);
	}

	/// <summary>O jato da pistola d'água bateu no mapa (11/12): um respingo — a
	/// névoa fina e as gotas que saltam e caem —, sem faísca, sem clarão e sem
	/// luz, igual em todo material.</summary>
	public static void Splash(Node world, Vector3 point, Vector3 normal, Vector3 incoming, Node collider)
	{
		if (collider is CharacterBody3D || Player.IsInvisibleLimit(collider)) return;
		if (normal.LengthSquared() < 1e-6f) return;
		For(world)?.Hit(point, normal.Normalized(), incoming, "agua", 1f);
	}

	/// <summary>O disparo de quem se vê de fora (o bot, o outro jogador, o lobo
	/// em terceira pessoa não atira): a luz, o brilho, as faíscas e a fumaça na
	/// boca do cano.</summary>
	public static void Muzzle(Node world, Vector3 at, Vector3 direction, Color tint)
	{
		ImpactFx fx = For(world);
		if (fx == null || fx.TooFar(at)) return;
		direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Forward;
		fx.Flash(at + direction * 0.12f, tint, MuzzleLightEnergy, MuzzleLightRange, MuzzleLightLife);
		fx.AddGlow(at + direction * 0.06f, 0.42f, 0.05f, new Color(tint.R * 2.4f, tint.G * 2.2f, tint.B * 1.8f, 0.9f));
		fx.AddGlow(at + direction * 0.2f, 0.2f, 0.04f, new Color(2.6f, 2.4f, 2.0f, 0.9f));
		fx.MuzzleBits(at, direction, sparks: 3);
	}

	/// <summary>O disparo de quem joga: a luz e o clarão são da arma na mão
	/// (ViewModel); aqui ficam as faíscas e a fumaça, soltas no mundo.</summary>
	public static void MuzzleSmoke(Node world, Vector3 at, Vector3 direction)
	{
		ImpactFx fx = For(world);
		if (fx == null) return;
		direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector3.Forward;
		fx.MuzzleBits(at, direction, sparks: 2);
	}

	/// <summary>Monta o conjunto e desenha um impacto de cada peça em
	/// <paramref name="at"/>: atrás da tela de carregamento, para o primeiro
	/// tiro da partida não esperar o desenho dos materiais.</summary>
	public static void Warm(Node world, Vector3 at)
	{
		ImpactFx fx = For(world);
		if (fx == null) return;
		fx.Hit(at, Vector3.Up, Vector3.Down, "metal", 1f);
		fx.Hit(at + Vector3.Right * 0.4f, Vector3.Up, Vector3.Down, "", 1f);
		fx.MuzzleBits(at + Vector3.Up * 0.3f, Vector3.Forward, sparks: 2);
	}

	/// <summary>O conjunto da cena (monta na primeira vez). Nulo sem tela ou fora da árvore.</summary>
	private static ImpactFx For(Node world)
	{
		if (world == null || !world.IsInsideTree() || DisplayServer.GetName() == "headless") return null;
		Node scene = world.GetTree().CurrentScene ?? world;
		if (scene.GetNodeOrNull(NodeName) is ImpactFx found) return found;
		var fx = new ImpactFx { Name = NodeName };
		scene.AddChild(fx);
		return fx.IsInsideTree() ? fx : null;
	}

	// ------------------------------------------------------------------ montar

	public override void _Ready()
	{
		TopLevel = true;
		GlobalTransform = Transform3D.Identity;

		_sparkMesh = new ImmediateMesh();
		MeshInstance3D sparks = FxRibbon.Canvas(_sparkMesh, true);
		sparks.CustomAabb = Everywhere;
		// A faísca passa do branco da tela (é o que o brilho, o glow, espalha):
		// com o material comum das fitas ela saía bege à luz do dia. Um material
		// só, do conjunto, montado uma vez.
		sparks.MaterialOverride = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			BlendMode = BaseMaterial3D.BlendModeEnum.Add,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			VertexColorUseAsAlbedo = true,
			AlbedoTexture = FxRibbon.Soft(),
			AlbedoColor = new Color(SparkGlow, SparkGlow * 0.8f, SparkGlow * 0.55f),
			DisableReceiveShadows = true,
			DisableFog = true
		};
		AddChild(sparks);

		// A poeira recebe a luz do lugar (no escuro é escura; o clarão do tiro a
		// acende) e some rente à parede em vez de cortar nela.
		_moteMesh = FxQuads.Cloud(CloudTexture(), MaxMotes);
		if (((QuadMesh)_moteMesh.Mesh).Material is StandardMaterial3D dust)
		{
			dust.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex;
			dust.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.LambertWrap;
			dust.SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled;
			dust.Roughness = 1f;
			dust.BacklightEnabled = true;
			dust.Backlight = new Color(0.55f, 0.55f, 0.55f);
			dust.ProximityFadeEnabled = true;
			dust.ProximityFadeDistance = 0.18f;
			dust.DisableReceiveShadows = true;
		}
		AddChild(Cloud(_moteMesh, "Poeira"));

		_chipMesh = FxQuads.Cloud(ChipTexture(), MaxChips);
		if (((QuadMesh)_chipMesh.Mesh).Material is StandardMaterial3D chip)
		{
			chip.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex;
			chip.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.LambertWrap;
			chip.SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled;
			chip.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
			chip.AlphaScissorThreshold = 0.5f;
			chip.DisableReceiveShadows = true;
		}
		AddChild(Cloud(_chipMesh, "Lascas"));

		_glowMesh = FxQuads.Cloud(GlowTexture(), MaxGlows, additive: true);
		if (((QuadMesh)_glowMesh.Mesh).Material is StandardMaterial3D glow)
		{
			glow.DisableFog = true;
			glow.ProximityFadeEnabled = true;
			glow.ProximityFadeDistance = 0.08f;
		}
		AddChild(Cloud(_glowMesh, "Brilho"));

		for (int i = 0; i < MaxLights; i++)
		{
			var light = new OmniLight3D
			{
				Name = $"Luz{i}",
				TopLevel = true,
				Visible = false,
				ShadowEnabled = false,
				OmniAttenuation = 1.4f,
				LightSpecular = 0.25f
			};
			AddChild(light);
			_lamps[i].Light = light;
		}

		_moteMesh.VisibleInstanceCount = 0;
		_chipMesh.VisibleInstanceCount = 0;
		_glowMesh.VisibleInstanceCount = 0;
		SetProcess(false);
	}

	/// <summary>As partículas andam pelo mapa todo: a malha nunca sai de vista.</summary>
	private static readonly Aabb Everywhere = new(new Vector3(-4000, -4000, -4000), new Vector3(8000, 8000, 8000));

	private static MultiMeshInstance3D Cloud(MultiMesh mesh, string name) => new()
	{
		Name = name,
		Multimesh = mesh,
		TopLevel = true,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		CustomAabb = Everywhere
	};

	/// <summary>A nuvem de poeira: ruído sem borda nem círculo.</summary>
	private static Texture2D CloudTexture()
	{
		const int side = 64;
		var noise = new FastNoiseLite
		{
			Seed = 711,
			NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
			FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
			FractalOctaves = 4,
			Frequency = 0.04f
		};
		Image image = Image.CreateEmpty(side, side, true, Image.Format.Rgba8);
		for (int y = 0; y < side; y++)
		for (int x = 0; x < side; x++)
		{
			float dx = (x + 0.5f) / side * 2f - 1f, dy = (y + 0.5f) / side * 2f - 1f;
			float wobble = noise.GetNoise2D(x * 0.5f + 40f, y * 0.5f - 90f) * 0.28f;
			float falloff = Mathf.Clamp(1f - (dx * dx + dy * dy) / (0.6f + wobble), 0f, 1f);
			float cloud = Mathf.Clamp(noise.GetNoise2D(x, y) * 0.9f + 0.6f, 0f, 1f);
			float shade = 0.82f + 0.18f * cloud;
			image.SetPixel(x, y, new Color(shade, shade, shade, falloff * falloff * cloud));
		}
		image.GenerateMipmaps();
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>A lasca: um caco torto, de borda seca.</summary>
	private static Texture2D ChipTexture()
	{
		const int side = 16;
		Image image = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
		// Um quadrilátero torto: quatro meios-planos.
		var edges = new (Vector2 N, float D)[]
		{
			(new Vector2(0.94f, 0.34f), 5.6f), (new Vector2(-0.87f, 0.5f), 5.0f),
			(new Vector2(0.26f, -0.97f), 4.6f), (new Vector2(-0.17f, 0.98f), 6.2f)
		};
		for (int y = 0; y < side; y++)
		for (int x = 0; x < side; x++)
		{
			var p = new Vector2(x + 0.5f - side * 0.5f, y + 0.5f - side * 0.5f);
			float inside = 1f;
			foreach (var (n, d) in edges) inside = Mathf.Min(inside, Mathf.Clamp(d - p.Dot(n) + 0.5f, 0f, 1f));
			float shade = 0.75f + 0.25f * ((x * 7 + y * 13) % 5) / 4f;
			image.SetPixel(x, y, new Color(shade, shade, shade, inside));
		}
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>O brilho: um ponto de luz que apaga para fora.</summary>
	private static Texture2D GlowTexture() => new GradientTexture2D
	{
		Gradient = new Gradient
		{
			Offsets = new[] { 0f, 0.18f, 0.5f, 1f },
			Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 0) }
		},
		Fill = GradientTexture2D.FillEnum.Radial,
		FillFrom = new Vector2(0.5f, 0.5f),
		FillTo = new Vector2(1f, 0.5f),
		Width = 64,
		Height = 64
	};

	// ------------------------------------------------------------------ nascer

	private bool TooFar(Vector3 at)
	{
		Camera3D camera = GetViewport()?.GetCamera3D();
		return camera != null && camera.GlobalPosition.DistanceSquaredTo(at) > MaxDistance * MaxDistance;
	}

	/// <summary>Mais ou menos partículas pela qualidade das opções (Baixa: metade).</summary>
	private int Count(int amount, float scale)
	{
		float quality = Settings.Values.Quality switch { 0 => 0.5f, 1 => 0.75f, 3 => 1.25f, _ => 1f };
		return amount <= 0 ? 0 : Mathf.Max(Mathf.RoundToInt(amount * quality * scale), scale < 1f ? 0 : 1);
	}

	private void Hit(Vector3 point, Vector3 normal, Vector3 incoming, string surface, float scale)
	{
		if (TooFar(point)) return;
		Look look = LookOf(surface);
		incoming = incoming.LengthSquared() > 1e-6f ? incoming.Normalized() : -normal;
		// Para onde as coisas saltam: entre a normal e o ricochete da bala.
		Vector3 bounce = incoming - 2f * incoming.Dot(normal) * normal;
		Vector3 away = (normal * 0.65f + bounce * 0.35f).Normalized();
		float plane = normal.Dot(point);
		Vector3 from = point + normal * 0.02f;

		for (int i = Count(look.Sparks, scale); i > 0; i--)
		{
			ref Spark s = ref _sparks[_nextSpark++ % MaxSparks];
			s.At = from;
			s.Velocity = Cone(away, 0.75f) * look.SparkSpeed * _rng.RandfRange(0.35f, 1.15f);
			s.PlaneNormal = normal;
			s.PlaneAt = plane;
			s.Age = 0f;
			s.Life = _rng.RandfRange(0.16f, 0.5f);
			s.Width = _rng.RandfRange(0.008f, 0.016f);
			s.Heat = look.Heat * _rng.RandfRange(0.7f, 1f);
			s.Bounced = false;
		}

		for (int i = Count(look.Dust, scale); i > 0; i--)
		{
			ref Mote m = ref _motes[_nextMote++ % MaxMotes];
			m = default;
			m.At = from + Cone(normal, 1.2f) * _rng.RandfRange(0f, 0.05f);
			m.Velocity = Cone(away, 0.9f) * _rng.RandfRange(0.4f, 2.2f);
			m.Life = _rng.RandfRange(0.7f, 1.4f);
			m.Size = look.DustSize * _rng.RandfRange(0.5f, 1f) * Mathf.Sqrt(Mathf.Max(scale, 0.3f));
			m.Grow = _rng.RandfRange(1.8f, 3.2f);
			m.Alpha = look.DustAlpha * _rng.RandfRange(0.7f, 1f);
			m.Drag = 3.2f;
			m.Gravity = surface == "neve" ? -1.2f : surface == "agua" ? -2.5f : 0.25f;   // a poeira fina sobe um fio; a neve e a água caem
			m.Tint = Shade(look.DustTint);
		}

		for (int i = Count(look.Chips, scale); i > 0; i--)
		{
			ref Mote c = ref _chips[_nextChip++ % MaxChips];
			c = default;
			c.At = from;
			c.Velocity = Cone(away, 1.0f) * _rng.RandfRange(1.2f, 5.2f);
			c.PlaneNormal = normal;
			c.PlaneAt = plane;
			c.Life = _rng.RandfRange(0.45f, 0.9f);
			c.Size = _rng.RandfRange(0.012f, 0.034f);
			c.Grow = 1f;
			c.Alpha = 1f;
			c.Drag = 0.6f;
			c.Gravity = -9.8f;
			c.Tint = Shade(look.ChipTint);
			c.Solid = true;
		}

		if (look.Flash > 0f)
		{
			AddGlow(from, 0.3f * look.Flash * scale, 0.07f, new Color(Hot.R * 2.6f, Hot.G * 2.2f, Hot.B * 1.6f, 0.95f));
			// No metal o furo fica um instante em brasa.
			if (look.Flash > 0.8f) AddGlow(from, 0.07f, 0.4f, new Color(Hot.R * 1.8f, Hot.G * 1.1f, Hot.B * 0.5f, 0.8f));
		}
		if (look.Light > 0f && scale >= 1f)
			Flash(from + normal * 0.1f, Hot, HitLightEnergy * look.Light, HitLightRange, HitLightLife);

		Wake();
	}

	/// <summary>As faíscas e a fumaça da boca do cano.</summary>
	private void MuzzleBits(Vector3 at, Vector3 direction, int sparks)
	{
		for (int i = Count(sparks, 1f); i > 0; i--)
		{
			ref Spark s = ref _sparks[_nextSpark++ % MaxSparks];
			s = default;
			s.At = at;
			s.Velocity = Cone(direction, 0.32f) * _rng.RandfRange(5f, 13f);
			s.Life = _rng.RandfRange(0.06f, 0.16f);
			s.Width = _rng.RandfRange(0.005f, 0.01f);
			s.Heat = _rng.RandfRange(0.6f, 0.9f);
			s.Bounced = true;                         // no ar não há em que quicar
		}

		ref Mote m = ref _motes[_nextMote++ % MaxMotes];
		m = default;
		m.At = at + direction * 0.08f;
		m.Velocity = direction * _rng.RandfRange(0.5f, 1.3f) + Cone(Vector3.Up, 0.7f) * _rng.RandfRange(0.1f, 0.3f);
		m.Life = _rng.RandfRange(0.55f, 0.9f);
		m.Size = _rng.RandfRange(0.06f, 0.1f);
		m.Grow = _rng.RandfRange(2.4f, 3.6f);
		m.Alpha = _rng.RandfRange(0.2f, 0.3f);
		m.Drag = 3.5f;
		m.Gravity = 0.5f;
		m.Tint = Shade(new Color(0.66f, 0.66f, 0.68f));
		Wake();
	}

	private void AddGlow(Vector3 at, float size, float life, Color tint)
	{
		ref Glow g = ref _glows[_nextGlow++ % MaxGlows];
		g.At = at;
		g.Size = size;
		g.Life = life;
		g.Age = 0f;
		g.Tint = tint;
		Wake();
	}

	/// <summary>Uma luz que acende e cai. Todas ocupadas: a mais velha dá lugar.</summary>
	private void Flash(Vector3 at, Color color, float energy, float range, float life)
	{
		int pick = 0;
		float oldest = -1f;
		for (int i = 0; i < MaxLights; i++)
		{
			float done = _lamps[i].Life <= 0f ? float.MaxValue : _lamps[i].Age / _lamps[i].Life;
			if (done > oldest) { oldest = done; pick = i; }
		}
		ref Lamp lamp = ref _lamps[pick];
		lamp.Age = 0f;
		lamp.Life = life;
		lamp.Energy = energy;
		lamp.Light.GlobalPosition = at;
		lamp.Light.LightColor = color;
		lamp.Light.OmniRange = range;
		lamp.Light.LightEnergy = energy;
		lamp.Light.Visible = true;
		Wake();
	}

	private void Wake()
	{
		if (_busy) return;
		_busy = true;
		SetProcess(true);
	}

	/// <summary>Um sentido sorteado em volta de <paramref name="axis"/>;
	/// <paramref name="spread"/> 0 é o próprio eixo, 1 é quase a meia-esfera.</summary>
	private Vector3 Cone(Vector3 axis, float spread)
	{
		var jitter = new Vector3(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f));
		Vector3 v = axis + jitter * spread;
		return v.LengthSquared() > 1e-6f ? v.Normalized() : axis;
	}

	/// <summary>A mesma cor, um pouco mais clara ou mais escura: duas nuvens nunca iguais.</summary>
	private Color Shade(Color tint)
	{
		float k = _rng.RandfRange(0.85f, 1.12f);
		return new Color(tint.R * k, tint.G * k, tint.B * k, 1f);
	}

	// ------------------------------------------------------------------ andar

	public override void _Process(double delta)
	{
		float dt = Mathf.Min((float)delta, 0.05f);
		Vector3 eye = GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
		bool alive = StepSparks(dt, eye);
		alive |= StepMotes(_motes, _moteMesh, dt);
		alive |= StepMotes(_chips, _chipMesh, dt);
		alive |= StepGlows(dt);
		alive |= StepLamps(dt);
		if (alive) return;
		_busy = false;
		SetProcess(false);
	}

	private bool StepSparks(float dt, Vector3 eye)
	{
		_sparkMesh.ClearSurfaces();
		bool any = false;
		for (int i = 0; i < MaxSparks; i++)
		{
			ref Spark s = ref _sparks[i];
			if (s.Life <= 0f) continue;
			s.Age += dt;
			if (s.Age >= s.Life) { s.Life = 0f; continue; }

			s.Velocity += Vector3.Down * 11f * dt;
			s.Velocity *= Mathf.Max(1f - 1.6f * dt, 0f);
			s.At += s.Velocity * dt;
			// Quica uma vez na superfície de onde saltou (o chão, quase sempre).
			float depth = s.PlaneNormal.Dot(s.At) - s.PlaneAt;
			if (!s.Bounced && depth < 0f)
			{
				s.At -= s.PlaneNormal * depth;
				s.Velocity = (s.Velocity - 2f * s.Velocity.Dot(s.PlaneNormal) * s.PlaneNormal) * 0.4f;
				s.Bounced = true;
			}

			if (!any)
			{
				_sparkMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
				any = true;
			}
			float t = s.Age / s.Life;
			// Esfria: de quase branca para o laranja escuro, e apaga no fim.
			Color tint = new Color(1f, Mathf.Lerp(0.82f, 0.42f, t), Mathf.Lerp(0.5f, 0.12f, t));
			float strength = s.Heat * (1f - t * t);
			float speed = s.Velocity.Length();
			Vector3 dir = speed > 0.01f ? s.Velocity / speed : Vector3.Down;
			// O risco é o caminho dos últimos centésimos: rápida, comprida.
			float streak = Mathf.Clamp(speed * 0.028f, 0.015f, 0.32f);
			FxRibbon.Dart(_sparkMesh, s.At + dir * (s.Width * 1.5f), s.At, s.At - dir * streak, eye, s.Width, tint, strength);
		}
		if (any) _sparkMesh.SurfaceEnd();
		return any;
	}

	private static bool StepMotes(Mote[] motes, MultiMesh mesh, float dt)
	{
		int shown = 0;
		for (int i = 0; i < motes.Length; i++)
		{
			ref Mote m = ref motes[i];
			if (m.Life <= 0f) continue;
			m.Age += dt;
			if (m.Age >= m.Life) { m.Life = 0f; continue; }

			m.Velocity += Vector3.Up * m.Gravity * dt;
			m.Velocity *= Mathf.Max(1f - m.Drag * dt, 0f);
			m.At += m.Velocity * dt;
			if (m.Solid)
			{
				float depth = m.PlaneNormal.Dot(m.At) - m.PlaneAt;
				if (depth < 0f)
				{
					m.At -= m.PlaneNormal * depth;
					m.Velocity = (m.Velocity - 2f * m.Velocity.Dot(m.PlaneNormal) * m.PlaneNormal) * 0.3f;
				}
			}

			float t = m.Age / m.Life;
			float size, alpha;
			if (m.Solid)
			{
				size = m.Size;
				alpha = t < 0.8f ? 1f : 1f - (t - 0.8f) * 5f * 0.6f;   // a lasca encolhe no corte do alfa
				if (t > 0.8f) size *= 1f - (t - 0.8f) * 4f;
			}
			else
			{
				// A nuvem abre depressa e depois devagar; nasce num instante e some aos poucos.
				size = m.Size * (1f + (m.Grow - 1f) * (1f - (1f - t) * (1f - t)));
				alpha = m.Alpha * Mathf.Min(t * 14f, 1f) * Mathf.Pow(1f - t, 1.4f);
			}
			mesh.SetInstanceTransform(shown, new Transform3D(Basis.Identity.Scaled(Vector3.One * Mathf.Max(size, 0.0001f)), m.At));
			mesh.SetInstanceColor(shown, new Color(m.Tint.R, m.Tint.G, m.Tint.B, alpha));
			shown++;
		}
		mesh.VisibleInstanceCount = shown;
		return shown > 0;
	}

	private bool StepGlows(float dt)
	{
		int shown = 0;
		for (int i = 0; i < MaxGlows; i++)
		{
			ref Glow g = ref _glows[i];
			if (g.Life <= 0f) continue;
			g.Age += dt;
			if (g.Age >= g.Life) { g.Life = 0f; continue; }
			float k = 1f - g.Age / g.Life;
			float size = g.Size * (0.55f + 0.45f * k);
			_glowMesh.SetInstanceTransform(shown, new Transform3D(Basis.Identity.Scaled(Vector3.One * size), g.At));
			_glowMesh.SetInstanceColor(shown, new Color(g.Tint.R, g.Tint.G, g.Tint.B, g.Tint.A * k * k));
			shown++;
		}
		_glowMesh.VisibleInstanceCount = shown;
		return shown > 0;
	}

	private bool StepLamps(float dt)
	{
		bool any = false;
		for (int i = 0; i < MaxLights; i++)
		{
			ref Lamp lamp = ref _lamps[i];
			if (lamp.Life <= 0f) continue;
			lamp.Age += dt;
			if (lamp.Age >= lamp.Life)
			{
				lamp.Life = 0f;
				lamp.Light.Visible = false;
				continue;
			}
			float k = 1f - lamp.Age / lamp.Life;
			lamp.Light.LightEnergy = lamp.Energy * k * k;
			any = true;
		}
		return any;
	}
}
