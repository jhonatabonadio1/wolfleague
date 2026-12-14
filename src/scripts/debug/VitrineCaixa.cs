using Godot;
using System;
using System.Linq;

/// <summary>
/// Vitrine da caixa de recompensa (descartável): a abertura inteira, sem
/// servidor e sem gastar caixa — para ver e ouvir cada raridade. Abra
/// <c>scenes/debug/vitrine_caixa.tscn</c> e rode (F6), ou:
///
/// <code>
/// godot --path . res://src/scenes/debug/vitrine_caixa.tscn -- --raridade=4
///     --raridade=N    0 comum … 4 lendário (sem isto, sorteia a cada caixa)
///     --tipo=X        item (o padrão), cash ou xp
///     --item=id       o item que sai (sem isto, um do catálogo com a raridade)
///     --fotos=pasta   abre sozinha, grava um PNG de cada tempo da abertura e fecha
/// </code>
/// </summary>
public partial class VitrineCaixa : Control
{
	private LootboxOverlay _overlay;
	private string _shots;
	private double _clock;
	private int _shot;
	private readonly Random _random = new();

	// Os tempos fotografados (s desde o começo): o lobo da caixa aceso e apagado (parada), carregando, a explosão, o prêmio subindo, o fim.
	private static readonly (double At, string Name)[] Shots =
	{
		(0.9, "0_lobo_aceso"), (1.5, "1_parada"), (3.05, "2_carga"), (3.33, "3_explosao"), (3.6, "4_feixe"), (4.4, "5_premio"), (6.2, "6_final")
	};
	private const double OpenAt = 1.6;
	private bool _opened;

	public override void _Ready()
	{
		UiTokens.Menu = true;
		UiKit.Fill(this);
		AddChild(UiKit.Fill(new ColorRect { Color = new Color("0b111c") }));
		_shots = Arg("fotos");
		_overlay = LootboxOverlay.Open(this, Arg("caixa") ?? Loot.BoxId, () => GetTree().Quit(), Prize);
	}

	private static string Arg(string name) =>
		OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}="))?[(name.Length + 3)..];

	private LootPrize Prize()
	{
		int rarity = int.TryParse(Arg("raridade"), out int asked) ? Mathf.Clamp(asked, 0, 4) : _random.Next(5);
		string kind = Arg("tipo") ?? LootPrize.Item;
		if (kind != LootPrize.Item)
			return new LootPrize { Kind = kind, Rarity = Mathf.Min(rarity, 2), Amount = 80 + 190 * rarity };

		string id = Arg("item") ?? Catalog.All.Where(i => i.Rarity == rarity && !i.Starter && !Loot.IsBox(i))
			.OrderBy(_ => _random.Next()).FirstOrDefault()?.Id;
		return id == null
			? new LootPrize { Kind = LootPrize.Cash, Rarity = rarity, Amount = 60 }
			: new LootPrize { Kind = LootPrize.Item, Rarity = rarity, ItemId = id, Days = rarity >= 4 ? 0 : 3 + 4 * rarity };
	}

	public override void _Process(double delta)
	{
		if (_shots == null) return;
		// Um quadro comprido (o primeiro, preparando os desenhos) não engole duas fotos de uma vez.
		_clock += Math.Min(delta, 0.05);

		if (!_opened && _clock >= OpenAt)
		{
			_opened = true;
			_overlay.Begin();
		}

		if (_shot < Shots.Length && _clock >= Shots[_shot].At)
		{
			// Desenha agora: com a janela fora da tela o sistema para de pedir quadros,
			// e duas fotos seguidas saíam com o mesmo desenho.
			RenderingServer.ForceDraw(true, delta);
			GetViewport().GetTexture().GetImage().SavePng($"{_shots}/{Shots[_shot].Name}.png");
			_shot++;
		}
		else if (_shot >= Shots.Length) GetTree().Quit();
	}
}
