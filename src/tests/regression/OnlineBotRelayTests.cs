using Godot;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// O bot da sala visto daqui na partida autoritativa (Jhon, 09/12, jogando na
/// produção com bots na sala: "os jogadores aparecem em lugares aleatórios
/// que não condizem com a tela dele, passando por dentro de containers...
/// ficam piscando, aparecendo pra lá e pra cá").
///
/// Desde 11/12 o bot roda no servidor de partida (decisão 0022), que manda o
/// estado dele a quem pode vê-lo ou ouvi-lo (SightRules), com a hora do
/// servidor. Até então rodava na máquina do dono da sala, e o teste fazia o
/// papel do dono; agora o teste leva o bot do servidor pela mão (parado de
/// cérebro) e mede o boneco deste jogo.
///
/// 1. O bot vai e volta (como o bot que desvia de tiro): o boneco daqui não
///    passa do caminho de verdade nas viradas.
/// 2. O bot some de vista (o servidor para de contar) e volta 3 m adiante: o
///    boneco some enquanto não há notícia e reaparece no lugar novo — não
///    fica parado onde estava, nem desliza até lá.
/// </summary>
public sealed class OnlineBotRelayTest : OnlineGameTest
{
	public override string Name => "BotDoServidorOnline";
	public override string Description => "online (autoritativo): o bot que o servidor roda anda daqui no caminho dele, sem passar das viradas; sumiu de vista, some e reaparece no lugar certo";
	protected override bool Authoritative => true;

	private const long BotId = -1;

	// Como o saguão manda: o bot é "do mestre da sala". O servidor é quem o roda.
	protected override OnlineMatch.Seat[] ExtraSeats =>
		new[] { new OnlineMatch.Seat(BotId, "Robô", Teams.Orange, 0, TestMatchServer.OtherAccount) };

	private Bot _bot;

	/// <summary>Leva o bot do servidor para um lugar, com a velocidade que ele teria.</summary>
	private void MoveBot(Vector3 at, Vector3 velocity)
	{
		_bot.GlobalPosition = at;
		_bot.Velocity = velocity;
		if (velocity.LengthSquared() > 0.01f) _bot.Rotation = new Vector3(0, Mathf.Atan2(-velocity.X, -velocity.Z), 0);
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
		b.Check(found && puppet != null, "o boneco do bot existe neste jogo");
		if (puppet == null) return;
		puppet.CollisionLayer = 0;
		await b.Until(() => Server.Match.BotOf(BotId) != null, 5.0);
		_bot = Server.Match.BotOf(BotId);
		b.Check(_bot != null && NetMatch.Current.ServerBots, "o servidor roda o bot, e o jogo sabe");
		if (_bot == null) return;
		// Parado de cérebro: o teste o leva pela mão. Sem colisão, para o corpo
		// do jogador no servidor não esbarrar nele.
		RegressionBench.Freeze(_bot);
		_bot.CollisionLayer = 0;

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
		int samples = 0;
		var path = new List<Vector3>();
		double end = b.Time + 6.0;
		while (b.Time < end)
		{
			await b.PhysicsFrame();
			double dt = 1.0 / Engine.PhysicsTicksPerSecond;
			along += dir * speed * (float)dt;
			if (along > 2.8f) { along = 2.8f; dir = -1f; }
			if (along < 0f) { along = 0f; dir = 1f; }
			Vector3 at = a + (z - a) * (along / 2.8f);
			MoveBot(at, (z - a).Normalized() * speed * dir);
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

		// 2. Some de vista (longe, debaixo do chão: nem se vê nem se ouve) e volta 3 m adiante.
		Vector3 before = puppet.GlobalPosition;
		bool hidden = false;
		double quiet = b.Time + 1.5;
		while (b.Time < quiet)
		{
			await b.PhysicsFrame();
			MoveBot(new Vector3(before.X, -300f, before.Z), Vector3.Zero);
			if (!puppet.IsVisibleInTree()) hidden = true;
		}
		Vector3 next = z + ahead.Normalized() * 3f;
		float wrong = 0f;
		bool back2 = false;
		double again = b.Time + 1.0;
		while (b.Time < again)
		{
			await b.PhysicsFrame();
			MoveBot(next, Vector3.Zero);
			if (puppet.IsVisibleInTree())
			{
				back2 = true;
				float d = new Vector2(puppet.GlobalPosition.X - next.X, puppet.GlobalPosition.Z - next.Z).Length();
				wrong = Mathf.Max(wrong, d);
			}
		}
		RegressionBench.Note($"sumiu de vista: {(hidden ? "o boneco sumiu" : "o boneco FICOU parado no último lugar")}; de volta, o mais longe do lugar novo: {RegressionBench.F(wrong)} m (antes estava a {RegressionBench.F(before.DistanceTo(next))} m)");
		b.Check(hidden, "sem notícia do bot (fora de vista), o boneco some");
		b.Check(back2, "a notícia volta e o boneco reaparece");
		b.AtMost(0.3, wrong, "reaparece no lugar novo, sem deslizar desde o antigo (m)");
	}
}
