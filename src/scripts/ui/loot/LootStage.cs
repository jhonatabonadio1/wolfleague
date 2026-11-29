using Godot;
using System;

/// <summary>
/// O palco 3D da caixa de recompensa: a caixa (o modelo de
/// <c>src/tools/caixa/caixa.py</c>) num estúdio escuro, com a luz, o feixe,
/// os raios, o anel de choque e as faíscas da abertura. É só o que se vê —
/// quem manda (quando cair, quando abrir, que raridade saiu) é o
/// <see cref="LootboxOverlay"/>.
///
/// A abertura tem quatro tempos, e cada um tem o som dele:
/// 1. **cai** (<see cref="Drop"/>): a caixa despenca, amassa no chão e assenta;
/// 2. **carrega** (<see cref="Charge"/>): treme cada vez mais, a luz da
///    junta sobe e, no fim, vaza a cor da raridade que vem aí;
/// 3. **abre** (<see cref="Reveal"/>, quando a carga acaba): a tampa salta
///    (no lendário, voa), o feixe sobe na cor da raridade, clarão, anel de
///    choque no chão e faíscas — mais de tudo quanto mais raro;
/// 4. **fica aberta**: o feixe e os raios girando atrás do prêmio. No épico
///    e no lendário há um **segundo pulso** (<see cref="Pulse"/>), que o
///    overlay dispara junto com o acorde do som da raridade.
///
/// O ar do palco tem névoa (névoa volumétrica): é ela que desenha os cones
/// das luzes e o halo em volta da caixa. No instante da abertura o palco
/// para por 70 ms (<see cref="HitStop"/>): o tranco se sente mais quando a
/// imagem segura um instante antes de explodir.
///
/// Tudo brilha de propósito (Jhon, 28/11: "deve brilhar bem, principalmente
/// ao abrir"): as luzes da caixa passam do branco do monitor e o ambiente
/// tem brilho (glow) ligado.
///
/// Sem cache <c>static</c> de material nem de shader: cada palco monta os
/// seus e eles morrem com ele.
/// </summary>
public partial class LootStage : SubViewportContainer
{
	public const string ModelPath = "res://src/assets/ui/caixa/caixa.glb";

	/// <summary>Quanto dura a carga: o tamanho do <c>caixa_tremer.wav</c>.</summary>
	[Export] public float ChargeTime = 1.6f;
	[Export] public float FallTime = 0.4f;
	[Export] public float FallHeight = 5.5f;

	/// <summary>A luz da caixa parada, antes de se saber a raridade: branco
	/// frio — nenhuma cor de raridade, para o dourado ser surpresa.</summary>
	public static readonly Color Neutral = new(0.72f, 0.86f, 1f);

	/// <summary>A caixa bateu no chão.</summary>
	public event Action Landed;
	/// <summary>A caixa abriu (a raridade).</summary>
	public event Action<int> Burst;

	private enum Phase { Waiting, Falling, Idle, Charging, Holding, Open }

	/// <summary>Quanto o palco para no instante da abertura (s).</summary>
	[Export] public float HitStop = 0.07f;

	/// <summary>O calor da caixa, de 0 a 1 e além: sobe na carga, estoura na
	/// abertura e assenta. O overlay acende o reflexo de lente com ele.</summary>
	public float Heat { get; private set; }

	/// <summary>A cor da luz da caixa agora (a neutra, ou a da raridade).</summary>
	public Color Tint => _tint;

	/// <summary>A caixa de brinde: a mesma caixa, pintada de vinho.</summary>
	public bool Wine { get; set; }

	private Phase _phase = Phase.Waiting;
	private NoiseTexture2D _grain;
	private OmniLight3D _wash;
	private float _t, _clock, _shake, _kick = 10f, _freeze, _pulse = 10f;
	private int _rarity = -1;
	private Color _tint = Neutral;

	private SubViewport _view;
	private Camera3D _camera;
	private Godot.Environment _env;
	private Node3D _pivot, _lid, _beams;
	private Transform3D _lidRest;
	private Vector3 _lidSpeed, _lidSpin;
	private StandardMaterial3D _lightMat, _coreMat;
	private ShaderMaterial _logoMat;
	private ShaderMaterial _beamWide, _beamCore, _raysMat, _ringMat, _ring2Mat, _poolMat;
	private OmniLight3D _inner, _flash;
	private SpotLight3D _key;
	private GpuParticles3D _sparks, _embers, _glitter, _dust;
	private ParticleProcessMaterial _sparksFlow, _embersFlow, _glitterFlow, _dustFlow;
	private float _lookY = LookIdle;

	private const float LookIdle = 0.5f, LookOpen = 1.02f;
	private const float KeyEnergy = 16f, WashEnergy = 3.2f;

	/// <summary>Quadros de aquecimento: no começo, com a caixa ainda fora da
	/// tela, o feixe e as faíscas são desenhados uma vez sem luz nenhuma —
	/// para o Godot preparar os desenhos deles agora, e não travar a tela no
	/// instante da abertura (medido: um quadro de 130 ms bem na explosão).</summary>
	private int _warm = 6;
	private static readonly Vector3 CameraHome = new(0f, 1.6f, 4.3f);
	private const float Yaw = -0.42f;

	public override void _Ready()
	{
		Stretch = true;
		MouseFilter = MouseFilterEnum.Ignore;

		_view = new SubViewport
		{
			OwnWorld3D = true,
			TransparentBg = false,
			Msaa3D = Viewport.Msaa.Msaa4X,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
			HandleInputLocally = false
		};
		AddChild(_view);

		BuildWorld();
		BuildCrate();
		BuildEffects();
		Apply(0f);
	}

	// ------------------------------------------------------------------ montar

