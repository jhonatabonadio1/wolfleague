using Godot;

/// <summary>
/// Quanto tempo sem resposta a ligação ENet aguenta antes de cair. O padrão
/// do ENet desiste depois de 5 s sem confirmação: um jogo que para alguns
/// segundos (a máquina mais fraca carregando um personagem, compilando os
/// efeitos da ultimate) era desligado da partida e entrava de novo, num lugar
/// novo (Jhon, 09/12: "quando eu ulto, trava tudo, ele só entra na partida
/// depois"; o log do Paulinho: 5 vezes "A ligação com a partida caiu").
/// Os dois lados usam o mesmo: o servidor com cada jogo, o jogo com o servidor.
/// </summary>
public static class NetTimeouts
{
	/// <summary>Quantas vezes o tempo de ida e volta (o limite do ENet).</summary>
	public const int Limit = 32;

	/// <summary>Sem confirmação por este tempo, a ligação só cai se também passou
	/// do limite pelo tempo de ida e volta (ms; o padrão do ENet é 5000).</summary>
	public const int MinMs = 15000;

	/// <summary>Sem confirmação por este tempo, cai de qualquer jeito (ms; o
	/// padrão do ENet, 30000).</summary>
	public const int MaxMs = 30000;

	public static void Tolerate(ENetPacketPeer peer) => peer?.SetTimeout(Limit, MinMs, MaxMs);
}
