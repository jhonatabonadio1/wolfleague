using Godot;
using System.Collections.Generic;

/// <summary>
/// O poder de gelo do lobo (a Eve Winter; pedido do Jhon, 07/12), no lugar do
/// salto e com um tiro no botão direito. **O poder de fogo (o Barut Darkness, 11/12) é este mesmo gesto**:
/// a mira, a bola, o aviso e o anel daqui valem para os dois (<see cref="ElementPower"/>); o que a bola e o
/// chão fazem em quem pegam — queimar em vez de congelar — está em Weapon.Fire.cs. Os números e as regras são do
/// domínio (<see cref="IceRules"/>); aqui é o gesto.
///
/// - **Bola de gelo**: o uivo completo dá uma (<see cref="GrantIceShot"/>).
///   Com ela, botão direito segurado no chão abre a mira
///   (<see cref="SetIceAim"/>) e soltar dispara
///   (<see cref="ReleaseIceShot"/>). A bola voa reto para onde a mira aponta
///   e estoura ao passar perto de um inimigo (<see cref="IceRules.BallFuse"/>)
///   ou onde bate; os inimigos a <see cref="IceRules.BallRadius"/> m do estouro
///   ficam lentos. Atirou, tem de uivar de novo.
/// - **Área de gelo** (Q, com a carga do especial cheia;
///   <see cref="TryIceArea"/>): o lobo fica onde está pelo aviso curto — o
///   círculo aparece para todos — e então quem é inimigo dentro dele fica
///   parado de vez por <see cref="IceRules.AreaSeconds"/> s. No ar, a carga sobe com os braços e o aviso só
///   começa ao pousar (<see cref="IceAirWait"/>).
///
/// Quem decide é o jogo de quem lança, como o resto da arma do lobo: ele
/// aplica o gelo nos corpos que move e conta à partida (<see cref="NetMatch"/>
/// ouve os eventos daqui); o servidor confere o ritmo e a distância
/// (<see cref="IcePace"/>, HostedMatch.ReadIce) e repassa. No corpo do
/// servidor este arquivo só conta o aviso da área como rugido
/// (<see cref="MirrorIceCast"/>).
/// </summary>
public partial class Weapon
{
	/// <summary>No corpo do servidor de partida, que não tem o personagem: o
	/// poder que o jogo contou (Loadout: "gelo", "fogo" ou vazio). Nulo em todo outro corpo.</summary>
	public string PowerOverride { get; set; }

	/// <summary>O poder do lobo deste corpo (o personagem diz: <c>CharacterSkin.WolfPower</c>).</summary>
	public string WolfPower => PowerOverride
		?? (_body is Player player ? player.Character : (_body as Bot)?.Character)?.WolfPower ?? "";

	/// <summary>Este lobo tem o poder de gelo (a Eve Winter).</summary>
	public bool IcePower => WolfPower == IceRules.PowerId;

	/// <summary>Este lobo tem o poder de fogo (o Barut Darkness, 11/12): o mesmo gesto do gelo — a bola no
	/// botão direito, uma por uivo, e o chão de fogo no Q —, mas queima em vez de congelar (Weapon.Fire.cs).</summary>
	public bool FirePower => WolfPower == FireRules.PowerId;

	/// <summary>Este lobo tem um dos poderes de bola e área (gelo ou fogo): tudo o que é gesto — a mira, a
	/// bola, o aviso, o anel — vale igual para os dois; o que muda é o que pega em quem foi atingido.</summary>
	public bool ElementPower => IcePower || FirePower;

	/// <summary>O corpo do servidor: segue o jogo, não decide nada do gelo.</summary>
	private bool IceFollows => _body is Player { Driven: true };

	// ------------------------------------------------------------ a bola

	/// <summary>Tem uma bola guardada (uivou e ainda não atirou).</summary>
	public bool IceShotReady { get; private set; }

	/// <summary>0 solto, 1 com os braços à frente, mirando.</summary>
	public float IceAimBlend { get; private set; }

	private bool _iceAimWanted;

	/// <summary>Mirando a bola: botão direito segurado, no chão, com uma bola guardada.</summary>
	public bool IceAiming => _iceAimWanted && ElementPower && IceShotReady
		&& _form.IsWolf && !_health.IsDead && !IceCasting && !_iceAirWait && _iceSlamLeft <= 0 && !_diving && !_flying && !_charging && _body.IsOnFloor();

	/// <summary>O meio das duas palmas na mira, no mundo (quem desenha o lobo
	/// atualiza a cada quadro): a bola se forma e sai dali.</summary>
	public Vector3? IceHands { get; set; }

	/// <summary>O aviso da área foi cortado (quem lançou morreu ou deixou de
	/// ser lobo): o círculo some sem congelar.</summary>
	public event System.Action IceAreaCancelled;