	private void BuildWorld()
	{
		_env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			// (Clareado em 28/11: "tô achando muito escuro".)
			BackgroundColor = new Color(0.02f, 0.028f, 0.05f),
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = new Color(0.5f, 0.6f, 0.85f),
			AmbientLightEnergy = 0.9f,
			TonemapMode = Godot.Environment.ToneMapper.Aces,
			TonemapWhite = 6f,
			GlowEnabled = true,
			GlowIntensity = 0.8f,
			GlowStrength = 1.0f,
			GlowBloom = 0.04f,
			GlowHdrThreshold = 0.85f,
			GlowHdrScale = 2f,
			GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
			// A névoa: quase nada no ar, só o bastante para as luzes desenharem
			// os cones delas e a caixa ganhar um halo de verdade.
			VolumetricFogEnabled = true,
			VolumetricFogDensity = 0.011f,
			VolumetricFogAlbedo = Colors.White,
			VolumetricFogAnisotropy = 0.55f,
			VolumetricFogLength = 22f,
			VolumetricFogAmbientInject = 0f,
			VolumetricFogTemporalReprojectionEnabled = true
		};
		// O brilho largo: os níveis de cima espalham a luz pela tela.
		for (int level = 0; level < 7; level++) _env.SetGlowLevel(level, level is >= 1 and <= 5 ? 1f : 0f);
		_view.AddChild(new WorldEnvironment { Environment = _env });

		_camera = new Camera3D { Fov = 32f, Position = CameraHome, Current = true };
		_view.AddChild(_camera);

		// O grão: um ruído só, que o piso, a parede e a pintura da caixa leem em escalas diferentes.
		_grain = new NoiseTexture2D
		{
			Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
			Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.022f, FractalOctaves = 4 }
		};

		// O piso: placas de metal escuro com junta, cada uma num tom, umas mais
		// polidas que outras — é no brilho delas que a luz da caixa se espalha.
		// (Na camada 2: a luz de recorte não o alcança, senão pintava uma poça azul nele.)
		ShaderMaterial floorMat = Shaded(FloorCode);
		floorMat.SetShaderParameter("grain", _grain);
		_view.AddChild(new MeshInstance3D { Layers = 2, Mesh = new PlaneMesh { Size = new Vector2(40f, 40f) }, MaterialOverride = floorMat });

		// A parede do fundo: lajes de aço com filetes de luz fria, lá atrás.
		// Uma luz a lava, e na abertura essa luz toma a cor do prêmio.
		ShaderMaterial wallMat = Shaded(WallCode);
		wallMat.SetShaderParameter("grain", _grain);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(34f, 12f) }, MaterialOverride = wallMat,
			Position = new Vector3(0f, 6f, -9f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		_wash = new OmniLight3D { Position = new Vector3(0f, 3.2f, -6.2f), OmniRange = 12f, LightEnergy = WashEnergy, LightColor = new Color(0.5f, 0.65f, 1f), LightVolumetricFogEnergy = 0f };
		_view.AddChild(_wash);

		// A luz principal, de cima e da frente; a de recorte, fria, por trás; e o preenchimento.
		_key = new SpotLight3D
		{
			Position = new Vector3(-1.4f, 5.2f, 3.4f), SpotRange = 14f, SpotAngle = 26f, SpotAngleAttenuation = 1.4f,
			LightEnergy = KeyEnergy, LightColor = new Color(1f, 0.95f, 0.88f), ShadowEnabled = true, LightVolumetricFogEnergy = 0.3f
		};
		_view.AddChild(_key);
		_key.LookAtFromPosition(_key.Position, new Vector3(0f, 0.3f, 0f));

		var rim = new SpotLight3D
		{
			Position = new Vector3(2.6f, 3.2f, -3.2f), SpotRange = 12f, SpotAngle = 30f,
			LightEnergy = 9f, LightColor = new Color(0.45f, 0.62f, 1f), LightCullMask = 1, LightVolumetricFogEnergy = 0f
		};
		_view.AddChild(rim);
		rim.LookAtFromPosition(rim.Position, new Vector3(0f, 0.5f, 0f));

		var fill = new OmniLight3D { Position = new Vector3(2.4f, 1.2f, 3f), OmniRange = 9f, LightEnergy = 2.4f, LightColor = new Color(0.75f, 0.84f, 1f), LightVolumetricFogEnergy = 0f };
		_view.AddChild(fill);
	}

	private void BuildCrate()
	{
		_pivot = new Node3D { Rotation = new Vector3(0f, Yaw, 0f) };
		_view.AddChild(_pivot);

		_lightMat = new StandardMaterial3D { AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = Neutral, EmissionEnergyMultiplier = 3f };
		_coreMat = new StandardMaterial3D { AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = Neutral, EmissionEnergyMultiplier = 6f };

		if (ResourceLoader.Exists(ModelPath) && GD.Load<PackedScene>(ModelPath)?.Instantiate() is Node3D model)
		{
			_pivot.AddChild(model);
			_lid = model.FindChild("Tampa", true, false) as Node3D;
			foreach (Node node in model.FindChildren("*", "MeshInstance3D", true, false))
				Dress((MeshInstance3D)node);
		}

		// Sem o modelo (ainda não importado), uma tampa que não se vê: a abertura segue com a luz.
		_lid ??= new Node3D();
		if (_lid.GetParent() == null) _pivot.AddChild(_lid);
		_lidRest = _lid.Transform;

		// O lobo do logotipo no centro da caixa (Jhon, 28/11: "ao centro dela,
		// coloque o ícone do logotipo, do lobo"): na placa da frente e no
		// medalhão da tampa, aceso na cor da luz da caixa.
		_logoMat = Shaded(LogoCode);
		if (ResourceLoader.Exists(LogoPath)) _logoMat.SetShaderParameter("mask", GD.Load<Texture2D>(LogoPath));
		_pivot.AddChild(Logo(0.25f, new Vector3(0f, 0.29f, 0.452f), Vector3.Zero));
		_lid.AddChild(Logo(0.2f, _lidRest.AffineInverse() * new Vector3(0f, 0.826f, 0f), new Vector3(-Mathf.Pi / 2f, 0f, 0f)));

		// A luz de dentro da caixa: ilumina o chão e a tampa na cor do prêmio.
		_inner = new OmniLight3D { Position = new Vector3(0f, 0.75f, 0f), OmniRange = 5f, LightEnergy = 0f, LightColor = Neutral, LightVolumetricFogEnergy = 0.9f };
		_pivot.AddChild(_inner);
	}

	public const string LogoPath = "res://src/assets/ui/icones/wolf.png";

	private const string LogoCode = @"
