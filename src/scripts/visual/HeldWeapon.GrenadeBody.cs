using Godot;

/// <summary>
/// O corpo da granada vista de fora (Jhon, 28/11: "deixe mais dinâmico o tronco e menos ereto, e o
/// cotovelo para o lado de fora, o que segura a granada"). Os clipes da granada (<c>granada.json</c>)
/// vêm da primeira pessoa com o peito em pé e de frente, como no Blender; aqui, por cima deles, como
/// no agachado (<see cref="LeanIntoCrouch"/>), o tronco inclina e torce conforme o gesto:
///
/// - pronto (parado, andando, sacando): um pouco para a frente, o ombro direito um pouco atrás;
/// - armando: o tronco vai para trás e torce para a direita, carregando o lance;
/// - no lance: destorce para a esquerda e cai para a frente, por cima da perna da frente.
///
/// A cabeça desfaz quase tudo (<see cref="GrenadeHeadKeep"/>), para o olhar seguir na mira. Os
/// cotovelos giram em volta da linha do ombro ao punho: a mão e a granada ficam onde o clipe as põe,
/// só o braço abre ou fecha. Com a mão em cima (armando, armada, no lance) o direito abre; parada e no
/// saque as duas mãos ficam na cintura, e de costas os cotovelos abertos pareciam mãos no quadril
/// (Jhon, 28/11: "tá vendo como fica estranho de costas?") — ali o direito fecha para junto do corpo,
/// e o esquerdo, que o clipe deixa puxado para trás, desce alinhado com a cintura e um pouco para fora
/// (Jhon, 28/11: "somente mova o cotovelo do lado esquerdo, alinhe ele mais um pouco à cintura e abra
/// ele para o lado de fora"). Girar o braço em volta da linha do ombro ao punho não dava: com o punho
/// parado, o cotovelo que sai de trás só chega à cintura indo para o lado e para cima, e o braço
/// abria em "V" e torcia ("o cotovelo abriu para cima, entortou o braço dela"). O braço esquerdo é
/// posto por inteiro (<see cref="ArmIK"/>): o de cima desce do ombro, o antebraço vai para a frente e
/// para baixo, e a mão fica relaxada na frente do quadril, com a pegada do clipe em relação ao antebraço.
///
/// Os ângulos são graus. Lean: + para a frente. Twist: + o peito vira para a direita (o ombro
/// direito vai para trás). Tilt: + o alto do tronco vai para a direita. Elbow: + o cotovelo para
/// fora e um pouco para cima, − para junto do corpo.
/// </summary>
public partial class HeldWeapon
{
	[ExportGroup("Granada: o corpo")]
	[Export] public float GrenadeReadyLean = 9f;
	[Export] public float GrenadeReadyTwist = 7f;
	[Export] public float GrenadeReadyElbow = -14f;
	/// <summary>Com a granada parada e no saque, onde fica o punho esquerdo em relação ao ombro, em
	/// metros, no corpo (x para fora do lado esquerdo, y para baixo, z para a frente), e para onde o
	/// cotovelo aponta (a mesma conta, só a direção). No armar e no lance a mão esquerda puxa o pino e
	/// vai para a frente: fica como o clipe põe.</summary>
	[Export] public Vector3 GrenadeLeftWrist = new(0.09f, 0.44f, 0.13f);
	[Export] public Vector3 GrenadeLeftElbowAim = new(0.45f, 1f, -0.02f);
	/// <summary>Quanto do caminho até essa pose o braço esquerdo anda (0: o do clipe; 1: ela inteira).</summary>
	[Export(PropertyHint.Range, "0,1")] public float GrenadeLeftElbowAlign = 1f;

	[Export] public float GrenadeWindLean = 2f;
	[Export] public float GrenadeWindTwist = 26f;
	[Export] public float GrenadeWindTilt = 6f;
	[Export] public float GrenadeWindElbow = 32f;