	/// <summary>A bola saiu: de onde, para onde e quanto ela voa (s).</summary>
	public event System.Action<Vector3, Vector3, float> IceShotFired;

	/// <summary>O aviso da área começou, neste ponto do chão; o segundo valor diz
	/// se é o do pouso (a ultimate lançada no ar), que dura só o golpe.</summary>
	public event System.Action<Vector3, bool> IceAreaStarted;

	/// <summary>O gelo pegou: parado de vez (a área) ou lento (a bola), onde, e em quem.</summary>
	public event System.Action<bool, Vector3, List<Node3D>> IceLanded;

	/// <summary>Ganhou ou gastou a bola (o HUD e o brilho dos braços).</summary>
	public event System.Action<bool> IceChargeChanged;

	/// <summary>O uivo completo carrega uma bola. Só uma: uivar de novo com
	/// ela guardada não soma.</summary>
	public void GrantIceShot()
	{
		if (!ElementPower || IceShotReady) return;
		// No corpo do servidor o uivo pode acabar um instante depois de o
		// disparo dele já ter chegado: essa bola já foi.
		if (IceFollows && _iceSpentAgo < 0.6) return;
		IceShotReady = true;
		IceChargeChanged?.Invoke(true);
	}

	private double _iceSpentAgo = 99;

	/// <summary>No corpo do servidor: o jogo disparou (HostedMatch.ReadIce).
	/// A bola que o servidor contava vai embora — é por ela que ele sabe, e
	/// conta aos outros, se o lobo está mirando.</summary>
	public void SpendIceShot()
	{
		IceShotReady = false;
		_iceSpentAgo = 0;
	}

	/// <summary>No boneco de outro jogador: ele está mirando a bola (o estado
	/// que a partida conta). Só leva os braços à frente.</summary>
	public bool RemoteIceAim { get; set; }

	/// <summary>O botão direito, a cada passo. Soltou, a desistência
	/// (<see cref="CancelIceAim"/>) acaba: o próximo aperto mira de novo.</summary>
	public void SetIceAim(bool on)
	{
		if (!on) _iceAimCancelled = false;
		_iceAimWanted = on && !_iceAimCancelled;
	}

	private bool _iceAimCancelled;

	/// <summary>O clique esquerdo na mira: baixa os braços sem atirar. A bola
	/// fica guardada.</summary>
	public void CancelIceAim()
	{
		_iceAimCancelled = true;
		_iceAimWanted = false;
		_iceAimHeld = 0;
	}

	/// <summary>Há quanto tempo a mira está aberta (s). Soltar o botão dispara
	/// se ela chegou a abrir.</summary>
	private double _iceAimHeld;

	/// <summary>Uma bola no ar: de onde saiu, o rumo, até onde vai e quanto já andou (m).</summary>
	private sealed class IceBall
	{
		public Vector3 From, Heading;
		public float Length, Done;
		/// <summary>O caminho acaba em algo (parede, chão), não no fim do alcance.</summary>
		public bool Hits;
	}

	private readonly List<IceBall> _iceBalls = new();
	private double _iceFireHold;

	/// <summary>Do soltar o botão à bola sair (s): o tempo do empurrão do
	/// hadouken — os braços vão do lado do quadril à frente do peito.</summary>
	public const float ThrowTime = 0.14f;

	/// <summary>Quanto os braços ficam à frente depois que a bola sai (s).</summary>
	public const float ThrowHold = 0.38f;

	/// <summary>0 armado (as mãos ao lado do quadril, a bola entre elas),
	/// 1 lançado (os braços à frente). O corpo desenhado segue isto
	/// (<see cref="IceAimPose.Thrust"/>).</summary>
	public float IceThrust { get; private set; }

	private double _iceThrow;
	private bool _iceThrowing;

	/// <summary>Soltou o botão direito com a mira aberta: o lobo lança — os
	/// braços vão à frente e, no fim do empurrão (<see cref="ThrowTime"/>), a
	/// bola sai das mãos para onde a câmera aponta. (Quem chama já baixou a
	/// mira neste passo: vale a que estava aberta até agora.)</summary>
	public bool ReleaseIceShot()
	{
		bool aimed = _iceAimHeld > 0.05;
		_iceAimHeld = 0;
		if (IceFollows || _iceThrowing || !aimed || !ElementPower || !IceShotReady) return false;
		if (!_form.IsWolf || _health.IsDead || IceCasting || _diving || _flying || _charging || !_body.IsOnFloor()) return false;

		_iceThrowing = true;
		_iceThrow = ThrowTime;
		_iceFireHold = ThrowTime + ThrowHold;
		_iceAimWanted = false;
		_attackQueue = 0;
		_cooldown = ThrowTime + 0.4f;
		return true;
	}

