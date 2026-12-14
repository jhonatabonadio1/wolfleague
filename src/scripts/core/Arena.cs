using Godot;
using System.Collections.Generic;

/// <summary>
/// De que partida é um corpo. No jogo há uma partida só, e o que é dela mora
/// em estáticos (<see cref="Match.Current"/>, <see cref="RoomConfig.Rules"/>,
/// os grupos da árvore). No servidor de partida há várias no mesmo processo,
/// cada uma no seu <see cref="MatchWorld"/> — e desde a decisão 0022 os bots
/// rodam lá dentro, com o mesmo código (<see cref="Bot"/>, <see cref="Weapon"/>,
/// <see cref="Grenade"/>). O bot de uma partida não pode enxergar o corpo de
/// outra, ouvir o tiro de outra, nem valer pela regra de outra.
///
/// Quem precisa de algo da partida pergunta aqui, dizendo quem é: dentro de
/// um mundo de servidor a resposta é a daquele mundo; fora, a de sempre.
/// </summary>
public static class Arena
{
	/// <summary>O mundo de servidor em que este nó está (nulo no jogo).</summary>
	public static MatchWorld Of(Node node) =>
		node != null && node.IsInsideTree() ? node.GetViewport() as MatchWorld : null;

	/// <summary>
	/// Este nó está num mundo do servidor de partida, onde ninguém vê nem ouve.
	/// O corpo animado, o lobo e a arma na mão continuam lá (parados, sem
	/// desenho), mas não reagem à morte, ao golpe nem à troca de arma: cada
	/// morte montava o corpo caído e a arma de novo — 3 MB de lixo de memória
	/// por morte, medidos em 11/12 com os bots no servidor (decisão 0022).
	/// </summary>
	public static bool OnServer(Node node) => Of(node) != null;

	/// <summary>O número do mundo de um nó (0 no jogo): para separar o que é
	/// de cada partida sem guardar o mundo (<see cref="NoiseBus"/>, <see cref="TeamIntel"/>).</summary>
	public static ulong ScopeOf(Node node) => Of(node)?.GetInstanceId() ?? 0UL;

	/// <summary>A partida de quem pergunta está valendo.</summary>
	public static bool IsLive(Node asker) => Of(asker) is MatchWorld world ? world.Live : Match.IsLive;

	/// <summary>A partida de quem pergunta acabou.</summary>
	public static bool IsOver(Node asker) => Of(asker) is MatchWorld world ? world.Over : Match.IsOver;

	/// <summary>Fogo amigo, na sala de quem pergunta.</summary>
	public static bool FriendlyFire(Node asker) => Of(asker) is MatchWorld world ? world.FriendlyFire : RoomConfig.Rules.FriendlyFire;

	/// <summary>Onde pôr o que nasce no meio da partida (a granada lançada).</summary>
	public static Node Root(Node asker) => Of(asker) ?? asker.GetTree().CurrentScene;

	/// <summary>Os corpos que lutam na partida de quem pergunta: jogadores e
	/// bots. No servidor, os do mundo dele; no jogo, os dos grupos.</summary>
	public static IEnumerable<Node> Fighters(Node asker)
	{
		if (Of(asker) is MatchWorld world) return world.Fighters;
		return TreeFighters(asker.GetTree());
	}

	private static IEnumerable<Node> TreeFighters(SceneTree tree)
	{
		foreach (string group in Groups.Fighters)
			foreach (Node node in tree.GetNodesInGroup(group))
				yield return node;
	}

	/// <summary>É um dos que lutam (jogador ou bot), no jogo ou num mundo de servidor.</summary>
	public static bool IsFighter(Node thing) =>
		thing.IsInGroup(Groups.Players) || thing.IsInGroup(Groups.Bots) || thing.IsInGroup(Groups.ServerBodies);
}
