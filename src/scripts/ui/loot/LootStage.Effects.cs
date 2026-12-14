using Godot;

/// <summary>
/// Os efeitos do palco da caixa (<see cref="LootStage"/>): o feixe, os raios,
/// os anéis, a onda de choque, a coluna de névoa acesa e as partículas.
/// Aqui só se monta; quem os acende a cada quadro é <c>Frame</c>.
/// </summary>
public partial class LootStage
{
	private ShaderMaterial _beamWide, _beamCore, _raysMat, _ringMat, _ring2Mat, _poolMat, _shockMat;
	private MeshInstance3D _shock;
	private FogMaterial _columnMat;
	private OmniLight3D _inner, _flash;
	private GpuParticles3D _sparks, _embers, _glitter, _dust, _smoke;
	private ParticleProcessMaterial _sparksFlow, _embersFlow, _glitterFlow, _dustFlow, _smokeFlow;

	private void BuildEffects()
	{
		// O feixe: um cone largo e macio e, dentro, um miolo fino e forte.
		_beams = new Node3D { Position = new Vector3(0f, 0.62f, 0f) };
		_pivot.AddChild(_beams);
		_beamWide = Shaded(BeamCode);
		_beamCore = Shaded(BeamCode);
		_beamCore.SetShaderParameter("speed", 1.8f);
		_beams.AddChild(Beam(0.44f, 1.25f, 8f, _beamWide));
		_beams.AddChild(Beam(0.16f, 0.36f, 8f, _beamCore));

		// A coluna de névoa acesa em cima da caixa: o feixe com volume de verdade.
		if (_rich)
		{
			_columnMat = new FogMaterial { Density = 0f, Albedo = Colors.White, Emission = Colors.Black, EdgeFade = 1.2f };
			// Começa meio metro acima da boca da caixa: rente a ela, a névoa cobria o interior.
			_pivot.AddChild(new FogVolume { Shape = RenderingServer.FogVolumeShape.Cylinder, Size = new Vector3(2.2f, 6.4f, 2.2f), Position = new Vector3(0f, 4.4f, 0f), Material = _columnMat });
		}

		// Os raios girando atrás da caixa (e do prêmio).
		_raysMat = Shaded(RaysCode);
		_raysMat.SetShaderParameter("grain", _grain);
		_view.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(11f, 11f) }, MaterialOverride = _raysMat,
			Position = new Vector3(0f, 1.9f, -2.2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// O anel de choque no chão, o do segundo pulso, e a poça de luz da cor do prêmio.
		_ringMat = Shaded(RingCode);
		_view.AddChild(Flat(9f, 0.02f, _ringMat));
		_ring2Mat = Shaded(RingCode);
		_view.AddChild(Flat(13f, 0.03f, _ring2Mat));
		_poolMat = Shaded(PoolCode);
		_view.AddChild(Flat(8f, 0.015f, _poolMat));

		// A onda de choque no ar: um disco de frente para a câmera que entorta
		// o que está atrás. Só é desenhado enquanto a onda passa.
		_shockMat = Shaded(ShockCode);
		_shock = new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(9f, 9f) }, MaterialOverride = _shockMat,
			Position = new Vector3(0f, 0.9f, 0.5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false
		};
		_view.AddChild(_shock);

		// O clarão da abertura.
		_flash = new OmniLight3D { Position = new Vector3(0f, 1.1f, 0.6f), OmniRange = 9f, LightEnergy = 0f, LightVolumetricFogEnergy = 0.2f };
		_view.AddChild(_flash);

		// O chão das faíscas: elas batem no piso e quicam.
		_view.AddChild(new GpuParticlesCollisionBox3D { Size = new Vector3(30f, 1f, 30f), Position = new Vector3(0f, -0.5f, 0f) });

		// As faíscas da abertura (uma rajada de riscos que voam em arco e quicam).
		_sparks = Particles(out _sparksFlow, 260, 1.7f, new Vector2(0.008f, 0.11f), 2.2f, oneShot: true, streak: true);
		_sparks.Position = new Vector3(0f, 0.7f, 0f);
		_sparksFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere;
		_sparksFlow.EmissionSphereRadius = 0.3f;
		_sparksFlow.Direction = Vector3.Up;
		_sparksFlow.Spread = 64f;
		_sparksFlow.InitialVelocityMin = 3.5f;
		_sparksFlow.InitialVelocityMax = 9f;
		_sparksFlow.Gravity = new Vector3(0f, -8.5f, 0f);
		_sparksFlow.DampingMin = 0.5f;
		_sparksFlow.DampingMax = 1.4f;
		_sparksFlow.CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid;
		_sparksFlow.CollisionBounce = 0.42f;
		_sparksFlow.CollisionFriction = 0.25f;
		_pivot.AddChild(_sparks);

		// As brasas que sobem devagar o tempo todo.
		_embers = Particles(out _embersFlow, 70, 4.5f, new Vector2(0.016f, 0.016f), 1.3f, oneShot: false);
		_embers.Position = new Vector3(0f, 0.2f, 0f);
		_embersFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box;
		_embersFlow.EmissionBoxExtents = new Vector3(2.4f, 0.1f, 1.6f);
		_embersFlow.Direction = Vector3.Up;
		_embersFlow.Spread = 18f;
		_embersFlow.InitialVelocityMin = 0.15f;
		_embersFlow.InitialVelocityMax = 0.5f;
		_embersFlow.Gravity = new Vector3(0f, 0.12f, 0f);
		_embersFlow.TurbulenceEnabled = true;
		_embersFlow.TurbulenceNoiseStrength = 0.35f;
		_embersFlow.TurbulenceNoiseScale = 2.2f;
		_embers.Emitting = true;
		_view.AddChild(_embers);

