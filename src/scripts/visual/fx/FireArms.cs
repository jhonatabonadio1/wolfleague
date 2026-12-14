using Godot;

/// <summary>
/// Os braços em chamas do lobo de fogo (o Barut Darkness). Jhon, 11/12, depois de ver a primeira versão (uma
/// nuvem de partículas em volta do antebraço): "o fogo nos braços deve ser mais sutil, e ao invés de
/// partículas, exibir chamas mesmo, igual o 'on fire', labaredas". Agora são poucas labaredas desenhadas
/// inteiras (<c>fogo_labareda.gdshader</c>), cada uma presa a um ponto do antebraço ou da pata: o pé anda
/// com o osso, a chama sobe para o cima do mundo e, com o braço em movimento (a garrada, a corrida), a ponta
/// fica para trás em rastro. Sem brasas e com uma luz fraca na pata: o braço e as garras continuam à vista.
///
/// A força (<see cref="Level"/>) é do <see cref="WolfFx"/>: baixa com o lobo sem a bola, acesa com ela
/// guardada — o mesmo aviso dos braços de gelo ("mãos acesas, pode atirar") — e baixa de novo na mira e na
/// ultimate, quando o fogo está na bola entre as mãos.
/// </summary>
public partial class FireArms : Node3D
{
	/// <summary>A altura do cartão de uma labareda do antebraço e da pata com a bola guardada (m) — a chama
	/// ocupa uns dois terços dele (o fogo simulado, <c>fogo_folha_chama.png</c>) —, e a largura dele em
	/// vezes a altura (o quadro da folha mostra 1 × 2 m de fogo: 0,5 não estica a chama).</summary>
	[Export] public float ForearmHeight = 0.36f;
	[Export] public float PawHeight = 0.42f;
	[Export] public float TongueWidth = FireFx.FlameWidth;

	/// <summary>O tamanho das labaredas sem a bola (vezes o de cima) e o quanto crescem a mais por ponto de
	/// <see cref="Level"/> acima de 1 (hoje ninguém pede mais que 1).</summary>
	[Export] public float IdleSize = 0.6f;
	[Export] public float HotGrow = 0.3f;

	/// <summary>O quanto a chama esconde o que está atrás (0 só soma luz, 1 tapa). Alto: meio transparente,
	/// contra um chão claro, ela saía cor de pêssego em vez de laranja. O que deixa a pata e as garras à
	/// vista é serem poucas labaredas, e baixas.</summary>
	[Export] public float Cover = 0.9f;

	/// <summary>A que distância do braço a chama já aparece inteira (m): ela some macia onde entra nele.</summary>
	[Export] public float SoftEdge = 0.015f;

	/// <summary>A que distância do eixo do antebraço as labaredas nascem (m): na pele, não no osso (o
	/// antebraço do lobo tem uns 12 cm de raio). Nascendo dentro do braço, com ele caído a chama subia por
	/// dentro da malha e só aparecia a de cima.</summary>
	[Export] public float ForearmRadius = 0.115f;

	/// <summary>
	/// A ponta da pata no espaço do osso da mão, em comprimentos do antebraço: a pata do lobo cai do pulso
	/// (não segue a linha do antebraço), 13,7 cm para fora e 36 cm adiante com o antebraço de 27,9 cm —
	/// medido na malha do lobo de base (o décimo dos vértices da mão mais longe do pulso), igual nos quatro
	/// lobos. O X vale para a esquerda; a direita espelha.
	/// </summary>
	[Export] public Vector3 PawTip = new(0.49f, 1.29f, 0f);

	/// <summary>A luz da pata: fraca (o fogo é sutil), e até onde chega (m).</summary>
	[Export] public float LightEnergy = 0.55f;
	[Export] public float LightRange = 2.4f;

	/// <summary>Quão depressa a ponta da chama alcança o braço (1/s): menor, mais rastro.</summary>
	[Export] public float Catch = 9f;

