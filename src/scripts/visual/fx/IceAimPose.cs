using Godot;

/// <summary>
/// O hadouken do lobo de gelo, no ataque da bola (Jhon, 07/12: "igual ao
/// hadouken que te mandei, ele arma e espera igual a imagem 1 e lança como na
/// imagem 2"; "mexa em tudo, curvatura da coluna, posicionamento das pernas,
/// mãos"). Entra depois da animação, no esqueleto do lobo, em dois tempos:
///
/// - **armado** (<see cref="Thrust"/> 0, enquanto o botão está segurado): a
///   base abre e o quadril desce, a coluna curva para a frente e o tronco gira
///   para a direita, e as duas mãos vão em concha para a frente do lado
///   direito do abdômen — a direita por cima, a esquerda por baixo, as palmas
///   uma para a outra — com a bola entre elas;
/// - **lançado** (<see cref="Thrust"/> 1, ao soltar): o pé esquerdo dá o
///   passo, o quadril avança e desce, a perna de trás estica, o tronco volta e
///   se joga à frente, e os dois braços estendem diante do peito, os punhos
///   juntos, as palmas para o alvo — as garras de cima para cima, as de baixo
///   para baixo — com a bola na frente delas, de onde ela sai.
///
/// A pose sai do repouso do esqueleto, não da animação do momento: braços e
/// pernas são resolvidos da raiz à ponta (o cotovelo e o joelho dobram para o
/// lado pedido), a mão recebe a direção dos dedos e da palma — repartindo a
/// torção pelo braço todo, com teto (veja <see cref="Arm"/>) — e os pés ficam
/// chatos no chão. A base
/// (<see cref="Stance"/>: os pés plantados) só entra com o lobo parado; andando, os
/// pés são os do clipe, mas o quadril segue embaixo e o tronco e a cabeça na pose. Os números foram acertados olhando o lobo de gelo no Godot, com esta
/// mesma conta (maquete em src/tools/lobo/gelo, pose.gd e braco.gd).
///
/// E o gesto da **ultimate** (a área de gelo; Jhon, 07/12: "capriche na
/// animação do lobo na ultimate, tem que ser mais impactante"), em
/// <see cref="Cast"/>: o lobo se recolhe com os braços cruzados no peito, sobe
/// arqueando as costas com os dois braços acima da cabeça — a carga se forma
/// entre as mãos — e, na hora em que a área congela, desce de uma vez e crava
/// as garras no chão, a cabeça erguida. Esse é inteiro do repouso (quadril,
/// pernas, coluna, cabeça e braços): não depende da animação que estiver
/// tocando. Maquete: src/tools/lobo/gelo, ult.gd.
/// </summary>
public partial class IceAimPose : SkeletonModifier3D
{
	/// <summary>0 a animação como está, 1 a pose inteira.</summary>
	public float Blend { get; set; }

	/// <summary>0 armado (as mãos ao lado do quadril), 1 lançado (os braços à frente).</summary>
	public float Thrust { get; set; }

	/// <summary>0 as pernas da animação (o lobo anda), 1 a base do golpe (parado).</summary>
	public float Stance { get; set; } = 1f;

	/// <summary>Quanto o tronco gira armado (para a direita) e lançado, em graus.</summary>
	public float ChargeTwist { get; set; } = -24f;
	public float ThrustTwist { get; set; } = 6f;

	/// <summary>Quanto a coluna curva para a frente armado e lançado, em graus
	/// (eram 8 e 14 até 08/12), e a parte disso que já começa no quadril.</summary>
	public float ChargeLean { get; set; } = 22f;
	public float ThrustLean { get; set; } = 30f;
	public float HipsLean { get; set; } = 0.3f;

	/// <summary>Quanto o quadril desce armado e lançado, em comprimentos de
	/// perna (eram 0,05 e 0,07, e só com o lobo parado).</summary>
	public float ChargeDrop { get; set; } = 0.13f;
	public float ThrustDrop { get; set; } = 0.15f;

	/// <summary>Na mira o lobo anda a 1 m/s (<see cref="IceRules.AimMoveSpeed"/>),
	/// e o andar do clipe é de 3,95 m/s: tocado a um quarto, era uma passada
	/// enorme em câmera lenta, e o corpo parecia deslizar (Jhon, 08/12: "a
	/// animação do lobo está muito mais lenta que a passada dele... o lobo
	/// praticamente desliza"). Na mira os pés do clipe vão só esta fração do
	/// passo — passos curtos — e o <see cref="WolfVisual"/> toca o clipe mais
	/// depressa na mesma razão: o pé de apoio acompanha o chão.</summary>
	public const float AimStep = 0.5f;

	/// <summary>Quanto do sobe-e-desce do quadril do clipe volta no passo (0 o
	/// quadril parado na altura da base, 1 o do clipe inteiro; até 4% da perna
	/// para cada lado), e quantos graus o tronco pende para a frente quando o
	/// quadril desce no apoio — o peso caindo no pé (Jhon, 08/12: "subir e descer ou ir para frente e para trás
	/// sincronizado aos passos, efeito da física").</summary>
	public float Bob { get; set; } = 0.55f;
	public float BobPitch { get; set; } = 3.5f;