		// O brilho que chove do épico para cima.
		_glitter = Particles(out _glitterFlow, 150, 3.2f, new Vector2(0.024f, 0.024f), 2.2f, oneShot: false);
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
		_dust = Particles(out _dustFlow, 34, 1.1f, new Vector2(0.5f, 0.5f), 0.22f, oneShot: true);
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

		// A fumaça de luz da abertura: sopros grandes e fracos que saem da caixa, sobem e se desfazem.
		_smoke = Particles(out _smokeFlow, 22, 2.4f, new Vector2(1.1f, 1.1f), 0.1f, oneShot: true, grow: true);
		_smoke.Position = new Vector3(0f, 0.75f, 0f);
		_smokeFlow.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere;
		_smokeFlow.EmissionSphereRadius = 0.35f;
		_smokeFlow.Direction = Vector3.Up;
		_smokeFlow.Spread = 48f;
		_smokeFlow.InitialVelocityMin = 0.6f;
		_smokeFlow.InitialVelocityMax = 2.4f;
		_smokeFlow.DampingMin = 0.8f;
		_smokeFlow.DampingMax = 1.6f;
		_smokeFlow.Gravity = new Vector3(0f, 0.5f, 0f);
		_pivot.AddChild(_smoke);

		// O aquecimento (veja _warm): tudo ligado, sem cor.
		_sparksFlow.Color = new Color(0f, 0f, 0f, 0f);
		_glitterFlow.Color = new Color(0f, 0f, 0f, 0f);
		_smokeFlow.Color = new Color(0f, 0f, 0f, 0f);
		_sparks.Emitting = true;
		_glitter.Emitting = true;
		_smoke.Emitting = true;
	}

	private MeshInstance3D Beam(float bottom, float top, float height, ShaderMaterial material)
	{
		material.SetShaderParameter("height", height);
		material.SetShaderParameter("grain", _grain);
		return new MeshInstance3D
		{
			Mesh = new CylinderMesh { BottomRadius = bottom, TopRadius = top, Height = height, RadialSegments = 48, Rings = 1, CapTop = false, CapBottom = false },
			MaterialOverride = material,
			Position = new Vector3(0f, height / 2f, 0f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
	}

	/// <summary>Um disco de luz deitado no piso.</summary>
	private static MeshInstance3D Flat(float size, float height, ShaderMaterial material) => new()
	{
		Mesh = new PlaneMesh { Size = new Vector2(size, size) }, MaterialOverride = material,
		Position = new Vector3(0f, height, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
	};

	/// <summary>Um emissor de pontos de luz: cada um nasce forte, some no fim
	/// da vida e fica de frente para a câmera. Com <paramref name="streak"/>
	/// é um risco comprido no sentido em que voa (faísca); com
	/// <paramref name="grow"/> cresce em vez de encolher (fumaça).</summary>
	private static GpuParticles3D Particles(out ParticleProcessMaterial flow, int amount, float life, Vector2 size, float gain, bool oneShot,
		bool streak = false, bool grow = false)
	{
		var fade = new Gradient();
		fade.SetColor(0, grow ? new Color(1f, 1f, 1f, 0f) : Colors.White);
		fade.SetColor(1, new Color(1f, 1f, 1f, 0f));
		fade.AddPoint(grow ? 0.18f : 0.55f, Colors.White);

		var scale = new Curve();
		scale.AddPoint(new Vector2(0f, grow ? 0.35f : 1f));
		scale.AddPoint(new Vector2(1f, grow ? 1.6f : 0.2f));

		flow = new ParticleProcessMaterial
		{
			ColorRamp = new GradientTexture1D { Gradient = fade },
			ScaleCurve = new CurveTexture { Curve = scale },
			ScaleMin = 0.5f,
			ScaleMax = 1.6f
		};

		var dot = new Gradient();
		dot.SetColor(0, Colors.White);
		dot.SetColor(1, new Color(1f, 1f, 1f, 0f));
		var sprite = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			// A faísca é sólida (recortada, sem soma): fica nítida com o fundo
			// fora de foco — a soma herdava o desfoque da parede e virava um
			// borrão — e o piso polido a espelha. Quem a faz brilhar é o glow.
			Transparency = streak ? BaseMaterial3D.TransparencyEnum.AlphaScissor : BaseMaterial3D.TransparencyEnum.Alpha,
			AlphaScissorThreshold = 0.35f,
			BlendMode = streak ? BaseMaterial3D.BlendModeEnum.Mix : BaseMaterial3D.BlendModeEnum.Add,
			VertexColorUseAsAlbedo = true,
			// O risco já vem virado para a câmera e alinhado ao voo pelo emissor.
			BillboardMode = streak ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.Particles,
			BillboardKeepScale = true,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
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
			Explosiveness = oneShot ? (grow ? 0.7f : 0.94f) : 0f,
			Emitting = false,
			ProcessMaterial = flow,
			DrawPass1 = new QuadMesh { Size = size, Material = sprite },
			TransformAlign = streak ? GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity : GpuParticles3D.TransformAlignEnum.Disabled,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			VisibilityAabb = new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(16f, 14f, 16f))
		};
	}
}