	/// <summary>Quanto cada labareda pende para os lados, devagar e cada uma no seu passo (a tangente do
	/// ângulo): de pé todas iguais, pareciam uma fila de velas em cima do braço.</summary>
	[Export] public float Lean = 0.28f;

	/// <summary>Onde nasce cada labareda do antebraço: a fração do cotovelo ao pulso, a volta em torno do
	/// eixo (graus) e o tamanho (vezes <see cref="ForearmHeight"/>).</summary>
	private static readonly (float Along, float Turn, float Size)[] ForearmSpots =
	{
		(0.22f, 20f, 0.8f), (0.48f, 150f, 1f), (0.72f, 265f, 1.1f), (0.93f, 70f, 1f),
	};

	/// <summary>Onde nasce cada labareda da pata: a fração do pulso à ponta das garras, o desvio para os
	/// dois lados dela (no espaço da mão, em comprimentos do antebraço como <see cref="PawTip"/>: 0,3 são
	/// uns 8 cm, a pele da pata) e o tamanho (vezes <see cref="PawHeight"/>). A das garras é a menor: a
	/// ponta da garra fica de fora do fogo.</summary>
	private static readonly (float Along, float Side, float Across, float Size)[] PawSpots =
	{
		(0.18f, 0.3f, 0f, 1f), (0.45f, -0.3f, 0.1f, 1.1f), (0.68f, 0f, 0.32f, 1f), (0.9f, 0.1f, -0.25f, 0.75f),
	};

	private Skeleton3D _skeleton;
	private readonly (int Elbow, int Wrist)[] _arms = new (int, int)[2];
	private MeshInstance3D[] _tongues;
	private Vector3[] _tips;
	private readonly OmniLight3D[] _light = new OmniLight3D[2];
	private float _units = 1f;
	private bool _foe, _placed;
	/// <summary>Os ossos do antebraço e da mão como o corpo foi desenhado (veja <see cref="OnPosed"/>).</summary>
	private readonly Transform3D[] _forearmPose = new Transform3D[2], _handPose = new Transform3D[2];
	private ulong _posedFrame = ulong.MaxValue;
	private double _lastPlaced;

	/// <summary>0 apagado, 1 aceso (a bola guardada); acima de 1 as labaredas crescem (<see cref="HotGrow"/>).</summary>
	public float Level { get; set; }

	/// <summary>O lobo está à vista e vivo (de humano, morto ou sumindo, os braços apagam).</summary>
	public bool Shown { get; set; }

	private static int PerArm => ForearmSpots.Length + PawSpots.Length;

	/// <summary>Os braços do lobo deste esqueleto; nulo se ele não tem os ossos.</summary>
	public static FireArms For(Skeleton3D skeleton, bool foe)
	{
		if (skeleton == null || DisplayServer.GetName() == "headless") return null;
		int Bone(string end)
		{
			for (int i = 0; i < skeleton.GetBoneCount(); i++)
				if (skeleton.GetBoneName(i).EndsWith(end)) return i;
			return -1;
		}
		var arms = new FireArms { Name = "BracosEmChamas", _skeleton = skeleton, _foe = foe };
		arms._arms[0] = (Bone("LeftForeArm"), Bone("LeftHand"));
		arms._arms[1] = (Bone("RightForeArm"), Bone("RightHand"));
		if (arms._arms[0].Elbow < 0 || arms._arms[0].Wrist < 0 || arms._arms[1].Elbow < 0 || arms._arms[1].Wrist < 0)
		{
			arms.Free();
			return null;
		}
		return arms;
	}

