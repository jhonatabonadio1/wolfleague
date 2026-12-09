using Godot;

/// <summary>
/// A barreira da área de gelo (Jhon, 08/12: "esses espetos podem ser maiores:
/// bloquear entrada e saída, tipo barreiras, ao redor do círculo"): enquanto a
/// área está congelada, um anel de paredes na borda dela — ninguém entra,
/// ninguém sai, e tiro não passa. O que se vê são as lanças do
/// <see cref="IceFx"/>; isto é só a colisão.
///
/// Ergue-se em todo jogo que roda aquele mundo — o de quem lançou, o dos
/// outros (pelo boneco dele) e o servidor (pelo corpo dele) —, a partir do
/// mesmo aviso e com os mesmos tempos (<see cref="Weapon"/>, Weapon.Ice.cs):
/// o servidor empurra os corpos pela mesma parede que cada jogador prevê.
/// Desligar: <see cref="IceRules.AreaWall"/>.
/// </summary>
public partial class IceWall : Node3D
{
	public const string Group = "barreira_de_gelo";

	private double _delay, _left;
	private bool _up;

	/// <summary>Uma barreira em volta de <paramref name="center"/>, que sobe
	/// em <paramref name="delay"/> s e fica <paramref name="seconds"/> s. Uma
	/// só por lugar: pedir de novo a mesma devolve a que já existe.</summary>
	public static IceWall Raise(Node world, Vector3 center, float delay, float seconds)
	{
		if (!IceRules.AreaWall || world == null || !IsInstanceValid(world) || !world.IsInsideTree()) return null;
		foreach (Node node in world.GetTree().GetNodesInGroup(Group))
			if (node is IceWall other && other.GetParent() == world && other.GlobalPosition.DistanceTo(center) < 1f) return other;

		var wall = new IceWall { Name = "BarreiraDeGelo", _delay = delay, _left = seconds };
		world.AddChild(wall);
		wall.GlobalPosition = center;
		wall.AddToGroup(Group);
		return wall;
	}

	/// <summary>Só o desenho, sem colisão (FxWarmup: a barreira desenhada atrás
	/// da tela de carregamento para o jogo preparar o material dela).</summary>
	public bool Ghost { get; set; }

	/// <summary>O aviso foi cortado antes de congelar: a barreira não sobe.</summary>
	public void Cancel()
	{
		if (!_up) QueueFree();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!_up)
		{
			_delay -= delta;
			if (_delay <= 0) Build();
			return;
		}

		_left -= delta;
		if (_left <= 0) QueueFree();
	}

	/// <summary>O corpo da barreira (para quem precisa saber que uma parede é
	/// esta: a corrida na parede do lobo, que nela dá a volta — Player.WallRun).</summary>
	public StaticBody3D Body { get; private set; }

	/// <summary>Esta colisão é a de uma barreira de gelo? Devolve o centro dela.</summary>
	public static bool Is(GodotObject collider, out Vector3 center)
	{
		center = default;
		if (collider is not StaticBody3D body || body.GetParent() is not IceWall wall) return false;
		center = wall.GlobalPosition;
		return true;
	}

	private void Build()
	{
		_up = true;
		// Camada 1: o cenário. Os corpos batem nela e os tiros param nela.
		// (O nome não pode começar com "Barreira": seria o muro invisível que
		// fecha o mapa, em que o lobo não gruda — Player.IsInvisibleLimit.)
		Body = new StaticBody3D { Name = "ParedeDeGelo", CollisionLayer = Ghost ? 0u : 1u, CollisionMask = 0 };
		AddChild(Body);

		// Um anel liso: a face de dentro, a de fora e a tampa, numa malha só.
		// Até 08/12 eram 18 caixas viradas de 20° em 20°, uma por cima da ponta
		// da outra: por fora sobrava um dente a cada 2 m e por dentro um canto,
		// e a corrida na parede via neles obstáculo, quina e ponta de parede —
		// o lobo não corria nela e era jogado ("as barreiras da ult não se
		// comportam como paredes... ela buga quando chega perto,
		// arremessando-o"; Jhon, 08/12).
		float inner = IceRules.AreaRadius - IceRules.AreaWallThickness * 0.5f, outer = IceRules.AreaRadius + IceRules.AreaWallThickness * 0.5f;
		float low = -1f, high = IceRules.AreaWallHeight;
		var faces = new System.Collections.Generic.List<Vector3>();
		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			faces.Add(a); faces.Add(b); faces.Add(c);
			faces.Add(a); faces.Add(c); faces.Add(d);
		}
		for (int k = 0; k < Sides; k++)
		{
			float a0 = Mathf.Tau * k / Sides, a1 = Mathf.Tau * (k + 1) / Sides;
			Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
			Vector3 up0 = Vector3.Up * high, down = Vector3.Up * low;
			Quad(d0 * outer + down, d1 * outer + down, d1 * outer + up0, d0 * outer + up0);
			Quad(d1 * inner + down, d0 * inner + down, d0 * inner + up0, d1 * inner + up0);
			Quad(d0 * inner + up0, d0 * outer + up0, d1 * outer + up0, d1 * inner + up0);
		}
		var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
		shape.SetFaces(faces.ToArray());
		Body.AddChild(new CollisionShape3D { Shape = shape });
	}

	/// <summary>Quantos lados tem o anel (7,5° cada, 0,8 m: liso para quem corre nele).</summary>
	private const int Sides = 48;
}
