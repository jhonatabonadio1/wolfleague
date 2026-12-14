using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Os efeitos visuais do lobo (guia de efeitos do Jhon, 16/11):
///
/// - **Aura**: contorno de luz no corpo (assets/efeitos/aura.gdshader), no
///   rugido e carregando o salto — o lobo usando poder.
/// - **Ar de velocidade**: riscos de vento passando em volta do corpo
///   (partículas) e um brilho frio nas bordas (assets/efeitos/vento.gdshader).
///   Fraco correndo normal, cheio de quatro, no salto e no bote. Sutil e com
///   poucos riscos (pedido do Jhon, 16/11). Some ao frear. **Só no seu
///   lobo** (25/11): o dos outros, bot ou boneco da rede, corre sem vento.
/// - **Rastro das garras** (<see cref="ClawTrail"/>): feixe de luz na mão
///   que bate, na janela do golpe — garrada, salto e bote.
/// - **Fumaça da transformação** (<see cref="TransformSmoke"/>): o corpo
///   troca na metade dela (<see cref="FormController.ShowsWolf"/>).
/// - **Raios do especial** (<see cref="LightningBurst"/>): saem do corpo
///   quando o especial dispara e correm pelo chão quando o lobo cai.
///
/// **A cor é do personagem** (<see cref="CharacterSkin.EffectColor"/>);
/// sem personagem, a do time.
///
/// Tudo é cosmético e local: nada vai pela rede. Cada máquina desenha os
/// efeitos de cada lobo a partir do estado que já recebe (forma, golpe,
/// velocidade) — o mesmo que a animação usa. Por lobo, o que muda (cor,
/// quanto aparece) é <c>instance uniform</c>: dois lobos com o mesmo
/// material não se afetam.
///
/// Fica no corpo, ao lado do WolfVisual (que o cria), e não dentro dele:
/// a fumaça aparece com o lobo ainda escondido.
/// </summary>
public partial class WolfFx : Node3D
{
	public const string AuraPath = "res://src/assets/efeitos/aura.tres";
	public const string TrailPath = "res://src/assets/efeitos/rastro.tres";

	/// <summary>Os efeitos existem nesta máquina. Não no servidor dedicado
	/// (que nem carrega mapa).</summary>
	public static bool Enabled => !OS.HasFeature("dedicated_server");

	/// <summary>A partir de que fração da velocidade máxima (a de quatro) o
	/// vento aparece. 0,35: correndo normal (58% da máxima) já tem um pouco.</summary>
	[Export] public float AirFrom = 0.35f;

	/// <summary>Quanto a aura aparece no rugido e carregando o salto (0 a 1).</summary>
	[Export] public float PowerAura = 0.7f;

	/// <summary>Quanto a câmera do dono abre (graus) com o vento cheio.</summary>
	[Export] public float AirFovKick = 5f;

	/// <summary>Cores dos efeitos dos lobos de sempre, por time.</summary>
	public static readonly Color BlueEffect = new(0.35f, 0.75f, 1f);
	public static readonly Color OrangeEffect = new(1f, 0.5f, 0.15f);

	private CharacterBody3D _body;
	private FormController _form;
	private Weapon _weapon;
	private Health _health;
	private WolfVisual _visual;
	private Player _player;

	/// <summary>Correndo de quatro: o jogador pelo "W W", o bot pela velocidade.</summary>
	private bool Sprinting => _player?.IsSprinting ?? (_body as Bot)?.IsSprinting ?? false;

	private readonly List<MeshInstance3D> _meshes = new();
	private Material _overlay;
	private bool _overlayOn;
	private int _warm = 3;
	private float _aura, _air;

	private ClawTrail _left, _right;
	private double _strikeLeft;
	private TransformSmoke _smoke;
	private WindWisps _wisps;
	private LightningAura _sparks;
	private RoarBurst _roar;
	private EyeGlow _eyes;
	private Skeleton3D _skeleton;
	private int _muzzle = -1;
	private bool _wasArmed;

	/// <summary>Os raios do especial armado, o rugido e o vento. Para os testes.</summary>
	public LightningAura Sparks => _sparks;
	public RoarBurst Roar => _roar;
	public WindWisps Wisps => _wisps;

	private Camera3D _wolfCamera;
	private float _wolfCameraFov;

	/// <summary>Quanto o vento aparece agora (0 a 1). Para os testes.</summary>
	public float AirAmount => _air;

	/// <summary>Quanto a aura aparece agora (0 a 1). Para os testes.</summary>
	public float AuraAmount => _aura;

	/// <summary>As garras estão riscando.</summary>
	public bool TrailsActive => _left?.Active == true || _right?.Active == true;

	public TransformSmoke Smoke => _smoke;

	/// <summary>As duas garras (esquerda, direita), para os testes.</summary>
	public ClawTrail LeftTrail => _left;
	public ClawTrail RightTrail => _right;

	/// <summary>A cor dos efeitos deste lobo: a do personagem, ou a do time.</summary>
	public Color EffectColor
	{
		get
		{
			Color own = (_player != null ? _player.Character : (_body as Bot)?.Character)?.EffectColor ?? new Color(0, 0, 0, 0);
			if (own.A > 0.01f) return new Color(own, 1f);
			return _health != null && _health.Team == Teams.Orange ? OrangeEffect : BlueEffect;
		}
	}