	public override void _Ready()
	{
		// O antebraço em unidades do esqueleto (o do lobo vem em centímetros): a pata se mede nele.
		_units = (_skeleton.GetBoneGlobalRest(_arms[0].Wrist).Origin - _skeleton.GetBoneGlobalRest(_arms[0].Elbow).Origin).Length();
		ShaderMaterial material = FireFx.Tongue(_foe, Cover);
		// (a chama nasce na pele: macia contra o braço só no último dedo, ou a de frente para a câmera some)
		material.SetShaderParameter("macio", SoftEdge);
		QuadMesh card = FireFx.Card();
		_tongues = new MeshInstance3D[2 * PerArm];
		_tips = new Vector3[_tongues.Length];
		for (int i = 0; i < _tongues.Length; i++)
		{
			var tongue = new MeshInstance3D
			{
				Mesh = card, MaterialOverride = material, TopLevel = true, Visible = false,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				// (o cartão se monta no shader: a caixa da malha não diz onde ele está)
				ExtraCullMargin = 1f,
			};
			AddChild(tongue);
			tongue.SetInstanceShaderParameter("fase", (i * 0.61803f) % 1f);
			_tongues[i] = tongue;
		}
		for (int k = 0; k < 2; k++)
		{
			_light[k] = new OmniLight3D { LightColor = FireFx.Glow(_foe), LightEnergy = 0f, OmniRange = LightRange, ShadowEnabled = false, TopLevel = true };
			AddChild(_light[k]);
		}
		_skeleton.SkeletonUpdated += OnPosed;
	}

	public override void _ExitTree()
	{
		if (_skeleton != null && IsInstanceValid(_skeleton)) _skeleton.SkeletonUpdated -= OnPosed;
	}

	/// <summary>
	/// O esqueleto acabou de ser posado, com os modificadores (a mira da bola põe os braços à frente,
	/// <see cref="IceAimPose"/>): é aqui que os ossos estão onde o corpo é desenhado. Fora daqui o esqueleto
	/// devolve a pose de antes dos modificadores, e as labaredas ficavam no ar, ao lado do quadril, onde os
	/// braços estariam sem a mira (11/12, visto nas fotos da mira de costas).
	/// </summary>
	private void OnPosed()
	{
		Transform3D frame = _skeleton.GlobalTransform;
		for (int k = 0; k < 2; k++)
		{
			_forearmPose[k] = frame * _skeleton.GetBoneGlobalPose(_arms[k].Elbow);
			_handPose[k] = frame * _skeleton.GetBoneGlobalPose(_arms[k].Wrist);
		}
		_posedFrame = Engine.GetProcessFrames();
		Lay();
	}

	public override void _Process(double delta)
	{
		// Sem pose nova neste quadro nem no anterior (o esqueleto parado): os ossos como estão.
		if (_skeleton == null || !IsInstanceValid(_skeleton) || _tongues == null) return;
		ulong now = Engine.GetProcessFrames();
		if (_posedFrame != ulong.MaxValue && now - _posedFrame <= 1) return;
		Transform3D frame = _skeleton.GlobalTransform;
		for (int k = 0; k < 2; k++)
		{
			_forearmPose[k] = frame * _skeleton.GetBoneGlobalPose(_arms[k].Elbow);
			_handPose[k] = frame * _skeleton.GetBoneGlobalPose(_arms[k].Wrist);
		}
		Lay();
	}

