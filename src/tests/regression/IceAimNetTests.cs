using Godot;
using System.Threading.Tasks;

/// <summary>
/// A mira da bola de gelo na partida online (servidor de partida autoritativo):
/// o lobo uiva (o servidor também, pelos comandos), mira com o botão direito e
/// anda — no jogo e no servidor a 1 m/s (IceRules.AimMoveSpeed), sem o servidor
/// puxar o jogo de volta à velocidade de andar (Jhon, 08/12: "parece que a
/// velocidade de andar e de mirar continuam as mesmas").
/// </summary>
public sealed class IceAimOnlineTest : WallNetTest
{
	public override string Name => "MiraDeGeloOnline";
	public override string Description => "online (autoritativo): mirando a bola de gelo o lobo anda a 1 m/s no jogo e no servidor, sem correção puxando para a velocidade de andar";

	public override async Task Run(RegressionBench b)
	{
		b.RemoveBots();
		await b.Until(() => Match.Current?.Phase == MatchPhase.Live, 30);
		await b.BecomeWolf();
		Player p = b.Player;
		Weapon w = b.Weapon;
		b.Form.WolfTimeLimit = 0f;
		w.PowerOverride = IceRules.PowerId;
		await b.Place(p.GlobalPosition, p.RotationDegrees.Y, settle: 0.5);

		MatchWorld world = await StartServer(b);
		var server = new ServerBody(1, 0, world.SpawnBody("Servidor", Teams.Blue));
		server.ApplyLoadout(Profile.OwnedWolfUpgrades());
		server.Weapon.PowerOverride = IceRules.PowerId;

		Player.NetQuantize = true;
		var up = new FakeLink();
		var down = new FakeLink { DropEvery = 0 };
		var prediction = new Prediction();
		var recent = new InputCommand[InputCommand.Redundancy];
		var buffer = new byte[256];
		Vector3 spawn = p.GlobalPosition;
		uint seq = 0, tick = 0;
		bool confirmed = false;
		float clientSum = 0f, serverSum = 0f;
		int samples = 0, aimClient = 0, aimServer = 0;
		int fixesBefore = 0;
		bool serverBall = false, clientBall = false;

		for (int step = 0; step < 9 * 60; step++)
		{
			if (step == 30) RegressionBench.Press("howl");
			if (step == 30 + 4 * 60) RegressionBench.Release("howl");
			if (step == 5 * 60) { clientBall = w.IceShotReady; serverBall = server.Weapon.IceShotReady; RegressionBench.Press("special"); }
			if (step == 5 * 60 + 20) { RegressionBench.Press("move_left"); fixesBefore = prediction.Corrections; }

			await b.Frames(1);
			tick++;
			seq++;
			recent[seq % InputCommand.Redundancy] = Command(p, seq, !confirmed, spawn);
			prediction.Record(seq, p.GlobalPosition.ToNumerics(), p.Velocity.ToNumerics());
			up.Send(tick, NetCommands.InputPacket(recent, seq, buffer));
			foreach (byte[] packet in up.Arrived(tick)) NetCommands.ReadInputPacket(packet, server.Commands);
			server.Step(tick, NetRates.TickSeconds);

			if (step > 5 * 60 + 60 && step < 8 * 60)
			{
				clientSum += new Vector2(p.Velocity.X, p.Velocity.Z).Length();
				serverSum += new Vector2(server.Body.Velocity.X, server.Body.Velocity.Z).Length();
				samples++;
				if (w.IceAiming) aimClient++;
				if (server.Weapon.IceAiming) aimServer++;
			}

			if (tick % NetRates.SnapshotEvery == 0 && server.Placed)
				down.Send(tick, Snapshot(server, server.Commands.LastProcessed));
			foreach (byte[] packet in down.Arrived(tick))
			{
				(uint acked, EntityState e) = ReadSnapshot(packet);
				confirmed = true;
				System.Numerics.Vector3 fix = prediction.Reconcile(acked, seq, e.Position);
				if (fix != System.Numerics.Vector3.Zero) p.GlobalPosition += fix.ToGodot();
			}
		}
		RegressionBench.ReleaseAll();
		Player.NetQuantize = false;

		float client = clientSum / Mathf.Max(samples, 1), serverSpeed = serverSum / Mathf.Max(samples, 1);
		RegressionBench.Note($"bola: jogo {clientBall}, servidor {serverBall}; mirando (passos): jogo {aimClient}, servidor {aimServer} de {samples}; velocidade: jogo {RegressionBench.F(client)} m/s, servidor {RegressionBench.F(serverSpeed)} m/s; correções andando {prediction.Corrections - fixesBefore}");
		b.Check(clientBall, "o jogo ganhou a bola no uivo");
		b.Check(serverBall, "o servidor também");
		b.AtLeast(samples - 2, aimServer, "o servidor sabe que o lobo está mirando (passos)");
		b.AtMost(1.05, client, "no jogo, mirando anda a 1 m/s");
		b.AtMost(1.05, serverSpeed, "no servidor também");
		b.AtMost(2, prediction.Corrections - fixesBefore, "sem correção puxando o lobo");
		world.QueueFree();
	}
}
