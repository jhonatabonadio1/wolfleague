using Godot;
using System.Threading.Tasks;

/// <summary>
/// A partida só começa quando o jogo de todos está pronto para desenhar (Jhon,
/// 09/12: "a tela de carregamento tem que aparecer até todos os players ficarem
/// prontos para renderizar; a partida não inicia sem isso"). O jogo daqui avisa
/// que carregou (NetWire.Loaded); o outro jogador está ligado mas ainda
/// carregando: a partida espera por ele, e começa quando ele fica pronto.
/// </summary>
public sealed class LoadedStartTest : OnlineGameTest
{
	public override string Name => "ComecaComTodosProntos";
	public override string Description => "online: a partida espera o jogo de todos os ligados carregar — um carregando segura a contagem; pronto, ela começa";
	protected override bool Authoritative => true;

	public override void Prepare()
	{
		base.Prepare();
		Server.Match.Referee.RequireLoaded = true;
	}

	public override async Task Run(RegressionBench b)
	{
		bool joined = await b.Until(() => NetMatch.Current is { Joined: true }, 30);
		b.Check(joined, "o jogo entrou na partida");
		bool mine = await b.Until(() => Server.Match.Referee.Find(TestMatchServer.MeAccount)?.Loaded == true, 5);
		b.Check(mine, "o jogo daqui avisou que carregou (sem tela de carregamento, ao entrar)");
		await b.Seconds(4.0);
		b.Check(Server.Match.Referee.Phase == RefPhase.Waiting, $"o outro ligado e carregando: a partida espera (fase {Server.Match.Referee.Phase})");
		b.Check(Match.Current != null && Match.Current.NetWaiting, "o jogo daqui sabe que está esperando");
		b.Check(OnlineMatch.Arrived.Contains(TestMatchServer.MeAccount) && !OnlineMatch.Arrived.Contains(TestMatchServer.OtherAccount),
			"a lista de prontos: eu sim, o outro não");

		Server.Match.Referee.MarkLoaded(TestMatchServer.OtherAccount);
		bool started = await b.Until(() => Server.Match.Referee.Phase != RefPhase.Waiting && Match.Current is { NetWaiting: false }, 5);
		b.Check(started, "o outro ficou pronto: a partida começa, aqui também");
	}
}