	/// <summary>O fim do empurrão: a bola sai.</summary>
	private void FireIceShot()
	{
		_iceThrowing = false;
		if (!IceShotReady || !_form.IsWolf || _health.IsDead) return;

		// Das mãos (o meio das duas palmas, que o corpo desenhado conta: WolfFx),
		// ou de onde elas ficam na pose, sem corpo desenhado.
		Vector3 forward = -_body.GlobalTransform.Basis.Z;
		Vector3 palms = IceHands is Vector3 hands && hands.DistanceTo(_body.GlobalPosition) < 2.5f
			? hands : _body.GlobalPosition + Vector3.Up * 0.45f + forward * 0.95f;
		(Vector3 from, Vector3 to) = IceShotPath(palms);
		float flight = IceRules.BallTravel(from.DistanceTo(to));

		IceShotReady = false;
		Vector3 way = to - from;
		if (way.Length() > 0.05f) _iceBalls.Add(new IceBall { From = from, Heading = way.Normalized(), Length = way.Length(), Hits = IceRules.BallHits(way.Length()) });
		else LandIce(false, to);
		IceShotFired?.Invoke(from, to, flight);
		IceChargeChanged?.Invoke(false);
	}

	/// <summary>No boneco de outro jogador: a bola dele saiu agora — os
	/// braços vão à frente e ficam um instante.</summary>
	public void RemoteIceThrow()
	{
		_iceFireHold = ThrowHold;
		_iceRemoteThrow = ThrowHold;
		RemoteIceReady = false;
	}

	/// <summary>No boneco de outro jogador: ele tem a bola guardada — uivou
	/// até o fim (o boneco viu) e ainda não atirou. É o que acende as mãos
	/// dele para os outros (WolfFx): mãos acesas, pode atirar; escuras, não.</summary>
	public bool RemoteIceReady { get; set; }

	private double _iceRemoteThrow;

	/// <summary>De onde a bola sai e até onde voa: das mãos no rumo do que a
	/// câmera vê no meio da tela (um corpo conta: é nele que se mira), reto
	/// até bater no cenário ou acabar o alcance. Os corpos não a param — quem
	/// a estoura no caminho é a passagem perto de um inimigo (<see cref="TickIce"/>),
	/// e assim o alvo que saiu do lugar não deixa a bola parada no ar.
	///
	/// A câmera da mira fica por cima do ombro direito (Player.IceAimShoulder),
	/// e a linha das mãos até o alvo não é a da câmera: um poste ao lado do
	/// lobo, que a câmera via passar, ficava no caminho das mãos, e a bola
	/// estourava nele em vez de ir aonde se mirou (Jhon, 08/12). Quando o
	/// cenário corta o caminho das mãos antes do ponto mirado, a bola sai do
	/// lugar mais perto das mãos, a caminho da linha da câmera, de onde o
	/// ponto mirado se alcança — a câmera mostrou que de lá a linha é livre.</summary>
	private (Vector3 Start, Vector3 End) IceShotPath(Vector3 hands)
	{
		Camera3D camera = (_body as Player)?.AimCamera;
		Vector3 forward = camera != null ? -camera.GlobalBasis.Z : -_body.GlobalTransform.Basis.Z;
		Vector3 from = camera != null ? camera.GlobalPosition : hands;
		// O raio sai da altura do lobo (a câmera fica atrás dele).
		from += forward * Mathf.Max((_body.GlobalPosition - from).Dot(forward), 0f);
		Vector3 far = from + forward * IceRules.BallRange;

		// (o aliado na frente não é alvo: a mira passa por ele e vai ao que está atrás)
		var query = PhysicsRayQueryParameters3D.Create(from, far);
		query.Exclude = IceAllies();
		var hit = _body.GetWorld3D().DirectSpaceState.IntersectRay(query);
		Vector3 seen = hit.Count > 0 ? (Vector3)hit["position"] : far;

		Vector3 end = IceLane(hands, seen, forward, out bool clear);
		if (clear || camera == null) return (hands, end);

		// O ponto da linha da câmera ao lado das mãos (nunca atrás do começo do raio).
		Vector3 sight = from + forward * Mathf.Max((hands - from).Dot(forward), 0f);
		foreach (float t in new[] { 0.25f, 0.5f, 0.75f, 1f })
		{
			Vector3 start = hands.Lerp(sight, t);
			// A bola não aparece do outro lado do que estava entre as mãos e ali.
			if (Blocked(hands, start)) break;
			Vector3 lane = IceLane(start, seen, forward, out bool open);
			if (open) return (start, lane);
		}
		return (hands, end);
	}

