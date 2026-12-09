using Godot;
using System.Threading.Tasks;

/// <summary>
/// A barreira da ultimate de gelo (<see cref="IceWall"/>) é parede para o
/// lobo: ele gruda e corre nela dando a volta, por dentro e por fora, sem
/// soltar e sem solavanco (Jhon, 08/12: "as barreiras da ult do lobo não se
/// comportam como paredes, o lobo não consegue escalar sobre ela como numa
/// parede normal, ela buga quando chega perto, arremessando-o").
///
/// Até 08/12 a colisão eram 18 caixas viradas de 20° em 20°, uma por cima da
/// ponta da outra: o lobo grudava, dava passos de lado a cada dente
/// ("shallow jut ahead"), a velocidade saltava de 5 para 8,6 m/s de um
/// quadro para o outro e, em 1,3 s, ele perdia a parede ("lost the wall",
/// "path blocked ahead"). Agora é um anel liso, e a corrida o trata como
/// parede redonda (o tonel): corre a 5 m/s, no mesmo raio, enquanto durar.
/// </summary>
public sealed class IceWallRunTest : RegressionTest
{
	public override string Name => "BarreiraDeGeloÉParede";
	public override string Description => "o lobo gruda na barreira da ultimate de gelo e corre nela dando a volta, por dentro e por fora, sem soltar nem ser jogado";

	public override async Task Run(RegressionBench b)
	{
		b.RemoveBots();
		await b.BecomeWolf();
		Player p = b.Player;

		// Um chão no alto, longe do cenário, e a barreira em cima dele.
		var floor = new StaticBody3D { Name = "ChaoDaBarreira", Position = new Vector3(0, 39.5f, 0) };
		floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(60, 1, 60) } });
		b.GetTree().CurrentScene.AddChild(floor);
		IceWall wall = IceWall.Raise(b.GetTree().CurrentScene, new Vector3(0, 40, 0), 0f, 600f);
		await b.Frames(3);
		b.Check(wall != null && wall.Body != null, "a barreira subiu");

		float inside = IceRules.AreaRadius - IceRules.AreaWallThickness * 0.5f, outside = IceRules.AreaRadius + IceRules.AreaWallThickness * 0.5f;
		foreach (var (name, start, yaw, near, far) in new (string, Vector3, float, float, float)[]
		{
			("por dentro, de frente", new Vector3(2, 40.1f, 0), -90f, inside - 0.7f, inside),
			("por dentro, em diagonal", new Vector3(2, 40.1f, -2), -60f, inside - 0.7f, inside),
			("por fora, de frente", new Vector3(10, 40.1f, 0), 90f, outside, outside + 0.7f),
		})
		{
			await b.Place(start, yaw, settle: 0.4);
			RegressionBench.Press("move_forward");
			await b.Seconds(0.35);
			RegressionBench.Press("jump");
			await b.Seconds(0.1);
			RegressionBench.Release("jump");
			bool grabbed = await b.Until(() => p.IsWallRunning, 0.8);
			b.Check(grabbed, $"{name}: grudou na barreira");

			int off = 0, frames = 0;
			float fastest = 0f, closest = float.MaxValue, farthest = 0f, y0 = p.GlobalPosition.Y, drop = 0f, swept = 0f;
			Vector3 last = p.GlobalPosition;
			float angle = Mathf.Atan2(last.Z, last.X);
			double end = b.Time + 2.0;
			while (b.Time < end)
			{
				await b.PhysicsFrame();
				frames++;
				Vector3 at = p.GlobalPosition;
				if (!p.IsWallRunning) off++;
				fastest = Mathf.Max(fastest, (at - last).Length() * 60f);
				float r = new Vector2(at.X, at.Z).Length();
				closest = Mathf.Min(closest, r);
				farthest = Mathf.Max(farthest, r);
				drop = Mathf.Max(drop, y0 - at.Y);
				float now = Mathf.Atan2(at.Z, at.X);
				swept += Mathf.Abs(Mathf.Wrap(now - angle, -Mathf.Pi, Mathf.Pi));
				angle = now;
				last = at;
			}
			RegressionBench.ReleaseAll();
			RegressionBench.Note($"{name}: {frames - off} de {frames} quadros na parede, volta de {RegressionBench.F(Mathf.RadToDeg(swept))}°, raio de {RegressionBench.F(closest)} a {RegressionBench.F(farthest)} m, passo mais rápido {RegressionBench.F(fastest)} m/s");
			b.Check(off == 0, $"{name}: correu 2 s sem soltar ({off} quadros fora; antes, soltava em 1,3 s)");
			b.AtLeast(60, Mathf.RadToDeg(swept), $"{name}: deu a volta pelo anel (graus em 2 s)");
			b.AtLeast(near, closest, $"{name}: sem entrar na parede nem ser jogado para longe dela (raio mínimo, m)");
			b.AtMost(far, farthest, $"{name}: rente à barreira o tempo todo (raio máximo, m)");
			b.AtMost(7.0, fastest, $"{name}: sem solavanco (m/s; antes, saltava a 8,6)");
			b.AtMost(0.3, drop, $"{name}: sem cair (m)");
		}

		wall.QueueFree();
		floor.QueueFree();
	}
}
