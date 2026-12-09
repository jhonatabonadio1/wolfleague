using Godot;
using System.Linq;

/// <summary>
/// A tela de carregamento antes da partida (decisão do Jhon, 17/11;
/// refeita em 27/11, "efeitos de loading personalizados e profissionais"):
/// a foto do mapa em tela cheia chegando perto devagar, o nome dele em
/// letra de placa no alto, as regras em etiquetas, os dois times à direita
/// (quem entra com quem) e, no pé, o carregador girando, o que está
/// acontecendo, uma dica que troca e a barra com a porcentagem.
///
/// Ela cobre o tempo de verdade da entrada: o mapa e a cena da partida
/// carregam em segundo plano (a barra é o progresso real do
/// <see cref="ResourceLoader"/>), a cena troca, o <see cref="MatchSetup"/>
/// põe cada um no seu ponto e a navegação dos bots é assada. Só então ela
/// some. Enquanto está na tela, a contagem da partida offline espera
/// (<see cref="Busy"/>).
///
/// **Online, ela espera a partida poder começar** (Jhon, 7/12: "o jogo deve
/// ficar na tela de loading até a maioria dos jogadores ou metade deles
/// estiverem prontos; os outros, com internet mais lenta, ficam
/// carregando"): depois de carregar, fica na frente enquanto o servidor de
/// partida espera metade dos jogadores (<see cref="Referee.NeededToStart"/>),
/// dizendo quantos já chegaram e marcando cada um na lista. Quem chega depois
/// disso carrega no tempo dele e entra na contagem ou na partida já valendo.
/// A lista dos times, online, é a escalação inteira da partida
/// (<see cref="OnlineMatch.Roster"/>): a sala que vai para a partida só tem
/// este jogador, e a lista mostrava só ele.
///
/// Fica pendurada na raiz da árvore, fora da cena, para sobreviver à troca.
/// Quando o servidor passar a servir o mapa e as posições, é aqui que se
/// espera por eles.
///
/// Uso: <c>LoadingScreen.Open(GetTree())</c> no lugar de trocar para
/// scenes/main.tscn, com <see cref="RoomConfig"/> já preenchido.
/// </summary>
public partial class LoadingScreen : CanvasLayer
{
	public const string MatchScene = "res://src/scenes/main.tscn";

	/// <summary>Tempo mínimo na tela, para a foto e o nome serem lidos.</summary>
	private const double MinShown = 2.0;

	/// <summary>Online, o máximo que a tela espera pelos outros depois de
	/// carregar (segundos). O servidor só começa com o jogo de todos pronto
	/// (<see cref="Referee.RequireLoaded"/>; desiste dos atrasados em
	/// <see cref="Referee.LoadCap"/>, 120 s); isto é só para ela nunca ficar
	/// presa se o aviso dele não vier.</summary>
	private const double MaxHold = 135.0;

	/// <summary>Há uma tela de carregamento aberta: a partida ainda não começou.</summary>
	public static bool Busy { get; private set; }

	private enum Step { Loading, Switching, Settling, Fading }

	private string _mapScene;
	private FxWarmup _warmup;
	private Step _step;
	private double _shown, _held;
	private int _settleFrames;
	private ProgressBar _bar;
	private Label _status;
	private Control _root;
	private readonly Godot.Collections.Array _progress = new();

	public static void Open(SceneTree tree)
	{
		var screen = new LoadingScreen { Layer = 128, Name = "Carregamento" };
		tree.Root.AddChild(screen);
	}

	public override void _Ready()
	{
		Busy = true;
		ProcessMode = ProcessModeEnum.Always;

		RoomSettings rules = RoomConfig.Rules;
		MapInfo map = Maps.Get(rules.Map);
		_mapScene = map.Scene;
		Build(map, rules);

		ResourceLoader.LoadThreadedRequest(_mapScene);
		ResourceLoader.LoadThreadedRequest(MatchScene);
		_step = Step.Loading;
	}

	public override void _ExitTree() => Busy = false;