	/// <summary>A respiração na mira: um ciclo a cada <see cref="BreathPeriod"/>
	/// segundos (tenso, mais curto que os 2 s do parado), o peito abrindo
	/// <see cref="BreathChest"/> graus e os ombros subindo com ele (as mãos e a
	/// bola sobem junto). A cabeça fica firme no alvo.</summary>
	public float BreathPeriod { get; set; } = 1.5f;
	public float BreathChest { get; set; } = 3f;

	private float _breath, _meanHeight, _bobWeight;
	private bool _posing;

	/// <summary>O meio da bola, no espaço do esqueleto: entre as palmas,
	/// armado; à frente delas, lançado. Vale enquanto a pose está de pé
	/// (<see cref="Blend"/> acima de zero).</summary>
	public Vector3 Hands { get; private set; }

	/// <summary>0 nada, 1 o gesto da ultimate inteiro (vale por cima do hadouken).</summary>
	/// <summary>0 no chão, 1 no ar: com a ultimate lançada no salto as pernas e o
	/// quadril seguem a animação do corpo, e só os braços e a coluna fazem o gesto.</summary>
	public float Air { get; set; }

	public float Cast { get; set; }

	/// <summary>Quanto do aviso da área já passou, de 0 a 1: recolhe, sobe, segura no alto.</summary>
	public float CastPhase { get; set; }

	/// <summary>0 no alto, 1 com as garras cravadas no chão.</summary>
	public float Slam { get; set; }

	private int _hips = -1, _head = -1, _neck = -1, _spine = -1, _spine1 = -1, _spine2 = -1;
	private readonly int[] _left = { -1, -1, -1 }, _right = { -1, -1, -1 };
	private readonly int[] _leftLeg = { -1, -1, -1 }, _rightLeg = { -1, -1, -1 };
	private bool _searched;

