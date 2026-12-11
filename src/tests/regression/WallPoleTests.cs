using Godot;
using System.Threading.Tasks;

/// <summary>
/// Só parede de tamanho considerável segura o lobo (Jhon, 11/12: "andar
/// somente em linha reta em paredes com tamanho considerável... nunca grudar
/// em postes, fios, placas e muito finas e pequenas, pois o lobo fica
/// extremamente bugado com isso").
///
/// De 26/11 a 11/12 o lobo grudava em tudo: dava a volta no poste (a duas
/// voltas por segundo), corria a placa de rua e a mureta e saía reto na
/// ponta. Agora, passando rente a poste, coluna, tonel pequeno, placa, fio,
/// parede curta e mureta, ele não gruda nenhum quadro; na
/// parede de verdade gruda, corre reto e sai reto na ponta. Tudo no alto,
/// longe do cenário da bancada.
/// </summary>
public sealed class WallPoleTest : RegressionTest
{
	public override string Name => "ParedePosteEPlaca";
	public override string Description => "o lobo não gruda em poste, coluna, tonel pequeno, placa, fio, parede curta nem mureta; numa parede de 4 m e numa chapa grande de 5 cm (as fachadas dos mapas de kit) gruda, corre reto e sai reto na ponta";

	public override async Task Run(RegressionBench b)
	{
		b.RemoveBots();
		await b.BecomeWolf();
		Player p = b.Player;

		// Pequeno, fino ou baixo: nenhum quadro na parede.
		foreach (var (name, shape) in new (string, Shape3D)[]
		{
			("poste fino de 12 cm", new BoxShape3D { Size = new Vector3(0.12f, 8, 0.12f) }),
			("poste quadrado de 28 cm", new BoxShape3D { Size = new Vector3(0.28f, 8, 0.28f) }),
			("poste redondo de 12 cm", new CylinderShape3D { Radius = 0.06f, Height = 8 }),
			("coluna de 50 cm", new BoxShape3D { Size = new Vector3(0.5f, 8, 0.5f) }),
			("pilar de 1 m", new BoxShape3D { Size = new Vector3(1f, 8, 1f) }),
			("tonel de 80 cm", new CylinderShape3D { Radius = 0.4f, Height = 8 }),
			("placa de 1,2 m x 5 cm", new BoxShape3D { Size = new Vector3(1.2f, 1.0f, 0.05f) }),
			("fio de 4 cm", new BoxShape3D { Size = new Vector3(6f, 0.04f, 0.04f) }),
			("parede curta de 1,5 m x 20 cm", new BoxShape3D { Size = new Vector3(1.5f, 3f, 0.2f) }),
			("mureta de 3 m x 1,2 m de altura", new BoxShape3D { Size = new Vector3(3f, 1.2f, 0.25f) }),
		})
		{
			PoleRun run = await RunBeside(b, shape, 1.2);
			RegressionBench.Note($"{name}: {run.On} de {run.Frames} quadros na parede");
			b.Check(!run.Grabbed && run.On == 0, $"{name}: não gruda ({run.On} quadros na parede; antes grudava)");
		}

		// Parede de verdade: gruda, corre reto e sai reto na ponta.
		foreach (var (name, size) in new[]
		{
			("parede de 4 m", new Vector3(4f, 4f, 0.5f)),
			// A grossura não decide: a fachada de um prédio de kit é uma chapa.
			("chapa de 4 m x 5 cm", new Vector3(4f, 3f, 0.05f)),
		})
		{
			PoleRun run = await RunBeside(b, new BoxShape3D { Size = size }, 2.0);
			RegressionBench.Note($"{name}: correu {RegressionBench.F(run.Path)} m na face, desviou {RegressionBench.F(run.Swerve)} m de lado; terminou em x = {RegressionBench.F(run.End.X)}, z = {RegressionBench.F(run.End.Z)}; na saída ia a ({RegressionBench.F(run.LeaveVelocity.X)}, {RegressionBench.F(run.LeaveVelocity.Z)}) m/s");
			b.Check(run.Grabbed, $"{name}: grudou");
			b.AtLeast(size.X - 1.2f, run.Path, $"{name}: correu a face até a ponta (m)");
			b.AtMost(0.12, run.Swerve, $"{name}: em linha reta (desvio de lado na parede, m)");
			b.AtLeast(size.X * 0.5f + 1f, run.End.X, $"{name}: passou da ponta e seguiu em frente (x)");
			b.AtLeast(0.0, run.End.Z, $"{name}: do lado em que corria, sem dar a volta na ponta (z)");
			b.AtLeast(2.0, run.LeaveVelocity.X, $"{name}: saiu no mesmo passo, para a frente (m/s)");
			b.AtMost(0.3, Mathf.Abs(run.LeaveVelocity.Z), $"{name}: saiu reto, sem virar na quina (m/s de lado)");
		}
	}

	private record struct PoleRun(bool Grabbed, int On, int Frames, float Path, float Swerve, Vector3 End, Vector3 LeaveVelocity);

	private static async Task<StaticBody3D> Make(RegressionBench b, Shape3D shape, Vector3 at)
	{
		var body = new StaticBody3D { Name = "Objeto" };
		body.AddChild(new CollisionShape3D { Shape = shape });
		b.Scene.AddChild(body);
		body.GlobalPosition = at;
		await b.Frames(2);
		return body;
	}

