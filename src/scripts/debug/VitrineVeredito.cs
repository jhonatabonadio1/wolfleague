using Godot;
using System.Linq;

/// <summary>
/// Vitrine do veredito do fim da partida (descartável): a vinheta de VITÓRIA,
/// DERROTA e EMPATE (<see cref="VerdictBanner"/>) sem partida nenhuma, uma
/// depois da outra. Abra <c>scenes/debug/vitrine_veredito.tscn</c> e rode (F6), ou:
///
/// <code>
/// godot --path . res://src/scenes/debug/vitrine_veredito.tscn -- --veredito=derrota
///     --veredito=X    vitoria, derrota ou empate (sem isto, as três em fila)
///     --texto=X       um texto qualquer no lugar do veredito, na cor de --cor=rrggbb
///                     (a peça serve a outros textos grandes: a raridade da caixa)
///     --fotos=pasta   grava um PNG de cada tempo da vinheta e fecha
/// </code>
///
/// Qualquer tecla ou clique passa para a próxima.
/// </summary>
public partial class VitrineVeredito : Control
{
	/// <summary>Quanto cada veredito fica, o mesmo da partida (<see cref="ResultScreen.VerdictAlone"/>).</summary>
	private const double Hold = 4.0;

	// Os tempos fotografados (s): a carga, o clarão, o texto abrindo, o impacto, o estrondo, assentado.
	private static readonly (double At, string Name)[] Shots =
	{
		(0.12, "1_carga"), (0.24, "2_clarao"), (0.42, "3_abrindo"), (0.68, "4_impacto"), (1.5, "5_estrondo"), (3.5, "6_assentado")
	};

	private static readonly (string Key, string Text, VerdictBanner.Look Look)[] All =
	{
		("vitoria", "VITÓRIA", VerdictBanner.Look.Of(VerdictBanner.Kind.Victory)),
		("derrota", "DERROTA", VerdictBanner.Look.Of(VerdictBanner.Kind.Defeat)),
		("empate", "EMPATE", VerdictBanner.Look.Of(VerdictBanner.Kind.Draw)),
	};

	private VerdictBanner _banner;
	private string _shots;
	private double _clock;
	private int _index = -1, _shot;
	private (string Key, string Text, VerdictBanner.Look Look)[] _queue;

	public override void _Ready()
	{
		UiKit.Fill(this);
		UiTheme.Apply(this);
		// Um fundo que não seja preto chapado: o efeito soma luz, e na partida
		// ele entra por cima do mapa escurecido.
		AddChild(UiKit.Fill(new ColorRect { Color = new Color("1a2230") }));
		AddChild(UiKit.Fill(new ColorRect { Color = new Color(UiTokens.Bg, 0.82f) }));
		_shots = Arg("fotos");
		string only = Arg("veredito");
		_queue = only == null ? All : All.Where(v => v.Key == only).ToArray();
		if (_queue.Length == 0) _queue = All;
		if (Arg("texto") is string custom)
			_queue = new[] { ("texto", custom, VerdictBanner.Look.Of(new Color(Arg("cor") ?? "a45cff"))) };
		Next();
	}

	private static string Arg(string name) =>
		OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}="))?[(name.Length + 3)..];

	private void Next()
	{
		_banner?.QueueFree();
		if (++_index >= _queue.Length)
		{
			if (_shots != null) { GetTree().Quit(); return; }
			_index = 0;
		}

		var (_, text, look) = _queue[_index];
		VBoxContainer below = UiKit.Column(UiTokens.S2);
		Label score = UiKit.Text("AZUL   40 × 32   LARANJA", "NumericLarge");
		score.AddThemeFontSizeOverride("font_size", 48);
		score.HorizontalAlignment = HorizontalAlignment.Center;
		below.AddChild(score);
		Label how = UiKit.Text("primeiro a 40", "Muted");
		how.HorizontalAlignment = HorizontalAlignment.Center;
		below.AddChild(how);

		_banner = VerdictBanner.Make(text, look, below);
		AddChild(_banner);
		_clock = 0;
		_shot = 0;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }) Next();
	}

	public override void _Process(double delta)
	{
		_clock += delta;
		if (_shots != null && _shot < Shots.Length && _clock >= Shots[_shot].At)
		{
			GetViewport().GetTexture().GetImage().SavePng($"{_shots}/{_queue[_index].Key}_{Shots[_shot].Name}.png");
			_shot++;
		}
		if (_clock >= Hold) Next();
	}
}
