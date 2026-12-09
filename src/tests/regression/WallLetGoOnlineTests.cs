using Godot;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// O lobo correndo na parede, na partida autoritativa de verdade (o jogo com
/// o NetMatch, o servidor com o HostedMatch), quando o corpo do servidor solta
/// a parede e não pode voltar — numa quina (a regra do giro máximo, 08/12),
/// o servidor solta e fica fora ("let go at a corner"). O log da produção
/// (09/12) tem isso: "wall server: 9 off the wall ... client on the wall:
/// True" e "says it is on the wall, this body can't go back (let go at a
/// corner)". O jogo seguia na parede por conta própria: na tela do dono o
/// lobo corria na parede, e quem via de fora o via onde o servidor estava
/// (Jhon: "os jogadores aparecem em lugares que não condizem com a tela
/// dele"). O jogo solta também, e os dois ficam no mesmo lugar.
/// </summary>
public sealed class WallLetGoOnlineTest : OnlineGameTest
{
	public override string Name => "ParedeServidorNaoVolta";
	public override string Description => "online (autoritativo): o servidor solta a parede e não pode voltar (quina); o jogo solta também, e o lobo fica no mesmo lugar nos dois";
	protected override bool Authoritative => true;

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		Player p = b.Player;
		await b.Until(() => !b.Health.IsProtected, 6.0);
		await b.BecomeWolf();
		ServerBody server = Server.Match.BodyOf(TestMatchServer.MeAccount);
		await b.Until(() => server.Form.IsWolf, 2.0);

		// O pátio de teste, igual nos dois mundos.
		const float Length = 18f, Height = 4f, Thickness = 0.4f;
		Vector3 floorCenter = p.GlobalPosition + Vector3.Up * 200f;
		foreach (Node world in new Node[] { b.GetTree().CurrentScene, Server.World })
		{
			var floor = new StaticBody3D { Name = "PisoDeTeste" };
			floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(30f, 1f, 30f) } });
			world.AddChild(floor);
			floor.GlobalPosition = floorCenter;
			var wall = new StaticBody3D { Name = "ParedeDeTeste" };
			wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Length, Height, Thickness) } });
			world.AddChild(wall);
			wall.GlobalPosition = floorCenter + new Vector3(0, 0.5f + Height / 2f, 0);
		}
		Vector3 start = floorCenter + new Vector3(-Length / 2f + 1f, 0.5f + 0.9f, Thickness / 2f + 0.42f);
		server.Body.GlobalPosition = start;
		server.Body.Velocity = Vector3.Zero;
		await b.Place(start, -90f, settle: 0.8);

		RegressionBench.Press("move_forward");
		await b.Seconds(0.05);
		RegressionBench.Press("jump");
		await b.Seconds(0.05);
		RegressionBench.Release("jump");
		bool both = await b.Until(() => p.IsWallRunning && server.Body.IsWallRunning, 1.5);
		b.Check(both, "os dois correndo na parede");
		if (!both) { RegressionBench.ReleaseAll(); return; }
		await b.Seconds(0.3);

		// O servidor solta numa "quina" e não pode voltar.
		typeof(Player).GetField("_cornerStop", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(server.Body, true);
		typeof(Player).GetMethod("ReleaseWall", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(server.Body, null);

		int apart = 0;
		double end = b.Time + 1.2;
		while (b.Time < end)
		{
			await b.PhysicsFrame();
			if (p.IsWallRunning && !server.Body.IsWallRunning) apart++;
		}
		RegressionBench.ReleaseAll();
		await b.Seconds(0.3);
		float gap = p.GlobalPosition.DistanceTo(server.Body.GlobalPosition);
		RegressionBench.Note($"o servidor fora da parede e o jogo nela em {apart} passos; no fim, jogo e servidor a {RegressionBench.F(gap)} m (jogo na parede: {p.IsWallRunning}, servidor: {server.Body.IsWallRunning})");
		b.AtMost(30, apart, "o jogo solta a parede logo depois do servidor (passos)");
		b.Check(!p.IsWallRunning, "o jogo não segue correndo na parede sozinho");
		b.AtMost(0.3, gap, "no fim, o lobo no mesmo lugar no jogo e no servidor (m)");
	}
}