	/// <summary>A bola saindo de <paramref name="start"/> rumo a
	/// <paramref name="seen"/>: até onde vai, e se chega ao ponto mirado (ou
	/// passa dele) antes de o cenário a parar.</summary>
	private Vector3 IceLane(Vector3 start, Vector3 seen, Vector3 forward, out bool clear)
	{
		Vector3 reach = seen - start;
		Vector3 heading = TowardSight(reach.Length() > 0.6f ? reach.Normalized() : forward, forward);
		Vector3 end = start + heading * IceRules.BallRange;
		var path = PhysicsRayQueryParameters3D.Create(start, end);
		path.Exclude = IceBodies();
		var blocked = _body.GetWorld3D().DirectSpaceState.IntersectRay(path);
		if (blocked.Count == 0) { clear = true; return end; }
		Vector3 stop = (Vector3)blocked["position"];
		// Parou na própria coisa mirada (a parede para onde se apontou) ou depois do alvo: vale.
		// (medido no rumo da bola: com o rumo limitado ela não passa pelo ponto mirado, passa ao lado dele)
		clear = start.DistanceTo(stop) >= reach.Dot(heading) - 0.5f;
		return stop;
	}

	/// <summary>O quanto o rumo da bola pode sair do rumo da câmera (graus). A câmera da mira fica 0,85 m à
	/// direita do lobo e a bola sai das mãos, no meio dele: para chegar ao ponto que a câmera vê, ela tem
	/// de virar para a direita — nada a 15 m (3°), mas 22° com o ponto a 3 m e de lado ou para trás com ele
	/// a 1 m (o chão perto, uma parede ao lado, alguém encostado). Jhon, 12/12: "às vezes miro em um local e
	/// ele entorta para o lado, indo para direção contrária que mirei". Com o limite, de perto a bola vai
	/// para onde a câmera aponta e passa a menos de um passo do ponto mirado (ela estoura num raio de
	/// 5,5 m: de perto não é a pontaria que conta); a partir de uns 6 m, chega nele exato.</summary>
	[Export] public float IceAimMaxTurn = 10f;

	/// <summary>O rumo pedido, sem sair mais que <see cref="IceAimMaxTurn"/> do rumo da câmera.</summary>
	private Vector3 TowardSight(Vector3 heading, Vector3 forward)
	{
		float limit = Mathf.DegToRad(IceAimMaxTurn);
		if (heading.AngleTo(forward) <= limit) return heading;
		Vector3 axis = forward.Cross(heading);
		// (o ponto mirado está exatamente atrás das mãos: não há lado para onde virar)
		return axis.LengthSquared() < 1e-8f ? forward : forward.Rotated(axis.Normalized(), limit);
	}

	/// <summary>O cenário corta a linha de <paramref name="a"/> a <paramref name="b"/>.</summary>
	private bool Blocked(Vector3 a, Vector3 b)
	{
		if (a.DistanceTo(b) < 0.02f) return false;
		var query = PhysicsRayQueryParameters3D.Create(a, b);
		query.Exclude = IceBodies();
		return _body.GetWorld3D().DirectSpaceState.IntersectRay(query).Count > 0;
	}

	/// <summary>Os corpos de todos os que lutam (para um raio que só quer o cenário).</summary>
	private Godot.Collections.Array<Rid> IceBodies()
	{
		var bodies = new Godot.Collections.Array<Rid> { _body.GetRid() };
		foreach (string group in Groups.Fighters)
			foreach (Node node in GetTree().GetNodesInGroup(group))
				if (node is CollisionObject3D body && body != _body) bodies.Add(body.GetRid());
		return bodies;
	}

	/// <summary>O próprio corpo e os dos aliados (para o raio da mira, que passa por eles).</summary>
	private Godot.Collections.Array<Rid> IceAllies()
	{
		var bodies = new Godot.Collections.Array<Rid> { _body.GetRid() };
		foreach (string group in Groups.Fighters)
			foreach (Node node in GetTree().GetNodesInGroup(group))
				if (node is CollisionObject3D body && body != _body && body.GetNodeOrNull<Health>("Health") is Health health && health.Team == _health.Team)
					bodies.Add(body.GetRid());
		return bodies;
	}

	/// <summary>Os inimigos vivos, de pé no mundo.</summary>
	private List<CharacterBody3D> IceEnemies()
	{
		var enemies = new List<CharacterBody3D>();
		foreach (string group in Groups.Fighters)
			foreach (Node node in GetTree().GetNodesInGroup(group))
			{
				if (node is not CharacterBody3D fighter || fighter == _body || !fighter.IsInsideTree() || fighter.CollisionLayer == 0) continue;
				if (enemies.Contains(fighter)) continue;
				Health health = fighter.GetNodeOrNull<Health>("Health");
				if (health == null || health.IsDead || health.Team == _health.Team) continue;
				enemies.Add(fighter);
			}
		return enemies;
	}

	// ------------------------------------------------------------ a área

	private double _iceCastLeft;
	private Vector3 _iceCenter;
	private bool _iceMirror;