	/// <summary>Põe as labaredas e a luz nos braços, pela última pose guardada.</summary>
	private void Lay()
	{
		if (_tongues == null) return;
		double clock = Time.GetTicksMsec() * 0.001;
		double delta = Mathf.Clamp(clock - _lastPlaced, 0.0, 0.1);
		_lastPlaced = clock;
		bool on = Shown && Level > 0.02f;
		if (!on)
		{
			if (_placed)
			{
				foreach (MeshInstance3D tongue in _tongues) tongue.Visible = false;
				foreach (OmniLight3D light in _light) light.LightEnergy = 0f;
			}
			_placed = false;
			return;
		}
		float level = Mathf.Clamp(Level, 0f, 1.4f);
		float size = Mathf.Lerp(IdleSize, 1f, Mathf.Min(level, 1f)) + Mathf.Max(level - 1f, 0f) * HotGrow;
		float shown = Mathf.Clamp(level / 0.3f, 0f, 1f);
		float follow = 1f - Mathf.Exp(-Catch * (float)delta);
		float t = Time.GetTicksMsec() * 0.001f;
		for (int k = 0; k < 2; k++)
		{
			Transform3D forearm = _forearmPose[k], hand = _handPose[k];
			Vector3 elbow = forearm.Origin, wrist = hand.Origin;
			Vector3 along = wrist - elbow;
			if (along.LengthSquared() < 1e-6f) continue;
			Vector3 dir = along.Normalized();
			// Os lados do antebraço giram com o osso: a labareda fica no mesmo ponto da pele quando o braço torce.
			Vector3 side = forearm.Basis.X - dir * forearm.Basis.X.Dot(dir);
			if (side.LengthSquared() < 1e-6f) side = forearm.Basis.Z - dir * forearm.Basis.Z.Dot(dir);
			side = side.Normalized();
			Vector3 front = dir.Cross(side);

			int first = k * PerArm;
			for (int s = 0; s < ForearmSpots.Length; s++)
			{
				(float f, float turn, float big) = ForearmSpots[s];
				float a = Mathf.DegToRad(turn);
				Vector3 foot = elbow + along * f + (side * Mathf.Cos(a) + front * Mathf.Sin(a)) * ForearmRadius;
				Place(first + s, foot, ForearmHeight * big * size, shown, follow);
			}
			Vector3 tip = new(k == 0 ? PawTip.X : -PawTip.X, PawTip.Y, PawTip.Z);
			Vector3 across = tip.Cross(Vector3.Back).Normalized();
			for (int s = 0; s < PawSpots.Length; s++)
			{
				(float f, float aside, float over, float big) = PawSpots[s];
				Vector3 local = (tip * f + Vector3.Back * aside + across * over) * _units;
				Place(first + ForearmSpots.Length + s, hand * local, PawHeight * big * size, shown, follow);
			}
			_light[k].GlobalPosition = hand * (tip * 0.45f * _units);
			float flicker = 0.85f + 0.1f * Mathf.Sin(t * 14f + k * 2.1f) + 0.07f * Mathf.Sin(t * 33f + k);
			_light[k].LightEnergy = LightEnergy * (0.45f + 0.55f * level) * flicker;
		}
		_placed = true;
	}

	/// <summary>Uma labareda no pé dela: de pé para o cima do mundo, do tamanho pedido, com a ponta
	/// atrasada em relação ao braço (o rastro) — nunca mais que a altura dela.</summary>
	private void Place(int index, Vector3 foot, float height, float shown, float follow)
	{
		MeshInstance3D tongue = _tongues[index];
		// A cada labareda o seu sopro: a altura respira devagar, fora de passo com as outras.
		float t = Time.GetTicksMsec() * 0.001f;
		height *= 1f + 0.14f * Mathf.Sin(t * (2.3f + index * 0.37f) + index * 1.7f);
		Vector3 axis = (Vector3.Up + new Vector3(Mathf.Sin(t * (1.1f + index * 0.23f) + index * 2.4f), 0f, Mathf.Cos(t * (0.8f + index * 0.31f) + index * 4.1f)) * Lean).Normalized();
		Vector3 ideal = foot + axis * height;
		_tips[index] = _placed ? _tips[index].Lerp(ideal, follow) : ideal;
		Vector3 pull = (_tips[index] - ideal).LimitLength(height * 0.9f);
		_tips[index] = ideal + pull;
		// (do nó o shader só lê o eixo Y — a direção e a altura da chama — e o tamanho do X, a largura)
		tongue.GlobalTransform = new Transform3D(new Basis(Vector3.Right * (height * TongueWidth), axis * height, Vector3.Back), foot);
		tongue.SetInstanceShaderParameter("nivel", shown);
		tongue.SetInstanceShaderParameter("puxa", pull);
		tongue.Visible = true;
	}
}
