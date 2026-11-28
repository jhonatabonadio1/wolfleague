using Godot;

/// <summary>
/// O agachado parado do humano: um instante do próprio andar agachado.
///
/// O andar agachado é o "Crouch Walking" do Mixamo que o Jhon pôs (26/11:
/// "use o da mixamo, a animação completa do jeito que está e adapte para a
/// altura dela"): pernas, quadril, tronco inclinado e braços do clipe,
/// ajustados ao corpo de cada personagem como os outros clipes. Não há clipe
/// parado; usar o andar no lugar fazia o pé patinar (31 cm/s), então o
/// parado é o instante de passada mais aberta com os dois pés baixos: um pé à
/// frente e o outro atrás, a base de quem agacha (no meio do passo uma perna
/// passava pela outra e os joelhos ficavam juntos). Nesse instante um pé está
/// sempre saindo do chão. Desde 28/11 a base é refeita por cima dele: o agachado
/// tático (<see cref="AnimationKit.CrouchStance"/>, os números abaixo).
/// O "Idle Crouching" do Mixamo não serve de parado: o quadril dele fica a 44%
/// da altura de pé (o do andar, a 72%), e a câmera, que fica nos olhos do corpo
/// (<c>CharacterAnimator.Eye</c>), cairia 35 cm cada vez que se para.
/// </summary>
public partial class CharacterAnimator
{
	/// <summary>Amostras por segundo para achar o instante do parado.</summary>
	private const float CrouchSampleRate = 30f;

	/// <summary>
	/// O agachado tático parado (Jhon, 28/11: "parece estar sentado em uma cadeira invisível... eu
	/// inclinaria um pouco mais o tronco para frente e ajustaria o quadril para criar uma postura de
	/// prontidão... uma base mais estável, com os joelhos acompanhando a direção dos pés"; aprovado na
	/// vitrine, "esses ficaram bons"). Em metros a partir do quadril: o pé da frente
	/// <see cref="CrouchFront"/> à frente (era 55 cm, a perna esticada), o de trás <see cref="CrouchRear"/>
	/// atrás (era embaixo do quadril, a canela deitada em cima do calcanhar) e na ponta, o calcanhar
	/// erguido <see cref="CrouchRearHeel"/> graus; <see cref="CrouchWidth"/> entre os dois de lado (era
	/// 15 cm); as pontas abertas <see cref="CrouchFrontOut"/> e <see cref="CrouchRearOut"/> graus, e os
	/// joelhos para a frente (AnimationKit.KneeAhead). O quadril sobe <see cref="CrouchHipsRaise"/> do instante do andar
	/// (a cintura inclinada desce a cabeça: os olhos ficam onde estavam, ~117 cm).
	/// </summary>
	[ExportGroup("Agachado")]
	[Export] public float CrouchFront = 0.32f;
	[Export] public float CrouchRear = 0.28f;
	[Export] public float CrouchWidth = 0.32f;
	[Export] public float CrouchHipsRaise = 0.04f;
	[Export] public float CrouchRearHeel = 45f;
	[Export] public float CrouchFrontOut = 12f;
	// (24° desde 28/11, era 30: no andar de trás, o pé que fica mais virado — Jhon: "somente o pé esquerdo ou o
	// direito um pouco mais reto nesse frame. mas essa é a passada")
	[Export] public float CrouchRearOut = 24f;

	/// <summary>Agachado, quanto o corpo visto vai para trás da cápsula (m), parado e andando: com a
	/// cintura inclinada (<see cref="CrouchLean"/>) a cabeça ia 23 cm à frente da câmera da 1ª pessoa
	/// (em pé, 8,4); para trás 15 cm, fica a ~8 (Jhon, 27/11: "cabeça sempre alinhada com o primeira
	/// pessoa").</summary>
	[Export] public float CrouchBack = 0.15f;