	public override void _ProcessModificationWithDelta(double delta)
	{
		Skeleton3D skeleton = GetSkeleton();
		float blend = Mathf.Clamp(Blend, 0f, 1f);
		float cast = Mathf.Clamp(Cast, 0f, 1f);
		if (skeleton == null || (blend <= 0.001f && cast <= 0.001f)) { _posing = false; return; }
		if (!_searched) Search(skeleton);
		if (_left[2] < 0 || _right[2] < 0 || _hips < 0 || _head < 0) return;
		if (cast > 0.001f)
		{
			Ultimate(skeleton, cast * cast * (3f - 2f * cast));
			return;
		}
		blend = blend * blend * (3f - 2f * blend);
		float u = Mathf.Clamp(Thrust, 0f, 1f);
		u = u * u * (3f - 2f * u);

		// Os eixos do corpo saem do repouso: a pose não depende de onde a animação está.
		Vector3 up = (skeleton.GetBoneGlobalRest(_head).Origin - skeleton.GetBoneGlobalRest(_hips).Origin).Normalized();
		Vector3 across = (skeleton.GetBoneGlobalRest(_left[0]).Origin - skeleton.GetBoneGlobalRest(_right[0]).Origin).Normalized();
		Vector3 forward = across.Cross(up).Normalized();
		Vector3 side = up.Cross(forward).Normalized();

		// A base, firme (Jhon, 08/12: "sinto falta de articulação nessa posição...
		// a base mais firme, a coluna mais curvada"): o quadril desce bem, os pés
		// abrem, e a curva da coluna começa nele. E vale parado e andando: o
		// quadril fica embaixo também no passo, com as pernas indo por alcance ao
		// pé do clipe — antes a base saía inteira quando o lobo andava, e ele
		// subia e descia a cada passo de lado ("a cabeça dele sobe estranhamente,
		// ele não mantém a posição"; "fica subindo e descendo rápido, como se
		// estivesse com glitches": a base ligava e desligava em volta de 0,6 m/s).
		// Parado (Stance 1) os pés são os da base; andando (0), os do clipe.
		float stance = blend * Mathf.Clamp(Stance, 0f, 1f);
		float lean = Mathf.DegToRad(Mathf.Lerp(ChargeLean, ThrustLean, u)) * blend;
		float twist = Mathf.DegToRad(Mathf.Lerp(ChargeTwist, ThrustTwist, u)) * blend;
		// A respiração: 0 expirado, 1 o peito cheio.
		_breath = Mathf.Wrap(_breath + (float)delta / Mathf.Max(BreathPeriod, 0.2f), 0f, 1f);
		float inhale = (0.5f - 0.5f * Mathf.Cos(_breath * Mathf.Tau)) * blend;
		float chest = Mathf.DegToRad(BreathChest) * inhale;
		var tilt = new Quaternion(side, lean * HipsLean);
		if (_leftLeg[2] >= 0 && _rightLeg[2] >= 0)
		{
			float leg = (skeleton.GetBoneGlobalRest(_leftLeg[1]).Origin - skeleton.GetBoneGlobalRest(_leftLeg[0]).Origin).Length()
				+ (skeleton.GetBoneGlobalRest(_leftLeg[2]).Origin - skeleton.GetBoneGlobalRest(_leftLeg[1]).Origin).Length();
			// Os pés do clipe, antes de o quadril descer.
			Transform3D leftStep = skeleton.GetBoneGlobalPose(_leftLeg[2]), rightStep = skeleton.GetBoneGlobalPose(_rightLeg[2]);
			Transform3D hips = skeleton.GetBoneGlobalPose(_hips);
			// A altura do quadril é a da base, medida do repouso, e não a do clipe
			// mais a descida: o andar de lado já abaixa o quadril, e somando as
			// duas a cabeça afundava 20 cm a cada passo. Assim ela fica na mesma
			// altura parado e andando; as pernas acham o pé do clipe por alcance.
			// O passo volta por cima dela: o quanto o quadril do clipe está acima
			// ou abaixo da média dele (a média anda devagar, 0,35 s), só andando.
			float clipHeight = hips.Origin.Dot(up);
			if (!_posing) _meanHeight = clipHeight;
			_posing = true;
			_meanHeight = Mathf.Lerp(_meanHeight, clipHeight, 1f - Mathf.Exp(-(float)delta / 0.35f));
			float walking = 1f - Mathf.Clamp(Stance, 0f, 1f);
			_bobWeight = Mathf.MoveToward(_bobWeight, walking, (float)delta / 0.25f);
			// Com teto: ao sair andando a média ainda é a do parado.
			float bob = Mathf.Clamp((clipHeight - _meanHeight) * Bob, -leg * 0.04f, leg * 0.04f) * _bobWeight;
			// Desceu no apoio, o peito pende para a frente; subiu, volta.
			float sway = -Mathf.Clamp((clipHeight - _meanHeight) / (leg * 0.06f), -1f, 1f) * Mathf.DegToRad(BobPitch) * _bobWeight * blend;
			lean += sway;
			tilt = new Quaternion(side, lean * HipsLean);
			float restHeight = skeleton.GetBoneGlobalRest(_hips).Origin.Dot(up);
			float wanted = restHeight - leg * Mathf.Lerp(ChargeDrop, ThrustDrop, u) + bob;
			hips.Origin += up * (wanted - hips.Origin.Dot(up)) * blend + forward * leg * Mathf.Lerp(-0.02f, 0.12f, u) * stance;
			hips.Basis = new Basis(tilt) * hips.Basis;
			skeleton.SetBoneGlobalPose(_hips, hips);

			// Passos curtos (veja AimStep): no chão, o pé do clipe chega mais
			// perto de onde fica no repouso; a altura do passo é a do clipe.
			float shrink = (1f - AimStep) * blend;
			Vector3 Short(Vector3 foot, Vector3 restFoot)
			{
				Vector3 d = foot - restFoot;
				return foot - (d - up * d.Dot(up)) * shrink;
			}
			leftStep.Origin = Short(leftStep.Origin, skeleton.GetBoneGlobalRest(_leftLeg[2]).Origin);
			rightStep.Origin = Short(rightStep.Origin, skeleton.GetBoneGlobalRest(_rightLeg[2]).Origin);

			Transform3D leftRest = skeleton.GetBoneGlobalRest(_leftLeg[2]), rightRest = skeleton.GetBoneGlobalRest(_rightLeg[2]);
			Vector3 leftFoot = leftRest.Origin + side * leg * Mathf.Lerp(0.12f, 0.10f, u)
				+ forward * leg * Mathf.Lerp(0.10f, 0.30f, u) + up * leg * 0.04f * Mathf.Sin(u * Mathf.Pi);
			Vector3 rightFoot = rightRest.Origin - side * leg * Mathf.Lerp(0.17f, 0.15f, u)
				- forward * leg * Mathf.Lerp(0.20f, 0.28f, u);
			Quaternion leftFlat = (new Basis(new Quaternion(up, Mathf.DegToRad(Mathf.Lerp(8f, 2f, u)))) * leftRest.Basis).GetRotationQuaternion();
			Quaternion rightFlat = (new Basis(new Quaternion(up, Mathf.DegToRad(Mathf.Lerp(-22f, -25f, u)))) * rightRest.Basis).GetRotationQuaternion();
			Leg(skeleton, _leftLeg, leftStep.Origin.Lerp(leftFoot, stance), forward + side * 0.35f,
				leftStep.Basis.GetRotationQuaternion().Slerp(leftFlat, stance), blend);
			Leg(skeleton, _rightLeg, rightStep.Origin.Lerp(rightFoot, stance), forward * 0.9f - side * 0.5f * stance,
				rightStep.Basis.GetRotationQuaternion().Slerp(rightFlat, stance), blend);
		}

		// A coluna curva para a frente (mais no lance) e o tronco gira para o
		// lado das mãos ao armar e volta (um pouco além) ao lançar. Sai do
		// repouso, não do clipe: andando, o clipe inclina e balança o tronco, e
		// os braços — que vão a alvos fixos — torciam para compensar (Jhon,
		// 08/12: "ao andar de lado ou virar, também torce"). Assim o tronco é o
		// mesmo parado e andando; só o primeiro osso fica a meio caminho do
		// clipe, para a cintura não quebrar.
		if (_spine >= 0)
			Set(skeleton, _spine, new Basis(new Quaternion(side, lean * 0.4f) * tilt) * skeleton.GetBoneGlobalRest(_spine).Basis, blend * 0.5f);
		// Inspirando, o peito abre (a parte de cima da coluna volta um pouco) e
		// os ombros sobem com ele.
		if (_spine1 >= 0)
			Set(skeleton, _spine1, new Basis(new Quaternion(up, twist * 0.5f) * new Quaternion(side, lean * 0.7f - chest * 0.35f) * tilt) * skeleton.GetBoneGlobalRest(_spine1).Basis, blend);
		if (_spine2 >= 0)
			Set(skeleton, _spine2, new Basis(new Quaternion(up, twist) * new Quaternion(side, lean - chest) * tilt) * skeleton.GetBoneGlobalRest(_spine2).Basis, blend);
		// A cabeça também sai do repouso, olhando o alvo. No clipe ela vem
		// erguida para compensar a corcunda dele; por cima do tronco da pose
		// (que não é o do clipe) apontava para o céu, e mais ainda no passo.
		if (_neck >= 0)
			Set(skeleton, _neck, new Basis(new Quaternion(up, twist * 0.5f) * new Quaternion(side, lean * 0.6f) * tilt) * skeleton.GetBoneGlobalRest(_neck).Basis, blend);
		Set(skeleton, _head, new Basis(new Quaternion(up, twist * 0.15f) * new Quaternion(side, lean * 0.25f)) * skeleton.GetBoneGlobalRest(_head).Basis, blend);

		Vector3 l = skeleton.GetBoneGlobalPose(_left[0]).Origin, r = skeleton.GetBoneGlobalPose(_right[0]).Origin;
		Vector3 middle = (l + r) * 0.5f;

		float arm = (skeleton.GetBoneGlobalRest(_left[1]).Origin - skeleton.GetBoneGlobalRest(_left[0]).Origin).Length()
			+ (skeleton.GetBoneGlobalRest(_left[2]).Origin - skeleton.GetBoneGlobalRest(_left[1]).Origin).Length();

		// Armado: a bola à frente do lado direito do abdômen (é até onde a mão
		// esquerda alcança, com o tronco girado), a mão direita por cima, a palma
		// para baixo, e a esquerda por baixo, a palma para cima. Os punhos ficam
		// afastados da bola pelo tamanho da mão do lobo (medido na malha: o meio
		// da palma a 0,31 de braço do punho; a bola e a palma, 0,32).
		Vector3 chargedBall = middle - side * arm * 0.16f - up * arm * 0.54f + forward * arm * 0.64f;
		Vector3 topCharged = (forward * 0.72f + side * 0.55f - up * 0.18f).Normalized();
		Vector3 lowCharged = (forward * 0.72f - side * 0.55f + up * 0.18f).Normalized();
		Vector3 topWrist0 = chargedBall + up * arm * 0.32f - topCharged * arm * 0.31f;
		Vector3 lowWrist0 = chargedBall - up * arm * 0.32f - lowCharged * arm * 0.31f;

		// Lançado: os punhos juntos à frente do peito, as palmas para o alvo — as
		// garras de cima para cima, as de baixo para baixo — e a bola na frente delas.
		Vector3 wrists = middle - up * arm * 0.12f + forward * arm * 0.78f;
		Vector3 thrownBall = wrists + forward * arm * 0.40f;
		Vector3 topThrown = (up * 0.97f + forward * 0.22f).Normalized();
		Vector3 lowThrown = (-up * 0.97f + forward * 0.22f).Normalized();
		Vector3 topWrist1 = wrists + up * arm * 0.05f - side * arm * 0.04f;
		Vector3 lowWrist1 = wrists - up * arm * 0.05f + side * arm * 0.04f;

		// De um ao outro, num arco para cima.
		Vector3 arc = up * arm * 0.08f * Mathf.Sin(u * Mathf.Pi);
		Vector3 ball = chargedBall.Lerp(thrownBall, u) + arc;
		// Os cotovelos: abertos armado, para baixo no lance (de palma para a
		// frente e braço estendido, é o cotovelo embaixo que não torce). A palma
		// de baixo, armada, olha para a bola de lado e por baixo, não reta para
		// cima: reta para cima é meia-volta do antebraço deste lobo.
		Arm(skeleton, _right, 1f, topWrist0.Lerp(topWrist1, u) + arc,
			(-side * 0.9f - forward * 0.3f + up * 0.3f).Lerp(-side * 0.6f - up * 0.8f - forward * 0.2f, u),
			topCharged.Lerp(topThrown, u), (-up).Lerp(forward, u), side, blend);
		Arm(skeleton, _left, -1f, lowWrist0.Lerp(lowWrist1, u) + arc,
			(side * 0.8f - up * 0.5f - forward * 0.2f).Lerp(side * 0.6f - up * 0.8f - forward * 0.2f, u),
			lowCharged.Lerp(lowThrown, u), (-side * 0.85f + up * 0.45f - forward * 0.25f).Lerp(forward, u), side, blend);
		Hands = ball;
	}

