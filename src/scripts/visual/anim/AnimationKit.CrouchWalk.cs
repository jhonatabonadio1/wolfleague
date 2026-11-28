using Godot;

/// <summary>
/// O andar agachado construído a partir do agachado parado (Jhon, 28/11, vendo o "Crouch Walking" do Mixamo
/// remendado: "não ficou profissional, movimento girando a perna no próprio eixo... na posição dele parado,
/// ele só deve avançar as pernas, trocar a ponta do pé e etc."). O tronco, os braços e a cabeça ficam como
/// no parado; o quadril só sobe e desce um pouco. As pernas avançam alternadas, cada pé na sua faixa de lado e
/// virado sempre para o mesmo lado: o pé de apoio fica parado no chão enquanto o corpo passa por cima dele,
/// rolando do calcanhar para a sola e da sola para a ponta; o outro sai da ponta, passa rente e pousa à
/// frente de calcanhar. A metade do ciclo é o parado com as pernas trocadas; o começo, o próprio parado.
/// Cada perna é uma dobra de duas juntas com o joelho para a frente (<see cref="KneeAhead"/>): a canela não
/// gira em volta de si, a coxa 7 a 10°, e o pé não vira de lado.
/// </summary>
public static partial class AnimationKit
{
	/// <summary>O passo do andar agachado (<see cref="CrouchCycle"/>).</summary>
	/// <param name="Speed">A velocidade do corpo para a qual o passo é feito (m/s): o pé de apoio anda para
	/// trás nela, e fica parado no chão.</param>
	/// <param name="Overlap">Quanto do ciclo os dois pés ficam no chão juntos, de cada lado da troca (fração).</param>
	/// <param name="HeelLift">O calcanhar de trás erguido no fim do apoio (graus; o do parado).</param>
	/// <param name="LiftOff">E quando o pé sai do chão (graus).</param>
	/// <param name="HeelStrike">A ponta erguida quando o pé pousa de calcanhar (graus).</param>
	/// <param name="Clearance">Quanto o pé sobe no meio do passo (m): rente.</param>
	/// <param name="Bob">Quanto o quadril sobe quando um pé passa pelo outro (m).</param>
	/// <param name="Keys">Chaves por ciclo.</param>
	/// <param name="HipsTwist">O quadril gira com a perna que avança (graus, para cada lado): o lado dela vai à
	/// frente. O peito não vai junto (a arma fica nele): os ombros ficam, contra o quadril.</param>
	public readonly record struct CrouchGait(float Speed, float Overlap, float HeelLift, float LiftOff, float HeelStrike,
		float Clearance, float Bob, int Keys, float HipsTwist = 0f);

	/// <summary>Uma pose de um pé: onde fica o tornozelo, o giro do pé e o dos dedos (no espaço do modelo).</summary>
	private readonly record struct FootPose(Vector3 Ankle, Quaternion Foot, Quaternion Toes);

	/// <summary>
	/// Para onde os joelhos do agachado dobram: para a frente do corpo, os dois (parado e andando). Com o
	/// joelho para onde cada pé aponta (o de trás aberto 30°), a coxa de trás girava 40° em volta de si a
	/// cada passo — o defeito que o Jhon viu ("girando a perna no próprio eixo"); para a frente, 7 a 10°.
	/// </summary>
	public static readonly Vector3 KneeAhead = new(0f, 0f, 1f);

	private static float Smooth(float x)
	{
		x = Mathf.Clamp(x, 0f, 1f);
		return x * x * (3f - 2f * x);
	}