	public override void _Ready()
	{
		_body = GetParent<CharacterBody3D>();
		_form = _body.GetNode<FormController>("FormController");
		_weapon = _body.GetNode<Weapon>("Weapon");
		_health = _body.GetNodeOrNull<Health>("Health");
		_visual = _body.GetNodeOrNull<WolfVisual>("WolfVisual");
		_player = _body as Player;
		_wolfCamera = _body.GetNodeOrNull<Camera3D>("Head/SpringArm3D/WolfCamera");
		if (_wolfCamera != null) _wolfCameraFov = _wolfCamera.Fov;

		_smoke = new TransformSmoke { Name = "Fumaca" };
		AddChild(_smoke);
		_wisps = new WindWisps { Name = "Vento" };
		AddChild(_wisps);
		_dust = new SprintDust { Name = "Poeira" };
		AddChild(_dust);
		float feet = _player?.FeetOffset ?? -0.875f;
		_sparks = new LightningAura { Name = "Raios", Feet = feet };
		AddChild(_sparks);
		_roar = new RoarBurst { Name = "Rugido", Feet = feet };
		AddChild(_roar);

		if (_visual?.Model is Node3D model)
		{
			foreach (Node node in model.FindChildren("*", "MeshInstance3D", true, false))
				_meshes.Add((MeshInstance3D)node);
			_overlay = ResourceLoader.Exists(AuraPath) ? GD.Load<Material>(AuraPath) : null;

			var skeleton = model.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
			_skeleton = skeleton;
			if (skeleton != null)
			{
				for (int i = 0; i < skeleton.GetBoneCount(); i++)
				{
					string bone = skeleton.GetBoneName(i);
					if (bone.EndsWith("headfront")) { _muzzle = i; break; }
					if (bone.EndsWith("Head") && _muzzle < 0) _muzzle = i;
				}
			}
			// Os olhos acesos (25/11): o disco de luz por cima da emissão de cada olho.
			// Onde ficam, o lobo de cada personagem diz (12/12, o de lava tem outro rosto).
			_eyes = EyeGlow.For(skeleton, CharacterSkin.OfWolfModel(_visual?.ModelOverride));
			Material trail = ResourceLoader.Exists(TrailPath) ? GD.Load<Material>(TrailPath) : null;
			if (skeleton != null && trail != null)
			{
				_left = ClawTrail.For(skeleton, "LeftHand", trail);
				_right = ClawTrail.For(skeleton, "RightHand", trail);
				if (_left != null) AddChild(_left);
				if (_right != null) AddChild(_right);
			}
		}

		_form.FormChanged += OnFormChanged;
		_weapon.WolfMoveStarted += OnMove;
		if (_health != null)
		{
			_health.Died += _ => StopAll();
			_health.Respawned += StopAll;
		}

		ApplyQuality();
		// Liga o material por alguns quadros já no começo: o shader compila
		// aqui, e não no primeiro rugido no meio da luta.
		SetOverlay(_overlay != null && _meshes.Count > 0);
	}

	/// <summary>Quantidade de cada efeito pela qualidade (Configurações).</summary>
	private void ApplyQuality()
	{
		int q = Mathf.Clamp(Settings.Values.Quality, 0, 3);
		int points = q switch { 0 => 12, 1 => 20, _ => 32 };
		if (_left != null) _left.MaxPoints = points;
		if (_right != null) _right.MaxPoints = points;
		if (_smoke != null) _smoke.Amount = q switch { 0 => 6, 1 => 10, _ => 16 };
		if (_wisps != null) _wisps.Max = q switch { 0 => 0, 1 => 5, _ => 8 };
		if (_sparks != null) _sparks.Arcs = q switch { 0 => 3, 1 => 5, _ => 7 };
		if (_roar != null) _roar.Detail = q;
	}

	private static float SmokeRatio => Mathf.Clamp(Settings.Values.Quality, 0, 3) switch { 0 => 0.35f, 1 => 0.65f, _ => 1f };

	private void OnFormChanged(int form)
	{
		Color tint = EffectColor;
		switch ((Form)form)
		{
			case Form.ShiftingToWolf:
				_smoke?.Play(_form.ShiftDuration, tint, SmokeRatio);
				break;
			case Form.ShiftingToHuman:
				_smoke?.Play(_form.ShiftBackDuration, tint, SmokeRatio);
				StopAll();
				break;
		}
	}

	/// <summary>Um golpe começou: as garras riscam na janela dele.</summary>
	private void OnMove(int move)
	{
		if (!_form.IsWolf) return;
		switch ((WolfMove)move)
		{
			case WolfMove.Claw:
			case WolfMove.Punch:
				// Do clique até um pouco depois do impacto. O rastro só
				// aparece onde a garra anda rápido (ClawTrail.FullSpeed):
				// a preparação e o recolher, lentos, não riscam.
				float impact = WolfMoves.ImpactDelay((WolfMove)move);
				StrikeWindow(0f, impact + 0.3f);
				// O corte: três riscos de neon na frente, quando a garra chega.
				Slash(impact - 0.03f, (WolfMove)move == WolfMove.Claw);
				break;

			// O especial: raios saindo do corpo no disparo (e de novo na
			// queda, rente ao chão — veja _Process).
			case WolfMove.Pounce:
				LightningBurst.Spawn(_body, new Vector3(0, 0.1f, 0), EffectColor, flat: false);
				Sound(BoltSound, SpecialSoundRadius);
				break;
		}
	}

	private bool _wasFlying;