	/// <summary>De <paramref name="from"/> a <paramref name="to"/> passando perto de <paramref name="through"/>.</summary>
	private static Vector3 Curve(Vector3 from, Vector3 through, Vector3 to, float t) =>
		from.Lerp(through, t).Lerp(through.Lerp(to, t), t);

	private static float Step(float from, float to, float x)
	{
		float t = Mathf.Clamp((x - from) / (to - from), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	/// <summary>O gesto da ultimate (veja o resumo da classe). Os números são
	/// os da maquete (ult.gd): frações da perna e do braço do lobo.</summary>
	private void Ultimate(Skeleton3D skeleton, float blend)
	{
		if (_leftLeg[2] < 0 || _rightLeg[2] < 0) return;
		Vector3 up = Vector3.Up;
		Vector3 across = (skeleton.GetBoneGlobalRest(_left[0]).Origin - skeleton.GetBoneGlobalRest(_right[0]).Origin).Normalized();
		Vector3 forward = across.Cross(up).Normalized();
		Vector3 side = up.Cross(forward).Normalized();
		float p = Mathf.Clamp(CastPhase, 0f, 1f), s = Mathf.Clamp(Slam, 0f, 1f);
		// O aviso é curto (0,4 s: "apertou, congelou"): os braços sobem quase
		// direto, e o golpe toma o fim dele.
		float gather = Step(0f, 0.12f, p), rise = Step(0.04f, 0.62f, p);
		float leg = (skeleton.GetBoneGlobalRest(_leftLeg[1]).Origin - skeleton.GetBoneGlobalRest(_leftLeg[0]).Origin).Length()
			+ (skeleton.GetBoneGlobalRest(_leftLeg[2]).Origin - skeleton.GetBoneGlobalRest(_leftLeg[1]).Origin).Length();
		float arm = (skeleton.GetBoneGlobalRest(_left[1]).Origin - skeleton.GetBoneGlobalRest(_left[0]).Origin).Length()
			+ (skeleton.GetBoneGlobalRest(_left[2]).Origin - skeleton.GetBoneGlobalRest(_left[1]).Origin).Length();

		// O quadril: desce ao recolher, sobe com os braços, e desce de vez no golpe.
		float drop = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, 0.16f, gather), 0.02f, rise), 0.55f, s);
		float advance = Mathf.Lerp(Mathf.Lerp(0f, -0.03f, rise), 0.06f, s);
		float lean = Mathf.DegToRad(Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, 26f, gather), -14f, rise), 100f, s));
		Transform3D hips = skeleton.GetBoneGlobalRest(_hips);
		hips.Origin += -up * leg * drop + forward * leg * advance;
		var turned = new Quaternion(side, lean * 0.25f);
		hips.Basis = new Basis(turned) * hips.Basis;
		float below = blend * (1f - 0.92f * Mathf.Clamp(Air, 0f, 1f));
		skeleton.SetBoneGlobalPose(_hips, skeleton.GetBoneGlobalPose(_hips).InterpolateWith(hips, below));

		// As pernas: a base abre; no golpe, a direita recua e a esquerda avança.
		float open = Mathf.Lerp(Mathf.Lerp(0.10f, 0.12f, rise), 0.30f, s);
		Vector3 leftRest = skeleton.GetBoneGlobalRest(_leftLeg[2]).Origin, rightRest = skeleton.GetBoneGlobalRest(_rightLeg[2]).Origin;
		Leg(skeleton, _leftLeg, leftRest + side * leg * open + forward * leg * 0.15f * s, forward + side * 0.5f, Mathf.DegToRad(Mathf.Lerp(10f, 16f, s)), up, below);
		Leg(skeleton, _rightLeg, rightRest - side * leg * open - forward * leg * 0.30f * s, forward - side * 0.5f, Mathf.DegToRad(Mathf.Lerp(-10f, -18f, s)), up, below);

		// A coluna, do repouso: um quarto da curva em cada osso. A cabeça olha
		// para baixo recolhido, para o céu no alto, e para a frente no golpe.
		Quaternion bend = turned;
		foreach (int bone in new[] { _spine, _spine1, _spine2 })
		{
			if (bone < 0) continue;
			bend = new Quaternion(side, lean * 0.25f) * bend;
			Set(skeleton, bone, new Basis(bend) * skeleton.GetBoneGlobalRest(bone).Basis, blend);
		}
		float look = Mathf.DegToRad(Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, 22f, gather), -34f, rise), -28f, s));
		if (_neck >= 0) Set(skeleton, _neck, new Basis(new Quaternion(side, Mathf.Lerp(lean, look, 0.5f))) * skeleton.GetBoneGlobalRest(_neck).Basis, blend);
		Set(skeleton, _head, new Basis(new Quaternion(side, look)) * skeleton.GetBoneGlobalRest(_head).Basis, blend);

		Vector3 middle = (skeleton.GetBoneGlobalPose(_left[0]).Origin + skeleton.GetBoneGlobalPose(_right[0]).Origin) * 0.5f;
		Vector3 pivot = skeleton.GetBoneGlobalPose(_hips).Origin;
		float ankle = leftRest.Dot(up);
		// O chão debaixo do quadril, na altura do tornozelo.
		Vector3 ground = pivot - up * (pivot.Dot(up) - ankle);
		// No alto, segurando: os braços tremem com a carga.
		float shake = Mathf.Sin(p * 140f) * 0.012f * arm * Step(0.7f, 0.95f, p) * (1f - s);

		foreach ((int[] bones, float g) in new[] { (_right, -1f), (_left, 1f) })
		{
			// Recolhido: os punhos cruzados na frente do peito. No alto: acima da
			// cabeça, abertos. No chão: as garras cravadas à frente.
			Vector3 gathered = middle - side * g * arm * 0.10f - up * arm * (g > 0 ? 0.52f : 0.42f) + forward * arm * 0.45f;
			Vector3 raised = middle + side * g * arm * 0.30f + up * arm * 0.78f + forward * arm * 0.18f;
			Vector3 planted = ground + up * ankle * 0.5f + side * g * arm * 0.45f + forward * arm * 1.0f;
			// O golpe desce num arco para a frente, de braço estendido: em linha
			// reta o punho passava rente ao ombro e o braço se dobrava todo no caminho.
			Vector3 wrist = (gathered.Lerp(raised, rise) + side * g * arm * 0.25f * Mathf.Sin(rise * Mathf.Pi) + up * shake).Lerp(planted, s)
				+ (forward * 0.8f + up * 0.6f) * arm * 0.35f * Mathf.Sin(s * Mathf.Pi);

			// A mão acompanha o braço (nada de pedir a palma do lado oposto ao que
			// o braço dá: é isso que torcia). Recolhido: os dedos para cima e para
			// dentro, a palma para o peito e para baixo. No alto: as garras para
			// cima e um pouco abertas, as palmas para a frente, em volta da carga. No golpe: as palmas
			// viram para baixo no meio do caminho e as garras cravam à frente. Cada
			// trecho passa por um meio (uma curva, não uma reta: de uma ponta à
			// outra a palma dá quase meia-volta, e a reta passaria pelo zero).
			Vector3 fingers = Curve(
				Curve((up * 0.8f - side * g * 0.5f + forward * 0.2f).Normalized(), -side * g + up * 0.3f,
					(up * 0.95f + side * g * 0.15f + forward * 0.1f).Normalized(), rise),
				forward + side * g * 0.1f,
				(-up * 0.80f + forward * 0.55f + side * g * 0.25f).Normalized(), s);
			Vector3 palm = Curve(
				Curve(-forward * 0.8f - up * 0.6f, -up + forward * 0.4f, forward * 0.95f + side * g * 0.2f + up * 0.1f, rise),
				-up + forward * 0.2f,
				-forward * 0.7f - up * 0.5f, s);
			Vector3 pole = (side * g - forward * 0.3f - up * 0.4f).Lerp(side * g + forward * 0.2f, rise).Lerp(side * g - forward * 0.5f + up * 0.4f, s);
			Arm(skeleton, bones, -g, wrist, pole, fingers, palm, side, blend);
		}

		// A carga: à frente do peito, sobe para entre as mãos, e desce com elas ao chão.
		Vector3 above = middle + up * arm * 1.25f + forward * arm * 0.2f;
		Hands = (middle - up * arm * 0.36f + forward * arm * 0.75f).Lerp(above, rise).Lerp(ground - up * ankle * 0.2f + forward * arm * 1.2f, s);
	}

	/// <summary>Até onde a mão torce o antebraço sem pedir licença, e o teto
	/// dessa torção, em graus (o antebraço e o punho levam metade cada).</summary>
	private const float TwistFree = 50f, TwistMax = 85f;

	/// <summary>O quanto o braço pode girar no ombro para ajudar a mão, em graus.</summary>
	private const float ShoulderMax = 60f;

	/// <summary>
	/// Um braço: o punho vai a <paramref name="wrist"/> (o cotovelo dobra para
	/// o lado de <paramref name="pole"/>) e a mão fica com os dedos e a palma
	/// pedidos — até onde o braço aguenta. No repouso a palma é −(antebraço ×
	/// lado), e a mão do lobo não continua o antebraço: cai para o lado (medido
	/// na malha: 0,79 do antebraço e 0,61 de lado; <paramref name="hand"/> é 1
	/// na direita e −1 na esquerda).
	///
	/// O que importa aqui é a torção: cada osso do lobo tem um osso só (sem os
	/// ossos de torção de um boneco de jogo grande), e um osso que gira mais de
	/// uns 45° em torno de si em relação ao de cima enrola a malha — o braço
	/// fica fino (Jhon, 08/12: "o braço na subida e descida fica torcido",
	/// "olha que estranho esses braços fininhos"). A conta de antes girava o
	/// braço e o antebraço cada um pelo caminho mais curto a partir do repouso,
	/// um sem saber do outro: com os braços no alto isso dava 135° a 168° de
	/// torção no cotovelo. Agora:
	///
	/// - o braço sai do ombro como o ombro está (o caminho mais curto a partir
	///   do osso de cima, e não do repouso: andando, o tronco da animação não
	///   torce mais o ombro), e o antebraço só dobra a partir do braço;
	/// - a torção que a mão pede é repartida em três: o braço gira no ombro o
	///   quanto isso ajuda (com o cotovelo dobrado ajuda pouco), e o antebraço
	///   e o punho dividem o resto;
	/// - e ela tem teto (<see cref="Limit"/>): o que passar, a palma cede.
	///
	/// Na maquete (src/tools/lobo/gelo, braco.gd) nenhuma junta passa de 42° em
	/// nenhum ponto dos dois gestos, parado, andando ou no ar.
	/// </summary>
	private static void Arm(Skeleton3D skeleton, int[] bones, float hand, Vector3 wrist, Vector3 pole, Vector3 fingers, Vector3 palm, Vector3 side, float blend)
	{
		Transform3D r1 = skeleton.GetBoneGlobalRest(bones[0]), r2 = skeleton.GetBoneGlobalRest(bones[1]), r3 = skeleton.GetBoneGlobalRest(bones[2]);
		float l1 = (r2.Origin - r1.Origin).Length(), l2 = (r3.Origin - r2.Origin).Length();
		Vector3 shoulder = skeleton.GetBoneGlobalPose(bones[0]).Origin;
		Vector3 reach = wrist - shoulder;
		if (reach.LengthSquared() < 1e-8f || l1 < 1e-5f || l2 < 1e-5f) return;

		float d = Mathf.Clamp(reach.Length(), Mathf.Abs(l1 - l2) + 0.001f, (l1 + l2) * 0.999f);
		Vector3 dir = reach.Normalized();
		float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
		float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
		Vector3 outward = pole - dir * pole.Dot(dir);
		outward = outward.LengthSquared() > 1e-8f ? outward.Normalized() : Vector3.Zero;
		Vector3 elbow = shoulder + dir * a + outward * h;
		Vector3 target = shoulder + dir * d;

		// A mão pedida.
		Vector3 u0 = (r2.Origin - r1.Origin).Normalized(), f0 = (r3.Origin - r2.Origin).Normalized();
		Vector3 n0 = -f0.Cross(side).Normalized();
		Vector3 f = fingers.Normalized();
		Vector3 n = (palm - f * palm.Dot(f)).Normalized();
		Vector3 rest = (f0 * 0.79f + f0.Cross(n0) * 0.61f * hand).Normalized();
		Basis from = new(rest, n0, rest.Cross(n0)), to = new(f, n, f.Cross(n));
		Quaternion grip = new Quaternion((to * from.Transposed()).Orthonormalized());

		Vector3 upper = (elbow - shoulder).Normalized(), along = (target - elbow).Normalized();

		// O braço, a partir de como o ombro está; o antebraço, dobrando a partir do braço.
		Quaternion carried = Quaternion.Identity;
		int parent = skeleton.GetBoneParent(bones[0]);
		if (parent >= 0)
			carried = (skeleton.GetBoneGlobalPose(parent).Basis.Orthonormalized()
				* skeleton.GetBoneGlobalRest(parent).Basis.Orthonormalized().Inverse()).GetRotationQuaternion();
		Quaternion q0 = Arc((carried * u0).Normalized(), upper) * carried;
		Quaternion q2 = Arc((q0 * f0).Normalized(), along) * q0;
		float twist = TwistAngle(grip * q2.Inverse(), along);

		// Quanto girar o braço no ombro muda essa torção (reto, tudo; dobrado em
		// esquadro, quase nada), e daí a parte do ombro: um terço, quando ajuda.
		const float Probe = 0.02f;
		Quaternion qe = new Quaternion(upper, Probe) * q0;
		float slope = Mathf.Wrap(TwistAngle(grip * (Arc((qe * f0).Normalized(), along) * qe).Inverse(), along) - twist, -Mathf.Pi, Mathf.Pi) / Probe;
		float roll = Mathf.Clamp(-0.5f * Limit(twist) * slope / (1f + 0.5f * slope * slope), -Mathf.DegToRad(ShoulderMax), Mathf.DegToRad(ShoulderMax));
		Quaternion q1 = new Quaternion(upper, roll) * q0;
		q2 = Arc((q1 * f0).Normalized(), along) * q1;
		twist = TwistAngle(grip * q2.Inverse(), along);

		// O teto: o que passar, a mão cede (gira junto com o antebraço, em torno
		// dele); o antebraço leva metade do que coube e o punho a outra metade.
		float fits = Limit(twist);
		grip = new Quaternion(along, fits - twist) * grip;
		q2 = new Quaternion(along, fits * 0.5f) * q2;

		Set(skeleton, bones[0], new Basis(q1) * r1.Basis, blend);
		Set(skeleton, bones[1], new Basis(q2) * r2.Basis, blend);
		Set(skeleton, bones[2], new Basis(grip) * r3.Basis, blend);
	}

	/// <summary>A torção que cabe: livre até <see cref="TwistFree"/>, encosta em
	/// <see cref="TwistMax"/>, e some perto de 180° — um pedido de meia-volta
	/// tanto faz ser por um lado ou pelo outro, e escolher daria um salto de um
	/// quadro para o seguinte; ali a mão desiste de torcer e passa pelo natural.</summary>
	private static float Limit(float twist)
	{
		float free = Mathf.DegToRad(TwistFree), max = Mathf.DegToRad(TwistMax), x = Mathf.Abs(twist);
		float y = x <= free ? x : free + (max - free) * Mathf.Tanh((x - free) / (max - free));
		y *= 1f - Step(Mathf.DegToRad(140f), Mathf.Pi, x);
		return Mathf.Sign(twist) * y;
	}

	/// <summary>O ângulo, com sinal (de −180° a 180°), da parte do giro que é
	/// torção em torno do eixo.</summary>
	private static float TwistAngle(Quaternion q, Vector3 axis) =>
		Mathf.Wrap(2f * Mathf.Atan2(new Vector3(q.X, q.Y, q.Z).Dot(axis), q.W), -Mathf.Pi, Mathf.Pi);

	/// <summary>Uma perna: o tornozelo vai a <paramref name="ankle"/> (o
	/// joelho dobra para o lado de <paramref name="pole"/>) e o pé fica chato
	/// no chão, virado de <paramref name="yaw"/>.</summary>
	private static void Leg(Skeleton3D skeleton, int[] bones, Vector3 ankle, Vector3 pole, float yaw, Vector3 up, float blend) =>
		Leg(skeleton, bones, ankle, pole, (new Basis(new Quaternion(up, yaw)) * skeleton.GetBoneGlobalRest(bones[2]).Basis).GetRotationQuaternion(), blend);

	/// <summary>A perna com o pé virado como pedido (<paramref name="foot"/>, o
	/// giro do osso no espaço do esqueleto): o pé do clipe, no passo.</summary>
	private static void Leg(Skeleton3D skeleton, int[] bones, Vector3 ankle, Vector3 pole, Quaternion foot, float blend)
	{
		Transform3D r1 = skeleton.GetBoneGlobalRest(bones[0]), r2 = skeleton.GetBoneGlobalRest(bones[1]), r3 = skeleton.GetBoneGlobalRest(bones[2]);
		float l1 = (r2.Origin - r1.Origin).Length(), l2 = (r3.Origin - r2.Origin).Length();
		Vector3 hip = skeleton.GetBoneGlobalPose(bones[0]).Origin;
		Vector3 reach = ankle - hip;
		if (reach.LengthSquared() < 1e-8f || l1 < 1e-5f || l2 < 1e-5f) return;

		float d = Mathf.Clamp(reach.Length(), Mathf.Abs(l1 - l2) + 0.001f, (l1 + l2) * 0.999f);
		Vector3 dir = reach.Normalized();
		float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
		float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
		Vector3 outward = pole - dir * pole.Dot(dir);
		outward = outward.LengthSquared() > 1e-8f ? outward.Normalized() : Vector3.Zero;
		Vector3 knee = hip + dir * a + outward * h;
		Vector3 target = hip + dir * d;

		Set(skeleton, bones[0], new Basis(Arc((r2.Origin - r1.Origin).Normalized(), (knee - hip).Normalized())) * r1.Basis, blend);
		Set(skeleton, bones[1], new Basis(Arc((r3.Origin - r2.Origin).Normalized(), (target - knee).Normalized())) * r2.Basis, blend);
		Set(skeleton, bones[2], new Basis(foot), blend);
	}

	private static void Set(Skeleton3D skeleton, int bone, Basis wanted, float blend)
	{
		Transform3D pose = skeleton.GetBoneGlobalPose(bone);
		Vector3 scale = skeleton.GetBoneGlobalRest(bone).Basis.Scale;
		pose.Basis = new Basis(pose.Basis.GetRotationQuaternion().Slerp(wanted.GetRotationQuaternion(), blend)).Scaled(scale);
		skeleton.SetBoneGlobalPose(bone, pose);
	}

	/// <summary>O giro mais curto de um vetor ao outro (os dois de tamanho 1).
	/// Opostos, qualquer eixo de lado serve.</summary>
	private static Quaternion Arc(Vector3 from, Vector3 to)
	{
		if (from.Dot(to) > -0.9999f) return new Quaternion(from, to);
		Vector3 axis = from.Cross(Mathf.Abs(from.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
		return new Quaternion(axis, Mathf.Pi);
	}

	private void Search(Skeleton3D skeleton)
	{
		_searched = true;
		for (int i = 0; i < skeleton.GetBoneCount(); i++)
		{
			string name = skeleton.GetBoneName(i);
			if (name.EndsWith("Hips")) _hips = i;
			else if (name.EndsWith("Head")) _head = i;
			else if (name.EndsWith("Neck")) _neck = i;
			else if (name.EndsWith("Spine")) _spine = i;
			else if (name.EndsWith("Spine1")) _spine1 = i;
			else if (name.EndsWith("LeftUpLeg")) _leftLeg[0] = i;
			else if (name.EndsWith("LeftLeg")) _leftLeg[1] = i;
			else if (name.EndsWith("LeftFoot")) _leftLeg[2] = i;
			else if (name.EndsWith("RightUpLeg")) _rightLeg[0] = i;
			else if (name.EndsWith("RightLeg")) _rightLeg[1] = i;
			else if (name.EndsWith("RightFoot")) _rightLeg[2] = i;
			else if (name.EndsWith("Spine2")) _spine2 = i;
			else if (name.EndsWith("LeftArm")) _left[0] = i;
			else if (name.EndsWith("LeftForeArm")) _left[1] = i;
			else if (name.EndsWith("LeftHand")) _left[2] = i;
			else if (name.EndsWith("RightArm")) _right[0] = i;
			else if (name.EndsWith("RightForeArm")) _right[1] = i;
			else if (name.EndsWith("RightHand")) _right[2] = i;
		}
	}
}
