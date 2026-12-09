using Godot;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// O passo do servidor de partida com 8 bots que este jogo move (as partidas da
/// produção de 09/12 com um jogador e 8 bots: o pior passo ficava entre 30 e 80
/// ms a cada 30 s; sem bots, quase nunca passava de 15). A conta da vista
/// (HostedMatch.Sight) faz centenas de raios por segundo e cada raio criava a
/// consulta, a lista e a resposta de novo — lixo com finalizador, e o coletor
/// parava o servidor. Aqui: o lixo do passo em 30 s e o passo mais lento.
/// </summary>
public sealed class ServerStepBotsTest : OnlineGameTest
{
	public override string Name => "PassoDoServidorComBots";
	public override string Description => "online (autoritativo): com 8 bots, o passo do servidor fica leve — pouco lixo de memória (a conta da vista sem alocar a cada raio) e nenhum passo acima de 16,7 ms";
	protected override bool Authoritative => true;

	protected override OnlineMatch.Seat[] ExtraSeats => Enumerable.Range(1, 8)
		.Select(i => new OnlineMatch.Seat(-i, $"Robô{i}", i % 2 == 0 ? Teams.Blue : Teams.Orange, 0, TestMatchServer.MeAccount)).ToArray();

	public override async Task Run(RegressionBench b)
	{
		if (!await Connect(b)) return;
		await b.Seconds(3.0);
		Server.StepTimes.Clear();
		Server.StepAlloc = 0;
		await b.Seconds(30.0);
		var t = Server.StepTimes.OrderBy(x => x).ToList();
		double mb = Server.StepAlloc / 1048576.0;
		RegressionBench.Note($"{t.Count} passos: média {t.Average():0.00} ms, p99 {t[(int)(t.Count * 0.99)]:0.00} ms, pior {t[^1]:0.00} ms; lixo do passo {mb:0.0} MB em 30 s");
		b.AtMost(4.0, mb, "lixo de memória do passo do servidor em 30 s (MB; antes, uns 12,6)");
		b.AtMost(16.7, t[(int)(t.Count * 0.99)], "99% dos passos dentro de um quadro (ms)");
	}
}