	/// <summary>
	/// O andar agachado, feito a partir do parado (<see cref="AnimationKit.CrouchCycle"/>; Jhon, 28/11: "não
	/// ficou profissional, movimento girando a perna no próprio eixo... na posição dele parado, ele só deve
	/// avançar as pernas, trocar a ponta do pé e etc."). O passo é o do parado (de <see cref="CrouchFront"/> à
	/// frente a <see cref="CrouchRear"/> atrás), feito para <see cref="CrouchStepSpeed"/>, a velocidade do
	/// agachado (o pé de apoio fica parado no chão); os dois pés no chão juntos por <see cref="CrouchOverlap"/>
	/// do ciclo de cada lado da troca; o calcanhar de trás sobe até <see cref="CrouchLiftOff"/> ao sair, e o pé
	/// pousa de calcanhar com a ponta <see cref="CrouchHeelStrike"/> graus para cima; no ar sobe
	/// <see cref="CrouchClearance"/>; o quadril sobe <see cref="CrouchBob"/> quando um pé passa pelo outro.
	/// </summary>
	[Export] public float CrouchStepSpeed = 1.267f;
	[Export] public float CrouchOverlap = 0.06f;
	[Export] public float CrouchLiftOff = 60f;
	[Export] public float CrouchHeelStrike = 18f;
	[Export] public float CrouchClearance = 0.07f;
	[Export] public float CrouchBob = 0.016f;

	/// <summary>
	/// O tronco vivo no andar agachado (Jhon, 28/11, vendo a passada nova: "falta movimentação do tronco agora,
	/// tá muito engessado, falta algo no tronco, algo sutil"). Ligado ao passo e só andando (parado é a pose
	/// aprovada): o quadril gira <see cref="CrouchHipsTwist"/> graus com a perna que avança, e o peito não vai
	/// junto — os ombros ficam contra o quadril, e a arma, presa ao peito, fica firme; a cintura leva o peito
	/// para o lado do pé de apoio (<see cref="CrouchWeightShift"/> graus de cintura, ~1 cm no peito) e mergulha
	/// <see cref="CrouchStepDip"/> graus para a frente logo depois de cada pisada. O peito volta o que a cintura
	/// dobra (<see cref="HeldWeapon"/>): ele e a cabeça andam um pouco, sem virar.
	/// </summary>
	[Export] public float CrouchHipsTwist = 4f;
	[Export] public float CrouchWeightShift = 4f;
	[Export] public float CrouchStepDip = 1.5f;

	private AnimationKit.CrouchGait CrouchGait => new(CrouchStepSpeed, CrouchOverlap, CrouchRearHeel, CrouchLiftOff,
		CrouchHeelStrike, CrouchClearance, CrouchBob, 60, CrouchHipsTwist);

	/// <summary>O lado (sinal de X do modelo) do pé da frente do parado, o de apoio na primeira metade do ciclo.</summary>
	private float _crouchFrontSide;

	/// <summary>Andando agachado: quanto do andar está entrando (0 parado, 1 a pleno), e o ponto do ciclo.</summary>
	public float CrouchWalkWeight { get; private set; }
	public float CrouchStepPhase => _crouchPhase;

	/// <summary>
	/// A cintura do andar agachado agora, para a <see cref="HeldWeapon"/>: quanto ela dobra para a frente
	/// (graus, o mergulho da pisada) e para o lado (graus, positivo leva o peito para a direita do corpo).
	/// </summary>
	public (float Dip, float Shift) CrouchSway()
	{
		if (!_crouched || _dead || CrouchWalkWeight <= 0f) return (0f, 0f);
		float phase = _crouchPhase;
		// o pé da frente do parado apoia na primeira metade: para que lado do corpo ele está
		float right = _model != null && _body != null ? Mathf.Sign((_model.GlobalBasis * Vector3.Right).Dot(_body.GlobalBasis.X)) : 1f;
		float shift = CrouchWeightShift * _crouchFrontSide * right * Mathf.Sin(Mathf.Tau * phase);
		// logo depois de cada pisada (no começo e na metade do ciclo)
		float dip = CrouchStepDip * 0.5f * (1f + Mathf.Cos(2f * Mathf.Tau * (phase - 0.08f)));
		return (dip * CrouchWalkWeight, shift * CrouchWalkWeight);
	}