	[Export] public float GrenadeThrowLean = 24f;
	[Export] public float GrenadeThrowTwist = -20f;
	[Export] public float GrenadeThrowTilt = -7f;
	[Export] public float GrenadeThrowElbow = 12f;

	/// <summary>Em que parte do clipe "arremesso" (0 a 1) o tronco chega ao fim do lance.</summary>
	[Export(PropertyHint.Range, "0.1,1")] public float GrenadeThrowAt = 0.4f;

	/// <summary>Quanto do giro do tronco a cabeça desfaz (0 a 1): 1, ela fica olhando para onde olhava.</summary>
	[Export(PropertyHint.Range, "0,1")] public float GrenadeHeadKeep = 0.8f;

	/// <summary>Em quanto tempo (s) o corpo chega à pose de agora: entrando na granada e saindo dela.</summary>
	[Export] public float GrenadeBodyTime = 0.06f;
	[Export] public float GrenadeBodyOutTime = 0.15f;

	// lean, twist, tilt, elbow: o de agora (alisado)
	private Vector4 _grenadeBody;
	private float _grenadeLeftElbow;

	/// <summary>A pose do gesto neste instante do clipe.</summary>
	private Vector4 GrenadeBodyTarget(HoldClip clip, double at)
	{
		if (!Arsenal.IsGrenade(_id) || clip == null) return Vector4.Zero;
		var ready = new Vector4(GrenadeReadyLean, GrenadeReadyTwist, 0f, GrenadeReadyElbow);
		var wind = new Vector4(GrenadeWindLean, GrenadeWindTwist, GrenadeWindTilt, GrenadeWindElbow);
		var thrown = new Vector4(GrenadeThrowLean, GrenadeThrowTwist, GrenadeThrowTilt, GrenadeThrowElbow);
		float u = clip.Length > 0f ? Mathf.Clamp((float)(at / clip.Length), 0f, 1f) : 1f;
		return clip.Name switch
		{
			"armar" => ready.Lerp(wind, Smooth(u)),
			"armado" => wind,
			"arremesso" => wind.Lerp(thrown, Smooth(Mathf.Min(u / GrenadeThrowAt, 1f))),
			// correndo, o tronco é o da corrida; fica só o cotovelo
			"correr" => new Vector4(0f, 0f, 0f, GrenadeReadyElbow),
			// do bolso para a pose de pronto
			"sacar" => Vector4.Zero.Lerp(ready, Smooth(u)),
			_ => ready,
		};
	}

	private static float Smooth(float u) => u * u * (3f - 2f * u);

	/// <summary>Leva o corpo da granada em direção à pose do gesto (uma vez por quadro).</summary>
	private void UpdateGrenadeBody(HoldClip now, double at, double delta)
	{
		Vector4 target = GrenadeBodyTarget(now, at);
		float time = Arsenal.IsGrenade(_id) ? GrenadeBodyTime : GrenadeBodyOutTime;
		float k = 1f - Mathf.Exp(-(float)delta / Mathf.Max(time, 0.005f));
		_grenadeBody = _grenadeBody.Lerp(target, k);
		float left = Arsenal.IsGrenade(_id) && now?.Name is "parado" or "andar" or "correr" ? GrenadeLeftElbowAlign
			: Arsenal.IsGrenade(_id) && now?.Name == "sacar" ? GrenadeLeftElbowAlign * Smooth(Mathf.Clamp((float)(at / Mathf.Max(now.Length, 0.01f)), 0f, 1f))
			: 0f;
		_grenadeLeftElbow = Mathf.Lerp(_grenadeLeftElbow, left, k);
	}

