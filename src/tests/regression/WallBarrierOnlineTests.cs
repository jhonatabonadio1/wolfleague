using Godot;
using System.Threading.Tasks;

/// <summary>
/// A regra única da parede, na Cidade de verdade (Jhon, 10/12: "mãos tremendo
/// ao encostar em barreira, mapa cidade, lobo"). No registro da partida, o lobo
/// do Jhon nas casas do lado leste (a fachada em x ≈ 33, a barreira do limite
/// logo atrás), na cerca do pátio (x 27–31, z ≈ 1) e o do Paulinho no miolo
/// oeste (o vão de 1,4 m entre dois prédios, x ≈ −24, z ≈ −19): o servidor subia a parede enquanto o jogo caía
/// ("wall server: 4 on the wall … client on the wall: False") e a correção
/// puxava o lobo de um para o outro 25 a 30 vezes por segundo.
///
/// Aqui o lobo corre e salta contra esses lugares, segurando W, na partida
/// autoritativa com o servidor de verdade. O jogo e o servidor têm de estar na
/// mesma parede (ou fora dela) no mesmo passo, e as correções têm de ser raras.
/// </summary>
public sealed class WallBarrierOnlineTest : OnlineGameTest
{
	public override string Name => "ParedeComBarreiraOnline";
	public override string Description => "online (autoritativo), Cidade: o lobo salta contra as casas com a barreira atrás, a cerca e o miolo — jogo e servidor na mesma parede, sem a correção puxando de um para o outro";
	protected override bool Authoritative => true;
	protected override string MapId => "cidade";

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		Player p = b.Player;
		await b.Until(() => !b.Health.IsProtected, 6.0);
		await b.BecomeWolf();
		ServerBody server = Server.Match.BodyOf(TestMatchServer.MeAccount);
		await b.Until(() => server.Form.IsWolf, 2.0);

		// De onde sai, para onde olha (graus), quanto corre antes de saltar (s).
		var runs = new (string Where, Vector3 From, float Yaw, double RunUp)[]
		{
			("casas do leste, z −7,8", new Vector3(28.5f, 0, -7.8f), -90f, 0.45),
			("casas do leste, z −4,5", new Vector3(28.5f, 0, -4.5f), -90f, 0.45),
			("casas do leste, z −9 em diagonal", new Vector3(29f, 0, -5f), -125f, 0.45),
			("cerca do pátio", new Vector3(29.2f, 0, 4.5f), 0f, 0.3),
			("vão de 1,4 m entre os miolos do oeste (o do Paulinho)", new Vector3(-23.95f, 0, -16.2f), 0f, 0.35),
			("vão do oeste, entrando de lado", new Vector3(-23.95f, 0, -16.2f), 20f, 0.35),
		};

		int totalMismatch = 0, worstMismatch = 0, totalFixes = 0, steps = 0, wallSteps = 0;
		float worstFixRate = 0f;
		foreach (var run in runs)
		{
			var down = p.GetWorld3D().DirectSpaceState.IntersectRay(
				PhysicsRayQueryParameters3D.Create(run.From + Vector3.Up * 1.5f, run.From + Vector3.Down * 3f));
			if (down.Count == 0)
			{
				RegressionBench.Note($"{run.Where}: sem chão em {run.From}");
				continue;
			}
			Vector3 start = (Vector3)down["position"] + Vector3.Up * 0.95f;
			server.Body.GlobalPosition = start;
			server.Body.Velocity = Vector3.Zero;
			await b.Place(start, run.Yaw, settle: 0.6);

			int fixesBefore = NetMatch.Current.Corrections, mismatch = 0, onWall = 0, count = 0, worstRun = 0, apart = 0;
			RegressionBench.Press("move_forward");
			double jumpAt = b.Time + run.RunUp, end = b.Time + run.RunUp + 2.2;
			bool jumped = false;
			while (b.Time < end)
			{
				await b.PhysicsFrame();
				if (!jumped && b.Time >= jumpAt)
				{
					jumped = true;
					RegressionBench.Press("jump");
				}
				else if (jumped && b.Time >= jumpAt + 0.08) RegressionBench.Release("jump");
				count++;
				if (OS.GetEnvironment("SONDA_PAREDE") == "1" && count % 10 == 0)
					RegressionBench.Note($"   {run.Where} t{count}: jogo {p.GlobalPosition} v {p.Velocity} chão {p.IsOnFloor()}; servidor {server.Body.GlobalPosition} v {server.Body.Velocity} chão {server.Body.IsOnFloor()}");
				if (p.IsWallRunning) onWall++;
				if (p.IsWallRunning != server.Body.IsWallRunning) { apart++; worstRun = Mathf.Max(worstRun, apart); mismatch++; }
				else apart = 0;
			}
			RegressionBench.ReleaseAll();
			await b.Seconds(0.4);
			int fixes = NetMatch.Current.Corrections - fixesBefore;
			float rate = fixes / (float)(count / 60.0);
			RegressionBench.Note($"{run.Where}: {onWall} passos na parede, jogo e servidor discordando em {mismatch} (no máximo {worstRun} seguidos), {fixes} correções ({rate:0.0}/s)");
			totalMismatch += mismatch;
			worstMismatch = Mathf.Max(worstMismatch, worstRun);
			totalFixes += fixes;
			steps += count;
			wallSteps += onWall;
			worstFixRate = Mathf.Max(worstFixRate, rate);
		}
		RegressionBench.Note($"no total: {wallSteps} passos na parede em {steps}; discordando {totalMismatch}; {totalFixes} correções");
		b.AtLeast(30, wallSteps, "o lobo correu na parede em algum desses lugares (passos)");
		b.AtMost(3, worstMismatch, "jogo e servidor nunca discordam da parede por mais de 3 passos seguidos");
		b.AtMost(6f, worstFixRate, "correções por segundo, no pior lugar (eram 25 a 30 na partida)");
	}
}