	/// <summary>Agachado, quanto a cintura inclina para a frente (graus): o peito volta o mesmo tanto, e a
	/// arma e a cabeça seguem retas (<see cref="HeldWeapon"/>). Parado e andando.</summary>
	[Export] public float CrouchLean = 30f;

	/// <summary>A inclinação da cintura agora (graus): entra e sai com a mistura do agachado.</summary>
	public float CrouchLeanNow { get; private set; }

	private AnimationKit.Stance CrouchStance => new(CrouchFront, CrouchRear, CrouchWidth, CrouchHipsRaise, CrouchBack,
		CrouchRearHeel, CrouchFrontOut, CrouchRearOut);

	/// <summary>A cintura inclina ao agachar e volta ao levantar, no tempo da troca de pose (0,15 s).</summary>
	private void UpdateCrouchLean(double delta) =>
		CrouchLeanNow = Mathf.MoveToward(CrouchLeanNow, _crouched && !_dead ? CrouchLean : 0f, CrouchLean / 0.15f * (float)delta);

	/// <summary>
	/// Na troca do agachado parado para o andar e de volta (a mistura das duas poses, 0,25 s), as pernas
	/// de uma base e da outra se misturam osso a osso, e a bota ou o joelho entrava até 9 cm no chão
	/// (medido em 28/11). Enquanto agachado, o corpo visto sobe o que a bota estiver abaixo do chão (os
	/// pontos da pele dos pés, <see cref="AnimationKit.FootPoints"/>) ou o joelho abaixo de
	/// <see cref="CrouchKneeFloor"/>. Parado e no meio do andar não há o que subir.
	/// </summary>
	[Export] public float CrouchKneeFloor = 0.07f;
	private float _crouchLift;
	private System.Collections.Generic.List<(int Bone, Vector3 Local)> _soles;
	private int _leftKnee = -1, _rightKnee = -1;

	/// <summary>Com a pose do quadro já feita (a árvore acabou de misturar): sobe o corpo o que for preciso.
	/// Medido antes, no _Process, era a pose do quadro anterior, e a bota ficava até 1,8 cm no chão.</summary>
	private void LiftOffFloor()
	{
		if (!IsInstanceValid(this) || _dead) return;
		UpdateCrouchLift();
		Position = new Vector3(Position.X, BaseY + _crouchLift, Position.Z);
	}

	private void UpdateCrouchLift()
	{
		if (!_crouched || _dead || _feetSkeleton == null || !IsInstanceValid(_feetSkeleton)) { _crouchLift = 0f; return; }
		if (_soles == null)
		{
			_soles = AnimationKit.FootPoints(_model, _feetSkeleton);
			_leftKnee = _feetSkeleton.FindBone("mixamorig_LeftLeg");
			_rightKnee = _feetSkeleton.FindBone("mixamorig_RightLeg");
		}
		Transform3D skeleton = _feetSkeleton.GlobalTransform;
		float base_ = GlobalPosition.Y, under = 0f;
		foreach (var (bone, local) in _soles)
			under = Mathf.Max(under, base_ - (skeleton * (_feetSkeleton.GetBoneGlobalPose(bone) * local)).Y);
		foreach (int knee in new[] { _leftKnee, _rightKnee })
			if (knee >= 0) under = Mathf.Max(under, CrouchKneeFloor - BoneHeight(knee));
		// (2 mm de folga: a bota de apoio do andar fica rente ao chão, e o corpo não balança)
		_crouchLift = Mathf.Max(0f, under - 0.002f);
	}

