using Godot;

/// <summary>
/// O cenário do palco da caixa (<see cref="LootStage"/>): o ar, a câmera, o
/// piso, a parede, as luzes e a caixa vestida.
///
/// O que faz a imagem parecer de verdade (Jhon, 11/12: "padrão AAA+, com
/// textura, gráfico e fx melhorados, mais realistas e bonitos"):
/// - **o metal tem o que refletir**: um céu de estúdio, que não aparece,
///   dá ao aço, ao latão e ao verniz da tinta os painéis de luz que eles
///   espelham;
/// - **a caixa encosta no chão**: sombra de contato (oclusão de ambiente) e
///   o piso polido espelhando a caixa e as luzes dela (reflexo de tela);
/// - **a lente**: o fundo fica fora de foco, as beiras da tela escurecem;
/// - **o relevo fino**: casca de laranja na tinta e escovado no metal,
///   lidos de um ruído (o modelo não tem textura desenhada).
///
/// O reflexo no piso, o desfoque e a névoa em volume saem com a qualidade
/// dos efeitos em Baixa (<c>Settings.Values.Quality</c>).
/// </summary>
public partial class LootStage
{
	private NoiseTexture2D _grain, _relief;
	private ShaderMaterial _floorMat, _wallMat;
	private OmniLight3D _wash, _logoLight;
	private ShaderMaterial _logoHalo;
	private SpotLight3D _logoBeam;
	/// <summary>As pinturas da tampa: é nelas que mora o forro, que a luz de dentro acende.</summary>
	private readonly System.Collections.Generic.List<ShaderMaterial> _lidPaints = new();
	private SpotLight3D _key;
	private FogMaterial _mistMat;

	/// <summary>Os efeitos caros estão ligados (qualidade Média ou Alta).</summary>
	private bool _rich = true;

	private const float KeyEnergy = 13f, WashEnergy = 2.4f;
	private static readonly Color CoolLight = new(0.34f, 0.56f, 1f);

	private void BuildWorld()
	{
		_rich = Settings.Values.Quality > 0;

		_env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = new Color(0.008f, 0.011f, 0.02f),
			// O céu de estúdio: só para a luz de ambiente e para os reflexos.
			Sky = new Sky { SkyMaterial = Shaded(StudioSkyCode), RadianceSize = Sky.RadianceSizeEnum.Size256 },
			AmbientLightSource = Godot.Environment.AmbientSource.Sky,
			AmbientLightEnergy = 0.42f,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
			TonemapMode = Godot.Environment.ToneMapper.Aces,
			TonemapWhite = 6f,
			GlowEnabled = true,
			GlowIntensity = 0.7f,
			GlowStrength = 1.0f,
			GlowBloom = 0.02f,
			GlowHdrThreshold = 1.0f,
			GlowHdrScale = 2f,
			GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
			// A sombra de contato: a caixa pesa no chão e as ferragens na caixa.
			SsaoEnabled = true,
			SsaoRadius = 0.7f,
			SsaoIntensity = 2.6f,
			SsaoPower = 1.6f,
			// O piso polido espelha a caixa e as luzes dela.
			SsrEnabled = _rich,
			SsrMaxSteps = 96,
			SsrFadeIn = 0.1f,
			SsrFadeOut = 3f,
			SsrDepthTolerance = 0.3f,
			AdjustmentEnabled = true,
			AdjustmentContrast = 1.07f,
			AdjustmentSaturation = 1.08f,
			// A névoa: quase nada no ar, só o bastante para as luzes desenharem
			// os cones delas. (Mais que isto e a abertura lavava a tela inteira.)
			VolumetricFogEnabled = true,
			VolumetricFogDensity = 0.005f,
			VolumetricFogAlbedo = Colors.White,
			VolumetricFogAnisotropy = 0.6f,
			VolumetricFogLength = 22f,
			VolumetricFogAmbientInject = 0f,
			VolumetricFogTemporalReprojectionEnabled = true
		};
		// O brilho largo: os níveis de cima espalham a luz pela tela.
		for (int level = 0; level < 7; level++) _env.SetGlowLevel(level, level is >= 1 and <= 5 ? 1f : 0f);
		_view.AddChild(new WorldEnvironment { Environment = _env });