	/// <summary>O lobo acabou de cair do especial: raios pelo chão.</summary>
	private void WatchLanding()
	{
		bool flying = _weapon.IsPounceFlying;
		if (_wasFlying && !flying && _form.IsWolf && (_health == null || !_health.IsDead)
			&& _body.GetParent() is Node3D world)
		{
			// Solto no mundo, não no corpo: o lobo sai andando e os raios ficam.
			float feet = _player?.FeetOffset ?? -0.875f;
			LightningBurst burst = LightningBurst.Spawn(world, Vector3.Zero, EffectColor, flat: true);
			burst.GlobalPosition = _body.GlobalPosition + new Vector3(0, feet + 0.08f, 0);
			Sound(StrikeSound, SpecialSoundRadius);
		}
		_wasFlying = flying;
	}

	/// <summary>Os três riscos de neon do golpe (<see cref="NeonSlash"/>),
	/// soltos no mundo no instante em que a garra chega.</summary>
	private async void Slash(float delay, bool rightHand)
	{
		if (delay > 0f) await ToSignal(GetTree().CreateTimer(delay, false), SceneTreeTimer.SignalName.Timeout);
		if (!IsInstanceValid(this) || !IsInsideTree() || !_form.ShowsWolf || (_health != null && _health.IsDead)) return;
		if (_body.GetParent() is not Node3D world) return;
		LastSlash = NeonSlash.Spawn(world, _body.GlobalTransform, EffectColor, rightHand);
	}

	/// <summary>O último corte solto. Para os testes.</summary>
	public NeonSlash LastSlash { get; private set; }

	private async void StrikeWindow(float delay, float length)
	{
		if (delay > 0f) await ToSignal(GetTree().CreateTimer(delay, false), SceneTreeTimer.SignalName.Timeout);
		if (!IsInstanceValid(this)) return;
		_strikeLeft = Mathf.Max((float)_strikeLeft, length);
	}

	private void StopAll()
	{
		_strikeLeft = 0;
		_left?.Clear();
		_right?.Clear();
		_wisps?.Clear();
		if (_sparks != null) _sparks.Active = false;
		if (_roar != null) _roar.Active = false;
		_aura = _air = 0f;
		Push();
	}

	// ------------------------------------------------------------ o gelo

	private IceAimPose _iceAim;
	private CanvasLayer _iceSight;
	private Node3D _iceOrb, _iceArea, _flurry, _iceBall;
	private HowlFrostDisc _iceFrost;
	private bool _iceWired, _iceRoared, _iceSwept, _iceWasAirWait;
	private float _iceHowl, _iceStance = 1f, _iceAir, _iceFrostTime;
	private bool _icePlanted = true;

	/// <summary>Este lobo é inimigo de quem joga nesta máquina: o gelo dele e
	/// a casca do escudo saem avermelhados (o lobo em si, não).</summary>
	private bool IceFoe => IceFx.IsFoe(this, _health?.Team ?? 0);

	/// <summary>A cor do escudo (e do rugido) de um lobo inimigo (Jhon,
	/// 08/12: "se for do inimigo, avermelhado").</summary>
	[Export] public Color EnemyTint = new(1f, 0.2f, 0.14f);
	/// <summary>O gesto da ultimate: quanto vale (0 a 1), a fase do aviso e o golpe no chão.</summary>
	private float _iceCast, _icePhase, _iceSlam;
	/// <summary>O tranco da câmera no golpe da ultimate (1 na batida, cai a 0).</summary>
	private float _iceKick;
	/// <summary>Quanto os braços de gelo estão acesos (0 apagados, 1 com a bola pronta).</summary>
	private float _iceGlow;

	/// <summary>O som do fim do uivo de gelo (o escudo encheu), no lugar do elétrico.</summary>
	[Export] public string IceHowlEndSound = "gelo_uivo_fim";

	/// <summary>Quanto o corpo todo do lobo de gelo acende no uivo (frost_glow, lobo.gdshaderinc).</summary>
	[Export] public float IceHowlBodyGlow = 0.65f;

	/// <summary>Quanto os braços de gelo acendem com a bola guardada, em
	/// vezes o neon comum do lobo (o shader multiplica a emissão por isto).</summary>
	[Export] public float IceChargedGlow = 2.4f;

	/// <summary>Quanto a câmera do dono abre no golpe da ultimate (graus) e quanto treme (m).</summary>
	[Export] public float IceSlamFovKick = 7f;
	[Export] public float IceSlamShake = 0.07f;

	/// <summary>O som da bola se formando nas mãos, e até onde chega (m).</summary>
	[Export] public string IceChargeSound = "gelo_carga";
	[Export] public float IceChargeRadius = 40f;
	private bool _iceArming;

	/// <summary>O som do uivo de gelo, no lugar da energia elétrica.</summary>
	[Export] public string IceHowlSound = "gelo_uivo";