	/// <summary>No aviso da área (no jogo de quem lança ou, espelhado, no corpo do servidor).</summary>
	public bool IceCasting => _iceCastLeft > 0;

	/// <summary>O aviso segura o lobo no lugar (<see cref="Player.Frozen"/>).
	/// Só no jogo de quem lança: o corpo do servidor para pelo comando dele,
	/// que já vem parado — se parasse por conta própria, pararia atrasado e
	/// soltaria atrasado, e a correção puxaria o lobo.</summary>
	public bool IceHolds => (IceCasting || _iceSlamLeft > 0) && !_iceMirror;

	/// <summary>O fim do aviso em que as garras descem ao chão (s): elas
	/// chegam nele na hora em que a área congela.</summary>
	public const float SlamTime = 0.14f;

	/// <summary>Quanto o lobo fica com as garras cravadas depois de congelar (s).</summary>
	public const float SlamHold = 0.45f;

	private double _iceSlamLeft;

	/// <summary>No gesto da ultimate: do começo do aviso ao fim do golpe no chão.</summary>
	public bool IceUltPosed => IceCasting || _iceAirWait || _iceSlamLeft > 0;

	/// <summary>Q no ar (Jhon, 08/12: "posso ultar com o winter no ar, ele só vai
	/// aplicar a ult ao cair no chão"): o lobo sobe os braços com a carga e a
	/// segura no alto até pousar; só então o aviso da área começa e as garras
	/// descem.</summary>
	public bool IceAirWait => _iceAirWait;

	/// <summary>Com a carga se formando entre as mãos: no ar, esperando o chão, ou no aviso.</summary>
	public bool IceGathering => IceCasting || _iceAirWait;

	private bool _iceAirWait, _iceFromAir;

	/// <summary>A ultimate saiu no ar: quem vê de fora mostra o lobo subindo a carga.</summary>
	public event System.Action IceAirStarted;

	/// <summary>A espera no ar é a de outro jogador (o boneco dele): quem diz
	/// que pousou é o aviso da área que chega (<see cref="MirrorIceCast"/>).</summary>
	private bool _iceAirMirror;
	private double _iceAirGround;

	/// <summary>No boneco de outro jogador: ele lançou a ultimate no ar. Os
	/// braços sobem com a carga e esperam o aviso do pouso. Sem ele (o dono
	/// morreu, o servidor recusou), a pose se desfaz: no chão há 1 s, ou no
	/// tempo máximo da espera.</summary>
	public void MirrorIceAir()
	{
		if (IceCasting || _iceAirWait) return;
		_iceAirWait = true;
		_iceAirMirror = true;
		_iceAirTime = 0;
		_iceAirGround = 0;
	}
	private double _iceAirTime;
	private float _iceAirPhase;
	/// <summary>A duração do aviso que está correndo (s): o inteiro ou o do pouso.</summary>
	private float _iceCastTotal = IceRules.AreaWindup;

	/// <summary>Os braços chegam ao alto em tanto tempo (s) quando a ultimate é no ar.</summary>
	public const float AirRise = 0.3f;

	/// <summary>A fase do gesto com os braços no alto (o fim da subida em IceAimPose).</summary>
	public const float AirUpPhase = 0.62f;

	/// <summary>Quanto tempo no máximo a carga espera no ar (s): passado isto ela se desfaz.</summary>
	public const float AirMax = 8f;

	/// <summary>Quanto do aviso passou (0 a 1; fica em 1 com as garras no chão).</summary>
	public float IceUltPhase => IceCasting
		// Vindo do ar os braços já estão no alto, onde pararam: ficam ali até o golpe.
		? _iceFromAir ? _iceAirPhase : Mathf.Clamp(1f - (float)(_iceCastLeft / _iceCastTotal), 0f, 1f)
		: _iceAirWait ? AirUpPhase * Mathf.SmoothStep(0f, 1f, Mathf.Clamp((float)(_iceAirTime / AirRise), 0f, 1f))
		: _iceSlamLeft > 0 ? 1f : 0f;

	/// <summary>0 com os braços no alto, 1 com as garras no chão.</summary>
	public float IceSlam => IceCasting ? Mathf.Clamp(1f - (float)(_iceCastLeft / SlamTime), 0f, 1f) : _iceSlamLeft > 0 ? 1f : 0f;

	/// <summary>As garras bateram no chão (a área congelou), em qualquer
	/// corpo que mostre o gesto: o de quem lança e o boneco dele nos outros jogos.</summary>
	public event System.Action IceSlammed;

	/// <summary>Um inimigo encostou na barreira e congelou (o centro da área
	/// e quem foi), no jogo de quem lançou.</summary>
	public event System.Action<Vector3, List<Node3D>> IceTouched;

