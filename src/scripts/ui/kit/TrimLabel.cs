using Godot;

/// <summary>
/// Rótulo de uma linha que nunca empurra o que está ao lado: sem espaço,
/// corta com reticências, e aí mostra o texto inteiro numa dica ao passar
/// o mouse (pedido do Jhon, 11/12: nome de arma comprido alargava o
/// inventário e a loja). Quem cria é o <see cref="UiKit.Truncated"/>.
///
/// Recebe o mouse só para a dica (<c>Pass</c>): o clique segue para quem
/// está por trás dele na árvore — o cartão, a linha, o botão. Cabendo
/// inteiro, não tem dica própria, e vale a de quem o contém.
/// </summary>
public partial class TrimLabel : Label
{
	public TrimLabel()
	{
		TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		ClipText = true;
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		MouseFilter = MouseFilterEnum.Pass;
	}

	/// <summary>O texto não coube e está cortado com reticências.</summary>
	public bool Cut => UiKit.Overflows(this, Text, Uppercase);

	public override string _GetTooltip(Vector2 atPosition) => Cut ? Text : TooltipText;
}