	/// <summary>
	/// O lobo de gelo (Weapon.Ice; Jhon, 07/12). O uivo troca os raios por
	/// flocos e por geada no chão. Na mira os braços vão retos à frente
	/// (<see cref="IceAimPose"/>), a bola se forma entre as palmas — e é dali
	/// que ela sai — e, para quem joga, a mira aparece no meio da tela. A bola
	/// e o círculo de quem lança aparecem aqui; os dos outros jogadores chegam
	/// pela partida (NetMatch.ReadIce).
	/// </summary>
	private void UpdateIce(bool shown, bool roaring)
	{
		// O lobo de fogo (o Barut Darkness, 11/12) é este mesmo gesto, com os efeitos de fogo (FireFx) no
		// lugar dos de gelo: cada chamada de efeito abaixo escolhe pelo elemento (WolfFx.Fire.cs).
		bool ice = _weapon.ElementPower;
		if (_roar != null)
		{
			// O uivo de gelo não tem o que é elétrico (Jhon, 07/12: "o uivar
			// também ainda tem eletricidade, melhore isso"): raios, faíscas,
			// riscos e os veios de luz no chão ficam de fora (Frost). O escudo
			// fica — a casca fechando em volta do lobo, a bolha e o sopro — como
			// nos outros lobos (Jhon, 08/12: "o lobo winter tá sem o escudo ao
			// redor, coloque igual tem nos outros lobos").
			_roar.Frost = ice;
			_roar.Visible = true;
		}
		UpdateFireArms(shown);
		if (!ice) return;
		float dt = (float)GetProcessDeltaTime();

		Node world = _body.GetParent();
		float feet = _player?.FeetOffset ?? -0.875f;
		if (!_iceWired)
		{
			_iceWired = true;
			_weapon.IceShotFired += (from, to, flight) => _iceBall = PowerBall(from, to, flight);
			// A bola estourou (passou perto de alguém, ou bateu): o desenho dela acaba ali.
			_weapon.IceLanded += (frozen, point, _) => { if (!frozen) PowerEndBall(_iceBall, point); };
			_weapon.IceAreaStarted += (center, landing) => _iceArea = PowerArea(center, landing ? IceRules.AreaLandWindup : IceRules.AreaWindup);
			_weapon.IceAreaCancelled += () => PowerCancelArea(_iceArea);
			_weapon.IceSlammed += OnIceSlam;
			_flurry = PowerHowl(feet);
		}

		// O uivo: flocos de neve subindo em redemoinho, uma luz fria e a geada
		// abrindo no chão — nada em volta do corpo (Jhon, 07/12: "o lobo ainda
		// tem o escudo ao redor do lobo no uivo"; saíram a coluna de frio e a
		// casca que estourava no fim). (O aviso da área também conta como
		// uivo, mas o chão dela já é o círculo.)
		_iceHowl = Mathf.MoveToward(_iceHowl, roaring ? 1f : 0f, dt / (roaring ? 0.35f : 0.25f));
		PowerSetHowl(roaring);
		// A geada do chão cresce com o tempo que o R está segurado (Jhon, 08/12:
		// "não deve aumentar se eu soltar o R antes da hora"): soltou antes do
		// escudo cheio, ela para onde estava e some.
		float howlFull = Player.HowlDuration * Player.HowlFullAt;
		if (roaring && !_iceRoared && !_weapon.IceCasting && _body.IsOnFloor())
		{
			_iceFrost = PowerHowlGround(_body.GlobalPosition + Vector3.Up * feet);
			_iceFrostTime = 0f;
		}
		bool frostLive = _iceFrost != null && IsInstanceValid(_iceFrost) && !_iceFrost.Ended;
		if (frostLive && roaring)
		{
			_iceFrostTime += dt;
			_iceFrost.Progress = _iceFrostTime / howlFull;
		}
		else if (frostLive)
		{
			// A fração com folga de um quadro: o escudo enche quando o tempo chega ao fim.
			_iceFrost.End(_iceFrostTime >= howlFull - 0.05f);
			_iceFrost = null;
		}
		_iceRoared = roaring;
		// O uivo chegou ao fim (o escudo encheu): a neve salta para fora.
		bool swept = _roar != null && _roar.Sweeping;
		if (swept && !_iceSwept && shown && !_weapon.IceUltPosed)
		{
			PowerHowlBurst(_body.GlobalPosition + Vector3.Up * feet);
			// No boneco de outro jogador: uivou até o fim, a bola dele está guardada.
			if (_body is Bot) _weapon.RemoteIceReady = true;
		}
		if (!shown) _weapon.RemoteIceReady = false;
		_iceSwept = swept;

		if (_iceAim == null && _skeleton != null && IsInstanceValid(_skeleton))
		{
			_iceAim = new IceAimPose { Name = "MiraDeGelo" };
			_skeleton.AddChild(_iceAim);
		}
		float aim = shown ? _weapon.IceAimBlend : 0f;
		bool posed = _iceAim != null && IsInstanceValid(_iceAim) && IsInstanceValid(_skeleton);
		if (posed)
		{
			_iceAim.Blend = aim;
			_iceAim.Thrust = _weapon.IceThrust;
			// A base do golpe (pernas, quadril) só com o lobo parado no chão:
			// andando, as pernas são as da animação.
			float speed = new Vector2(_body.Velocity.X, _body.Velocity.Z).Length();
			// Com folga (planta abaixo de 0,3 m/s, solta acima de 0,6): num só
			// limite, trocando de lado na mira os pés iam e voltavam da base.
			bool planted = _body.IsOnFloor() && speed < (_icePlanted ? 0.6f : 0.3f);
			_icePlanted = planted;
			_iceStance = Mathf.MoveToward(_iceStance, planted ? 1f : 0f, dt / 0.18f);
			_iceAim.Stance = _iceStance;

			// A ultimate: recolhe, sobe com os braços no alto e crava as garras
			// no chão quando a área congela. Saindo, a pose se desfaz a partir
			// de onde parou (as garras no chão).
			bool casting = shown && _weapon.IceUltPosed;
			if (casting)
			{
				_icePhase = _weapon.IceUltPhase;
				float slam = _weapon.IceSlam;
				_iceSlam = slam * slam;
			}
			// Morto, o gesto some na hora (a pose vale por cima do clipe: desfazendo
			// devagar, o lobo morria com os braços no alto; Jhon, 08/12).
			_iceCast = shown ? Mathf.MoveToward(_iceCast, casting ? 1f : 0f, dt / (casting ? 0.07f : 0.32f)) : 0f;
			// No ar as pernas seguem a animação do salto (só os braços sobem com a carga);
			// no pouso elas se plantam para o golpe.
			_iceAir = Mathf.MoveToward(_iceAir, _body.IsOnFloor() ? 0f : 1f, dt / 0.1f);
			_iceAim.Air = _iceAir;
			_iceAim.Cast = _iceCast;
			_iceAim.CastPhase = _icePhase;
			_iceAim.Slam = _iceSlam;
		}

		// A bola entre as palmas: cresce com a mira e pulsa. É de onde o tiro sai.
		Vector3? hands = posed && aim > 0.3f ? _skeleton.GlobalTransform * _iceAim.Hands : null;
		// Sem bola guardada (acabou de atirar, os braços ainda à frente) não há o que mostrar.
		bool charged = _weapon.IceShotReady || _weapon.RemoteIceAim;
		_weapon.IceHands = hands;
		// Na ultimate, a carga se forma entre as mãos no alto e cresce até o golpe.
		bool gathering = posed && shown && _weapon.IceGathering && _iceCast > 0.3f && _iceSlam < 0.6f;
		Vector3? orb = gathering ? _skeleton.GlobalTransform * _iceAim.Hands : hands is Vector3 held && charged ? held : null;
		if (orb is Vector3 at)
		{
			if (_iceOrb == null)
			{
				_iceOrb = PowerOrb(world);
				// Solta no mundo, ela anda com o lobo desenhado (alisado entre os
				// passos da física), não com o da física: senão tremia entre as mãos.
				if (_iceOrb != null) _body.GetNodeOrNull<VisualSmoothing>("VisualSmoothing")?.Follow(_iceOrb);
			}
			if (_iceOrb != null && IsInstanceValid(_iceOrb))
			{
				_iceOrb.Visible = true;
				_iceOrb.GlobalPosition = at;
				float size = gathering ? Mathf.Lerp(0.5f, 1.15f, Mathf.SmoothStep(0f, 0.6f, _icePhase)) : aim;
				PowerAnimateOrb(size);
			}
		}
		else if (_iceOrb != null && IsInstanceValid(_iceOrb)) _iceOrb.Visible = false;

		// Ultimate no ar: o som da carga se junta quando os braços sobem.
		bool airWait = shown && _weapon.IceAirWait;
		if (airWait && !_iceWasAirWait) Sound(PowerChargeSound, IceChargeRadius);
		_iceWasAirWait = airWait;

		// Armou: o som da carga, que se ouve de longe como se vê o clarão.
		bool arming = hands != null && charged;
		if (arming && !_iceArming) Sound(PowerChargeSound, IceChargeRadius);
		_iceArming = arming;

		// A mira (um anel e um ponto), só na tela de quem joga.
		if (_player is { Driven: false } && _body == Groups.LocalPlayer(GetTree()))
		{
			bool aiming = shown && _weapon.IceAimBlend > 0.35f;
			if (aiming && _iceSight == null) _iceSight = BuildIceSight();
			if (_iceSight != null) _iceSight.Visible = aiming;
		}
	}