	/// <summary>A barreira desta área: até quando fica de pé, e quem ela já
	/// congelou (os de dentro no começo, e cada um que encostou).</summary>
	private double _iceWallLeft;
	private readonly HashSet<ulong> _iceWallCaught = new();

	/// <summary>O gelo pegou alguém (a bola ou a área), no jogo de quem lançou:
	/// é o retorno de tiro acertado — o som e o X na mira (Jhon, 07/12: "ao
	/// acertar, deve ter aquele barulho de tiro acertado também").</summary>
	public event System.Action IceHit;

	/// <summary>O quadro de física do último <see cref="IceHit"/>: vários pegos no mesmo instante (a bola
	/// estourando em três, as parcelas de fogo de três que queimam juntos) dão um retorno só, não três sons
	/// empilhados.</summary>
	private ulong _powerHitFrame = ulong.MaxValue;

	/// <summary>
	/// O poder de quem joga nesta máquina pegou alguém: o som de acerto e o X na mira (<see cref="IceHit"/>),
	/// uma vez por quadro. É também o retorno de cada parcela da queima da bola de fogo e do chão de fogo
	/// (Jhon, 12/12: "quando lançar a bola de fogo, devo ficar ouvindo o barulho de dano até acabar e os sinais
	/// ao redor da mira"), offline (<see cref="FireDamage"/>) e online, quando o servidor avisa que a parcela
	/// saiu (NetMatch, <c>Hurt</c>).
	/// </summary>
	public void PowerHit()
	{
		ulong frame = Engine.GetPhysicsFrames();
		if (frame == _powerHitFrame) return;
		_powerHitFrame = frame;
		IceHit?.Invoke();
	}

	/// <summary>Quanto do aviso já passou, de 0 a 1.</summary>
	public float IceCastProgress => IceCasting ? Mathf.Clamp(1f - (float)(_iceCastLeft / _iceCastTotal), 0.01f, 1f) : 0f;

	/// <summary>Q, de lobo de gelo: gasta a carga do especial e começa o
	/// aviso da área, em volta de onde o lobo está. No chão.</summary>
	public bool TryIceArea()
	{
		if (IceFollows || !ElementPower || IceCasting || _iceAirWait) return false;
		if (_charging || _diving || _flying) return false;
		if (!_form.IsWolf || !_form.CanAttack || !PounceReady) return false;

		SpendSpecial();
		_iceAimWanted = false;
		_attackQueue = 0;
		_iceMirror = false;
		// No ar a carga sobe e espera o chão: a área só é avisada no pouso. Os
		// outros jogos ficam sabendo só do gesto (IceAirStarted), para o boneco
		// subir os braços com a carga também.
		if (!_body.IsOnFloor())
		{
			_iceAirWait = true;
			_iceAirMirror = false;
			_iceAirTime = 0;
			IceAirStarted?.Invoke();
			return true;
		}
		BeginIceCast(false);
		return true;
	}

	/// <summary>O aviso da área começa, em volta de onde o lobo está: no chão
	/// ao apertar o Q, ou no pouso, se a ultimate foi no ar.</summary>
	private void BeginIceCast(bool fromAir)
	{
		_iceFromAir = fromAir;
		// Vindo do ar os braços já estão no alto: ao pousar só falta o golpe.
		_iceCastTotal = fromAir ? IceRules.AreaLandWindup : IceRules.AreaWindup;
		_iceCastLeft = _iceCastTotal;
		_iceCenter = _body.GlobalPosition + Vector3.Up * ((_body as Player)?.FeetOffset ?? -0.875f);
		_iceWall = FirePower ? null : IceWall.Raise(_body.GetParent(), _iceCenter, _iceCastTotal, IceRules.AreaSeconds);
		IceAreaStarted?.Invoke(_iceCenter, fromAir);
	}

	/// <summary>No corpo do servidor: o jogo avisou que a área começou. O
	/// corpo conta como rugindo pelo tempo do aviso (quem vê de fora vê o
	/// gesto), sem efeito nenhum.</summary>
	public void MirrorIceCast(Vector3 center, bool landing = false)
	{
		_iceMirror = true;
		// O boneco de quem lançou no ar: os braços já estão no alto (onde a
		// espera os deixou, se este jogo a viu), só falta o golpe.
		_iceFromAir = landing;
		_iceAirPhase = _iceAirWait ? IceUltPhase : AirUpPhase;
		_iceAirWait = false;
		_iceCastTotal = landing ? IceRules.AreaLandWindup : IceRules.AreaWindup;
		_iceCastLeft = _iceCastTotal;
		// A barreira sobe neste jogo também (o servidor, o jogo dos outros),
		// no centro que quem lançou mandou: a mesma parede em todo lugar.
		_iceWall = FirePower ? null : IceWall.Raise(_body.GetParent(), center, _iceCastTotal, IceRules.AreaSeconds);
	}

	private IceWall _iceWall;