	/// <summary>O tronco, a cabeça e o cotovelo da granada, por cima do clipe.</summary>
	private void LeanIntoGrenade()
	{
		if ((_grenadeBody.LengthSquared() < 1e-4f && _grenadeLeftElbow < 0.002f) || _spines.Count == 0) return;
		Basis body = _skeleton.GlobalBasis.Orthonormalized();
		Vector3 side = _body.GlobalBasis.X.Normalized(), ahead = -_body.GlobalBasis.Z.Normalized();
		Vector3 up = _body.GlobalBasis.Y.Normalized();
		float lean = _grenadeBody.X, twist = _grenadeBody.Y, tilt = _grenadeBody.Z, elbow = _grenadeBody.W;

		// Em volta do lado, o negativo leva o alto para a frente; em volta do alto, o negativo vira o
		// peito para a direita; em volta da frente, o positivo leva o alto para a direita.
		Quaternion total = (new Quaternion(up, -Mathf.DegToRad(twist))
			* new Quaternion(side, -Mathf.DegToRad(lean))
			* new Quaternion(ahead, Mathf.DegToRad(tilt))).Normalized();
		Quaternion part = Quaternion.Identity.Slerp(total, 1f / _spines.Count);
		foreach (int bone in _spines) TurnBone(bone, part, body);
		int look = _neck >= 0 ? _neck : _head;
		if (look >= 0 && GrenadeHeadKeep > 0f)
			TurnBone(look, Quaternion.Identity.Slerp(total.Inverse(), GrenadeHeadKeep), body);

		OpenElbow(_rightUpper, _rightLower, _rightHand, elbow, side, up, body);
		RestLeftArm(side, up, ahead);
	}

	/// <summary>O braço esquerdo da granada parada (<see cref="GrenadeLeftWrist"/>), <see cref="_grenadeLeftElbow"/>
	/// do caminho a partir do clipe: o punho e o cotovelo andam juntos até lá, e a mão vai com o
	/// antebraço, sem torcer o punho.</summary>
	private void RestLeftArm(Vector3 side, Vector3 up, Vector3 ahead)
	{
		float w = Mathf.Clamp(_grenadeLeftElbow, 0f, 1f);
		if (w < 0.002f || _leftUpper < 0 || _leftLower < 0 || _leftHand < 0) return;
		Transform3D skeleton = _skeleton.GlobalTransform;
		Vector3 shoulder = Bone(skeleton, _leftUpper), elbow = Bone(skeleton, _leftLower), wrist = Bone(skeleton, _leftHand);
		Vector3 Body(Vector3 v) => -side * v.X - up * v.Y + ahead * v.Z;
		Vector3 target = wrist.Lerp(shoulder + Body(GrenadeLeftWrist), w);
		Vector3 pole = elbow.Lerp(shoulder + Body(GrenadeLeftElbowAim).Normalized() * 0.4f, w);
		ArmIK.Reach(_skeleton, _leftUpper, _leftLower, _leftHand, target, null, pole, Write);
	}

	/// <summary>Gira um braço em volta da linha do ombro ao punho (o punho não sai do lugar), levando o
	/// cotovelo para fora (<paramref name="side"/>: o lado de fora desse braço) ou, negativo, para junto
	/// do corpo; a mão volta o giro, e fica como estava.</summary>
	private void OpenElbow(int upper, int lower, int hand, float degrees, Vector3 side, Vector3 up, Basis body)
	{
		if (Mathf.Abs(degrees) < 0.05f || upper < 0 || lower < 0 || hand < 0) return;
		Transform3D skeleton = _skeleton.GlobalTransform;
		Vector3 shoulder = Bone(skeleton, upper), wrist = Bone(skeleton, hand), elbowAt = Bone(skeleton, lower);
		Vector3 axis = wrist - shoulder;
		if (axis.LengthSquared() < 1e-6f) return;
		axis = axis.Normalized();
		Vector3 bend = elbowAt - shoulder;
		bend -= axis * bend.Dot(axis);
		if (bend.LengthSquared() < 1e-6f) return;
		// O sentido que leva o cotovelo para fora (o lado direito do corpo, e um pouco para cima).
		Vector3 outward = (side + up * 0.5f).Normalized();
		float sign = axis.Cross(bend).Dot(outward) >= 0f ? 1f : -1f;
		var turn = new Quaternion(axis, sign * Mathf.DegToRad(degrees));
		TurnBone(upper, turn, body);
		TurnBone(hand, turn.Inverse(), body);
	}
}