	/// <summary>
	/// O ciclo do andar agachado a partir do parado (<paramref name="idle"/>, já com a base de
	/// <see cref="CrouchStance"/>): no instante 0 é o parado, na metade o parado com as pernas trocadas.
	/// </summary>
	/// <param name="frontSide">O lado (o sinal de X do modelo) do pé que está à frente no parado: é o pé de apoio
	/// da primeira metade do ciclo.</param>
	public static Animation CrouchCycle(Animation idle, Skeleton3D body, Node bodyRoot, Stance s, CrouchGait g, out float frontSide)
	{
		frontSide = 0f;
		Transform3D fb = ChainTo(body, bodyRoot);
		var soles = Soles(bodyRoot, body, fb);
		var tracks = new BoneTracks(idle);
		Quaternion frame = fb.Basis.Orthonormalized().GetRotationQuaternion();
		Transform3D back = fb.AffineInverse();
		Quaternion Rest(int bone) => (frame * body.GetBoneGlobalRest(bone).Basis.Orthonormalized().GetRotationQuaternion()).Normalized();
		int lf = body.FindBone("mixamorig_LeftFoot"), rf = body.FindBone("mixamorig_RightFoot");
		if (lf < 0 || rf < 0 || !tracks.Position.TryGetValue("mixamorig_Hips", out int hp)) return null;
		string front = (fb * PoseAt(idle, tracks, body, lf, 0).Origin).Z > (fb * PoseAt(idle, tracks, body, rf, 0).Origin).Z ? "Left" : "Right";

		float stride = s.Front + s.Rear;
		float length = 2f * stride / Mathf.Max(g.Speed, 0.05f);
		float d = g.Overlap;
		var cycle = (Animation)idle.Duplicate();
		cycle.Length = length;
		cycle.LoopMode = Animation.LoopModeEnum.Linear;
		// O que não é perna nem quadril fica como no parado, do começo ao fim.
		for (int track = 0; track < cycle.GetTrackCount(); track++)
		{
			if (cycle.TrackGetKeyCount(track) == 0) continue;
			Variant value = cycle.TrackGetKeyValue(track, 0);
			while (cycle.TrackGetKeyCount(track) > 0) cycle.TrackRemoveKey(track, 0);
			cycle.TrackInsertKey(track, 0, value);
			cycle.TrackInsertKey(track, length, value);
		}

		Vector3 hipsIdle = fb * (Vector3)idle.TrackGetKeyValue(hp, 0);
		float SideOf(string side) => Mathf.Sign((fb * body.GetBoneGlobalRest(body.FindBone($"mixamorig_{side}Foot")).Origin).X);
		frontSide = SideOf(front);
		// O quadril só sobe e desce (o de lado faria a raiz andar no chão: o teste Animacoes não deixa).
		Vector3 HipsShift(float phase) => new(0f, g.Bob * (1f - Mathf.Cos(2f * Mathf.Tau * phase)) * 0.5f, 0f);

		while (cycle.TrackGetKeyCount(hp) > 0) cycle.TrackRemoveKey(hp, 0);
		for (int key = 0; key <= g.Keys; key++)
		{
			float phase = (float)key / g.Keys;
			cycle.TrackInsertKey(hp, phase * length, back * (hipsIdle + HipsShift(phase % 1f)));
		}

		// O giro do quadril: na primeira metade avança a perna de trás do parado (o lado dela vai à frente),
		// na segunda a outra; zero no parado e na troca. Em volta do alto do modelo, no espaço do esqueleto.
		string rearSide = front == "Left" ? "Right" : "Left";
		Vector3 up = (back.Basis * Vector3.Up).Normalized();
		Quaternion HipsTurn(float phase) =>
			new(up, -SideOf(rearSide) * Mathf.DegToRad(g.HipsTwist) * Mathf.Sin(Mathf.Tau * phase));
		bool turns = g.HipsTwist != 0f && tracks.Rotation.TryGetValue("mixamorig_Hips", out int hr);
		if (turns)
		{
			tracks.Rotation.TryGetValue("mixamorig_Hips", out hr);
			var hipsRotation = (Quaternion)idle.TrackGetKeyValue(hr, 0);
			while (cycle.TrackGetKeyCount(hr) > 0) cycle.TrackRemoveKey(hr, 0);
			Quaternion? last = null;
			for (int key = 0; key <= g.Keys; key++)
			{
				float phase = (float)key / g.Keys;
				Quaternion q = (HipsTurn(phase % 1f) * hipsRotation).Normalized();
				Keep(ref q, ref last);
				cycle.TrackInsertKey(hr, phase * length, q);
			}
		}

		foreach (string side in new[] { "Left", "Right" })
		{
			bool isFront = side == front;
			string thigh = $"mixamorig_{side}UpLeg", shin = $"mixamorig_{side}Leg", foot = $"mixamorig_{side}Foot", toes = $"mixamorig_{side}ToeBase";
			int bt = body.FindBone(thigh), bs = body.FindBone(shin), bf = body.FindBone(foot), bo = body.FindBone(toes);
			if (bt < 0 || bs < 0 || bf < 0 || bo < 0) continue;
			if (!tracks.Rotation.TryGetValue(thigh, out int tt) || !tracks.Rotation.TryGetValue(shin, out int ts)
				|| !tracks.Rotation.TryGetValue(foot, out int tf)) continue;
			bool hasToes = tracks.Rotation.TryGetValue(toes, out int to);
			Transform3D thighAt = PoseAt(idle, tracks, body, bt, 0), knee = PoseAt(idle, tracks, body, bs, 0), ankle = PoseAt(idle, tracks, body, bf, 0);
			int parent = body.GetBoneParent(bt);
			Quaternion parentWorld = parent < 0 ? Quaternion.Identity : PoseAt(idle, tracks, body, parent, 0).Basis.Orthonormalized().GetRotationQuaternion();

			// O pé aponta sempre para o mesmo lado (o do parado), na sua faixa.
			float outside = SideOf(side);
			float open = outside * Mathf.DegToRad(isFront ? s.FrontOut : s.RearOut);
			var dir = new Vector3(Mathf.Sin(open), 0f, Mathf.Cos(open));
			Vector3 along = fb * body.GetBoneGlobalRest(bo).Origin - fb * body.GetBoneGlobalRest(bf).Origin;
			Quaternion heading = Arc(new Vector3(along.X, 0f, along.Z).Normalized(), dir);
			Vector3 axis = Vector3.Up.Cross(dir).Normalized();
			float ankleY = (fb * body.GetBoneGlobalRest(bf).Origin).Y;
			// O calcanhar da bota: o ponto da sola mais para trás, em relação ao tornozelo (em repouso).
			Vector3 ankleRest = fb * body.GetBoneGlobalRest(bf).Origin, heelAt = new(0f, -ankleY, -0.05f);
			float rearmost = float.MaxValue;
			Vector3 toward = new Vector3(along.X, 0f, along.Z).Normalized();
			foreach (var (bone, local) in soles[side])
			{
				Vector3 point = fb * (body.GetBoneGlobalRest(bone) * local) - ankleRest;
				if (point.Dot(toward) < rearmost) { rearmost = point.Dot(toward); heelAt = point; }
			}
			float lane = outside * s.Width * 0.5f;
			float frontZ = -s.Back + s.Front;
			Quaternion footFlat = heading * Rest(bf), toesFlat = heading * Rest(bo);
			Quaternion Pitch(float degrees) => new(axis, Mathf.DegToRad(degrees));

			// No chão: w de -d (pousa) a 0,5 + d (sai). O tornozelo do pé reto anda para trás na velocidade do
			// corpo; o pé gira em volta do calcanhar ao pousar e da base dos dedos ao sair, que ficam parados.
			FootPose Planted(float w)
			{
				var flat = new Vector3(lane, ankleY, frontZ - 2f * stride * w);
				if (w < 0f)
				{
					Quaternion q = Pitch(-g.HeelStrike * (1f - Smooth((w + d) / d)));
					Vector3 heel = flat + heading * heelAt;
					return new FootPose(heel + q * (flat - heel), q * footFlat, q * toesFlat);
				}
				float lift = w <= 0.5f ? g.HeelLift * Smooth((w - 0.2f) / 0.3f) : g.HeelLift + (g.LiftOff - g.HeelLift) * Smooth((w - 0.5f) / d);
				if (lift <= 0f) return new FootPose(flat, footFlat, toesFlat);
				Quaternion p = Pitch(lift);
				Vector3 ball = flat + heading * along;
				return new FootPose(ball + p * (flat - ball), p * footFlat, toesFlat);
			}

			// No ar: da saída ao pouso, rente, com a velocidade da saída e do pouso nas pontas da curva.
			FootPose start = Planted(0.5f + d), end = Planted(-d);
			float swing = 0.5f - 2f * d;
			var tangent = new Vector3(0f, 0f, -2f * stride * swing * 0.35f);
			FootPose Swinging(float x)
			{
				float x2 = x * x, x3 = x2 * x;
				Vector3 at = (2f * x3 - 3f * x2 + 1f) * start.Ankle + (x3 - 2f * x2 + x) * tangent
					+ (-2f * x3 + 3f * x2) * end.Ankle + (x3 - x2) * tangent + Vector3.Up * (g.Clearance * Mathf.Sin(Mathf.Pi * x));
				float angle = Mathf.Lerp(g.LiftOff, -g.HeelStrike, Smooth(x));
				Quaternion p = Pitch(angle);
				return new FootPose(at, p * footFlat, toesFlat.Slerp(p * toesFlat, Smooth(x / 0.4f)));
			}

			var turned = new (Quaternion, Quaternion, Quaternion)?[g.Keys + 1];
			var toeTurns = new Quaternion[g.Keys + 1];
			float landing = isFront ? 0f : 0.5f;
			for (int key = 0; key <= g.Keys; key++)
			{
				float phase = (float)key / g.Keys;
				float u = Mathf.PosMod(phase - landing, 1f);
				FootPose pose = u <= 0.5f + d ? Planted(u) : u >= 1f - d ? Planted(u - 1f) : Swinging((u - 0.5f - d) / swing);
				Vector3 shift = back.Basis * HipsShift(phase % 1f);
				// o quadril anda (sobe e desce) e gira; a perna sai dele
				Quaternion turn = turns ? HipsTurn(phase % 1f) : Quaternion.Identity;
				Vector3 hipsAt = back * (hipsIdle + HipsShift(phase % 1f));
				Transform3D Moved(Transform3D t) => new(new Basis(turn) * t.Basis, hipsAt + turn * (t.Origin + shift - hipsAt));
				Quaternion footWorld = (frame.Inverse() * pose.Foot).Normalized();
				turned[key] = Bend(Moved(thighAt), Moved(knee), Moved(ankle), back * pose.Ankle, (turn * parentWorld).Normalized(), footWorld, back.Basis * KneeAhead);
				toeTurns[key] = (footWorld.Inverse() * (frame.Inverse() * pose.Toes)).Normalized();
			}

			foreach (int track in new[] { tt, ts, tf })
				while (cycle.TrackGetKeyCount(track) > 0) cycle.TrackRemoveKey(track, 0);
			for (int key = 0; key <= g.Keys; key++)
			{
				float time = (float)key / g.Keys * length;
				cycle.TrackInsertKey(tt, time, Quaternion.Identity);
				cycle.TrackInsertKey(ts, time, Quaternion.Identity);
				cycle.TrackInsertKey(tf, time, Quaternion.Identity);
			}
			WriteLeg(cycle, tt, ts, tf, turned);
			if (hasToes)
			{
				while (cycle.TrackGetKeyCount(to) > 0) cycle.TrackRemoveKey(to, 0);
				Quaternion? last = null;
				for (int key = 0; key <= g.Keys; key++)
				{
					Quaternion q = toeTurns[key];
					Keep(ref q, ref last);
					cycle.TrackInsertKey(to, (float)key / g.Keys * length, q);
				}
			}
		}
		return cycle;
	}
}
