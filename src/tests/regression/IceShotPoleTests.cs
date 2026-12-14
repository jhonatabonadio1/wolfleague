using Godot;
using System.Threading.Tasks;

/// <summary>
/// A bola de gelo vai aonde a mira aponta, mesmo com um poste rente às mãos
/// (Jhon, 08/12: "mirei num inimigo perto de mim e tinha um poste bem ao lado
/// na minha frente, a bola de gelo pegou no poste ao invés de ir até o
/// inimigo"). A câmera fica por cima do ombro direito e a bola sai das mãos:
/// o poste estava no caminho das mãos e não no da câmera. Barrada assim, ela
/// sai do ponto mais perto das mãos que enxerga o alvo (Weapon.IceAimPoint).
/// </summary>
public sealed class IceShotPoleTest : RegressionTest
{
	public override string Name => "BolaDeGeloPassaOPoste";
	public override string Description => "com um poste rente às mãos e fora da linha da câmera, a bola de gelo vai até o alvo mirado, e não para no poste";

	public override async Task Run(RegressionBench b)
	{
		b.RemoveBots();
		await b.BecomeWolf();
		Player p = b.Player;
		Weapon weapon = b.Weapon;
		weapon.PowerOverride = IceRules.PowerId;
		weapon.GrantIceShot();

		// No alto, longe do cenário: um chão, o alvo (um muro a 9 m) e, rente às
		// mãos, um poste fino.
		Node scene = b.GetTree().CurrentScene;
		StaticBody3D Box(string name, Vector3 at, Vector3 size)
		{
			var body = new StaticBody3D { Name = name, Position = at };
			body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
			scene.AddChild(body);
			return body;
		}
		var floor = Box("ChaoDoTiro", new Vector3(0, 39.5f, 0), new Vector3(40, 1, 40));
		var target = Box("Alvo", new Vector3(0, 41, -9f), new Vector3(6, 4, 0.5f));
		await b.Place(new Vector3(0, 40.9f, 0), 0f, settle: 0.5);
		RegressionBench.Press("special");
		b.Check(await b.Until(() => weapon.IceAiming && weapon.IceAimBlend >= 1f, 1.0), "abriu a mira");
		await b.Seconds(0.3);

		// O poste: entre as mãos e o alvo, fora do raio da câmera.
		Vector3 hands = weapon.IceHands ?? p.GlobalPosition + Vector3.Up * 0.45f - p.GlobalBasis.Z * 0.95f;
		Camera3D camera = p.AimCamera;
		Vector3 look = -camera.GlobalBasis.Z;
		Vector3 pole = hands + (new Vector3(0, 0, -9f) + p.GlobalPosition - hands).Normalized() * 0.8f;
		var post = Box("Poste", new Vector3(pole.X, 41, pole.Z), new Vector3(0.12f, 4, 0.12f));
		await b.Frames(2);
		var ray = PhysicsRayQueryParameters3D.Create(camera.GlobalPosition, camera.GlobalPosition + look * 30f);
		ray.Exclude = new Godot.Collections.Array<Rid> { p.GetRid() };
		var seen = p.GetWorld3D().DirectSpaceState.IntersectRay(ray);
		b.Check(seen.Count > 0 && seen["collider"].Obj == target, "a câmera vê o alvo, não o poste");

		Vector3 landed = Vector3.Zero;
		bool fired = false;
		weapon.IceShotFired += (from, to, _) => { landed = to; fired = true; };
		RegressionBench.Release("special");
		b.Check(await b.Until(() => fired, 1.0), "a bola saiu");
		RegressionBench.Note($"mãos em ({RegressionBench.F(hands.X)}, {RegressionBench.F(hands.Z)}), poste em ({RegressionBench.F(pole.X)}, {RegressionBench.F(pole.Z)}); a bola vai até z = {RegressionBench.F(landed.Z)}");
		b.AtMost(-8.5, landed.Z, "a bola chega ao alvo (z do fim; o poste está a menos de 1 m das mãos)");

		RegressionBench.ReleaseAll();
		post.QueueFree();
		target.QueueFree();
		floor.QueueFree();
	}
}
