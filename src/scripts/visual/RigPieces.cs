using Godot;
using System.Collections.Generic;

/// <summary>
/// Peças do conjunto animado mexidas por código, por cima da animação: o
/// carregador que cai e volta e o ferrolho puxado na recarga de código do
/// AR-15 (o pacote dele não tem animação de recarga), e o ferrolho que fica
/// aberto depois do último tiro (<see cref="Hold"/>).
///
/// É um modificador do esqueleto: roda depois de a animação pôr a pose,
/// então soma ao que ela pôs em vez de brigar com ela. Os deslocamentos
/// são em metros, no espaço do osso pai; quem pede não precisa saber que
/// os ossos do pacote estão em centímetros.
/// </summary>
public partial class RigPieces : SkeletonModifier3D
{
	private readonly Dictionary<int, Vector3> _offsets = new();
	private readonly Dictionary<int, Vector3> _holds = new();

	/// <summary>A quanto do repouso ficou o último osso segurado, em metros
	/// (0 sem nenhum): o que foi para a tela. A pose que o esqueleto devolve
	/// depois do quadro é a da animação, sem os modificadores.</summary>
	public float HeldAt { get; private set; }
	private float _unitsPerMeter = 1f;

	/// <summary>Põe o modificador no esqueleto do conjunto. <paramref name="rigRoot"/>
	/// é a cena do conjunto, para saber em que unidade os ossos estão.</summary>
	public static RigPieces Attach(Skeleton3D skeleton, Node3D rigRoot)
	{
		var pieces = new RigPieces { Name = "PecasDeCodigo" };
		skeleton.AddChild(pieces);
		float scale = Relative(rigRoot, skeleton).Basis.Scale.X;
		pieces._unitsPerMeter = scale > 1e-6f ? 1f / scale : 1f;
		return pieces;
	}

	/// <summary>Desloca o osso <paramref name="bone"/> (metros, espaço do pai); zero tira.</summary>
	public void Offset(int bone, Vector3 meters)
	{
		if (bone < 0) return;
		if (meters.IsZeroApprox()) _offsets.Remove(bone);
		else _offsets[bone] = meters * _unitsPerMeter;
	}

	/// <summary>Segura o osso <paramref name="bone"/> a pelo menos
	/// <paramref name="meters"/> do repouso, na direção dada (espaço do pai);
	/// zero solta. Não soma: se a animação já o levou mais longe nessa
	/// direção, vale a animação — o ferrolho aberto no último tiro fica
	/// atrás, e o tiro que o joga para trás não o leva duas vezes.</summary>
	public void Hold(int bone, Vector3 meters)
	{
		if (bone < 0) return;
		if (meters.IsZeroApprox()) _holds.Remove(bone);
		else _holds[bone] = meters * _unitsPerMeter;
	}

	public override void _ProcessModificationWithDelta(double delta)
	{
		Skeleton3D skeleton = GetSkeleton();
		if (skeleton == null) return;
		foreach (var (bone, offset) in _offsets)
			skeleton.SetBonePosePosition(bone, skeleton.GetBonePosePosition(bone) + offset);
		foreach (var (bone, hold) in _holds)
		{
			Vector3 axis = hold.Normalized();
			Vector3 at = skeleton.GetBonePosePosition(bone);
			float gone = (at - skeleton.GetBoneRest(bone).Origin).Dot(axis);
			if (gone < hold.Length()) skeleton.SetBonePosePosition(bone, at + axis * (hold.Length() - gone));
			HeldAt = Mathf.Max(gone, hold.Length()) / _unitsPerMeter;
		}
		if (_holds.Count == 0) HeldAt = 0f;
	}

	/// <summary>A transformação de <paramref name="node"/> no espaço de
	/// <paramref name="root"/>, sem precisar estar na árvore.</summary>
	public static Transform3D Relative(Node3D root, Node3D node)
	{
		Transform3D t = Transform3D.Identity;
		for (Node n = node; n != null && n != root; n = n.GetParent())
			if (n is Node3D n3) t = n3.Transform * t;
		return t;
	}
}