		_camera = new Camera3D { Fov = 32f, Position = CameraHome, Current = true };
		// A lente: a caixa em foco, a parede e o fundo do piso desfocados.
		if (_rich)
			_camera.Attributes = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarDistance = 8.5f, DofBlurFarTransition = 7f, DofBlurAmount = 0.06f };
		_view.AddChild(_camera);

		// O grão: um ruído só, que o piso, a parede, a pintura e os feixes leem
		// em escalas diferentes. E o relevo: o mesmo tipo de ruído, como mapa de
		// normal, para a casca de laranja da tinta, o escovado do metal e o
		// polimento do piso.
		_grain = new NoiseTexture2D
		{
			Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
			Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.022f, FractalOctaves = 4 }
		};
		_relief = new NoiseTexture2D
		{
			Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, AsNormalMap = true, BumpStrength = 5f,
			Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.05f, FractalOctaves = 3 }
		};

		// O piso (na camada 2: a luz de recorte não o alcança, senão pintava uma poça azul nele).
		_floorMat = Shaded(FloorCode);
		_floorMat.SetShaderParameter("grain", _grain);
		_floorMat.SetShaderParameter("relief", _relief);
		_view.AddChild(new MeshInstance3D { Layers = 2, Mesh = new PlaneMesh { Size = new Vector2(40f, 40f) }, MaterialOverride = _floorMat });

		// A parede do fundo, lá atrás. Uma luz a lava, e na abertura essa luz toma a cor do prêmio.
		_wallMat = Shaded(WallCode);
		_wallMat.SetShaderParameter("grain", _grain);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(34f, 12f) }, MaterialOverride = _wallMat,
			Position = new Vector3(0f, 6f, -9f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		_wash = new OmniLight3D { Position = new Vector3(0f, 3.2f, -6.2f), OmniRange = 12f, LightEnergy = WashEnergy, LightColor = CoolLight, LightVolumetricFogEnergy = 0f };
		_view.AddChild(_wash);

		// A luz principal, de cima e da frente, com sombra macia; duas de recorte
		// por trás (fria de um lado, quente do outro: é a quente que acende o
		// latão); e o preenchimento.
		_key = new SpotLight3D
		{
			Position = new Vector3(-1.4f, 5.2f, 3.4f), SpotRange = 14f, SpotAngle = 34f, SpotAngleAttenuation = 2.6f,
			LightEnergy = KeyEnergy, LightColor = new Color(1f, 0.95f, 0.88f), ShadowEnabled = true, ShadowBlur = 1.6f,
			LightSize = _rich ? 0.3f : 0f, LightVolumetricFogEnergy = 0.35f
		};
		_view.AddChild(_key);
		_key.LookAtFromPosition(_key.Position, new Vector3(0f, 0.3f, 0f));

		var rim = new SpotLight3D
		{
			Position = new Vector3(2.6f, 3.2f, -3.2f), SpotRange = 12f, SpotAngle = 30f,
			LightEnergy = 10f, LightColor = new Color(0.42f, 0.6f, 1f), LightCullMask = 1, LightVolumetricFogEnergy = 0f
		};
		_view.AddChild(rim);
		rim.LookAtFromPosition(rim.Position, new Vector3(0f, 0.5f, 0f));

		var warm = new SpotLight3D
		{
			Position = new Vector3(-3.2f, 2.4f, -2.2f), SpotRange = 11f, SpotAngle = 28f,
			LightEnergy = 5f, LightColor = new Color(1f, 0.74f, 0.46f), LightCullMask = 1, LightVolumetricFogEnergy = 0f
		};
		_view.AddChild(warm);
		warm.LookAtFromPosition(warm.Position, new Vector3(0f, 0.5f, 0f));

		var fill = new OmniLight3D { Position = new Vector3(2.4f, 1.2f, 3f), OmniRange = 9f, LightEnergy = 1.6f, LightColor = new Color(0.75f, 0.84f, 1f), LightVolumetricFogEnergy = 0f };
		_view.AddChild(fill);

		// A bruma rente ao chão: uma camada baixa de névoa que as luzes da caixa pintam.
		if (_rich)
		{
			_mistMat = new FogMaterial { Density = 0.045f, Albedo = new Color(0.8f, 0.86f, 1f), HeightFalloff = 2.2f, EdgeFade = 0.5f };
			_view.AddChild(new FogVolume { Shape = RenderingServer.FogVolumeShape.Box, Size = new Vector3(18f, 1.2f, 14f), Position = new Vector3(0f, 0.6f, -1f), Material = _mistMat });
		}

		// Por cima de tudo: as beiras da tela escurecem.
		var vignette = new ColorRect { Material = new ShaderMaterial { Shader = new Shader { Code = VignetteCode } }, MouseFilter = MouseFilterEnum.Ignore };
		AddChild(vignette);
		vignette.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	private void BuildCrate()
	{
		_pivot = new Node3D { Rotation = new Vector3(0f, Yaw, 0f) };
		_view.AddChild(_pivot);

		_lightMat = Shaded(LightCode);
		LightMat(Neutral, 3f);
		_coreMat = Shaded(CoreCode);
		_coreMat.SetShaderParameter("grain", _grain);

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
		// O halo do lobo da frente: a luz dele espalhada na placa, quando acende.
		_logoHalo = Shaded(HaloCode);
		_pivot.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(1.5f, 1.5f) }, MaterialOverride = _logoHalo,
			Position = new Vector3(0f, 0.29f, 0.4515f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		_lid.AddChild(Logo(0.2f, _lidRest.AffineInverse() * new Vector3(0f, 0.826f, 0f), new Vector3(-Mathf.Pi / 2f, 0f, 0f)));

		// A luz de dentro da caixa: ilumina o chão e a tampa na cor do prêmio.
		_inner = new OmniLight3D { Position = new Vector3(0f, 0.75f, 0f), OmniRange = 5f, LightEnergy = 0f, LightColor = Neutral, LightVolumetricFogEnergy = 0.5f };
		_pivot.AddChild(_inner);

		// A luz do lobo da frente: acende com ele a placa em volta...
		_logoLight = new OmniLight3D { Position = new Vector3(0f, 0.29f, 0.62f), OmniRange = 1.2f, OmniAttenuation = 1.6f, LightEnergy = 0f, LightColor = Neutral, LightVolumetricFogEnergy = 0f };
		_pivot.AddChild(_logoLight);
		// ...e o facho que sai dele para a frente e para o chão: o lobo aceso ilumina, como uma
		// lanterna, o piso diante da caixa (que o espelha) e o ar na frente dela.
		_logoBeam = new SpotLight3D
		{
			Position = new Vector3(0f, 0.29f, 0.5f), Rotation = new Vector3(-0.42f, Mathf.Pi, 0f),
			SpotRange = 3.6f, SpotAngle = 44f, SpotAngleAttenuation = 1.4f, SpotAttenuation = 1.2f,
			LightEnergy = 0f, LightColor = Neutral, LightVolumetricFogEnergy = 3f
		};
		_pivot.AddChild(_logoBeam);
	}

	public const string LogoPath = "res://src/assets/ui/icones/wolf.png";

	private MeshInstance3D Logo(float size, Vector3 at, Vector3 turn) => new()
	{
		Mesh = new QuadMesh { Size = new Vector2(size, size) },
		MaterialOverride = _logoMat,
		Position = at,
		Rotation = turn,
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
	};

	/// <summary>A matéria de cada material do modelo: a cor da peça, a do
	/// metal por baixo dela, o quanto é metal, o quanto é áspero, o verniz por
	/// cima (tinta de carro), e a fotografia que a veste (<see cref="Skins"/>):
	/// qual, quantos ladrilhos por metro, a força do relevo dela, o quanto a
	/// tinta lasca onde a foto lascou e o quanto a aspereza varia com a dela.
	/// A foto do inventário sai de <c>src/tools/caixa/caixa.py</c>, com cores
	/// mais vivas.</summary>
	private readonly record struct Paint(string Color, string Bare, float Metallic, float Roughness, float Coat,
		string Skin, float Tiles, float Bump, float Chips = 0f, float RoughGain = 1f);

	private static Paint? PaintOf(string material, bool wine) => material switch
	{
		"casco" => new Paint(wine ? "6a1a2b" : "1c3368", "a4adb7", 0.6f, 0.38f, 0.75f, "tinta", 0.8f, 0.5f, 0.3f),
		"painel" => new Paint(wine ? "2a0a13" : "101a30", "a4adb7", 0.25f, 0.55f, 0.25f, "tinta", 1.1f, 0.5f, 0.15f),
		"tampa" => new Paint(wine ? "86223a" : "20408a", "a4adb7", 0.68f, 0.34f, 0.85f, "tinta", 0.8f, 0.5f, 0.3f),
		"aco" => new Paint("8792a0", "d2d8de", 1f, 0.32f, 0f, "aco", 1.1f, 0.8f, RoughGain: 0.9f),
		"latao" => new Paint("d8a546", "f6d98f", 1f, 0.24f, 0f, "ouro", 1.2f, 0.8f, RoughGain: 2f),
		"escuro" => new Paint("111723", "5a626d", 0.3f, 0.56f, 0f, "preto", 2.2f, 1f),
		_ => null
	};

	/// <summary>
	/// As fotografias de material da caixa (ambientCG, CC0;
	/// <c>src/tools/caixa/texturas.py</c> baixa, copia e mede): a pasta, e de
	/// cada conjunto a cor média (linear) e a aspereza média — é dividindo
	/// pela média que a foto vira detalhe e aceita a cor que a peça quiser.
	/// </summary>
	private const string SkinDir = "res://src/assets/ui/caixa/texturas/";

	private static (Color Mean, float Rough)? SkinOf(string skin) => skin switch
	{
		"tinta" => (new Color(0.0537f, 0.1605f, 0.7778f), 0.209f),
		"aco" => (new Color(0.2884f, 0.2990f, 0.3139f), 0.469f),
		"ouro" => (new Color(0.9655f, 0.7500f, 0.3234f), 0.144f),
		"preto" => (new Color(0.0274f, 0.0262f, 0.0351f), 0.649f),
		_ => null
	};

	/// <summary>
	/// Veste o modelo. Os materiais de luz ("luz" e "nucleo") viram os do
	/// palco, que mudam de cor e de força durante a abertura. Os outros
	/// ganham a pintura (<see cref="CrateCode"/>): o modelo vem sem mapa de
	/// textura, só com a sombra e as quinas gravadas nos vértices, e é o
	/// shader que dá a matéria, com a fotografia do conjunto dele.
	/// </summary>
	private void Dress(MeshInstance3D mesh)
	{
		if (mesh.Mesh == null) return;
		for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
		{
			string name = mesh.Mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
			if (name == "luz") mesh.SetSurfaceOverrideMaterial(surface, _lightMat);
			else if (name == "nucleo") mesh.SetSurfaceOverrideMaterial(surface, _coreMat);
			else if (PaintOf(name, Wine) is Paint paint)
			{
				ShaderMaterial painted = Shaded(CrateCode);
				painted.SetShaderParameter("base", new Color(paint.Color));
				painted.SetShaderParameter("bare", new Color(paint.Bare));
				painted.SetShaderParameter("metallic", paint.Metallic);
				painted.SetShaderParameter("roughness", paint.Roughness);
				painted.SetShaderParameter("coat", paint.Coat);
				painted.SetShaderParameter("tiles", paint.Tiles);
				painted.SetShaderParameter("chips", paint.Chips);
				painted.SetShaderParameter("rough_gain", paint.RoughGain);
				// A face de baixo da tampa é o forro acolchoado (CrateCode, "lining"), não a tinta de fora —
				// em todas as peças dela: a cinta, os cantos e a espinha têm a face de baixo no mesmo plano.
				bool lid = mesh.Name == "Tampa";
				painted.SetShaderParameter("lining", lid ? 1f : 0f);
				painted.SetShaderParameter("lining_color", Wine ? new Color("1a0c10") : new Color("0c1018"));
				if (lid) _lidPaints.Add(painted);
				// A altura da peça dentro da caixa (a origem da tampa é a dobradiça): o degradê é da caixa inteira.
				painted.SetShaderParameter("lift", mesh.Position.Y);
				painted.SetShaderParameter("grain", _grain);
				// A fotografia. Sem os arquivos (ainda não importados), a peça fica na cor lisa.
				if (SkinOf(paint.Skin) is var (mean, rough) && ResourceLoader.Exists(SkinDir + paint.Skin + "_cor.jpg"))
				{
					painted.SetShaderParameter("skin_color", Skin(paint.Skin, "cor"));
					painted.SetShaderParameter("skin_rough", Skin(paint.Skin, "aspereza"));
					painted.SetShaderParameter("skin_normal", Skin(paint.Skin, "normal"));
					painted.SetShaderParameter("skin_mean", new Vector3(mean.R, mean.G, mean.B));
					painted.SetShaderParameter("rough_mean", rough);
					painted.SetShaderParameter("bump", paint.Bump);
				}
				else painted.SetShaderParameter("bump", 0f);
				mesh.SetSurfaceOverrideMaterial(surface, painted);
			}
		}
	}

	// Cada foto é carregada uma vez por palco: várias peças usam o mesmo conjunto.
	private readonly System.Collections.Generic.Dictionary<string, Texture2D> _skins = new();

	private Texture2D Skin(string skin, string map)
	{
		string path = $"{SkinDir}{skin}_{map}.jpg";
		if (!_skins.TryGetValue(path, out Texture2D texture)) _skins[path] = texture = GD.Load<Texture2D>(path);
		return texture;
	}
}
