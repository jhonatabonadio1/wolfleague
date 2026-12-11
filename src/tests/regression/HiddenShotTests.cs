using Godot;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// O tiro de quem este jogo não via (Jhon, 10/12: "pessoas atirando dentro de
/// prédios, mas estavam em outro lugar"). O servidor esconde o inimigo que
/// este jogador não vê nem ouve (HostedMatch.Sight): o boneco some e fica
/// parado onde foi visto pela última vez — no registro da partida de 10/12,
/// a até 31 m de onde o jogador estava de verdade. O aviso do tiro chegava
/// antes do lugar, e o tiro saía do boneco parado.
///
/// Aqui, num pátio no alto (o mesmo nos dois mundos), o outro fica atrás de
/// uma parede, longe demais para ser ouvido; o boneco dele é posto 15 m longe
/// de onde ele está (o lugar velho). Ele atira: o tiro tem de sair de onde o
/// servidor diz que ele está, e o boneco aparecer lá logo depois.
/// </summary>
public sealed class HiddenShotTest : OnlineGameTest
{
	public override string Name => "TiroDoEscondido";
	public override string Description => "online (autoritativo): o inimigo escondido atira — o tiro sai de onde o servidor diz que ele está, não do lugar em que o boneco sumiu";
	protected override bool Authoritative => true;

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		Player p = b.Player;
		await b.Until(() => !b.Health.IsProtected, 6.0);
		ServerBody mine = Server.Match.BodyOf(TestMatchServer.MeAccount);

		// O pátio: chão e uma parede alta no meio.
		Vector3 floorCenter = p.GlobalPosition + Vector3.Up * 200f;
		foreach (Node world in new Node[] { b.GetTree().CurrentScene, Server.World })
		{
			var floor = new StaticBody3D { Name = "PisoDeTeste" };
			floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(40f, 1f, 40f) } });
			world.AddChild(floor);
			floor.GlobalPosition = floorCenter;
			var wall = new StaticBody3D { Name = "ParedeDeTeste" };
			wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1f, 8f, 30f) } });
			world.AddChild(wall);
			wall.GlobalPosition = floorCenter + new Vector3(0, 4.5f, 0);
		}

		Vector3 here = floorCenter + new Vector3(-6f, 1.4f, 0);
		Vector3 there = floorCenter + new Vector3(6f, 1.4f, 0);
		mine.Body.GlobalPosition = here;
		mine.Body.Velocity = Vector3.Zero;
		await b.Place(here, -90f, settle: 0.3);

		var other = new FakeOther(Server, there, Mathf.Pi / 2f, 0f);
		other.Status();
		Bot puppet = null;
		bool hidden = false;
		double end = b.Time + 4.0;
		while (b.Time < end)
		{
			other.Step();
			await b.PhysicsFrame();
			puppet ??= b.GetTree().CurrentScene.FindChildren("Jogador*", "", true, false).OfType<Bot>().FirstOrDefault(x => x.Remote);
			ServerBody theirs = Server.Match.BodyOf(TestMatchServer.OtherAccount);
			if (puppet != null && theirs is { Alive: true } && theirs.Body.GlobalPosition.DistanceTo(there) < 1.5f && !puppet.Visible && b.Time > end - 2.5)
			{
				hidden = true;
				break;
			}
		}
		b.Check(puppet != null, "o boneco do outro jogador existe neste jogo");
		b.Check(hidden, "atrás da parede e longe, o outro está escondido neste jogo");
		if (!hidden) return;

		Vector3 truth = Server.Match.BodyOf(TestMatchServer.OtherAccount).Body.GlobalPosition;
		Vector3 stale = truth + new Vector3(0, 0, 15f);
		puppet.GlobalPosition = stale;
		int before = puppet.AttacksFromServerPlace;
		Vector3 lastBefore = puppet.LastAttackFrom;

		BinaryWriter w = NetWire.Begin(NetWire.Attack, out MemoryStream stream);
		w.Write((byte)Slot.Primary);
		w.Write(Mathf.Pi / 2f);
		w.Write(0f);
		Server.FromOther(stream.ToArray());

		bool played = false, shown = false;
		double shotAt = b.Time;
		Vector3 shownAt = Vector3.Zero;
		end = b.Time + 1.0;
		while (b.Time < end && !(played && shown))
		{
			other.Step();
			await b.PhysicsFrame();
			if (!played && puppet.LastAttackFrom != lastBefore) { played = true; shotAt = b.Time - shotAt; }
			if (!shown && puppet.Visible) { shown = true; shownAt = puppet.GlobalPosition; }
		}
		float fromGap = puppet.LastAttackFrom.DistanceTo(truth), shownGap = shownAt.DistanceTo(truth);
		RegressionBench.Note($"o tiro saiu a {RegressionBench.F(fromGap)} m de onde o servidor tem o atirador (o lugar velho estava a 15 m), " +
			$"{(puppet.AttacksFromServerPlace > before ? "pelo lugar do servidor" : "do boneco já de volta")}; o boneco apareceu a {RegressionBench.F(shownGap)} m");
		b.Check(played, "o tiro do escondido tocou neste jogo");
		b.AtMost(1.5f, fromGap, "o tiro sai de onde o atirador está, não de onde o boneco sumiu (m)");
		b.Check(shown, "quem atirou aparece neste jogo (o tiro se ouve de longe)");
		b.AtMost(1.5f, shownGap, "e aparece onde está (m)");
	}
}