shader_type spatial;
render_mode unshaded, shadows_disabled;
uniform sampler2D mask : filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float energy = 2.0;
void fragment() {
	ALBEDO = tint.rgb * energy;
	ALPHA = texture(mask, UV).a;
}";

	private MeshInstance3D Logo(float size, Vector3 at, Vector3 turn) => new()
	{
		Mesh = new QuadMesh { Size = new Vector2(size, size) },
		MaterialOverride = _logoMat,
		Position = at,
		Rotation = turn,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
	};

	/// <summary>A pintura de cada material do modelo: a cor da tinta, a do
	/// metal por baixo dela, o quanto é metal e o quanto é áspero. As mesmas
	/// de <c>src/tools/caixa/caixa.py</c> (a foto do inventário sai de lá).</summary>
	private static (string Paint, string Bare, float Metallic, float Roughness)? PaintOf(string material, bool wine) => material switch
	{
		"casco" => (wine ? "7a1f33" : "2c4477", "9aa3ad", 0.45f, 0.46f),
		"painel" => (wine ? "3a0f1b" : "1c2b49", "9aa3ad", 0.3f, 0.62f),
		"tampa" => (wine ? "a02a44" : "3b5a99", "9aa3ad", 0.5f, 0.4f),
		"aco" => ("7c8796", "c9d0d8", 1f, 0.34f),
		"latao" => ("d9a441", "f3d48a", 1f, 0.3f),
		"escuro" => ("161f30", "59616c", 0.4f, 0.5f),
		_ => null
	};

	/// <summary>
	/// Veste o modelo. Os materiais de luz ("luz" e "nucleo") viram os do
	/// palco, que mudam de cor e de força durante a abertura. Os outros
	/// ganham a pintura (<see cref="CrateCode"/>): o modelo vem sem textura
	/// desenhada, só com a sombra e as quinas gravadas nos vértices, e é o
	/// shader que pinta — degradê pela altura, sombra nas frestas, luz nas
	/// quinas, tinta comida e riscos.
	/// </summary>
	private void Dress(MeshInstance3D mesh)
	{
		if (mesh.Mesh == null) return;
		for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
		{
			string name = mesh.Mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
			if (name == "luz") mesh.SetSurfaceOverrideMaterial(surface, _lightMat);
			else if (name == "nucleo") mesh.SetSurfaceOverrideMaterial(surface, _coreMat);
			else if (PaintOf(name, Wine) is var (paint, bare, metallic, roughness))
			{
				ShaderMaterial painted = Shaded(CrateCode);
				painted.SetShaderParameter("base", new Color(paint));
				painted.SetShaderParameter("bare", new Color(bare));
				painted.SetShaderParameter("metallic", metallic);
				painted.SetShaderParameter("roughness", roughness);
				// A altura da peça dentro da caixa (a origem da tampa é a dobradiça): o degradê é da caixa inteira.
				painted.SetShaderParameter("lift", mesh.Position.Y);
				painted.SetShaderParameter("grain", _grain);
				mesh.SetSurfaceOverrideMaterial(surface, painted);
			}
		}
	}

	private const string CrateCode = @"
shader_type spatial;
uniform vec3 base : source_color = vec3(0.1);
uniform vec3 bare : source_color = vec3(0.6);
uniform float metallic = 0.5;
uniform float roughness = 0.45;
uniform float lift = 0.0;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
varying vec3 at;
varying vec3 facing;
void vertex() {
	at = VERTEX;
	facing = NORMAL;
}
// O grão lido pelos três lados (o modelo não tem mapa de textura).
float tri(vec3 p, float scale) {
	vec3 w = pow(abs(normalize(facing)), vec3(4.0));
	w /= (w.x + w.y + w.z);
	return texture(grain, p.zy * scale).r * w.x + texture(grain, p.xz * scale).r * w.y + texture(grain, p.xy * scale).r * w.z;
}
void fragment() {
	float edge = COLOR.r;    // quina: onde bate a luz e a tinta gasta
	float shade = COLOR.g;   // sombra: fresta e canto fechado
	float blotch = tri(at, 0.7);
	float fine = tri(at, 6.0);
	float streak = texture(grain, vec2(at.x * 0.6 + at.z * 0.37, at.y * 9.0 + at.z * 4.0)).r;
	float height = clamp((at.y + lift) / 0.85, 0.0, 1.0);

	// Pintura de jogo: clareia para cima, com uma variação leve de tom.
	vec3 paint = base * (0.62 + 0.83 * (height * 0.55 + blotch * 0.22));
	paint = mix(paint, base * 0.12, shade * 0.85);
	paint = mix(paint, min(base * 2.6 + 0.02, vec3(1.0)), smoothstep(0.1, 0.6, edge) * 0.6);

	// O gasto: a tinta comida nas quinas mais vivas e uns riscos finos.
	float chipped = smoothstep(0.45, 0.9, edge) * smoothstep(0.35, 0.7, fine);
	float scratch = smoothstep(0.74, 0.8, streak) * smoothstep(0.5, 0.7, blotch) * 0.5;
	float worn = max(chipped, scratch);
	ALBEDO = mix(paint, bare, worn);
	METALLIC = max(metallic, worn);
	ROUGHNESS = clamp(roughness - 0.15 + blotch * 0.3 + shade * 0.3 - worn * 0.1, 0.06, 1.0);
	AO = 1.0 - shade * 0.75;
	AO_LIGHT_AFFECT = 0.6;
}";

	private const string FloorCode = @"
