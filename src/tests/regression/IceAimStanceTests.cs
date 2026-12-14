using Godot;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// A pose da bola de gelo (IceAimPose, o hadouken) segura a posição andando
/// (Jhon, 08/12: "quando o lobo está com o secundário e mirando e ando para o
/// lado, a cabeça dele sobe estranhamente, ele não mantém a posição"; "fica
/// subindo e descendo rápido, como se estivesse com glitches").
///
/// Até 08/12 a base da pose (o quadril embaixo, as pernas abertas) só valia
/// com o lobo parado, e a coluna e a cabeça vinham por cima do clipe: ao dar
/// o passo de lado, o quadril subia de uma vez e a cabeça, que no clipe vem
/// erguida, apontava para o céu. Agora o quadril fica embaixo andando também,
/// e o tronco e a cabeça saem do repouso: a cabeça fica na mesma altura e
/// olhando o alvo, parado ou andando.
/// </summary>
public sealed class IceAimStanceTest : RegressionTest
{
	public override string Name => "MiraDeGeloFirme";
	public override string Description => "na mira da bola de gelo, parado e andando de lado, a cabeça do lobo fica na mesma altura e olhando para a frente, sem subir nem tremer";

	public override async Task Run(RegressionBench b)
	{
		b.RemoveBots();
		await b.BecomeWolf();
		Player p = b.Player;
		Weapon weapon = b.Weapon;
		weapon.PowerOverride = IceRules.PowerId;
		weapon.GrantIceShot();
		b.Check(weapon.IceShotReady, "tem a bola de gelo");

		var fx = p.GetNode<Node3D>("WolfFx");
		var visual = p.GetNode<WolfVisual>("WolfVisual");
		Skeleton3D skeleton = visual.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().First();
		int head = -1, hips = -1;
		for (int i = 0; i < skeleton.GetBoneCount(); i++)
		{
			string name = skeleton.GetBoneName(i);
			if (name.EndsWith("Head")) head = i;
			else if (name.EndsWith("Hips")) hips = i;
		}
		b.Check(head >= 0 && hips >= 0, "achou a cabeça e o quadril");

		await b.Place(new Vector3(0, 1.2f, 0), 0f, settle: 0.6);
		RegressionBench.Press("special");
		bool aiming = await b.Until(() => weapon.IceAiming && weapon.IceAimBlend >= 1f, 1.0);
		b.Check(aiming, "abriu a mira");
		await b.Seconds(0.4);

		// A pose final (com a da mira por cima) só existe dentro da atualização
		// do esqueleto: depois dela o Godot devolve a do clipe. Guarda-se a da cabeça ali.
		Transform3D final = Transform3D.Identity;
		int updates = 0;
		skeleton.SkeletonUpdated += () => { final = skeleton.GetBoneGlobalPose(head); updates++; };

		// A altura da cabeça acima dos pés (no corpo) e para onde ela olha.
		(float Height, float Up) Head()
		{
			Transform3D t = skeleton.GlobalTransform * final;
			Vector3 feet = p.GlobalPosition + Vector3.Up * p.FeetOffset;
			// Para onde o crânio aponta: o Y do eixo Z do osso (sobe quando a cabeça ergue).
			return (t.Origin.Y - feet.Y, t.Basis.Z.Normalized().Y);
		}

		async Task<(float Low, float High, float Jump, float LookLow, float LookHigh)> Watch(double seconds)
		{
			float low = float.MaxValue, high = float.MinValue, jump = 0f, lookLow = float.MaxValue, lookHigh = float.MinValue;
			float last = float.NaN;
			double end = b.Time + seconds;
			while (b.Time < end)
			{
				await b.ToSignal(b.GetTree(), SceneTree.SignalName.ProcessFrame);
				var (h, up) = Head();
				low = Mathf.Min(low, h); high = Mathf.Max(high, h);
				lookLow = Mathf.Min(lookLow, up); lookHigh = Mathf.Max(lookHigh, up);
				if (!float.IsNaN(last)) jump = Mathf.Max(jump, Mathf.Abs(h - last));
				last = h;
			}
			return (low, high, jump, lookLow, lookHigh);
		}

		b.Check(await b.Until(() => updates > 3, 1.0), "o esqueleto atualiza");
		var still = await Watch(0.6);
		RegressionBench.Note($"parado: cabeça de {RegressionBench.F(still.Low)} a {RegressionBench.F(still.High)} m, inclinação {RegressionBench.F(still.LookLow)} a {RegressionBench.F(still.LookHigh)}");

		foreach (string side in new[] { "move_left", "move_right" })
		{
			RegressionBench.Press(side);
			await b.Seconds(0.3);
			var walk = await Watch(1.2);
			RegressionBench.Release(side);
			RegressionBench.Note($"andando ({side}): cabeça de {RegressionBench.F(walk.Low)} a {RegressionBench.F(walk.High)} m (salto máximo num quadro {RegressionBench.F(walk.Jump * 100)} cm), inclinação {RegressionBench.F(walk.LookLow)} a {RegressionBench.F(walk.LookHigh)}");
			b.AtMost(0.08, walk.High - still.High, $"{side}: a cabeça não sobe ao andar (m acima da de parado)");
			b.AtMost(0.10, walk.High - walk.Low, $"{side}: a cabeça fica na mesma altura no passo (m de variação)");
			b.AtMost(0.025, walk.Jump, $"{side}: sem tremer (m de um quadro para o outro)");
			b.AtMost(0.15, Mathf.Abs(walk.LookHigh - still.LookHigh), $"{side}: a cabeça olha para onde olhava parado (inclinação)");
			await b.Seconds(0.5);
		}
		RegressionBench.ReleaseAll();
		_ = fx;
	}
}