	public override void _Process(double delta)
	{
		_shown += delta;

		// A dica troca sozinha.
		_tipHeld += delta;
		if (_tipHeld >= TipEvery && _tip != null)
		{
			_tipHeld = 0;
			_tipIndex = (_tipIndex + 1) % Tips.Length;
			_tip.Text = Loc.T(Tips[_tipIndex]);
			Motion.FadeIn(_tip, 0.4f);
		}

		switch (_step)
		{
			case Step.Loading:
			{
				float map = Progress(_mapScene, out bool mapDone);
				float match = Progress(MatchScene, out bool matchDone);
				SetBar(0.85f * (0.8f * map + 0.2f * match), "Carregando o mapa…");
				if (mapDone && matchDone)
				{
					// O mapa fica no cache: o MapSlot da partida o pega pronto.
					ResourceLoader.LoadThreadedGet(_mapScene);
					var scene = (PackedScene)ResourceLoader.LoadThreadedGet(MatchScene);
					SetBar(0.88f, "Posicionando os jogadores…");
					_step = Step.Switching;
					GetTree().ChangeSceneToPacked(scene);
				}
				break;
			}

			case Step.Switching:
				// A cena nova entra no quadro seguinte; o MatchSetup distribui
				// os jogadores e o NavBaker assa a navegação no _Ready deles.
				if (Match.Current != null)
				{
					_step = Step.Settling;
					_settleFrames = 0;
					SetBar(0.95f, "Preparando a partida…");
				}
				break;

			case Step.Settling:
				// Os efeitos e os personagens desenhados por baixo, uma vez, para
				// o jogo preparar os materiais aqui e não no meio da partida
				// (FxWarmup). Uns quadros para a primeira imagem (sombras,
				// materiais) sair por baixo, e o tempo mínimo para a tela ser lida.
				if (_settleFrames == 0) _warmup = FxWarmup.Start(GetTree().CurrentScene);
				if (++_settleFrames < 5 || _shown < MinShown) break;
				if (_warmup != null && IsInstanceValid(_warmup) && !_warmup.Done && _settleFrames < 600) break;
				// Tudo carregado e aquecido: o servidor fica sabendo. A partida só
				// começa com o jogo de todos assim, e esta tela fica até lá (Holding).
				NetMatch.Current?.ReportLoaded();
				MarkArrivals();
				if (Holding(delta)) break;

				SetBar(1f, "Pronto");
				_step = Step.Fading;
				Tween fade = CreateTween();
				fade.TweenProperty(_root, "modulate:a", 0f, 0.35f);
				fade.TweenCallback(Callable.From(QueueFree));
				Busy = false;
				break;
		}
	}

	/// <summary>Online: a partida ainda não pode começar (não entrei, ou o
	/// servidor espera o jogo de todos ficar pronto). A tela fica, dizendo
	/// quantos estão prontos. Falso fora de partida online, se a ligação caiu (a partida
	/// leva de volta à sala) e depois de <see cref="MaxHold"/>.</summary>
	private bool Holding(double delta)
	{
		if (!OnlineMatch.Active || Match.Current == null || NetMatch.Current is not { } net) return false;
		if (net.Joined && !Match.Current.NetWaiting) return false;
		_held += delta;
		if (_held >= MaxHold) return false;

		int needed = OnlineMatch.NeededToStart, arrived = OnlineMatch.Arrived.Count;
		SetBar(0.97f, !net.Joined ? Loc.T("Entrando na partida…")
			: needed > 0 ? Loc.F("Esperando os jogadores… {0} de {1} prontos", Mathf.Min(arrived, needed), needed)
			: Loc.T("Esperando os jogadores…"));
		return true;
	}

