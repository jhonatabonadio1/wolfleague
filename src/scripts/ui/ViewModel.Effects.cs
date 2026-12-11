using Godot;
using System.Collections.Generic;

/// <summary>
/// O que o tiro solta na tela: o clarão no cano (com a luz que ele joga
/// em volta), o ferrolho que recua e a cápsula que salta. Tudo enfeite,
/// com sorteio próprio — nada aqui mexe no sorteio do jogo.
///
/// O clarão foi refeito em 11/12 (Jhon: "melhore os efeitos de tiro das
/// armas... iluminação dos tiros... mais padrão AAA"). Era uma estrela de
/// três planos com um degradê redondo, igual em todo disparo, e uma luz que
/// acendia e apagava de uma vez. Agora:
///
/// - a **estrela**: uma de quatro formas desenhadas aqui (miolo branco,
///   pontas tortas que afinam, borda laranja), sorteada, girada e de tamanho
///   diferente a cada tiro, que abre e apaga dentro de <see cref="FlashLife"/>;
/// - o **halo**: um brilho largo e fraco por trás, que é o que o brilho da
///   tela (glow) espalha;
/// - as **línguas**: duas chamas compridas em cruz ao longo do cano, que dão
///   corpo ao clarão visto de lado;
/// - a **luz**: acende forte e cai em curva (<see cref="FlashLightLife"/>),
///   em vez de ligar e desligar: ilumina a arma, as mãos e a sala;
/// - a fumaça e as faíscas soltas no mundo (<see cref="ImpactFx.MuzzleSmoke"/>,
///   quem chama é a arma) e a cápsula, que agora quica no chão.
/// </summary>
public partial class ViewModel
{
	/// <summary>Quanto tempo a cápsula fica antes de sumir, e quantas ao mesmo tempo.</summary>
	private const float CasingLife = 2.4f;
	private const int MaxCasings = 18;

	/// <summary>A luz do disparo: força no pico, alcance (m) e quanto leva para apagar (s).</summary>
	[ExportGroup("Clarão do tiro")]
	[Export] public float FlashLightEnergy = 3.6f;
	[Export] public float FlashLightRange = 9f;
	[Export] public float FlashLightLife = 0.09f;

	/// <summary>O tamanho da estrela do clarão (m) e quanto as cores passam do
	/// branco da tela (é o que o brilho espalha).</summary>
	[Export] public float FlashSize = 0.2f;
	[Export] public float FlashHeat = 2.4f;

	private const int FlashShapes = 4;

	private Node3D _flash;
	private MeshInstance3D _flashStar, _flashHaze;
	private readonly MeshInstance3D[] _flashTongues = new MeshInstance3D[2];
	private StandardMaterial3D _starMaterial, _hazeMaterial, _tongueMaterial;
	private readonly Texture2D[] _starShapes = new Texture2D[FlashShapes];
	private OmniLight3D _flashLight;
	private float _flashAge = 10f, _flashScale = 1f;
	private GameRandom _fx;

	private sealed class Casing
	{
		public MeshInstance3D Node;
		public Vector3 Velocity;
		public Vector3 Spin;
		public Vector3 Scale;
		public float Age;
		public float Floor;
		public bool Resting;
	}

	private readonly List<Casing> _casings = new();
	private static Mesh _casingMesh;
	private static Material _brass;
	private static Material _shell;

