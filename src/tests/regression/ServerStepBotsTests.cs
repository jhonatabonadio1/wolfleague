using Godot;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// O servidor de partida com 8 bots.
///
/// Desde 11/12 os bots rodam no servidor (decisão 0022): pensam, andam e
/// atiram no mundo da partida, e o tempo deles entra no passo do servidor
/// (antes era só o dos corpos dos jogadores e o da conta da vista; os bots
/// gastavam a máquina do dono da sala). Aqui, em 30 s de partida: os 8
/// patrulham sem cair do mapa nem ficar parados, e o passo — com os bots
/// dentro — cabe no orçamento de 16,7 ms.
///
/// E o lixo de memória (09/12, as partidas da produção com um jogador e 8
/// bots: o pior passo ficava entre 30 e 80 ms a cada 30 s; sem bots, quase
/// nunca passava de 15): a conta da vista (HostedMatch.Sight) faz centenas de
/// raios por segundo e cada raio criava a consulta, a lista e a resposta de
/// novo — lixo com finalizador, e o coletor parava o servidor.
/// </summary>
public sealed class ServerStepBotsTest : OnlineGameTest
{
	public override string Name => "PassoDoServidorComBots";
	public override string Description => "online (autoritativo): o servidor roda os 8 bots — patrulham 30 s sem cair do mapa, o passo com eles dentro cabe em 16,7 ms e sobra pouco lixo de memória";
	protected override bool Authoritative => true;

	protected override OnlineMatch.Seat[] ExtraSeats => Enumerable.Range(1, 8)
		.Select(i => new OnlineMatch.Seat(-i, $"Robô{i}", i % 2 == 0 ? Teams.Blue : Teams.Orange, 0, TestMatchServer.MeAccount)).ToArray();

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		await b.Until(() => Server.Match.HostedBots == 8, 5.0);
		b.Check(Server.Match.HostedBots == 8 && NetMatch.Current.ServerBots, $"o servidor roda os 8 bots ({Server.Match.HostedBots}), e o jogo sabe");
		b.Check(b.GetTree().GetNodesInGroup("bot").OfType<Bot>().All(x => x.Remote), "neste jogo todo bot é boneco");
		await b.Seconds(3.0);
		Server.StepTimes.Clear();
		Server.StepAlloc = 0;
		Bot[] bots = Enumerable.Range(1, 8).Select(i => Server.Match.BotOf(-i)).ToArray();
		Vector3[] start = bots.Select(x => x.GlobalPosition).ToArray();
		var reach = new float[8];
		float lowest = float.MaxValue;
		double end = b.Time + 30.0;
		while (b.Time < end)
		{
			await b.PhysicsFrame();
			for (int i = 0; i < 8; i++)
			{
				reach[i] = Mathf.Max(reach[i], RegressionBench.Flat(bots[i].GlobalPosition - start[i]));
				lowest = Mathf.Min(lowest, bots[i].GlobalPosition.Y);
			}
		}
		RegressionBench.Note($"os bots no servidor: cada um chegou a {string.Join(", ", reach.Select(r => RegressionBench.F(r)))} m de onde estava; o mais baixo a y = {RegressionBench.F(lowest)}; placar {Server.Match.Referee.Score(Referee.Blue)} x {Server.Match.Referee.Score(Referee.Orange)}");
		b.AtLeast(7, reach.Count(r => r > 3f), "os bots andam pelo mapa (quantos saíram 3 m do lugar)");
		b.AtLeast(-3.0, lowest, "nenhum cai do mapa (y)");
		var t = Server.StepTimes.OrderBy(x => x).ToList();
		double mb = Server.StepAlloc / 1048576.0;
		RegressionBench.Note($"{t.Count} passos: média {t.Average():0.00} ms, p99 {t[(int)(t.Count * 0.99)]:0.00} ms, pior {t[^1]:0.00} ms; lixo do passo {mb:0.0} MB em 30 s");
		// O teto era 4 MB, de quando o passo não tinha bot (só os corpos dos
		// jogadores e a conta da vista). Com os 8 bots pensando, andando e
		// atirando dentro dele: 9 MB medidos (eram 63 antes de os raios do bot
		// e do tiro pararem de criar consulta e lista a cada vez, e de o corpo
		// sem desenho parar de montar o cadáver e a arma a cada morte).
		b.AtMost(20.0, mb, "lixo de memória do passo do servidor, com os bots, em 30 s (MB; 63 antes dos cortes de 11/12)");
		b.AtMost(16.7, t[(int)(t.Count * 0.99)], "99% dos passos, com os bots dentro, cabem num quadro (ms)");
	}
}