	/// <summary>No boneco de outro jogador: o aviso dele foi cortado.</summary>
	public void CancelIceMirror()
	{
		if (!_iceMirror) return;
		_iceCastLeft = 0;
		if (_iceWall != null && IsInstanceValid(_iceWall)) _iceWall.Cancel();
	}

	// ------------------------------------------------------------ o passo

	private void TickIce(double delta)
	{
		// O lance: os braços vão à frente em ThrowTime, a bola sai, e eles ficam
		// mais um instante (é o gesto do tiro).
		if (_iceThrowing)
		{
			_iceThrow -= delta;
			if (!_form.IsWolf || _health.IsDead) _iceThrowing = false;
			else if (_iceThrow <= 0) FireIceShot();
		}
		if (_iceFireHold > 0) _iceFireHold -= delta;
		if (_iceRemoteThrow > 0) _iceRemoteThrow -= delta;
		bool thrown = _iceThrowing || _iceRemoteThrow > 0 || (_iceFireHold > 0 && !IceAiming);
		IceThrust = thrown ? Mathf.MoveToward(IceThrust, 1f, (float)delta / ThrowTime)
			: IceAimBlend <= 0f || IceAiming || RemoteIceAim ? Mathf.MoveToward(IceThrust, 0f, (float)delta / 0.2f) : IceThrust;
		bool posed = IceAiming || _iceFireHold > 0 || (RemoteIceAim && ElementPower);
		IceAimBlend = Mathf.MoveToward(IceAimBlend, posed ? 1f : 0f, (float)delta / (posed ? 0.12f : 0.2f));
		if (IceAiming) _iceAimHeld += delta;
		else if (_iceAimWanted || IceAimBlend <= 0f) _iceAimHeld = 0;
		if (_iceSpentAgo < 99) _iceSpentAgo += delta;

		// Morreu com a bola guardada: ela vai embora com esta vida.
		if (IceShotReady && _health.IsDead)
		{
			IceShotReady = false;
			IceChargeChanged?.Invoke(false);
		}

		// A barreira de pé: o inimigo que encosta nela congela (uma vez cada).
		if (_iceWallLeft > 0)
		{
			_iceWallLeft -= delta;
			var touched = new List<Node3D>();
			foreach (CharacterBody3D enemy in IceEnemies())
			{
				if (_iceWallCaught.Contains(enemy.GetInstanceId())) continue;
				Vector3 at = enemy.GlobalPosition;
				float flat = new Vector2(at.X - _iceCenter.X, at.Z - _iceCenter.Z).Length();
				if (!IceRules.OnWall(flat, at.Y - IceRules.BodyHalfHeight - _iceCenter.Y)) continue;
				_iceWallCaught.Add(enemy.GetInstanceId());
				touched.Add(enemy);
			}
			if (touched.Count > 0)
			{
				PowerHit();
				if (FirePower) FireTouched(touched);
				else foreach (Node3D victim in touched) IceChill.Apply(victim, true, IceRules.AreaSeconds, _health.Team);
				IceTouched?.Invoke(_iceCenter, touched);
			}
			// O chão de fogo arde em quem fica dentro (Weapon.Fire.cs).
			if (FirePower) BurnInside(delta);
		}
		TickFire(delta);

		// A ultimate no ar: segura a carga no alto até pousar, e então o aviso começa.
		if (_iceAirWait)
		{
			_iceAirTime += delta;
			if (!_form.IsWolf || _health.IsDead || _iceAirTime > AirMax) _iceAirWait = false;
			else if (_iceAirMirror)
			{
				// O boneco de outro jogador espera o aviso do pouso; no chão e sem ele, desfaz.
				_iceAirGround = _body.IsOnFloor() ? _iceAirGround + delta : 0;
				if (_iceAirGround > 1.0) _iceAirWait = false;
			}
			else if (_body.IsOnFloor() && _iceAirTime > 0.05)
			{
				// Pousou: o golpe sai já, dos braços onde estavam.
				_iceAirPhase = IceUltPhase;
				_iceAirWait = false;
				BeginIceCast(true);
			}
		}

		if (_iceSlamLeft > 0)
		{
			_iceSlamLeft -= delta;
			if (!_form.IsWolf || _health.IsDead) _iceSlamLeft = 0;
		}

		if (_iceCastLeft > 0)
		{
			// Morreu ou deixou de ser lobo no aviso: a área não sai.
			if (!_form.IsWolf || _health.IsDead)
			{
				_iceCastLeft = 0;
				if (_iceWall != null && IsInstanceValid(_iceWall)) _iceWall.Cancel();
				if (!_iceMirror) IceAreaCancelled?.Invoke();
			}
			else
			{
				_iceCastLeft -= delta;
				if (_iceCastLeft <= 0)
				{
					_iceCastLeft = 0;
					_iceSlamLeft = SlamHold;
					IceSlammed?.Invoke();
					if (!_iceMirror) LandIce(true, _iceCenter);
				}
			}
		}

		// As bolas no ar: cada uma anda o pedaço deste passo e estoura onde
		// passa mais perto de um inimigo (se for perto o bastante e sem parede
		// no meio) ou, sem ninguém, no fim do caminho.
		for (int i = _iceBalls.Count - 1; i >= 0; i--)
		{
			IceBall ball = _iceBalls[i];
			float step = Mathf.Min(IceRules.BallSpeed * (float)delta, ball.Length - ball.Done);
			Vector3 at = ball.From + ball.Heading * ball.Done;
			bool last = ball.Done + step >= ball.Length - 0.001f;

			float nearest = float.MaxValue;
			foreach (CharacterBody3D enemy in IceEnemies())
			{
				(float along, float gap) = IceRules.Approach(N(at), N(ball.Heading), step, N(enemy.GlobalPosition));
				// O mais perto ainda é o fim do pedaço: ela está chegando — no próximo passo.
				if (gap > IceRules.BallFuse || (along >= step - 0.001f && !last) || along >= nearest) continue;
				if (IceReaches(at + ball.Heading * along, enemy)) nearest = along;
			}

			if (nearest < float.MaxValue || last)
			{
				_iceBalls.RemoveAt(i);
				// Passou perto de alguém ou bateu em algo: estoura. Chegou ao fim
				// do alcance no ar: some (o desenho dela se desfaz sozinho).
				if (nearest < float.MaxValue || ball.Hits)
					LandIce(false, at + ball.Heading * (nearest < float.MaxValue ? nearest : step));
			}
			else ball.Done += step;
		}
	}

