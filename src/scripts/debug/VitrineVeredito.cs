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
///     --fundo=mapa    a capa de um mapa atrás (cidade, deserto, neon...), no lugar do
///                     fundo escuro: a vinheta entra por cima do jogo, sem escurecer
///     --fotos=pasta   grava um PNG de cada tempo da vinheta e fecha
/// </code>
///
/// Qualquer tecla ou clique passa para a próxima.
/// </summary>
public partial class VitrineVeredito : Control
{
	/// <summary>Quanto cada veredito fica, o mesmo da partida (<see cref="ResultScreen.VerdictAlone"/>).</summary>
	private const double Hold = 5.5;

	// Os tempos fotografados (s): a carga, o clarão, o efeito sozinho, o texto abrindo, o golpe, o reflexo, assentado.
	private static readonly (double At, string Name)[] Shots =
	{
		(0.12, "1_carga"), (0.26, "2_clarao"), (0.95, "3_efeito"), (1.44, "4_abrindo"), (1.62, "5_golpe"), (2.45, "6_reflexo"), (4.6, "7_assentado")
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
	private int _index = -1;
	private (string Key, string Text, VerdictBanner.Look Look)[] _queue;

	public override void _Ready()
	{
		UiKit.Fill(this);
		UiTheme.Apply(this);
		// O fundo: a capa de um mapa (a vinheta entra por cima do jogo, sem
		// escurecer a tela) ou, sem ela, um azul escuro.
		AddChild(UiKit.Fill(new ColorRect { Color = new Color("131a24") }));
		if (Arg("fundo") is string map && ResourceLoader.Exists($"res://src/assets/ui/mapas/{map}_foto.png"))
			AddChild(UiKit.Fill(new TextureRect
			{
				Texture = GD.Load<Texture2D>($"res://src/assets/ui/mapas/{map}_foto.png"),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
			}));
		_shots = Arg("fotos");
		string only = Arg("veredito");
		_queue = only == null ? All : All.Where(v => v.Key == only).ToArray();
		if (_queue.Length == 0) _queue = All;
		if (Arg("texto") is string custom)
			_queue = new[] { ("texto", custom, VerdictBanner.Look.Of(new Color(Arg("cor") ?? "a45cff"))) };
		Next();
		if (_shots != null) Photograph();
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
		HudStyle.Outlined(score, 10);
		below.AddChild(score);
		Label how = UiKit.Text("primeiro a 40", "Muted");
		how.HorizontalAlignment = HorizontalAlignment.Center;
		HudStyle.Outlined(how, 6);
		below.AddChild(how);

		_banner = VerdictBanner.Make(text, look, below);
		AddChild(_banner);
		_clock = 0;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }) Next();
	}

	public override void _Process(double delta)
	{
		if (_shots != null) return;
		_clock += delta;
		if (_clock >= Hold) Next();
	}

	/// <summary>As fotos: cada veredito parado em cada tempo, esperando a tela
	/// ser desenhada antes de gravar. Não depende do relógio — com a janela
	/// fora da tela ou a máquina ocupada o jogo deixa de desenhar por
	/// instantes, e a foto por tempo saía de outro momento.</summary>
	private async void Photograph()
	{
		while (true)
		{
			await Drawn(4);
			foreach (var (at, name) in Shots)
			{
				_banner.Seek((float)at);
				await Drawn(3);
				GetViewport().GetTexture().GetImage().SavePng($"{_shots}/{_queue[_index].Key}_{name}.png");
			}
			if (_index + 1 >= _queue.Length) break;
			Next();
		}
		GetTree().Quit();
	}

	private async System.Threading.Tasks.Task Drawn(int frames)
	{
		for (int i = 0; i < frames; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
	}
}