	private void BuildEffects()
	{
		_fx = MatchRandom.Stream("arma-na-mao");

		for (int i = 0; i < FlashShapes; i++) _starShapes[i] = StarTexture(i);
		_starMaterial = Glowing(_starShapes[0]);
		_hazeMaterial = Glowing(HazeTexture());
		_tongueMaterial = Glowing(TongueTexture());

		_flash = new Node3D { Visible = false };
		_flashHaze = Sheet(new QuadMesh { Size = Vector2.One * FlashSize * 2.3f }, _hazeMaterial);
		_flashStar = Sheet(new QuadMesh { Size = Vector2.One * FlashSize }, _starMaterial);
		_flash.AddChild(_flashHaze);
		_flash.AddChild(_flashStar);
		for (int i = 0; i < 2; i++)
		{
			// Ao longo do cano (o X da folha vira o −Z), uma deitada e uma em pé.
			float length = FlashSize * 1.7f;
			_flashTongues[i] = Sheet(new QuadMesh { Size = new Vector2(length, FlashSize * 0.5f), CenterOffset = new Vector3(length * 0.5f, 0, 0) }, _tongueMaterial);
			_flashTongues[i].RotationDegrees = new Vector3(i * 90f, 90f, 0f);
			_flash.AddChild(_flashTongues[i]);
		}
		AddChild(_flash);

		_flashLight = new OmniLight3D
		{
			LightColor = FlashColor,
			LightEnergy = FlashLightEnergy,
			OmniRange = FlashLightRange,
			OmniAttenuation = 1.3f,
			LightSpecular = 0.35f,
			ShadowEnabled = false,
			Visible = false
		};
		AddChild(_flashLight);
	}

	private static MeshInstance3D Sheet(Mesh mesh, Material material) => new()
	{
		Mesh = mesh,
		MaterialOverride = material,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
	};

	/// <summary>Luz somada, sem sombra nem névoa, dos dois lados.</summary>
	private static StandardMaterial3D Glowing(Texture2D texture) => new()
	{
		AlbedoTexture = texture,
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		BlendMode = BaseMaterial3D.BlendModeEnum.Add,
		CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		DisableReceiveShadows = true,
		DisableFog = true
	};

	/// <summary>Do branco do miolo ao laranja da borda, pela força da chama.</summary>
	private static Color Flame(float heat)
	{
		var edge = new Color(1f, 0.42f, 0.1f);
		var body = new Color(1f, 0.8f, 0.42f);
		Color tint = heat < 0.5f ? edge.Lerp(body, heat * 2f) : body.Lerp(Colors.White, (heat - 0.5f) * 2f);
		return new Color(tint.R, tint.G, tint.B, Mathf.Clamp(heat * 1.25f, 0f, 1f));
	}