	/// <summary>Online: marca na lista quem já chegou à partida (o servidor
	/// conta, <c>NetWire.Ready</c>) e quem ainda está carregando. Antes do
	/// primeiro aviso ninguém leva marca.</summary>
	private void MarkArrivals()
	{
		bool known = OnlineMatch.Active && OnlineMatch.NeededToStart > 0;
		foreach ((long id, Control line, Control waiting, Control done) in _marks)
		{
			bool here = OnlineMatch.Arrived.Contains(id);
			waiting.Visible = known && !here;
			done.Visible = known && here;
			line.Modulate = new Color(1, 1, 1, known && !here ? 0.55f : 1f);
		}
	}

	private float Progress(string path, out bool done)
	{
		ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path, _progress);
		done = status == ResourceLoader.ThreadLoadStatus.Loaded;
		if (status is ResourceLoader.ThreadLoadStatus.Failed or ResourceLoader.ThreadLoadStatus.InvalidResource)
		{
			GD.PushError($"Loading: could not load {path}");
			done = true;
		}
		return done ? 1f : _progress.Count > 0 ? (float)_progress[0] : 0f;
	}

	private void SetBar(float value, string status)
	{
		if (_bar.Value < value * 100) _bar.Value = value * 100;
		_percent.Text = $"{(int)_bar.Value}%";
		_status.Text = Loc.T(status);
	}

	// ------------------------------------------------------------------ montagem

	/// <summary>As dicas que passam embaixo, uma por vez.</summary>
	private static readonly string[] Tips =
	{
		"Virar lobo não custa nada, mas dura 30 segundos: escolha a hora.",
		"O lobo mata em duas garradas e tem só 100 de escudo. Chegue por cima ou pelas costas.",
		"Segure o rugido até o fim e o escudo volta inteiro. Ele entrega onde você está.",
		"O Shift corre por quatro segundos. Sem fôlego, você fica 1,5 s sem correr.",
		"Agachado você não faz barulho de passo. Os bots escutam.",
		"Inimigo só aparece no minimapa enquanto alguém do seu time o enxerga.",
		"O lobo corre na parede: pule contra ela e segure para a frente.",
		"Tiro na cabeça atravessa a resistência do lobo.",
	};

	/// <summary>De quanto em quanto tempo a dica troca, em segundos.</summary>
	private const double TipEvery = 4.5;

	private Label _percent, _tip;
	private int _tipIndex;
	private double _tipHeld;

	private void Build(MapInfo map, RoomSettings rules)
	{
		// O estilo dos menus (letra de placa, papel e ouro), venha a tela de
		// onde vier — da sala ou do "jogar de novo" da partida.
		using var _ = UiTokens.MenuScope();

		_root = new Control { MouseFilter = Control.MouseFilterEnum.Stop, ClipContents = true };
		_root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		UiTheme.Apply(_root);
		AddChild(_root);

		var bg = new ColorRect { Color = UiTokens.Bg };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_root.AddChild(bg);

		// A foto em tela cheia, chegando perto devagar: escurecida de baixo
		// (onde fica a barra) e da esquerda (onde fica o nome).
		Control photo = UiKit.Fill(Deco.Photo(map.Picture, 0.9f, fromLeft: true, drift: 0.09f));
		_root.AddChild(photo);
		_root.AddChild(UiKit.Fill(Deco.Photo(null, 0.96f, fromLeft: false, drift: 0f)));

		// O nome do lugar, no alto à esquerda.
		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 0);
		text.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
		text.OffsetLeft = UiTokens.S7 + UiTokens.S3;
		text.OffsetTop = UiTokens.S7;
		_root.AddChild(text);

		PlayModes.Info mode = PlayModes.Of(rules.Play);
		string game = rules.Mode == GameMode.Equipe ? "Mata-mata em equipe" : RoomSettings.ModeName(rules.Mode);
		text.AddChild(Deco.Kicker($"{Loc.T(game)} · {Loc.T(mode.Name)}"));
		Label name = Deco.Big(map.Name, 132);
		text.AddChild(name);
		Control underline = Deco.Hairline(UiTokens.Accent, 3);
		underline.CustomMinimumSize = new Vector2(420, 3);
		underline.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
		text.AddChild(underline);
		text.AddChild(UiKit.Gap(UiTokens.S3));

		HBoxContainer tags = UiKit.Row(UiTokens.S2);
		foreach (string tag in new[] { Loc.F("{0} contra {1}", rules.TeamSize, rules.TeamSize), Loc.F("{0} pontos", rules.ScoreToWin), Loc.F("{0} min", rules.Minutes), map.Size })
			tags.AddChild(Deco.Tag(tag, new Color(UiTokens.Paper, 0.14f), UiTokens.TextPrimary));
		text.AddChild(tags);
		text.AddChild(UiKit.Gap(UiTokens.S3));

		Label description = UiKit.Paragraph(map.Description, "Muted");
		description.CustomMinimumSize = new Vector2(560, 0);
		description.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
		description.AddThemeColorOverride("font_color", new Color(UiTokens.TextPrimary, 0.8f));
		text.AddChild(description);

		// Os dois times, à direita: quem entra com quem.
		Control rosters = Rosters();
		if (rosters != null) _root.AddChild(rosters);

		// O pé: o carregador, o que está acontecendo, a dica e a barra.
		var foot = new VBoxContainer();
		foot.AddThemeConstantOverride("separation", UiTokens.S2);
		foot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
		foot.GrowVertical = Control.GrowDirection.Begin;
		foot.OffsetLeft = UiTokens.S7 + UiTokens.S3;
		foot.OffsetRight = -UiTokens.S7 - UiTokens.S3;
		foot.OffsetBottom = -UiTokens.S6;
		_root.AddChild(foot);

		HBoxContainer line = UiKit.Row(UiTokens.S3);
		line.AddChild(Loader.Make(40));
		VBoxContainer state = UiKit.Column(0);
		state.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		Label loading = Deco.Big("Carregando", 26);
		state.AddChild(loading);
		_status = UiKit.Text("Carregando o mapa…", "Caption", UiTokens.TextSecondary);
		state.AddChild(_status);
		line.AddChild(state);

		_tip = UiKit.Text(Loc.T(Tips[0]), null, new Color(UiTokens.TextPrimary, 0.85f));
		_tip.HorizontalAlignment = HorizontalAlignment.Right;
		_tip.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
		_tipIndex = (int)(Time.GetTicksMsec() % (ulong)Tips.Length);
		_tip.Text = Loc.T(Tips[_tipIndex]);
		line.AddChild(_tip);

		_percent = UiKit.Text("0%", "Numeric", UiTokens.Accent);
		_percent.AddThemeFontOverride("font", UiFonts.NumericDisplay);
		_percent.AddThemeFontSizeOverride("font_size", 34);
		_percent.CustomMinimumSize = new Vector2(84, 0);
		_percent.HorizontalAlignment = HorizontalAlignment.Right;
		_percent.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
		line.AddChild(_percent);
		foot.AddChild(line);

		_bar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 4) };
		_bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(UiTokens.Paper, 0.16f) });
		_bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = UiTokens.Accent });
		foot.AddChild(_bar);

		// A entrada: a tela vem do escuro, o nome e o pé deslizam.
		Motion.FadeIn(_root, 0.35f);
		Motion.SlideIn(text, new Vector2(-60, 0), 0.6f, 0.1f);
		Motion.FadeIn(foot, 0.5f, 0.3f);
	}

	/// <summary>Um nome na lista dos times.</summary>
	private readonly record struct Listed(long Id, string Name, int Team, bool IsBot, int Rank);

	/// <summary>Quem joga a partida. Online é a escalação que o saguão mandou
	/// (gente primeiro, depois os bots): a sala que vai para a partida
	/// (<see cref="RoomConfig.Members"/>) só tem este jogador, porque os outros
	/// são bonecos, e a lista saía só com ele. Offline, a sala.</summary>
	private static System.Collections.Generic.List<Listed> Listing()
	{
		if (OnlineMatch.Active && OnlineMatch.Roster.Count > 0)
			return OnlineMatch.Roster.OrderBy(s => s.IsBot).ThenBy(s => s.Id != OnlineMatch.AccountId)
				.Select(s => new Listed(s.Id, s.Name, s.Team, s.IsBot, s.IsBot ? Ranks.None : Ranks.RankFor(s.Xp))).ToList();
		return RoomConfig.Members.Select(m => new Listed(m.Id, m.Name, m.Team, m.IsBot, m.Rank)).ToList();
	}

	/// <summary>Online, a marca de cada jogador na lista: a linha dele, o
	/// carregador (ainda carregando) e o visto (já chegou).</summary>
	private readonly System.Collections.Generic.List<(long Id, Control Line, Control Waiting, Control Done)> _marks = new();

	/// <summary>Quem joga em duas colunas, cada time com a sua cor. Sem sala
	/// montada (a cena aberta direto), não aparece.</summary>
	private Control Rosters()
	{
		System.Collections.Generic.List<Listed> listing = Listing();
		if (listing.Count == 0) return null;
		bool online = OnlineMatch.Active;

		// Time cheio (6) com o cabeçalho cabe em qualquer tela; a placa encolhe
		// um pouco quando a lista é comprida, para o último não descer no pé.
		int longest = Mathf.Max(listing.Count(m => m.Team == Teams.Blue), listing.Count(m => m.Team == Teams.Orange));
		int plateHeight = longest > 6 ? 32 : 38;

		HBoxContainer row = UiKit.Row(UiTokens.S4);
		row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
		row.GrowHorizontal = Control.GrowDirection.Begin;
		row.OffsetRight = -UiTokens.S7 - UiTokens.S3;
		row.OffsetTop = UiTokens.S7 + UiTokens.S3;

		foreach (int team in new[] { Teams.Blue, Teams.Orange })
		{
			Color color = Teams.ColorOf(team);
			VBoxContainer column = UiKit.Column(UiTokens.S1);
			column.CustomMinimumSize = new Vector2(250, 0);
			column.AddChild(Deco.Big(Teams.NameOf(team), 26, color.Lerp(Colors.White, 0.35f)));
			var bar = new ColorRect { Color = color, CustomMinimumSize = new Vector2(0, 2) };
			column.AddChild(bar);

			int index = 0;
			foreach (Listed member in listing)
			{
				if (member.Team != team) continue;
				var plate = new PanelContainer { CustomMinimumSize = new Vector2(0, plateHeight) };
				var box = new StyleBoxFlat { BgColor = new Color(0.02f, 0.035f, 0.055f, 0.7f), BorderColor = color };
				box.BorderWidthLeft = 3;
				box.ContentMarginLeft = UiTokens.S2 + 2;
				box.ContentMarginRight = UiTokens.S2;
				plate.AddThemeStyleboxOverride("panel", box);
				HBoxContainer line = UiKit.Row(UiTokens.S2);
				plate.AddChild(line);
				if (member.IsBot) line.AddChild(Icon.Make(IconKind.Bot, 18, UiTokens.TextDisabled));
				else if (member.Rank >= 0) line.AddChild(LevelChip.Make(member.Rank, 18));
				Label who = UiKit.Truncated(member.Name, null, member.IsBot ? UiTokens.TextSecondary : UiTokens.TextPrimary);
				who.AddThemeFontOverride("font", UiFonts.DisplaySemi);
				who.AddThemeFontSizeOverride("font_size", 20);
				who.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
				line.AddChild(who);
				if (online && !member.IsBot)
				{
					// Escondidos até o servidor contar quem chegou (MarkArrivals).
					Loader waiting = Loader.Make(16, UiTokens.TextSecondary);
					Icon done = Icon.Make(IconKind.Check, 16, UiTokens.Success);
					waiting.Visible = done.Visible = false;
					line.AddChild(waiting);
					line.AddChild(done);
					_marks.Add((member.Id, line, waiting, done));
				}
				column.AddChild(plate);
				Motion.FadeIn(plate, 0.3f, 0.35f + 0.05f * index++);
			}
			row.AddChild(column);
		}
		return row;
	}
}