shader_type spatial;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
varying vec3 world;
void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}
void fragment() {
	// Placas de 1,4 m, deslocadas meia placa a cada fileira.
	vec2 uv = world.xz / 1.4;
	uv.x += 0.5 * floor(uv.y);
	vec2 cell = floor(uv);
	vec2 f = fract(uv);
	float seam = smoothstep(0.0, 0.02, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
	float wide = texture(grain, world.xz * 0.3).r;
	float fine = texture(grain, world.xz * 2.6).r;
	vec3 plate = vec3(0.1, 0.12, 0.17) * (0.75 + 0.5 * hash(cell)) * (0.7 + 0.6 * wide);
	ALBEDO = mix(vec3(0.006), plate, seam);
	METALLIC = 0.6;
	ROUGHNESS = clamp(mix(0.95, 0.2 + 0.4 * fine + 0.2 * hash(cell + 3.0), seam), 0.05, 1.0);
}";

	private const string WallCode = @"
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
float hash(float n) {
	return fract(sin(n * 91.7) * 43758.5453);
}
void fragment() {
	vec2 p = vec2(UV.x * 34.0, (1.0 - UV.y) * 12.0);   // em metros
	float id = floor(p.x / 2.3);
	float slab = fract(p.x / 2.3);
	float seam = smoothstep(0.0, 0.025, min(slab, 1.0 - slab)) * smoothstep(0.0, 0.05, abs(fract(p.y / 3.1) - 0.5) * 2.0);
	float g = texture(grain, p * 0.11).r;
	vec3 steel = vec3(0.09, 0.11, 0.16) * (0.65 + 0.7 * g) * (0.7 + 0.6 * hash(id));
	ALBEDO = mix(vec3(0.004), steel, seam);
	METALLIC = 0.45;
	ROUGHNESS = 0.5 + 0.35 * g;
	// Um filete de luz fria no meio de algumas lajes.
	float strip = smoothstep(0.035, 0.0, abs(slab - 0.5)) * step(0.5, hash(id + 7.0)) * smoothstep(0.8, 1.8, p.y) * smoothstep(7.5, 4.5, p.y);
	EMISSION = vec3(0.3, 0.55, 1.0) * strip * 1.8;
}";

	private const string BeamCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 1.0;
uniform float height = 7.0;
uniform float speed = 1.0;
varying float up;
varying float around;
void vertex() {
	up = VERTEX.y / height + 0.5;
	around = atan(VERTEX.x, VERTEX.z);
}
void fragment() {
	// Riscos de luz que giram devagar e pulsos que sobem pelo feixe.
	float streaks = 0.55 + 0.45 * sin(around * 7.0 + TIME * 1.3 * speed) * sin(around * 3.0 - TIME * 0.9 * speed + up * 4.0);
	float rise = 0.78 + 0.22 * sin(up * 16.0 - TIME * 7.0 * speed);
	float fade = pow(clamp(1.0 - up, 0.0, 1.0), 1.5) * smoothstep(0.0, 0.03, up);
	float soft = pow(abs(dot(normalize(NORMAL), normalize(VIEW))), 1.7);
	ALBEDO = tint.rgb * power * streaks * rise;
	ALPHA = clamp(fade * soft, 0.0, 1.0);
}";

	private const string RaysCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
uniform float turn = 0.0;
void fragment() {
	vec2 p = UV - vec2(0.5);
	float r = length(p) * 2.0;
	float a = atan(p.y, p.x) + turn;
	// Dois leques de raios girando em sentidos opostos, mais o miolo.
	float rays = pow(0.5 + 0.5 * sin(a * 12.0), 3.0) * 0.8 + pow(0.5 + 0.5 * sin(a * 7.0 * -1.0 - turn * 2.6 + 1.3), 2.0) * 0.45;
	float fall = smoothstep(1.0, 0.0, r);
	float core = exp(-r * r * 14.0);
	// Some antes de chegar ao chão: sem isto o leque acabava numa linha reta no horizonte.
	float above = smoothstep(0.62, 0.48, UV.y);
	ALBEDO = tint.rgb * power;
	ALPHA = clamp((rays * fall * fall * 0.6 + core * 0.3) * above, 0.0, 1.0);
}";

	private const string RingCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
uniform float radius = 0.0;
void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	float ring = smoothstep(0.09, 0.0, abs(r - radius)) + smoothstep(0.28, 0.0, abs(r - radius)) * 0.35;
	ALBEDO = tint.rgb * power;
	ALPHA = clamp(ring * (1.0 - radius), 0.0, 1.0);
}";

	private const string PoolCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	ALBEDO = tint.rgb * power;
	ALPHA = clamp(exp(-r * r * 5.0) - 0.007, 0.0, 1.0);
}";

	private static ShaderMaterial Shaded(string code) => new() { Shader = new Shader { Code = code } };

	private void BuildEffects()
	{
		// O feixe: um cone largo e macio e, dentro, um miolo fino e forte.
		_beams = new Node3D { Position = new Vector3(0f, 0.62f, 0f) };
		_pivot.AddChild(_beams);
		_beamWide = Shaded(BeamCode);
		_beamCore = Shaded(BeamCode);
		_beamCore.SetShaderParameter("speed", 1.8f);
		_beams.AddChild(Beam(0.44f, 1.15f, 8f, _beamWide));
		_beams.AddChild(Beam(0.18f, 0.4f, 8f, _beamCore));

		// Os raios girando atrás da caixa (e do prêmio).
		_raysMat = Shaded(RaysCode);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(11f, 11f) }, MaterialOverride = _raysMat,
			Position = new Vector3(0f, 1.9f, -2.2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// O anel de choque no chão.
		_ringMat = Shaded(RingCode);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(9f, 9f) }, MaterialOverride = _ringMat,
			Position = new Vector3(0f, 0.02f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// O anel do segundo pulso, e a poça de luz da cor do prêmio no chão.
		_ring2Mat = Shaded(RingCode);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(13f, 13f) }, MaterialOverride = _ring2Mat,
			Position = new Vector3(0f, 0.03f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		_poolMat = Shaded(PoolCode);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(7f, 7f) }, MaterialOverride = _poolMat,
			Position = new Vector3(0f, 0.015f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// O clarão da abertura.
		_flash = new OmniLight3D { Position = new Vector3(0f, 1.1f, 0.6f), OmniRange = 9f, LightEnergy = 0f, LightVolumetricFogEnergy = 0.25f };
		_view.AddChild(_flash);

		// As faíscas da abertura (uma rajada), as brasas que sobem devagar o
		// tempo todo e o brilho que chove do épico para cima.
		_sparks = Particles(out _sparksFlow, 260, 1.5f, 0.032f, 2.2f, oneShot: true);
		_sparks.Position = new Vector3(0f, 0.7f, 0f);
		_sparksFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere;
		_sparksFlow.EmissionSphereRadius = 0.3f;
		_sparksFlow.Direction = Vector3.Up;
		_sparksFlow.Spread = 62f;
		_sparksFlow.InitialVelocityMin = 3.5f;
		_sparksFlow.InitialVelocityMax = 9f;
		_sparksFlow.Gravity = new Vector3(0f, -7.5f, 0f);
		_sparksFlow.DampingMin = 0.6f;
		_sparksFlow.DampingMax = 1.6f;
		_pivot.AddChild(_sparks);

		_embers = Particles(out _embersFlow, 60, 4.5f, 0.016f, 1.3f, oneShot: false);
		_embers.Position = new Vector3(0f, 0.2f, 0f);
		_embersFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box;
		_embersFlow.EmissionBoxExtents = new Vector3(2.2f, 0.1f, 1.4f);
		_embersFlow.Direction = Vector3.Up;
		_embersFlow.Spread = 18f;
		_embersFlow.InitialVelocityMin = 0.15f;
		_embersFlow.InitialVelocityMax = 0.5f;
		_embersFlow.Gravity = new Vector3(0f, 0.12f, 0f);
		_embers.Emitting = true;
		_view.AddChild(_embers);

		_glitter = Particles(out _glitterFlow, 150, 3.2f, 0.024f, 2.2f, oneShot: false);
		_glitter.Position = new Vector3(0f, 4.2f, 0f);
		_glitterFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box;
		_glitterFlow.EmissionBoxExtents = new Vector3(2.6f, 0.3f, 1.2f);
		_glitterFlow.Direction = Vector3.Down;
		_glitterFlow.Spread = 25f;
		_glitterFlow.InitialVelocityMin = 0.4f;
		_glitterFlow.InitialVelocityMax = 1.3f;
		_glitterFlow.Gravity = new Vector3(0f, -0.9f, 0f);
		_view.AddChild(_glitter);

		// A poeira que a caixa levanta ao bater no chão: sopros largos e fracos, rente ao piso.
		_dust = Particles(out _dustFlow, 34, 1.1f, 0.5f, 0.22f, oneShot: true);
		_dust.Position = new Vector3(0f, 0.08f, 0f);
		_dustFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring;
		_dustFlow.EmissionRingAxis = Vector3.Up;
		_dustFlow.EmissionRingRadius = 0.75f;
		_dustFlow.EmissionRingInnerRadius = 0.55f;
		_dustFlow.EmissionRingHeight = 0.05f;
		_dustFlow.Direction = Vector3.Up;
		_dustFlow.Spread = 86f;
		_dustFlow.Flatness = 0.85f;
		_dustFlow.InitialVelocityMin = 1.2f;
		_dustFlow.InitialVelocityMax = 3.4f;
		_dustFlow.DampingMin = 3f;
		_dustFlow.DampingMax = 5f;
		_dustFlow.Gravity = new Vector3(0f, 0.35f, 0f);
		_dustFlow.Color = new Color(0.62f, 0.7f, 0.85f);
		_view.AddChild(_dust);

		// O aquecimento (veja _warm): tudo ligado, sem cor.
		_sparksFlow.Color = new Color(0f, 0f, 0f, 0f);
		_glitterFlow.Color = new Color(0f, 0f, 0f, 0f);
		_sparks.Emitting = true;
		_glitter.Emitting = true;
	}

	private static MeshInstance3D Beam(float bottom, float top, float height, ShaderMaterial material)
	{
		material.SetShaderParameter("height", height);
		return new MeshInstance3D
		{
			Mesh = new CylinderMesh { BottomRadius = bottom, TopRadius = top, Height = height, RadialSegments = 48, Rings = 1, CapTop = false, CapBottom = false },
			MaterialOverride = material,
			Position = new Vector3(0f, height / 2f, 0f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
	}

	/// <summary>Um emissor de pontos de luz: cada um nasce forte, some no fim
	/// da vida e vira de frente para a câmera.</summary>
	private static GpuParticles3D Particles(out ParticleProcessMaterial flow, int amount, float life, float size, float gain, bool oneShot)
	{
		var fade = new Gradient();
		fade.SetColor(0, Colors.White);
		fade.SetColor(1, new Color(1f, 1f, 1f, 0f));
		fade.AddPoint(0.55f, Colors.White);

		var shrink = new Curve();
		shrink.AddPoint(new Vector2(0f, 1f));
		shrink.AddPoint(new Vector2(1f, 0.2f));

		flow = new ParticleProcessMaterial
		{
			ColorRamp = new GradientTexture1D { Gradient = fade },
			ScaleCurve = new CurveTexture { Curve = shrink },
			ScaleMin = 0.5f,
			ScaleMax = 1.6f
		};

		var dot = new Gradient();
		dot.SetColor(0, Colors.White);
		dot.SetColor(1, new Color(1f, 1f, 1f, 0f));
		var sprite = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BlendMode = BaseMaterial3D.BlendModeEnum.Add,
			VertexColorUseAsAlbedo = true,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
			BillboardKeepScale = true,
			AlbedoColor = new Color(gain, gain, gain),
			AlbedoTexture = new GradientTexture2D
			{
				Gradient = dot, Width = 32, Height = 32,
				Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f)
			}
		};

		return new GpuParticles3D
		{
			Amount = amount,
			Lifetime = life,
			OneShot = oneShot,
			Explosiveness = oneShot ? 0.94f : 0f,
			Emitting = false,
			ProcessMaterial = flow,
			DrawPass1 = new QuadMesh { Size = new Vector2(size, size), Material = sprite },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			VisibilityAabb = new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(16f, 14f, 16f))
		};
	}

	// ------------------------------------------------------------------ comandos

	/// <summary>Uma caixa nova cai no palco (fechada, com a luz neutra).</summary>
	public void Drop()
	{
		_phase = Phase.Falling;
		_t = 0f;
		_rarity = -1;
		_tint = Neutral;
		_kick = 10f;
		_lid.Visible = true;
		_lid.Transform = _lidRest;
		_glitter.Emitting = false;
		_pivot.Position = new Vector3(0f, FallHeight, 0f);
		_pivot.Scale = Vector3.One;
		_pivot.Rotation = new Vector3(0f, Yaw, 0f);
	}

	/// <summary>Começa a tremer e carregar. A caixa abre quando a carga
	/// acaba e a raridade já chegou (<see cref="Reveal"/>).</summary>
	public void Charge()
	{
		if (_phase is not (Phase.Idle or Phase.Falling)) return;
		_phase = Phase.Charging;
		_t = 0f;
	}

	/// <summary>O servidor respondeu: é esta a raridade. Se a carga já
	/// tinha acabado (a rede demorou), abre agora.</summary>
	public void Reveal(int rarity)
	{
		_rarity = Mathf.Clamp(rarity, 0, UiTokens.Rarity.Length - 1);
		if (_phase == Phase.Holding) Open();
	}

	/// <summary>A abertura não vai acontecer (o servidor recusou): a caixa se acalma.</summary>
	public void Calm()
	{
		if (_phase is not (Phase.Charging or Phase.Holding)) return;
		_phase = Phase.Idle;
		_t = 0f;
		_rarity = -1;
		_lid.Transform = _lidRest;
		_pivot.Position = Vector3.Zero;
		_pivot.Rotation = new Vector3(0f, Yaw, 0f);
	}

	/// <summary>O segundo pulso de luz (épico e lendário), junto com o acorde
	/// do som: outro anel no chão, outra rajada de faíscas, tudo acende de novo.</summary>
	public void Pulse()
	{
		if (_phase != Phase.Open) return;
		_pulse = 0f;
		_shake = Mathf.Max(_shake, 0.4f);
		_sparks.Restart();
		_sparks.Emitting = true;
	}

	/// <summary>Onde está o topo da caixa, na tela: de onde o prêmio sai.</summary>
	public Vector2 CrateOnScreen() =>
		GlobalPosition + _camera.UnprojectPosition(new Vector3(0f, 0.95f, 0f)) * (Size / (Vector2)_view.Size);

	/// <summary>Onde está a junta da frente (entre a tampa e o corpo), na tela: onde o reflexo de lente acende.</summary>
	public Vector2 SeamOnScreen() =>
		GlobalPosition + _camera.UnprojectPosition(_pivot.GlobalTransform * new Vector3(0f, 0.56f, 0.44f)) * (Size / (Vector2)_view.Size);

	private void Open()
	{
		_phase = Phase.Open;
		_t = 0f;
		_kick = 0f;
		_pulse = 10f;
		_freeze = HitStop;
		_tint = UiTokens.Rarity[_rarity];
		_shake = 0.5f + 0.16f * _rarity;

		// No lendário a tampa voa; abaixo disso, salta na dobradiça.
		_lidSpeed = _rarity >= 4 ? new Vector3(0.6f, 7.5f, -2.4f) : Vector3.Zero;
		_lidSpin = new Vector3(-7f, 1.5f, 2.2f);

		_sparks.Amount = 70 + 48 * _rarity;
		_sparksFlow.Color = Hot(_tint, 1.5f);
		_sparksFlow.InitialVelocityMax = 7f + 1.2f * _rarity;
		_sparks.Restart();
		_sparks.Emitting = true;

		_glitterFlow.Color = Hot(_tint, 1.3f);
		_glitter.Emitting = _rarity >= 3;

		Burst?.Invoke(_rarity);
	}

	/// <summary>A cor mais clara e mais forte, para o que brilha.</summary>
	private static Color Hot(Color color, float gain)
	{
		Color hot = color.Lerp(Colors.White, 0.25f) * gain;
		hot.A = 1f;
		return hot;
	}

	// ------------------------------------------------------------------ por quadro

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_clock += dt;
		// O tranco: o palco segura um instante no começo da abertura.
		if (_freeze > 0f)
		{
			_freeze -= dt;
			dt = 0f;
		}
		_t += dt;
		_kick += dt;
		_pulse += dt;
		_shake *= Mathf.Exp(-5.5f * dt);

		switch (_phase)
		{
			case Phase.Falling: Fall(); break;
			case Phase.Idle: Idle(); break;
			case Phase.Charging:
				Shake(Mathf.Clamp(_t / ChargeTime, 0f, 1f));
				if (_t >= ChargeTime)
				{
					if (_rarity >= 0) Open();
					else _phase = Phase.Holding;
				}
				break;
			case Phase.Holding: Shake(1f); break;
			case Phase.Open: Opened(dt); break;
		}

		Frame(dt);
	}

	private void Fall()
	{
		float k = Mathf.Clamp(_t / FallTime, 0f, 1f);
		_pivot.Position = new Vector3(0f, FallHeight * (1f - k * k), 0f);
		Apply(0f);
		if (k < 1f) return;

		_phase = Phase.Idle;
		_t = 0f;
		_kick = 0f;
		_shake = 0.22f;
		_dust.Restart();
		_dust.Emitting = true;
		Landed?.Invoke();
	}

	private void Idle()
	{
		_pivot.Position = Vector3.Zero;
		_pivot.Rotation = new Vector3(0f, Yaw + 0.1f * Mathf.Sin(_clock * 0.55f), 0f);
		Squash();
		Apply(0f);
	}

	/// <summary>O amassado do impacto: uma mola amortecida (a caixa achata e volta).</summary>
	private void Squash()
	{
		float s = Mathf.Exp(-9f * _kick) * Mathf.Cos(24f * _kick);
		_pivot.Scale = new Vector3(1f + 0.09f * s, 1f - 0.14f * s, 1f + 0.09f * s);
	}

	/// <summary>A carga, de 0 a 1: a caixa pula e sacode cada vez mais, a
	/// tampa bate, e a luz sobe.</summary>
	private void Shake(float k)
	{
		float force = k * k;
		float t = _clock;
		_pivot.Position = new Vector3(
			Mathf.Sin(t * 71f) * 0.022f * force,
			Mathf.Abs(Mathf.Sin(t * (11f + 26f * k))) * 0.05f * force,
			Mathf.Sin(t * 53f + 1.7f) * 0.018f * force);
		_pivot.Rotation = new Vector3(
			Mathf.Sin(t * 47f) * 0.035f * force,
			Yaw + Mathf.Sin(t * 31f) * 0.05f * force,
			Mathf.Sin(t * 59f + 0.6f) * 0.045f * force);
		_pivot.Scale = Vector3.One * (1f + 0.035f * force);
		_lid.Transform = _lidRest * new Transform3D(new Basis(Vector3.Right, -Mathf.Abs(Mathf.Sin(t * 38f)) * 0.07f * force), Vector3.Zero);
		Apply(k);
	}

	private void Opened(float dt)
	{
		_pivot.Position = Vector3.Zero;
		_pivot.Rotation = new Vector3(0f, Yaw + 0.06f * Mathf.Sin(_clock * 0.5f), 0f);
		Squash();

		if (_lidSpeed != Vector3.Zero)
		{
			// A tampa voa, girando, e some de vista.
			_lidSpeed += new Vector3(0f, -9f, 0f) * dt;
			_lid.Position += _lidSpeed * dt;
			_lid.Rotation += _lidSpin * dt;
			if (_t > 2.2f) _lid.Visible = false;
		}
		else
		{
			// Salta na dobradiça: passa do ponto e volta.
			float k = Mathf.Clamp(_t / 0.34f, 0f, 1f);
			float back = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);
			_lid.Transform = _lidRest * new Transform3D(new Basis(Vector3.Right, -Mathf.DegToRad(108f) * back), Vector3.Zero);
		}
	}

	/// <summary>A luz da caixa parada e carregando (<paramref name="charge"/> de 0 a 1).</summary>
	private void Apply(float charge)
	{
		if (_phase == Phase.Open) return;
		float force = charge * charge;
		// No fim da carga a cor da raridade vaza pela junta — se o servidor já disse qual é.
		Color color = _rarity >= 0 ? Neutral.Lerp(UiTokens.Rarity[_rarity], Mathf.SmoothStep(0.5f, 1f, charge)) : Neutral;
		_tint = color;
		// Parada, respira a cada 2 s (o pulso do zumbido); carregando, cada vez mais depressa.
		float breathe = 0.5f + 0.5f * Mathf.Sin(_clock * (Mathf.Pi + 14f * force));
		Heat = force;
		Light(color, 1.15f + 0.6f * breathe + 6.5f * force, 0.25f + 0.25f * breathe + 2.6f * force, 0.22f * force);
	}

	private void Light(Color color, float emission, float inner, float rays)
	{
		_lightMat.Emission = color;
		_lightMat.EmissionEnergyMultiplier = emission;
		_logoMat.SetShaderParameter("tint", color);
		_logoMat.SetShaderParameter("energy", 0.9f + emission * 0.7f);
		_coreMat.Emission = color.Lerp(Colors.White, 0.35f);
		_coreMat.EmissionEnergyMultiplier = emission * 1.6f;
		_inner.LightColor = color;
		_inner.LightEnergy = inner;
		_raysMat.SetShaderParameter("tint", color);
		_raysMat.SetShaderParameter("power", rays);
	}

	/// <summary>O que roda todo quadro: a câmera, o feixe, o anel e o clarão.</summary>
	private void Frame(float dt)
	{
		bool open = _phase == Phase.Open;
		float o = open ? _t : 0f;
		int rarity = Mathf.Max(_rarity, 0);

		// A câmera chega perto na carga, leva o tranco da abertura e sobe para o prêmio.
		float charge = _phase == Phase.Charging ? Mathf.Clamp(_t / ChargeTime, 0f, 1f) : _phase == Phase.Holding ? 1f : 0f;
		_lookY = Mathf.Lerp(_lookY, open ? LookOpen : LookIdle, 1f - Mathf.Exp(-(open ? 3.2f : 6f) * dt));
		Vector3 at = CameraHome + new Vector3(0f, -0.12f * charge, -0.55f * charge * charge)
			+ (open ? new Vector3(0f, 0.25f, 0.55f) * (1f - Mathf.Exp(-4f * o)) : Vector3.Zero)
			+ new Vector3(Mathf.Sin(_clock * 67f), Mathf.Sin(_clock * 53f + 1.3f), 0f) * 0.07f * _shake;
		_camera.LookAtFromPosition(at, new Vector3(0f, _lookY, 0f));
		_raysMat.SetShaderParameter("turn", _clock * 0.22f);

		if (_warm > 0 && --_warm == 0) _glitter.Emitting = false;

		if (!open)
		{
			// Durante o aquecimento o feixe é desenhado, apagado (soma zero).
			_beams.Visible = _warm > 0;
			_beams.Scale = Vector3.One;
			_beamWide.SetShaderParameter("power", 0f);
			_beamCore.SetShaderParameter("power", 0f);
			_flash.LightEnergy = 0f;
			_ringMat.SetShaderParameter("power", _phase == Phase.Idle ? 0.5f * Mathf.Exp(-5f * _kick) : 0f);
			_ringMat.SetShaderParameter("radius", Mathf.Clamp(_kick * 1.6f, 0f, 1f));
			_ringMat.SetShaderParameter("tint", new Color(0.6f, 0.7f, 0.9f));
			_ring2Mat.SetShaderParameter("power", 0f);
			_poolMat.SetShaderParameter("tint", _tint);
			_poolMat.SetShaderParameter("power", 0.05f + 0.5f * charge * charge);
			_env.GlowIntensity = 0.8f + 0.35f * charge * charge;
			_wash.LightColor = new Color(0.5f, 0.65f, 1f).Lerp(_tint, charge * charge);
			_wash.LightEnergy = WashEnergy + 0.8f * charge * charge;
			_embersFlow.Color = Hot(_tint, 0.7f);
			return;
		}

		// Aberta: tudo na cor do prêmio, e mais de tudo quanto mais raro.
		float grade = 1f + 0.15f * rarity;
		// O estouro da abertura e, por cima, o do segundo pulso.
		float second = Mathf.Exp(-4f * _pulse);
		float pop = Mathf.Exp(-3.2f * o) + 0.7f * second;
		Heat = 0.35f + pop;
		Color hot = Hot(_tint, 1f);
		float breathe = 0.5f + 0.5f * Mathf.Sin(_clock * 2.4f);

		_lightMat.Emission = _tint;
		_lightMat.EmissionEnergyMultiplier = (2.6f + 0.8f * breathe + 7f * pop) * grade;
		_logoMat.SetShaderParameter("tint", _tint);
		_logoMat.SetShaderParameter("energy", (2.8f + 0.6f * breathe + 5f * pop) * grade);
		_coreMat.Emission = hot;
		_coreMat.EmissionEnergyMultiplier = (4.5f + 12f * pop) * grade;
		_inner.LightColor = _tint;
		_inner.LightEnergy = (2.2f + 7f * pop) * grade;
		_flash.LightColor = hot;
		_flash.LightEnergy = 20f * (Mathf.Exp(-7f * o) + 0.6f * Mathf.Exp(-7f * _pulse)) * grade;
		_key.LightEnergy = KeyEnergy - 6f * Mathf.Clamp(1f - pop, 0f, 1f);

		_beams.Visible = true;
		float rise = 1f - Mathf.Pow(1f - Mathf.Clamp(o / 0.22f, 0f, 1f), 3f);
		_beams.Scale = new Vector3(1f + 0.5f * pop, Mathf.Max(rise, 0.001f), 1f + 0.5f * pop);
		_beamWide.SetShaderParameter("tint", _tint);
		_beamWide.SetShaderParameter("power", (0.32f + 0.08f * breathe + 0.8f * pop) * grade);
		_beamCore.SetShaderParameter("tint", hot);
		_beamCore.SetShaderParameter("power", (1.0f + 1.8f * pop) * grade);

		_raysMat.SetShaderParameter("tint", _tint);
		_raysMat.SetShaderParameter("power", (0.26f * (1f - Mathf.Exp(-5f * o)) + 0.45f * pop) * grade);
		_ringMat.SetShaderParameter("tint", hot);
		_ringMat.SetShaderParameter("power", 2.2f * grade);
		_ringMat.SetShaderParameter("radius", 1f - Mathf.Exp(-2.6f * o));
		_ring2Mat.SetShaderParameter("tint", hot);
		_ring2Mat.SetShaderParameter("power", _pulse < 3f ? 2.6f * grade : 0f);
		_ring2Mat.SetShaderParameter("radius", 1f - Mathf.Exp(-2.2f * _pulse));
		_poolMat.SetShaderParameter("tint", _tint);
		_poolMat.SetShaderParameter("power", (0.28f + 0.08f * breathe + 0.7f * pop) * grade);
		_env.GlowIntensity = 0.9f + 0.6f * pop + 0.05f * rarity;
		_wash.LightColor = _tint;
		_wash.LightEnergy = (WashEnergy + 0.4f * breathe + 3.5f * pop) * grade;
		_embersFlow.Color = Hot(_tint, 1.2f);
	}
}