	/// <summary>Toca o chão: a regra da mesma parede recomeça.</summary>
	private static async Task Land(RegressionBench b)
	{
		await b.Place(new Vector3(-8, 1.2f, 8), -90f, settle: 0.5);
	}

	/// <summary>No ar, ao lado do objeto (+Z), um pouco antes dele, indo para
	/// +X a 3,5 m/s segurando W, por <paramref name="seconds"/>.</summary>
	private static async Task<PoleRun> RunBeside(RegressionBench b, Shape3D shape, double seconds)
	{
		Player p = b.Player;
		var center = new Vector3(0, 40, 0);
		var body = await Make(b, shape, center);
		await Land(b);
		float halfZ = shape is BoxShape3D box ? box.Size.Z * 0.5f : ((CylinderShape3D)shape).Radius;
		float startX = shape is BoxShape3D box2 ? -box2.Size.X * 0.5f - 0.3f : -0.3f;
		await b.Place(center + new Vector3(startX, 0, halfZ + 0.36f), -90f, settle: 0.02);
		p.Velocity = new Vector3(3.5f, 0, 0);
		RegressionBench.Press("move_forward");
		bool grabbed = await b.Until(() => p.IsWallRunning, 0.6);
		int on = 0, frames = 0;
		float path = 0, zMin = float.MaxValue, zMax = float.MinValue;
		Vector3 prev = p.GlobalPosition, leave = Vector3.Zero;
		bool was = p.IsWallRunning;
		double end = b.Time + seconds;
		while (b.Time < end && p.GlobalPosition.Y > 30)
		{
			await b.PhysicsFrame();
			frames++;
			if (p.IsWallRunning)
			{
				on++;
				grabbed = true;
				path += (p.GlobalPosition - prev).Length();
				zMin = Mathf.Min(zMin, p.GlobalPosition.Z);
				zMax = Mathf.Max(zMax, p.GlobalPosition.Z);
			}
			else if (was) leave = p.Velocity;
			was = p.IsWallRunning;
			prev = p.GlobalPosition;
		}
		RegressionBench.ReleaseAll();
		var run = new PoleRun(grabbed, on, frames, path, on > 0 ? zMax - zMin : 0f, p.GlobalPosition - center, leave);
		body.QueueFree();
		await b.Frames(3);
		return run;
	}
}

/// <summary>
/// Os postes da Cidade (os da rede elétrica, de 20 cm, e os troncos das
/// árvores da praça, de 28 cm): o lobo passa rente e não gruda (Jhon, 11/12:
/// "nunca grudar em postes"). De 26/11 a 11/12 ele grudava e dava a volta
/// neles.
/// </summary>
public sealed class WallPolesOnCityTest : RegressionTest
{
	public override string Name => "PostesNaCidade";
	public override string Description => "na Cidade, o lobo passa rente aos postes (20 e 28 cm) e não gruda neles";
	public override string Scene => RegressionBench.Match;

	public override void Prepare()
	{
		RoomConfig.Settings = new RoomSettings { Map = "cidade", TeamSize = 1 };
		RoomConfig.Members.Clear();
		RoomConfig.Members.Add(new RoomMember { Name = "Teste", Team = Teams.Blue });
		RoomConfig.Members.Add(new RoomMember { Name = "Bot", Team = Teams.Orange, IsBot = true });
		RoomConfig.Active = true;
	}

	public override async Task Run(RegressionBench b)
	{
		await b.Until(() => Match.Current?.Phase == MatchPhase.Live, 40);
		foreach (CharacterBody3D bot in b.Bots()) { RegressionBench.Freeze(bot); bot.GlobalPosition += Vector3.Down * 300f; }
		await b.BecomeWolf();
		Player p = b.Player;
		var space = p.GetWorld3D().DirectSpaceState;

		// Os postes (centro no chão), e de que lado da rua há lugar para passar rente.
		foreach (var (name, pole, side) in new[]
		{
			("poste da rede de 20 cm (pb21)", new Vector3(-19.1348f, 0, 10.3478f), -1f),
			("poste da rede de 20 cm (pb30)", new Vector3(12.7629f, 0, 10.3478f), -1f),
			("tronco de 28 cm (pb42)", new Vector3(26.9909f, 0, -9.4443f), 1f),
		})
		{
			var flat = new Vector3(pole.X - 0.45f, 0, pole.Z + side * 0.5f);
			var down = PhysicsRayQueryParameters3D.Create(flat + Vector3.Up * 4f, flat + Vector3.Down * 4f);
			down.Exclude = new Godot.Collections.Array<Rid> { p.GetRid() };
			var hit = space.IntersectRay(down);
			float floor = hit.Count > 0 ? ((Vector3)hit["position"]).Y : 0f;

			await b.Place(new Vector3(flat.X, floor + 1.0f, flat.Z), -90f, settle: 0.6);
			p.GlobalPosition = new Vector3(flat.X, floor + 1.45f, flat.Z);
			p.Velocity = new Vector3(3.5f, 0, 0);
			RegressionBench.Press("move_forward");
			int on = 0;
			double end = b.Time + 1.0;
			while (b.Time < end)
			{
				await b.PhysicsFrame();
				if (p.IsWallRunning) on++;
			}
			RegressionBench.ReleaseAll();
			RegressionBench.Note($"{name}: {on} quadros na parede em 1 s");
			b.Check(on == 0, $"{name}: não gruda ({on} quadros na parede; antes dava a volta nele)");
		}
	}
}