	/// <summary>Uma estrela de chama: o miolo e cinco a sete pontas tortas, de
	/// comprimentos diferentes, comidas por ruído — nenhuma igual à outra.</summary>
	private static Texture2D StarTexture(int variant)
	{
		const int side = 96;
		var rng = new RandomNumberGenerator { Seed = (ulong)(5150 + variant * 77) };
		var noise = new FastNoiseLite { Seed = 60 + variant, NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.09f };
		int points = rng.RandiRange(5, 7);
		var angle = new float[points];
		var reach = new float[points];
		var sharp = new float[points];
		for (int i = 0; i < points; i++)
		{
			angle[i] = Mathf.Tau * i / points + rng.RandfRange(-0.35f, 0.35f);
			reach[i] = rng.RandfRange(0.2f, 0.5f);
			sharp[i] = rng.RandfRange(9f, 38f);
		}

		Image image = Image.CreateEmpty(side, side, true, Image.Format.Rgba8);
		for (int y = 0; y < side; y++)
		for (int x = 0; x < side; x++)
		{
			float px = (x + 0.5f) / side * 2f - 1f, py = (y + 0.5f) / side * 2f - 1f;
			float r = Mathf.Sqrt(px * px + py * py), a = Mathf.Atan2(py, px);
			float heat = Mathf.Exp(-r * r / 0.05f) * 1.2f;
			for (int i = 0; i < points; i++)
			{
				float lobe = Mathf.Pow(Mathf.Max(Mathf.Cos(a - angle[i]), 0f), sharp[i]);
				heat += lobe * Mathf.Exp(-r / reach[i]) * 1.5f;
			}
			heat *= 0.72f + 0.4f * noise.GetNoise2D(x, y);
			heat *= 1f - Mathf.SmoothStep(0.78f, 1f, r);
			image.SetPixel(x, y, Flame(Mathf.Clamp(heat, 0f, 1f)));
		}
		image.GenerateMipmaps();
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>A língua de fogo vista de lado: grossa na boca do cano, afina e
	/// se desfaz para a frente.</summary>
	private static Texture2D TongueTexture()
	{
		const int width = 96, height = 32;
		var noise = new FastNoiseLite { Seed = 91, NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.07f };
		Image image = Image.CreateEmpty(width, height, true, Image.Format.Rgba8);
		for (int y = 0; y < height; y++)
		for (int x = 0; x < width; x++)
		{
			float along = (x + 0.5f) / width, across = (y + 0.5f) / height * 2f - 1f;
			float girth = 0.08f + 0.42f * Mathf.Pow(1f - along, 0.7f) * Mathf.SmoothStep(0f, 0.12f, along);
			float heat = Mathf.Exp(-across * across / (girth * girth)) * Mathf.Pow(1f - along, 0.55f);
			heat *= 0.7f + 0.45f * noise.GetNoise2D(x * 1.4f, y * 2.2f);
			heat *= Mathf.SmoothStep(0f, 0.05f, along);
			image.SetPixel(x, y, Flame(Mathf.Clamp(heat, 0f, 1f)));
		}
		image.GenerateMipmaps();
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>O halo: um brilho redondo e fraco, quente.</summary>
	private static Texture2D HazeTexture() => new GradientTexture2D
	{
		Gradient = new Gradient
		{
			Offsets = new[] { 0f, 0.3f, 1f },
			Colors = new[] { new Color(1f, 0.85f, 0.6f, 0.5f), new Color(1f, 0.6f, 0.25f, 0.16f), new Color(1f, 0.4f, 0.1f, 0f) }
		},
		Fill = GradientTexture2D.FillEnum.Radial,
		FillFrom = new Vector2(0.5f, 0.5f),
		FillTo = new Vector2(1f, 0.5f),
		Width = 64,
		Height = 64
	};

	private void FireEffects()
	{
		_boltKick = 1f;

		if (_muzzle != null)
		{
			_flash.Position = ToLocal(_muzzle.GlobalPosition) + new Vector3(0, 0, -0.03f);
			// Cada disparo é um clarão diferente: outra forma, outro giro, outro
			// tamanho — e, de vez em quando, um fraco (a rajada pisca, não carimba).
			_starMaterial.AlbedoTexture = _starShapes[_fx.Index(FlashShapes)];
			_flashStar.RotationDegrees = new Vector3(0, 0, _fx.Range(0f, 360f));
			_flashScale = _fx.Chance(0.14f) ? _fx.Range(0.5f, 0.7f) : _fx.Range(0.85f, 1.3f);
			for (int i = 0; i < 2; i++)
				_flashTongues[i].Scale = new Vector3(_fx.Range(0.7f, 1.25f), _fx.Range(0.75f, 1.2f), 1f);
			_flashAge = 0f;
			_flash.Visible = true;
			_flashLight.Position = _flash.Position + new Vector3(0, 0, -0.1f);
			_flashLight.LightColor = FlashColor;
			_flashLight.OmniRange = FlashLightRange;
			_flashLight.Visible = true;
			AnimateFlash();
		}

		// A escopeta só cospe o cartucho na bombeada.
		if (_pump != null) _pumpTime = 0f;
		else EjectCasing();
	}

	/// <summary>O clarão abre e apaga dentro de <see cref="FlashLife"/>; a luz
	/// cai em curva até <see cref="FlashLightLife"/>, um pouco depois dele.</summary>
	private void AnimateFlash()
	{
		float t = Mathf.Clamp(_flashAge / Mathf.Max(FlashLife, 0.001f), 0f, 1f);
		float fade = 1f - t * t;
		var hot = new Color(FlashColor.R * FlashHeat, FlashColor.G * FlashHeat, FlashColor.B * FlashHeat, fade);
		_starMaterial.AlbedoColor = hot;
		_tongueMaterial.AlbedoColor = new Color(hot.R, hot.G, hot.B, fade * 0.85f);
		_hazeMaterial.AlbedoColor = new Color(FlashColor.R * 1.4f, FlashColor.G * 1.4f, FlashColor.B * 1.4f, fade);
		_flash.Scale = Vector3.One * _flashScale * (0.7f + 0.5f * t);

		float l = Mathf.Clamp(_flashAge / Mathf.Max(FlashLightLife, 0.001f), 0f, 1f);
		_flashLight.LightEnergy = FlashLightEnergy * _flashScale * (1f - l) * (1f - l);
	}

	private void UpdateEffects(float dt)
	{
		if (_flashLight.Visible)
		{
			_flashAge += dt;
			if (_flashAge >= FlashLife) _flash.Visible = false;
			if (_flashAge >= Mathf.Max(FlashLightLife, FlashLife)) _flashLight.Visible = false;
			else AnimateFlash();
		}

		for (int i = _casings.Count - 1; i >= 0; i--)
		{
			Casing c = _casings[i];
			c.Age += dt;
			if (c.Age > CasingLife || !IsInstanceValid(c.Node))
			{
				if (IsInstanceValid(c.Node)) c.Node.QueueFree();
				_casings.RemoveAt(i);
				continue;
			}

			// No fim encolhe até sumir, em vez de piscar fora.
			float left = CasingLife - c.Age;
			if (left < 0.3f) c.Node.Scale = c.Scale * Mathf.Max(left / 0.3f, 0.01f);
			if (c.Resting) continue;

			c.Velocity += Vector3.Down * 9.8f * dt;
			Vector3 at = c.Node.GlobalPosition + c.Velocity * dt;
			// Bate no chão: quica baixo, perde o giro e, devagar, deita.
			if (at.Y < c.Floor && c.Velocity.Y < 0f)
			{
				at.Y = c.Floor;
				if (c.Velocity.Y > -1.1f)
				{
					c.Resting = true;
					c.Node.GlobalPosition = at;
					c.Node.Rotation = new Vector3(Mathf.Pi * 0.5f, c.Node.Rotation.Y, 0f);
					continue;
				}
				c.Velocity = new Vector3(c.Velocity.X * 0.5f, -c.Velocity.Y * 0.34f, c.Velocity.Z * 0.5f);
				c.Spin *= 0.55f;
			}
			c.Node.GlobalPosition = at;
			c.Node.Rotation += c.Spin * dt;
		}
	}

	/// <summary>Uma cápsula saltando da janela de ejeção, para a direita
	/// e para cima. Voa solta do corpo (não acompanha a câmera).</summary>
	private void EjectCasing()
	{
		Node3D port = _held?.GetNodeOrNull<Node3D>(WeaponModel.EjectName);
		if (port == null || !Visible || !IsInsideTree()) return;

		_casingMesh ??= new CylinderMesh { TopRadius = 0.0045f, BottomRadius = 0.0045f, Height = 0.024f, RadialSegments = 6, Rings = 0 };
		_brass ??= new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.6f, 0.22f), Metallic = 0.9f, Roughness = 0.3f };
		_shell ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.1f, 0.08f), Roughness = 0.6f };
		bool shotgun = _pump != null;

		if (_casings.Count >= MaxCasings)
		{
			if (IsInstanceValid(_casings[0].Node)) _casings[0].Node.QueueFree();
			_casings.RemoveAt(0);
		}

		var node = new MeshInstance3D
		{
			Mesh = _casingMesh,
			MaterialOverride = shotgun ? _shell : _brass,
			TopLevel = true,
			Scale = shotgun ? new Vector3(2f, 2.2f, 2f) : Vector3.One,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(node);
		node.GlobalPosition = port.GlobalPosition;

		// O chão debaixo da janela de ejeção: é nele que a cápsula quica.
		float floor = float.MinValue;
		var down = PhysicsRayQueryParameters3D.Create(port.GlobalPosition, port.GlobalPosition + Vector3.Down * 4f);
		down.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
		var ground = GetWorld3D().DirectSpaceState.IntersectRay(down);
		if (ground.Count > 0 && ((Vector3)ground["normal"]).Y > 0.5f) floor = ((Vector3)ground["position"]).Y + 0.006f;

		Basis view = _camera.GlobalTransform.Basis;
		_casings.Add(new Casing
		{
			Node = node,
			Scale = node.Scale,
			Floor = floor,
			Velocity = _body.Velocity + view.X * _fx.Range(1.5f, 2.3f) + view.Y * _fx.Range(1.1f, 1.8f) + view.Z * _fx.Range(0.1f, 0.5f),
			Spin = new Vector3(_fx.Range(-18f, 18f), _fx.Range(-6f, 6f), _fx.Range(-18f, 18f))
		});
	}
}