	/// <summary>As garras cravaram no chão (a área congelou): o anel, as
	/// lanças de gelo à frente das mãos e, para o dono, o tranco da câmera.</summary>
	private void OnIceSlam()
	{
		if (!_form.ShowsWolf || (_health != null && _health.IsDead)) return;
		float feet = _player?.FeetOffset ?? -0.875f;
		Vector3 ground = _body.GlobalPosition + Vector3.Up * feet;
		Vector3 forward = -_body.GlobalBasis.Z;
		Vector3 hands = ground + forward * 0.8f;
		if (_iceAim != null && IsInstanceValid(_iceAim) && IsInstanceValid(_skeleton) && _iceCast > 0.5f)
		{
			hands = _skeleton.GlobalTransform * _iceAim.Hands;
			Vector3 ahead = (hands - _body.GlobalPosition) with { Y = 0f };
			if (ahead.Length() > 0.2f) forward = ahead.Normalized();
		}
		PowerSlam(hands, forward, ground);
		_iceKick = 1f;
	}

	private CanvasLayer BuildIceSight()
	{
		var layer = new CanvasLayer { Name = "MiraDeGelo", Layer = 3 };
		var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		var ring = new Panel { CustomMinimumSize = new Vector2(34, 34), MouseFilter = Control.MouseFilterEnum.Ignore };
		var box = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(PowerSightColor, 0.9f) };
		box.SetBorderWidthAll(2);
		box.SetCornerRadiusAll(17);
		ring.AddThemeStyleboxOverride("panel", box);
		var dot = new ColorRect { Color = PowerSightColor, MouseFilter = Control.MouseFilterEnum.Ignore };
		dot.SetAnchorsPreset(Control.LayoutPreset.Center);
		dot.OffsetLeft = -2; dot.OffsetTop = -2; dot.OffsetRight = 2; dot.OffsetBottom = 2;
		ring.AddChild(dot);
		center.AddChild(ring);
		layer.AddChild(center);
		AddChild(layer);
		return layer;
	}

	public override void _ExitTree()
	{
		if (_iceOrb != null && IsInstanceValid(_iceOrb)) _iceOrb.QueueFree();
	}

	public override void _Process(double delta)
	{
		WatchLanding();
		float dt = (float)delta;
		bool shown = _form.ShowsWolf && (_health == null || !_health.IsDead);

		// Garras: a janela do golpe, o voo do salto e o bote.
		if (_strikeLeft > 0) _strikeLeft -= delta;
		bool striking = shown && (_strikeLeft > 0 || _weapon.IsPounceFlying || _weapon.IsDiving);
		Color color = EffectColor;
		foreach (ClawTrail trail in new[] { _left, _right })
		{
			if (trail == null) continue;
			trail.Active = striking;
			trail.Color = color;
		}

		// Aura: poder em uso (rugido e o especial, da saída à queda). Com
		// o especial no Q a carga não dura um quadro; sem o voo aqui, a
		// aura do especial tinha sumido junto com ela.
		bool power = shown && ((_visual?.Howling ?? false) || _weapon.IsChargingPounce || _weapon.SpecialArmed || _weapon.IsPounceFlying);
		_aura = Mathf.MoveToward(_aura, power ? PowerAura : 0f, dt / 0.3f);

		// Vento: velocidade acima de AirFrom da máxima (a de quatro). Só no
		// seu lobo (Jhon, 25/11: "não devo ver os efeitos de vento do lobo
		// inimigo, somente o meu"): é a sensação de velocidade de quem corre,
		// não um sinal para os outros.
		float max = MaxSpeed();
		float speed = _body.Velocity.Length();
		float t = max > 0.01f ? Mathf.Clamp(speed / max, 0f, 1.5f) : 0f;
		bool mine = _player is { Driven: false };
		float air = mine && shown && Settings.Values.Quality > 0 ? Mathf.Clamp((t - AirFrom) / (1f - AirFrom), 0f, 1f) : 0f;
		_air = Mathf.MoveToward(_air, air, dt / (air > _air ? 0.15f : 0.3f));

		Push();
		PushFur(dt, shown, power);
		UpdatePower(shown, color);
		UpdateStreaks();
		UpdateDust(delta);
		UpdateCamera(dt);
	}

	/// <summary>Os sons de raio do especial (pedido do Jhon, 18/11: "um
	/// barulho que todos podem ouvir"): ao armar, no salto e na queda. Como
	/// os efeitos, tocam em cada máquina a partir do estado do lobo: quem
	/// é o dono ouve de dentro; os outros, do lugar onde ele está, até
	/// <see cref="SpecialSoundRadius"/> metros (o mapa inteiro).</summary>
	[Export] public string ArmSound = "lobo_especial_armar";
	[Export] public string BoltSound = "lobo_especial_raio";
	[Export] public string StrikeSound = "lobo_especial_queda";
	[Export] public float ArmSoundRadius = 40f;
	[Export] public float SpecialSoundRadius = 95f;

	private double _armedHum;

	/// <summary>Os sons de energia do uivo (pedido do Jhon, 18/11: "faltam
	/// sons de brilho, energia para complementar"): a energia carregando
	/// enquanto ele ruge, e o escudo cheio quando termina. Ficam por baixo
	/// do rugido e chegam bem menos longe que ele: quem entrega a posição
	/// de longe continua sendo o rugido (<see cref="WorldAudio"/>). Em 23/11
	/// ficaram só os choques; em 24/11 voltaram estes, com os efeitos de luz
	/// (Jhon: "o rugido deve voltar a ser como era antes, com os efeitos
	/// visuais e sonoros, mas o rugido tem que ser o que tá atualmente"). Os
	/// choques (<c>lobo_uivo_choque</c>) ficam no disco.</summary>
	[Export] public string HowlEnergySound = "lobo_uivo_energia";
	[Export] public string HowlShieldSound = "lobo_uivo_escudo";
	[Export] public float HowlEnergyRadius = 22f;

	private Node _energy;
	private bool _wasRoaring, _wasSweeping;

	/// <summary>O som da energia está tocando. Para os testes.</summary>
	public bool EnergyPlaying => _energy != null && IsInstanceValid(_energy);

	private void UpdateHowlSound(bool roaring)
	{
		bool mine = _body == Groups.LocalPlayer(GetTree());
		if (roaring && !_wasRoaring)
		{
			CutEnergy(0.05f);
			// O lobo de gelo não tem energia elétrica no uivo: o som dele é de gelo.
			string energy = PowerHowlSound is string power && Sfx.Has(power) ? power : HowlEnergySound;
			_energy = Sfx.Attached(_body, energy, HowlEnergyRadius, mine, -1f);
		}
		// Soltou o rugido no meio: a energia some junto, sem escudo.
		if (!roaring && _wasRoaring && !_roar.Sweeping) CutEnergy(0.15f);
		_wasRoaring = roaring;

		// Rugiu até o fim: o escudo encheu.
		bool sweeping = _roar.Sweeping;
		if (sweeping && !_wasSweeping)
			Sound(PowerHowlEndSound is string end && Sfx.Has(end) ? end : HowlShieldSound, HowlEnergyRadius);
		_wasSweeping = sweeping;
	}

	private void CutEnergy(float seconds)
	{
		if (!EnergyPlaying) { _energy = null; return; }
		Node player = _energy;
		_energy = null;
		Tween fade = player.CreateTween();
		fade.TweenProperty(player, "volume_db", -50f, seconds);
		fade.TweenCallback(Callable.From(player.QueueFree));
	}

	private void Sound(string name, float radius, float volumeDb = 0f)
	{
		if (string.IsNullOrEmpty(name) || !Sfx.Has(name)) return;
		if (_body == Groups.LocalPlayer(GetTree())) Sfx.Own(name, volumeDb);
		else Sfx.At(name, _body.GlobalPosition, radius, volumeDb, radius);
	}

	/// <summary>Os raios do especial (do Q até o lobo cair) e o rugido.</summary>
	private void UpdatePower(bool shown, Color color)
	{
		// O lobo de gelo não tem nada elétrico (Jhon, 07/12: "o lobo não deve
		// eletrocutar mais"): nem raio no corpo, nem estalo, nem chiado.
		bool ice = _weapon.ElementPower;
		bool armed = shown && _weapon.SpecialArmed && !ice;
		// Armou: um estalo de raios na hora, e eles ficam no corpo. O chiado
		// elétrico se repete enquanto o especial está armado.
		if (armed && !_wasArmed)
		{
			LightningBurst.Spawn(_body, new Vector3(0, 0.1f, 0), color, flat: false);
			_armedHum = 0;
		}
		if (armed)
		{
			_armedHum -= GetProcessDeltaTime();
			if (_armedHum <= 0)
			{
				_armedHum = 1.0;
				Sound(ArmSound, ArmSoundRadius, _wasArmed ? -5f : 0f);
			}
		}
		_wasArmed = armed;

		_sparks.Tint = color;
		_sparks.Active = !ice && (armed || (shown && (_weapon.IsPounceFlying || _weapon.SpecialGuarded)));

		bool roaring = shown && (_visual?.Howling ?? false);
		_roar.Tint = IceFoe ? EnemyTint : color;
		_roar.Own = _player is { Driven: false } && _body == Groups.LocalPlayer(GetTree());
		_roar.Active = roaring;
		// O escudo que o lobo tem: a casca fica em volta dele enquanto houver.
		_roar.Hold = shown && _health != null && !_health.IsDead && _health.MaxShield > 0f ? Mathf.Clamp(_health.Shield / _health.MaxShield, 0f, 1f) : 0f;
		// No ar não há chão para rachar nem poeira para levantar.
		_roar.Grounded = _body.IsOnFloor();
		if (roaring && _skeleton != null && _muzzle >= 0 && IsInstanceValid(_skeleton))
		{
			// A boca, pelo osso do focinho; o rugido vai para onde o corpo olha.
			Vector3 muzzle = (_skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_muzzle)).Origin;
			Vector3 forward = -_body.GlobalBasis.Z;
			_roar.Mouth = _roar.ToLocal(muzzle + forward * 0.25f);
			_roar.Forward = _roar.GlobalBasis.Inverse() * (forward + Vector3.Up * 0.12f).Normalized();
		}
		UpdateHowlSound(roaring);
		UpdateIce(shown, roaring);
	}

	/// <summary>Quanto o pelo deita por m/s de velocidade (correndo, o
	/// vento o leva para trás), em metros.</summary>
	[Export] public float FurDrag = 0.0026f;

	/// <summary>Quanto o pelo sobra por m/s de mudança de velocidade
	/// (arrancou, ele fica para trás; freou, vai para a frente).</summary>
	[Export] public float FurInertia = 0.0075f;

	/// <summary>O máximo que a ponta de um tufo sai do lugar, em metros.</summary>
	[Export] public float FurMaxPush = 0.045f;

	/// <summary>Quanto o brilho dos olhos (<see cref="EyeGlow"/>) sobe com o
	/// neon do poder: no poder cheio, 1 + isto vezes o de parado.</summary>
	[Export] public float EyeBoost = 0.8f;

	private Vector3 _furLag;
	private Vector3 _furPush;
	private float _neon;

	/// <summary>O pelo e o neon do corpo (assets/efeitos/lobo.gdshader):
	/// o empurrão do movimento nas pontas dos tufos, a força do vento e o
	/// neon aceso com o poder em uso. Parâmetros de instância: cada lobo o
	/// seu.</summary>
	private void PushFur(float dt, bool shown, bool power)
	{
		if (_meshes.Count == 0) return;

		Vector3 velocity = shown ? _body.Velocity : Vector3.Zero;
		_furLag = _furLag.Lerp(velocity, 1f - Mathf.Exp(-7f * dt));
		Vector3 push = ((_furLag - velocity) * FurInertia - velocity * FurDrag).LimitLength(FurMaxPush);
		// Mola amortecida curta: o pelo não teleporta quando a velocidade pula.
		_furPush = _furPush.Lerp(push, 1f - Mathf.Exp(-14f * dt));
		_neon = Mathf.MoveToward(_neon, power ? 1f : 0f, dt / 0.25f);
		// No uivo o neon do corpo acende junto com a luz, e estoura quando o escudo enche.
		float neon = Mathf.Max(_neon, _roar != null ? _roar.Glow * 1.35f + _roar.Flash * 1.6f : 0f);
		// O lobo de gelo (Jhon, 07/12: "mãos brilhando (gelo forte), pode
		// atirar; mãos mais escuras, precisa uivar"): com a bola guardada os
		// braços ficam acesos, e mais ainda na mira; sem ela apagam e escurecem
		// (neon_level, lobo.gdshaderinc). No uivo eles vão acendendo de volta.
		bool ice = _weapon.ElementPower;
		if (ice)
		{
			bool lit = shown && (_weapon.IceShotReady || _weapon.RemoteIceReady || _weapon.RemoteIceAim || _weapon.IceAimBlend > 0f || _weapon.IceUltPosed);
			// Carregados, brilham bem acima do neon comum e pulsam devagar
			// (Jhon, 08/12: "o braço do lobo após o uivo deve brilhar mais").
			// (a lava dos braços do lobo de fogo cobre o antebraço inteiro: acende bem menos, WolfFx.Fire)
			float full = PowerChargedGlow;
			float charged = full * (1f + 0.12f * Mathf.Sin(Time.GetTicksMsec() * 0.001f * 4.2f));
			float want = lit ? charged : shown ? full * _iceHowl : 0f;
			_iceGlow = Mathf.MoveToward(_iceGlow, want, dt * full / (want > _iceGlow ? 0.2f : 0.35f));
			if (lit) neon = Mathf.Max(neon, 0.85f + 0.15f * _weapon.IceAimBlend);
		}

		_eyes?.Show(1f + EyeBoost * neon, EffectColor);

		float gust = Mathf.Clamp(velocity.Length() / Mathf.Max(MaxSpeed(), 0.1f), 0f, 1.2f);
		foreach (MeshInstance3D mesh in _meshes)
		{
			if (!IsInstanceValid(mesh)) continue;
			// O empurrão vai no espaço da malha (com a escala dela).
			mesh.SetInstanceShaderParameter("fur_push", mesh.GlobalBasis.Inverse() * _furPush);
			mesh.SetInstanceShaderParameter("fur_gust", gust);
			mesh.SetInstanceShaderParameter("neon_boost", neon);
			if (ice)
			{
				mesh.SetInstanceShaderParameter("neon_level", _iceGlow);
				// No uivo o corpo inteiro acende por dentro, não só o meio dele
				// (Jhon, 08/12: "o brilho interno do lobo do uivo deve ser no
				// corpo todo, não só no centro").
				// (o lobo de fogo acende na cor dele: WolfFx.Fire, TintHowlGlow)
				mesh.SetInstanceShaderParameter("frost_glow", shown ? PowerHowlBodyGlow * _iceHowl : 0f);
			}
		}
	}

	private void UpdateStreaks()
	{
		if (_wisps == null) return;
		_wisps.Amount = _air;
		_wisps.Velocity = _body.Velocity;
	}

	private SprintDust _dust;

	/// <summary>A poeira da corrida de quatro. Para os testes.</summary>
	public SprintDust Dust => _dust;

	private void UpdateDust(double delta)
	{
		if (_dust == null || _body == null) return;
		bool running = _form.IsWolf && Sprinting && _body.IsOnFloor();
		Vector3 feet = _body.GlobalPosition + Vector3.Up * (_player?.FeetOffset ?? -0.875f);
		_dust.Tick(_body, running, feet, delta);
	}

	/// <summary>A velocidade de quatro deste lobo: a do vento cheio.</summary>
	private float MaxSpeed()
	{
		if (_player == null) return 7f;
		float breed = _form.Breed?.SpeedMultiplier ?? 1f;
		return _player.HumanSpeed * breed * _player.WolfSprintFactor;
	}

	/// <summary>Passa a cor e as quantidades para cada malha do lobo, e
	/// tira o material de cima quando nada aparece (não gasta placa).</summary>
	private void Push()
	{
		if (_overlay == null || _meshes.Count == 0) return;
		bool need = _aura > 0.001f || _air > 0.001f || _warm > 0;
		if (_warm > 0) _warm--;
		if (need != _overlayOn) SetOverlay(need);
		if (!need) return;

		Color color = EffectColor;
		Vector3 dir = _body.Velocity with { Y = _body.Velocity.Y * 0.5f };
		dir = dir.LengthSquared() > 0.01f ? dir.Normalized() : -_body.GlobalBasis.Z;
		foreach (MeshInstance3D mesh in _meshes)
		{
			if (!IsInstanceValid(mesh)) continue;
			mesh.SetInstanceShaderParameter("aura_color", color);
			mesh.SetInstanceShaderParameter("aura_amount", _aura);
			mesh.SetInstanceShaderParameter("speed_amount", _air);
			mesh.SetInstanceShaderParameter("move_dir", dir);
		}
	}

	private void SetOverlay(bool on)
	{
		_overlayOn = on;
		foreach (MeshInstance3D mesh in _meshes)
			if (IsInstanceValid(mesh)) BodyOverlay.SetAura(mesh, on ? _overlay : null);
	}

	/// <summary>Quanto a câmera do dono abre (graus) no coice do rugido: um
	/// pouco no estouro do começo, inteiro quando o escudo fecha. Só o campo
	/// de visão: a mira não sai do lugar.</summary>
	[Export] public float RoarFovKick = 3.5f;

	/// <summary>Para o dono do lobo, a câmera abre um pouco com o vento: é
	/// o que vende velocidade de dentro. E dá um coice curto no rugido
	/// (<see cref="RoarBurst.Kick"/>): o estouro se sente, não só se vê.</summary>
	private void UpdateCamera(float dt)
	{
		if (_wolfCamera == null || _player == null || !_wolfCamera.Current) return;
		float kick = _roar?.Kick ?? 0f;
		// O coice entra de uma vez (a câmera persegue rápido) e volta devagar.
		float k = 1f - Mathf.Exp(-(kick > 0.01f ? 26f : 8f) * dt);
		// O golpe da ultimate: a câmera abre de uma vez e treme um instante.
		if (_iceKick > 0f)
		{
			_iceKick = Mathf.MoveToward(_iceKick, 0f, dt / 0.4f);
			float t = Time.GetTicksMsec() * 0.001f;
			_wolfCamera.HOffset = Mathf.Sin(t * 61f) * IceSlamShake * _iceKick;
			_wolfCamera.VOffset = Mathf.Sin(t * 83f + 1.3f) * IceSlamShake * _iceKick;
			k = Mathf.Max(k, 1f - Mathf.Exp(-26f * dt));
		}
		_wolfCamera.Fov = Mathf.Lerp(_wolfCamera.Fov, _wolfCameraFov * (1f - 0.2f * _weapon.IceAimBlend) + AirFovKick * _air + RoarFovKick * kick + IceSlamFovKick * _iceKick, k);
	}
}