	/// <summary>O gelo pega: os inimigos vivos ao alcance de <paramref name="point"/>
	/// — a 2 m de onde a bola estourou (parede no meio protege) ou dentro do
	/// círculo da área.</summary>
	private void LandIce(bool frozen, Vector3 point)
	{
		var victims = new List<Node3D>();
		foreach (CharacterBody3D fighter in IceEnemies())
		{
			Vector3 at = fighter.GlobalPosition;
			if (frozen)
			{
				float flat = new Vector2(at.X - point.X, at.Z - point.Z).Length();
				if (!IceRules.InArea(flat, at.Y - IceRules.BodyHalfHeight - point.Y)) continue;
			}
			else
			{
				// A distância é até o corpo em pé (dos pés à cabeça), não só até o meio dele.
				Vector3 nearest = new(at.X, Mathf.Clamp(point.Y, at.Y - IceRules.BodyHalfHeight, at.Y + IceRules.BodyHalfHeight), at.Z);
				if (nearest.DistanceTo(point) > IceRules.BallRadius || !IceReaches(point, fighter)) continue;
			}
			victims.Add(fighter);
		}

		float seconds = frozen ? IceRules.AreaSeconds : IceRules.BallSeconds;
		if (victims.Count > 0) PowerHit();
		if (FirePower) FireLanded(frozen, point, victims);
		else foreach (Node3D victim in victims) IceChill.Apply(victim, frozen, seconds, _health.Team);
		if (frozen && IceRules.AreaWall)
		{
			// A barreira sobe agora: quem já foi pego não é pego de novo por ela.
			_iceWallLeft = IceRules.AreaSeconds;
			_iceWallCaught.Clear();
			foreach (Node3D victim in victims) _iceWallCaught.Add(victim.GetInstanceId());
		}
		IceLanded?.Invoke(frozen, point, victims);
	}

	/// <summary>Do estouro da bola até o corpo sem parede no meio.</summary>
	private bool IceReaches(Vector3 point, CharacterBody3D fighter)
	{
		Vector3 to = fighter.GlobalPosition;
		Vector3 gap = to - point;
		// Estourou no próprio corpo: não há o que estar no meio.
		if (gap.Length() < 0.35f) return true;
		var query = PhysicsRayQueryParameters3D.Create(point + gap.Normalized() * 0.15f, to);
		query.Exclude = IceBodies();
		return _body.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
	}
}

/// <summary>O gelo num corpo qualquer: a regra (lento ou parado) em quem
/// este jogo move e a crosta de gelo em volta, até passar.</summary>
public static class IceChill
{
	public static void Apply(Node3D body, bool frozen, float seconds, int casterTeam = 0)
	{
		if (body == null || !GodotObject.IsInstanceValid(body)) return;
		if (body is Player player) player.ApplyChill(frozen, seconds);
		else if (body is Bot bot) bot.ApplyChill(frozen, seconds);
		// O gelo de um inimigo de quem joga aqui sai avermelhado.
		IceCrust.On(body, seconds, frozen, IceFx.IsFoe(body, casterTeam));
	}
}
