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
/// Em partes (<c>LootStage.*.cs</c>): aqui o ciclo, os comandos e o que roda
/// a cada quadro; <c>.World</c> monta o cenário, as luzes e veste a caixa;
/// <c>.Effects</c> monta o feixe, os anéis e as partículas; <c>.Shaders</c>
/// guarda os shaders. Sem cache <c>static</c> de material nem de shader:
/// cada palco monta os seus e eles morrem com ele.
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
	private float _t, _clock, _shake, _kick = 10f, _freeze, _pulse = 10f;
	private int _rarity = -1;
	private Color _tint = Neutral;

	private SubViewport _view;
	private Camera3D _camera;
	private Godot.Environment _env;
	private Node3D _pivot, _lid, _beams;
	private Transform3D _lidRest;
	private Vector3 _lidSpeed, _lidSpin;
	private ShaderMaterial _lightMat;

	/// <summary>A luz da caixa (o filete da junta e o losango do trinco): a cor e a força.</summary>
	private void LightMat(Color color, float energy)
	{
		_lightMat.SetShaderParameter("tint", color);
		_lightMat.SetShaderParameter("energy", energy);
	}
	private ShaderMaterial _logoMat, _coreMat;
	private float _lookY = LookIdle;

	private const float LookIdle = 0.5f, LookOpen = 1.02f;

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

		_smoke.Amount = 12 + 5 * _rarity;
		_smokeFlow.Color = Hot(_tint, 0.9f);
		_smoke.Restart();
		_smoke.Emitting = true;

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
		// O lobo: apagado com a caixa parada, sobe com a carga (a abertura começou).
		Logo(color, LogoDim + (LogoBright - LogoDim) * force, 0.18f + 0.3f * force);
		Lining(color, 0f);
	}

	/// <summary>
	/// O lobo da caixa: apagado com ela fechada (<see cref="LogoDim"/>), **acende
	/// quando a caixa abre** e fica aceso forte, branco-quente com o halo na cor
	/// do prêmio, como na foto da caixa na loja (Jhon, 12/12: "o lobo deve
	/// brilhar igual na thumb, ele começa a brilhar ao abrir a caixa"; "o lobo
	/// brilha forte"). Acima de 1 a luz dele espalha (glow). Na carga ele sobe
	/// até <see cref="LogoBright"/>, e a abertura o leva a <see cref="LogoOpen"/>.
	/// Até 12/12 ele pulsava com a caixa parada (pedido de 11/12) e, aberto,
	/// ia de 0,4 a 1,5: na cor do prêmio comum saía cinza.
	/// </summary>
	[Export] public float LogoDim = 0.3f;
	[Export] public float LogoBright = 1.5f;
	[Export] public float LogoOpen = 2.6f;

	/// <summary>O quanto o lobo aceso vai para o branco (0 a cor do prêmio, 1 branco).</summary>
	[Export] public float LogoWhite = 0.55f;

	/// <summary>A luz que sai do lobo aceso, por ponto de brilho dele acima de 0,4: o halo e os
	/// raios em volta (<c>HaloCode</c>), a luz na placa e o facho no piso diante da caixa.</summary>
	[Export] public float LogoHalo = 0.2f;
	[Export] public float LogoSpill = 0.5f;
	[Export] public float LogoBeam = 1.6f;

	/// <summary>A luz de dentro no forro da tampa aberta (acima de 1 espalha).</summary>
	[Export] public float LiningGlow = 0.7f;

	/// <summary>Acende o lobo e, junto, a luz que ele joga na placa em volta.</summary>
	private void Logo(Color color, float energy, float white)
	{
		_logoMat.SetShaderParameter("tint", color);
		_logoMat.SetShaderParameter("energy", energy);
		_logoMat.SetShaderParameter("white", white);
		float lit = Mathf.Max(energy - 0.4f, 0f);
		_logoHalo.SetShaderParameter("tint", color);
		_logoHalo.SetShaderParameter("power", LogoHalo * lit);
		_logoLight.LightColor = color;
		_logoLight.LightEnergy = LogoSpill * lit;
		_logoBeam.LightColor = color;
		_logoBeam.LightEnergy = LogoBeam * lit;
	}

	/// <summary>A luz de dentro da caixa no forro da tampa.</summary>
	private void Lining(Color color, float power)
	{
		foreach (ShaderMaterial paint in _lidPaints)
		{
			paint.SetShaderParameter("lining_glow", color);
			paint.SetShaderParameter("lining_power", power);
		}
	}

	private void Light(Color color, float emission, float inner, float rays)
	{
		LightMat(color, emission);
		_coreMat.SetShaderParameter("tint", color);
		_coreMat.SetShaderParameter("energy", emission * 1.6f);
		_inner.LightColor = color;
		_inner.LightEnergy = inner;
		_raysMat.SetShaderParameter("tint", color);
		_raysMat.SetShaderParameter("power", rays);
	}

	/// <summary>O que roda todo quadro: a câmera, o feixe, o piso, o anel e o clarão.</summary>
	private void Frame(float dt)
	{
		bool open = _phase == Phase.Open;
		float o = open ? _t : 0f;
		int rarity = Mathf.Max(_rarity, 0);

		// A câmera deriva de leve o tempo todo (o fundo fora de foco anda atrás
		// da caixa), chega perto na carga, leva o tranco da abertura e sobe para o prêmio.
		float charge = _phase == Phase.Charging ? Mathf.Clamp(_t / ChargeTime, 0f, 1f) : _phase == Phase.Holding ? 1f : 0f;
		_lookY = Mathf.Lerp(_lookY, open ? LookOpen : LookIdle, 1f - Mathf.Exp(-(open ? 3.2f : 6f) * dt));
		Vector3 at = CameraHome + new Vector3(0.14f * Mathf.Sin(_clock * 0.21f), 0.05f * Mathf.Sin(_clock * 0.17f + 1f) - 0.12f * charge, -0.55f * charge * charge)
			+ (open ? new Vector3(0f, 0.25f, 0.55f) * (1f - Mathf.Exp(-4f * o)) : Vector3.Zero)
			+ new Vector3(Mathf.Sin(_clock * 67f), Mathf.Sin(_clock * 53f + 1.3f), 0f) * 0.07f * _shake;
		_camera.LookAtFromPosition(at, new Vector3(0f, _lookY, 0f));
		_raysMat.SetShaderParameter("turn", _clock * 0.22f);
		_floorMat.SetShaderParameter("spin", _clock * (open ? 0.5f : 0.12f + 0.9f * charge * charge));

		if (_warm > 0 && --_warm == 0) _glitter.Emitting = false;

		if (!open)
		{
			float force = charge * charge;
			float idle = 0.5f + 0.5f * Mathf.Sin(_clock * Mathf.Pi);
			// Durante o aquecimento o feixe é desenhado, apagado (soma zero).
			_beams.Visible = _warm > 0;
			_beams.Scale = Vector3.One;
			_beamWide.SetShaderParameter("power", 0f);
			_beamCore.SetShaderParameter("power", 0f);
			_flash.LightEnergy = 0f;
			_shock.Visible = false;
			_ringMat.SetShaderParameter("power", _phase == Phase.Idle ? 0.5f * Mathf.Exp(-5f * _kick) : 0f);
			_ringMat.SetShaderParameter("radius", Mathf.Clamp(_kick * 1.6f, 0f, 1f));
			_ringMat.SetShaderParameter("tint", new Color(0.6f, 0.7f, 0.9f));
			_ring2Mat.SetShaderParameter("power", 0f);
			_poolMat.SetShaderParameter("tint", _tint);
			_poolMat.SetShaderParameter("power", 0.04f + 0.5f * force);
			_poolMat.SetShaderParameter("streak", 0.25f * force);
			// O pedestal: respira parado, enche na carga, e leva uma onda fraca quando a caixa bate no chão.
			_floorMat.SetShaderParameter("tint", _tint);
			_floorMat.SetShaderParameter("glow", 0.38f + 0.2f * idle + 2.2f * force);
			_floorMat.SetShaderParameter("charge", charge);
			_floorMat.SetShaderParameter("wave", _phase == Phase.Idle ? _kick + 0.25f : 10f);
			_wallMat.SetShaderParameter("tint", CoolLight.Lerp(_tint, force));
			_wallMat.SetShaderParameter("glow", 1.4f + 1.2f * force);
			if (_columnMat != null) _columnMat.Density = 0f;
			if (_mistMat != null) _mistMat.Emission = Colors.Black;
			_env.GlowIntensity = 0.7f + 0.3f * force;
			_wash.LightColor = CoolLight.Lerp(_tint, force);
			_wash.LightEnergy = WashEnergy + 0.8f * force;
			_embersFlow.Color = Hot(_tint, 0.7f);
			return;
		}

		// Aberta: tudo na cor do prêmio, e mais de tudo quanto mais raro.
		float grade = 1f + 0.15f * rarity;
		// O estouro da abertura e, por cima, o do segundo pulso.
		float second = Mathf.Exp(-4f * _pulse);
		float pop = Mathf.Exp(-3.2f * o) + 0.45f * second;
		Heat = 0.35f + pop;
		Color hot = Hot(_tint, 1f);
		float breathe = 0.5f + 0.5f * Mathf.Sin(_clock * 2.4f);

		LightMat(_tint, (2.2f + 0.7f * breathe + 6f * pop) * grade);
		// Aberta, o lobo fica aceso forte (um tremor leve de luz, sem apagar), na cor do prêmio.
		// (sem a escada da raridade: no lendário, 1,6 vezes isto apagava a silhueta num borrão branco)
		Logo(_tint, LogoOpen * (0.93f + 0.07f * breathe) + 3f * pop, LogoWhite);
		Lining(_tint, (LiningGlow * (0.9f + 0.1f * breathe) + 4f * pop) * grade);
		_coreMat.SetShaderParameter("tint", _tint);
		_coreMat.SetShaderParameter("energy", (3f + 9f * pop) * grade);
		_inner.LightColor = _tint;
		_inner.LightEnergy = (1.6f + 6f * pop) * grade;
		_flash.LightColor = hot;
		_flash.LightEnergy = 18f * (Mathf.Exp(-8f * o) + 0.6f * Mathf.Exp(-8f * _pulse)) * grade;
		_key.LightEnergy = KeyEnergy - 6f * Mathf.Clamp(1f - pop, 0f, 1f);

		_beams.Visible = true;
		float rise = 1f - Mathf.Pow(1f - Mathf.Clamp(o / 0.22f, 0f, 1f), 3f);
		_beams.Scale = new Vector3(1f + 0.5f * pop, Mathf.Max(rise, 0.001f), 1f + 0.5f * pop);
		_beamWide.SetShaderParameter("tint", _tint);
		_beamWide.SetShaderParameter("power", (0.28f + 0.08f * breathe + 0.5f * pop) * grade);
		_beamCore.SetShaderParameter("tint", hot);
		_beamCore.SetShaderParameter("power", (0.4f + 1.2f * pop) * grade);
		// A coluna de névoa acesa sobe com o feixe e fica, mais fraca.
		if (_columnMat != null)
		{
			_columnMat.Density = (0.035f + 0.07f * pop) * rise;
			_columnMat.Emission = _tint * ((0.22f + 0.5f * pop) * grade);
		}
		if (_mistMat != null) _mistMat.Emission = _tint * (0.05f * grade * (1f - Mathf.Exp(-3f * o)));

		_raysMat.SetShaderParameter("tint", _tint);
		_raysMat.SetShaderParameter("power", (0.28f * (1f - Mathf.Exp(-5f * o)) + 0.5f * pop) * grade);
		_ringMat.SetShaderParameter("tint", hot);
		_ringMat.SetShaderParameter("power", 2.2f * grade);
		_ringMat.SetShaderParameter("radius", 1f - Mathf.Exp(-2.6f * o));
		_ring2Mat.SetShaderParameter("tint", hot);
		_ring2Mat.SetShaderParameter("power", _pulse < 3f ? 2.6f * grade : 0f);
		_ring2Mat.SetShaderParameter("radius", 1f - Mathf.Exp(-2.2f * _pulse));
		_poolMat.SetShaderParameter("tint", _tint);
		_poolMat.SetShaderParameter("power", (0.24f + 0.08f * breathe + 0.7f * pop) * grade);
		_poolMat.SetShaderParameter("streak", 0.5f + 0.5f * pop);

		// A onda de choque no ar (a da abertura e a do segundo pulso), enquanto passa.
		float blast = Mathf.Min(o, _pulse);
		_shock.Visible = blast < 0.7f;
		_shockMat.SetShaderParameter("tint", hot);
		_shockMat.SetShaderParameter("radius", 1f - Mathf.Exp(-4.2f * blast));
		_shockMat.SetShaderParameter("power", Mathf.Exp(-5f * blast) * grade);

		// O pedestal aceso na cor do prêmio, com a onda correndo pelo piso.
		_floorMat.SetShaderParameter("tint", _tint);
		_floorMat.SetShaderParameter("glow", (1.3f + 0.4f * breathe + 2.5f * pop) * grade);
		_floorMat.SetShaderParameter("charge", 1f);
		_floorMat.SetShaderParameter("wave", blast);
		_wallMat.SetShaderParameter("tint", _tint);
		_wallMat.SetShaderParameter("glow", 1.8f + 3f * pop);

		_env.GlowIntensity = 0.62f + 0.45f * pop + 0.03f * rarity;
		_wash.LightColor = _tint;
		_wash.LightEnergy = (WashEnergy * 0.8f + 0.3f * breathe + 2.6f * pop) * grade;
		_embersFlow.Color = Hot(_tint, 1.2f);
	}
}