	private static Animation CrouchIdle(Animation walk, Skeleton3D body, string bodyPath, Node bodyRoot, AnimationKit.Stance stance)
	{
		if (body == null) return null;
		int left = body.FindBone("mixamorig_LeftFoot"), right = body.FindBone("mixamorig_RightFoot");
		if (left < 0 || right < 0) return null;
		Vector3 up = (body.GlobalBasis.Inverse() * Vector3.Up).Normalized();
		float meters = Mathf.Max((body.GlobalBasis * up).Length(), 1e-6f);

		var times = new System.Collections.Generic.List<(double T, float High, float Apart)>();
		for (double t = 0; t <= walk.Length; t += 1.0 / CrouchSampleRate)
		{
			Vector3 l = Bone(walk, body, bodyPath, left, t).Origin, r = Bone(walk, body, bodyPath, right, t).Origin;
			Vector3 gap = l - r;
			times.Add((t, Mathf.Max(l.Dot(up), r.Dot(up)), (gap - up * gap.Dot(up)).Length()));
		}
		float lowest = float.MaxValue;
		foreach (var x in times) lowest = Mathf.Min(lowest, x.High);
		// Entre os instantes com os dois pés baixos (a 6 cm do mais baixo), o de
		// passada mais aberta: um pé à frente e o outro atrás, a base firme de
		// quem agacha (no meio do passo, uma perna passava pela outra e os
		// joelhos ficavam juntos). Os dois pés ficam retos no chão depois.
		double best = 0;
		float widest = -1f;
		for (float slack = 0.06f; widest < 0f && slack < 1f; slack *= 2f)
			foreach (var x in times)
				if (x.High <= lowest + slack / meters && x.Apart > widest) { widest = x.Apart; best = x.T; }

		var idle = new Animation { Length = 1f, LoopMode = Animation.LoopModeEnum.Linear };
		for (int track = 0; track < walk.GetTrackCount(); track++)
		{
			Animation.TrackType type = walk.TrackGetType(track);
			Variant value;
			switch (type)
			{
				case Animation.TrackType.Position3D: value = walk.PositionTrackInterpolate(track, best); break;
				case Animation.TrackType.Rotation3D: value = walk.RotationTrackInterpolate(track, best); break;
				case Animation.TrackType.Scale3D: value = walk.ScaleTrackInterpolate(track, best); break;
				default: continue;
			}
			int copy = idle.AddTrack(type);
			idle.TrackSetPath(copy, walk.TrackGetPath(track));
			idle.TrackInsertKey(copy, 0, value);
			idle.TrackInsertKey(copy, 1, value);
		}
		// A base tática por cima do instante (no instante, um pé sempre está saindo do chão).
		AnimationKit.CrouchStance(idle, body, AnimationKit.ChainTo(body, bodyRoot), stance);
		return idle;
	}

	/// <summary>A pose do osso no espaço do esqueleto, no instante
	/// <paramref name="t"/> do clipe (o repouso no que o clipe não mexe).</summary>
	private static Transform3D Bone(Animation animation, Skeleton3D body, string bodyPath, int bone, double t)
	{
		Transform3D Local(int b)
		{
			Transform3D rest = body.GetBoneRest(b);
			string path = $"{bodyPath}:{body.GetBoneName(b)}";
			int p = animation.FindTrack(path, Animation.TrackType.Position3D);
			int r = animation.FindTrack(path, Animation.TrackType.Rotation3D);
			Vector3 origin = p >= 0 ? animation.PositionTrackInterpolate(p, t) : rest.Origin;
			Quaternion rotation = r >= 0 ? animation.RotationTrackInterpolate(r, t) : rest.Basis.GetRotationQuaternion();
			return new Transform3D(new Basis(rotation).Scaled(rest.Basis.Scale), origin);
		}
		Transform3D pose = Local(bone);
		for (int p = body.GetBoneParent(bone); p >= 0; p = body.GetBoneParent(p)) pose = Local(p) * pose;
		return pose;
	}
}
