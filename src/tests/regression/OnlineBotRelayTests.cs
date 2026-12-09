using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// O bot que a máquina de outro jogador move, visto daqui na partida
/// autoritativa (Jhon, 09/12, jogando na produção com bots na sala: "os
/// jogadores aparecem em lugares aleatórios que não condizem com a tela
/// dele, passando por dentro de containers... ficam piscando, aparecendo pra
/// lá e pra cá"). O bot não tem corpo no servidor: o dono conta onde ele está
/// (BotState) e o servidor repassa a quem pode vê-lo ou ouvi-lo (SightRules).
///
/// 1. O bot vai e volta (como o bot que desvia de tiro): o boneco daqui não
///    passa do caminho de verdade nas viradas.
/// 2. O servidor para de contar o bot (ele sumiu de vista) e volta a contar
///    com ele 3 m adiante: o boneco some enquanto não há notícia e reaparece
///    no lugar novo — não fica parado onde estava, nem desliza até lá.
/// </summary>
public sealed class OnlineBotRelayTest : OnlineGameTest
{
	public override string Name => "BotDoOutroOnline";
	public override string Description => "online (autoritativo): o bot que outra máquina move anda daqui no caminho dele, sem passar das viradas; sumiu de vista, some e reaparece no lugar certo";
	protected override bool Authoritative => true;

	private const long BotId = -1;

	protected override OnlineMatch.Seat[] ExtraSeats =>
		new[] { new OnlineMatch.Seat(BotId, "Robô", Teams.Orange, 0, TestMatchServer.OtherAccount) };

	private double _ownerClock = 1000;

	private void SendBot(Vector3 at, Vector3 velocity)
	{
		var state = new NetState
		{
			Position = at, Velocity = velocity, Yaw = velocity.LengthSquared() > 0.01f ? Mathf.Atan2(-velocity.X, -velocity.Z) : 0f,
			Grounded = true, Form = (byte)Form.Human, Slot = (byte)Slot.Primary, Hp = 200, MaxHp = 200,
			Primary = "m4a4", Secondary = "deagle", HasGear = true, HasTime = true, Time = _ownerClock
		};
		BinaryWriter w = NetWire.Begin(NetWire.BotState, out MemoryStream stream);
		w.Write(BotId);
		state.Write(w);
		Server.FromOther(stream.ToArray());
	}

	private static float Off(Vector3 p, Vector3 a, Vector3 b)
	{
		Vector2 q = new(p.X, p.Z), s = new(a.X, a.Z), e = new(b.X, b.Z);
		Vector2 d = e - s;
		float t = Mathf.Clamp((q - s).Dot(d) / d.LengthSquared(), 0f, 1f);
		return q.DistanceTo(s + d * t);
	}

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		Player p = b.Player;
		await b.Until(() => !b.Health.IsProtected, 6.0);
		bool found = await b.Until(() => b.GetTree().CurrentScene.FindChildren("Bot*", "", true, false).OfType<Bot>().Any(x => x.Remote), 5.0);
		Bot puppet = b.GetTree().CurrentScene.FindChildren("Bot*", "", true, false).OfType<Bot>().FirstOrDefault(x => x.Remote);
		b.Check(found && puppet != null, "o boneco do bot do outro existe neste jogo");
		if (puppet == null) return;
		puppet.CollisionLayer = 0;

		// Perto (dentro do raio em que sempre se sabe dele) e no plano do jogador.
		Vector3 right = p.GlobalBasis.X with { Y = 0 };
		Vector3 ahead = -p.GlobalBasis.Z with { Y = 0 };
		Vector3 center = p.GlobalPosition + right.Normalized() * 2.5f;
		Vector3 a = center - ahead.Normalized() * 1.4f, z = center + ahead.Normalized() * 1.4f;
		const float speed = 4f;

		Server.Latency = 0.05;
		Server.Jitter = 0.04;
		Server.Loss = 0.05;

		// 1. Vai e volta.
		float along = 0f, dir = 1f, worst = 0f, sum = 0f;
		int samples = 0, frame = 0;
		var path = new List<Vector3>();
		double end = b.Time + 6.0;
		while (b.Time < end)
		{
			await b.PhysicsFrame();
			double dt = 1.0 / Engine.PhysicsTicksPerSecond;
			_ownerClock += dt;
			along += dir * speed * (float)dt;
			if (along > 2.8f) { along = 2.8f; dir = -1f; }
			if (along < 0f) { along = 0f; dir = 1f; }
			Vector3 at = a + (z - a) * (along / 2.8f);
			if (++frame % 2 == 0) SendBot(at, (z - a).Normalized() * speed * dir);
			if (b.Time > end - 4.5 && puppet.IsVisibleInTree())
			{
				float off = Off(puppet.GlobalPosition, a, z);
				worst = Mathf.Max(worst, off);
				sum += off;
				samples++;
				path.Add(puppet.GlobalPosition);
			}
		}
		var (jolts, back, _) = OnlineFluidityTest.Roughness(path, 1.0 / Engine.PhysicsTicksPerSecond);
		RegressionBench.Note($"vai e volta: fora do caminho, em média {RegressionBench.F(sum / Mathf.Max(samples, 1))} m, no pior {RegressionBench.F(worst)} m ({samples} quadros, {jolts} trancos)");
		b.AtLeast(100, samples, "o boneco apareceu (quadros)");
		b.AtMost(0.25, worst, "nas viradas o boneco não passa do caminho de verdade (m)");

		// 2. Some de vista e volta 3 m adiante.
		Vector3 before = puppet.GlobalPosition;
		bool hidden = false;
		double quiet = b.Time + 1.5;
		while (b.Time < quiet)
		{
			await b.PhysicsFrame();
			_ownerClock += 1.0 / Engine.PhysicsTicksPerSecond;
			if (!puppet.IsVisibleInTree()) hidden = true;
		}
		Vector3 next = z + ahead.Normalized() * 3f;
		float wrong = 0f;
		bool back2 = false;
		double again = b.Time + 1.0;
		while (b.Time < again)
		{
			await b.PhysicsFrame();
			_ownerClock += 1.0 / Engine.PhysicsTicksPerSecond;
			if (++frame % 2 == 0) SendBot(next, Vector3.Zero);
			if (puppet.IsVisibleInTree())
			{
				back2 = true;
				float d = new Vector2(puppet.GlobalPosition.X - next.X, puppet.GlobalPosition.Z - next.Z).Length();
				wrong = Mathf.Max(wrong, d);
			}
		}
		RegressionBench.Note($"sumiu de vista: {(hidden ? "o boneco sumiu" : "o boneco FICOU parado no último lugar")}; de volta, o mais longe do lugar novo: {RegressionBench.F(wrong)} m (antes estava a {RegressionBench.F(before.DistanceTo(next))} m)");
		b.Check(hidden, "sem notícia do bot, o boneco some");
		b.Check(back2, "a notícia volta e o boneco reaparece");
		b.AtMost(0.3, wrong, "reaparece no lugar novo, sem deslizar desde o antigo (m)");
	}
}
