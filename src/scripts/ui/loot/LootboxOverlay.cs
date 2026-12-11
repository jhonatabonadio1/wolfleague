using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// A abertura da caixa de recompensa (Jhon, 28/11: "deve ter uma animação
/// de abertura, e sons também; liberar dopamina"), por cima do lobby.
///
/// O palco 3D (<see cref="LootStage"/>) é o fundo; aqui fica quem manda: o
/// botão, o pedido ao servidor, os sons e o cartão do prêmio.
///
/// **A ordem importa.** Clicou em abrir: a caixa começa a tremer (1,6 s, o
/// tamanho do som) e o pedido vai ao servidor na mesma hora — o prêmio é
/// decidido lá e já está na conta quando a resposta chega. A caixa só abre
/// com a resposta em mãos, na cor da raridade que saiu; se a rede demorar,
/// ela continua tremendo. Recusou (sem caixa, sem servidor)? Ela se acalma e
/// o motivo aparece. A conta só é relida (<see cref="AccountSync.Refresh"/>)
/// quando o prêmio aparece: antes disso a carteira do header entregaria o
/// final.
/// </summary>
public partial class LootboxOverlay : Control
{
	/// <summary>Tem uma abertura na tela (a comemoração de nível espera).</summary>
	public static bool Showing { get; private set; }

	/// <summary>O som da raridade que saiu (0 comum … 4 lendário).</summary>
	private static readonly string[] RarityCue = { "caixa_comum", "caixa_incomum", "caixa_raro", "caixa_epico", "caixa_lendario" };

	private enum Step { Arriving, Ready, Opening, Shown, Closing }

	private Step _step = Step.Arriving;
	private string _boxId = Loot.BoxId;
	private bool Gift => _boxId == Loot.GiftId;
	private Action _closed;
	private LootStage _stage;
	private Control _chrome, _prizeLayer;
	private ColorRect _flash;
	private Label _count;
	private CtaButton _open;
	private AudioStreamPlayer _riser, _cue, _hum, _aura;
	private AudioEffectAmplify _duck;
	private ShaderMaterial _flareMat;
	private float _shake2d;
	private LootPrize _prize;
	private int _boxes;
	private double _lastTick;

	/// <summary>Só para a vitrine (<see cref="VitrineCaixa"/>): o prêmio vem
	/// daqui em vez do servidor, e a conta não é tocada.</summary>
	public Func<LootPrize> Preview { get; set; }

	/// <summary><paramref name="boxId"/>: a caixa de recompensa ou a de brinde
	/// (<see cref="Loot.GiftId"/>). Acabando as de um tipo, a tela passa às do outro.</summary>
	public static LootboxOverlay Open(Node host, string boxId, Action closed = null, Func<LootPrize> preview = null)
	{
		var overlay = new LootboxOverlay { _closed = closed, Preview = preview, _boxId = boxId ?? Loot.BoxId };
		UiKit.Fill(overlay);
		overlay.MouseFilter = MouseFilterEnum.Stop;
		overlay.ZIndex = 80;
		if (overlay.Theme == null) UiTheme.Apply(overlay);
		host.AddChild(overlay);
		return overlay;
	}

	public override void _EnterTree() => Showing = true;

	public override void _ExitTree()
	{
		Showing = false;
		Unduck();
	}

	private const float Silent = -60f;

	/// <summary>A música do menu abaixa enquanto a caixa está na tela: um
	/// efeito a mais no barramento dela, que sai junto com a tela — o volume
	/// que o jogador escolheu nas opções não é tocado.</summary>
	private void Duck()
	{
		int bus = AudioServer.GetBusIndex(Sfx.BusMusic);
		if (bus < 0) return;
		_duck = new AudioEffectAmplify { VolumeDb = 0f };
		AudioServer.AddBusEffect(bus, _duck);
		CreateTween().TweenProperty(_duck, "volume_db", -11f, 0.5f);
	}

	private void Unduck()
	{
		int bus = AudioServer.GetBusIndex(Sfx.BusMusic);
		if (bus < 0 || _duck == null) return;
		for (int i = AudioServer.GetBusEffectCount(bus) - 1; i >= 0; i--)
			if (AudioServer.GetBusEffect(bus, i) == _duck) AudioServer.RemoveBusEffect(bus, i);
		_duck = null;
	}

	/// <summary>O som em laço, sem emenda (o arquivo é feito para dar a volta).
	/// Uma cópia: o laço não fica gravado no recurso que o resto do jogo usa.</summary>
	private static AudioStream Looping(string name)
	{
		if (Exact(name)?.Duplicate() is not AudioStreamWav wav) return null;
		wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
		wav.LoopBegin = 0;
		wav.LoopEnd = Mathf.RoundToInt((float)(wav.GetLength() * wav.MixRate));
		return wav;
	}

	/// <summary>Sobe ou desce um laço devagar (começa a tocar se estava parado; para ao chegar ao silêncio).</summary>
	private void FadeLoop(AudioStreamPlayer player, float db, float seconds)
	{
		if (player.Stream == null) return;
		if (!player.Playing && db > Silent) player.Play();
		Tween fade = player.CreateTween();
		fade.TweenProperty(player, "volume_db", db, seconds);
		if (db <= Silent) fade.TweenCallback(Callable.From(player.Stop));
	}

	private const string FlareCode = @"
shader_type canvas_item;
render_mode blend_add;
uniform vec2 center = vec2(0.5);
uniform float power = 0.0;
uniform float aspect = 1.78;
uniform vec4 tint : source_color = vec4(1.0);
void fragment() {
	vec2 p = (UV - center) * vec2(aspect, 1.0);
	// O risco comprido e fino, um mais curto e gordo, um traço vertical e o miolo.
	float streak = exp(-abs(p.y) * 110.0) * exp(-abs(p.x) * 1.9);
	float wide = exp(-abs(p.y) * 30.0) * exp(-abs(p.x) * 6.5) * 0.55;
	float up = exp(-abs(p.x) * 130.0) * exp(-abs(p.y) * 6.0) * 0.3;
	float core = exp(-dot(p, p) * 70.0) * 0.8;
	float a = (streak + wide + up + core) * power;
	COLOR = vec4(mix(tint.rgb, vec3(1.0), 0.35) * a, 1.0);
}";

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		// O reflexo segue a caixa e o calor dela.
		_flareMat.SetShaderParameter("center", _stage.SeamOnScreen() / Size);
		_flareMat.SetShaderParameter("aspect", Size.X / Mathf.Max(Size.Y, 1f));
		_flareMat.SetShaderParameter("tint", _stage.Tint);
		_flareMat.SetShaderParameter("power", Mathf.Min(0.5f * _stage.Heat * _stage.Heat, 1.1f));

		// O tranco na tela: a imagem e o prêmio sacodem e assentam.
		_shake2d *= Mathf.Exp(-9f * dt);
		double t = Time.GetTicksMsec() / 1000.0;
		Vector2 jolt = _shake2d < 0.01f ? Vector2.Zero : new Vector2((float)Math.Sin(t * 83.0), (float)Math.Sin(t * 67.0 + 1.3)) * 16f * _shake2d;
		_stage.Position = jolt;
		_prizeLayer.Position = jolt * 0.6f;
	}

	public override void _Ready()
	{
		_boxes = Preview != null ? 3 : Loot.BoxesOf(_boxId);

		_stage = UiKit.Fill(new LootStage { Wine = Gift });
		_stage.Landed += OnLanded;
		_stage.Burst += OnBurst;
		AddChild(_stage);

		// Escurece as bordas: o olho fica na caixa.
		AddChild(UiKit.Fill(new ColorRect { Color = Colors.White, Material = Vignette(), MouseFilter = MouseFilterEnum.Ignore }));

		// O reflexo de lente: um risco horizontal de luz em cima da caixa, que
		// acende com o calor dela (na carga e na explosão).
		_flareMat = new ShaderMaterial { Shader = new Shader { Code = FlareCode } };
		AddChild(UiKit.Fill(new ColorRect { Color = Colors.White, Material = _flareMat, MouseFilter = MouseFilterEnum.Ignore }));

		_prizeLayer = UiKit.Fill(new Control { MouseFilter = MouseFilterEnum.Ignore });
		AddChild(_prizeLayer);

		_chrome = UiKit.Fill(new Control { MouseFilter = MouseFilterEnum.Ignore });
		AddChild(_chrome);
		BuildChrome();

		_flash = UiKit.Fill(new ColorRect { Color = new Color(1f, 1f, 1f, 0f), MouseFilter = MouseFilterEnum.Ignore });
		AddChild(_flash);

		_riser = new AudioStreamPlayer { Stream = Exact("caixa_tremer"), Bus = Sfx.BusUi };
		AddChild(_riser);
		_cue = new AudioStreamPlayer { Bus = Sfx.BusUi };
		AddChild(_cue);
		// Dois laços: o zumbido da caixa esperando e a aura do prêmio épico ou lendário.
		_hum = new AudioStreamPlayer { Stream = Looping("caixa_zumbido"), Bus = Sfx.BusUi, VolumeDb = Silent };
		AddChild(_hum);
		_aura = new AudioStreamPlayer { Stream = Looping("caixa_aura"), Bus = Sfx.BusUi, VolumeDb = Silent };
		AddChild(_aura);
		Duck();

		Motion.FadeIn(this, UiTokens.Normal);
		_stage.Drop();
	}

	/// <summary>
	/// O som como foi gravado, sem o sorteio de tom do <see cref="Sfx"/> (que
	/// varia até 6% para cima ou para baixo a cada toque). A carga tem de durar
	/// exatamente o que a caixa treme, e os sons de raridade são uma família
	/// afinada no mesmo tom: desafinados, deixam de se reconhecer de ouvido.
	/// Null se o arquivo não existir (fica mudo, como no Sfx).
	/// </summary>
	private static AudioStream Exact(string name)
	{
		string path = $"{Sfx.Folder}/{name}.wav";
		return ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
	}

	private static ShaderMaterial Vignette() => new()
	{
		Shader = new Shader
		{
			Code = @"
shader_type canvas_item;
void fragment() {
	float d = length((UV - vec2(0.5)) * vec2(1.15, 1.0));
	COLOR = vec4(0.0, 0.0, 0.0, smoothstep(0.5, 1.0, d) * 0.45);
}"
		}
	};

	// ------------------------------------------------------------------ a moldura

	private void BuildChrome()
	{
		// No alto: o que é isto e quantas há.
		VBoxContainer head = UiKit.Column(UiTokens.S1);
		head.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
		head.GrowHorizontal = GrowDirection.Both;
		head.OffsetTop = UiTokens.S7;
		Label title = UiKit.Text(Gift ? "Caixa de brinde" : "Caixa de recompensa", "Display", UiTokens.TextPrimary);
		title.HorizontalAlignment = HorizontalAlignment.Center;
		head.AddChild(title);
		_count = UiKit.Text("", "Subtitle", UiTokens.Accent);
		_count.HorizontalAlignment = HorizontalAlignment.Center;
		head.AddChild(_count);
		_chrome.AddChild(head);

		// Embaixo: abrir.
		VBoxContainer foot = UiKit.Column(UiTokens.S2);
		foot.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
		foot.GrowHorizontal = GrowDirection.Both;
		foot.GrowVertical = GrowDirection.Begin;
		foot.OffsetBottom = -UiTokens.S7;
		_open = CtaButton.Make("Abrir caixa", CtaKind.Gold, Begin, 64, 24);
		_open.MinWidth = 340;
		_open.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		_open.Disabled = true;
		foot.AddChild(_open);
		Label hint = UiKit.Text("Espaço para abrir  ·  Esc para sair", "Muted");
		hint.HorizontalAlignment = HorizontalAlignment.Center;
		foot.AddChild(hint);
		_chrome.AddChild(foot);

		// No canto: as chances, para quem quer saber antes de abrir.
		Control odds = Gift ? GiftOdds() : Odds();
		odds.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
		odds.GrowVertical = GrowDirection.Begin;
		odds.OffsetLeft = UiTokens.S6;
		odds.OffsetBottom = -UiTokens.S6;
		_chrome.AddChild(odds);

		Button close = UiKit.IconButton(IconKind.Close, "Fechar", Close, 22);
		close.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
		close.GrowHorizontal = GrowDirection.Begin;
		close.OffsetTop = UiTokens.S5;
		close.OffsetRight = -UiTokens.S5;
		close.OffsetLeft = -UiTokens.S5 - 44;
		_chrome.AddChild(close);

		ShowCount();
	}

	private void ShowCount()
	{
		_count.Text = _boxes <= 0 ? Loc.T("Você não tem caixas") : _boxes == 1 ? Loc.T("Você tem 1 caixa") : Loc.F("Você tem {0} caixas", _boxes);
		_open.Text = _boxes <= 0 ? "Sem caixas" : "Abrir caixa";
	}

	/// <summary>As chances de cada prêmio, como o painel as deixou, e a garantia.</summary>
	private static Control Odds()
	{
		var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
		panel.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.03f, 0.045f, 0.075f, 0.72f), UiTokens.Border, 1, UiTokens.RadiusPanel, UiTokens.S3, UiTokens.S3));
		VBoxContainer column = UiKit.Column(UiTokens.S1);
		panel.AddChild(column);
		column.AddChild(UiKit.Caption("Chances"));

		double[] chances = Loot.Chances();
		for (int i = 0; i < chances.Length; i++)
		{
			if (chances[i] <= 0) continue;
			int rarity = Loot.ChanceRarity[i];
			Color color = rarity < 0 ? UiTokens.TextSecondary : UiTokens.Rarity[rarity];
			HBoxContainer row = UiKit.Row(UiTokens.S2);
			row.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(4, 16), SizeFlagsVertical = SizeFlags.ShrinkCenter });
			Label name = UiKit.Text(Loot.ChanceNames[i], null, rarity < 0 ? UiTokens.TextSecondary : color);
			name.CustomMinimumSize = new Vector2(150, 0);
			row.AddChild(name);
			Label percent = UiKit.Text(Loot.Percent(chances[i]), "Numeric", UiTokens.TextPrimary);
			percent.HorizontalAlignment = HorizontalAlignment.Right;
			percent.CustomMinimumSize = new Vector2(64, 0);
			percent.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			row.AddChild(percent);
			column.AddChild(row);
		}

		var (epic, legendary) = Loot.Pity();
		if (epic > 0 || legendary > 0)
		{
			string text = epic > 0 && legendary > 0
				? Loc.F("Garantia: um épico a cada {0} caixas e um lendário a cada {1}.", epic, legendary)
				: epic > 0 ? Loc.F("Garantia: um épico a cada {0} caixas.", epic) : Loc.F("Garantia: um lendário a cada {0} caixas.", legendary);
			Label pity = UiKit.Paragraph(text);
			pity.CustomMinimumSize = new Vector2(230, 0);
			pity.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			column.AddChild(UiKit.Gap(UiTokens.S1));
			column.AddChild(pity);
		}
		return panel;
	}

	/// <summary>O que pode sair da caixa de brinde: os itens que o painel escolheu.</summary>
	private static Control GiftOdds()
	{
		var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
		panel.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.03f, 0.045f, 0.075f, 0.72f), UiTokens.Border, 1, UiTokens.RadiusPanel, UiTokens.S3, UiTokens.S3));
		VBoxContainer column = UiKit.Column(UiTokens.S1);
		panel.AddChild(column);
		column.AddChild(UiKit.Caption("Pode sair"));

		var items = Loot.GiftItems();
		const int shown = 8;
		for (int i = 0; i < items.Count && i < shown; i++)
		{
			(CatalogItem item, int days) = items[i];
			Color color = UiTokens.Rarity[Mathf.Clamp(item.Rarity, 0, 4)];
			HBoxContainer row = UiKit.Row(UiTokens.S2);
			row.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(4, 16), SizeFlagsVertical = SizeFlags.ShrinkCenter });
			// Largura fixa: nome comprido corta, e a coluna do prazo não anda.
			Label name = UiKit.Truncated(item.Name, null, color);
			name.CustomMinimumSize = new Vector2(190, 0);
			name.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
			name.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			row.AddChild(name);
			Label term = UiKit.Text(item.Consumable ? "" : Loot.Term(days), "Muted");
			term.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			row.AddChild(term);
			column.AddChild(row);
		}
		if (items.Count > shown)
		{
			Label more = UiKit.Text(Loc.F("e mais {0}", items.Count - shown), "Muted");
			more.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			column.AddChild(more);
		}
		if (items.Count == 0) column.AddChild(UiKit.Paragraph("Um dos itens do brinde."));
		return panel;
	}

	// ------------------------------------------------------------------ o fluxo

	private void OnLanded()
	{
		Sfx.Ui("caixa_chegar");
		_shake2d = 0.35f;
		if (_step != Step.Arriving) return;
		FadeLoop(_hum, -4f, 0.6f);
		_step = Step.Ready;
		_open.Disabled = _boxes <= 0;
		if (!_open.Disabled) _open.CallDeferred(Control.MethodName.GrabFocus);
	}

	/// <summary>Clicou em abrir: a caixa treme e o pedido vai ao servidor.</summary>
	public async void Begin()
	{
		if (_step != Step.Ready || _boxes <= 0) return;
		_step = Step.Opening;
		_open.Disabled = true;
		Fade(_chrome, 0f);
		FadeLoop(_hum, Silent, 0.25f);
		_stage.Charge();
		_riser.Play();

		(LootPrize prize, string error) = Preview != null ? await Previewed() : await AccountSync.OpenBox(_boxId);
		if (!IsInsideTree()) return;

		if (prize == null)
		{
			// Não abriu: a caixa se acalma e o motivo aparece.
			_riser.Stop();
			_stage.Calm();
			_step = Step.Ready;
			_open.Disabled = false;
			Fade(_chrome, 1f);
			FadeLoop(_hum, -4f, 0.6f);
			Toast.Push(this, error ?? Loc.T("Não foi possível abrir a caixa."), UiTokens.Danger);
			_ = AccountSync.Refresh();
			return;
		}

		_prize = prize;
		_stage.Reveal(prize.Rarity);
	}

	/// <summary>O prêmio da vitrine, depois de uma espera de rede de mentira.</summary>
	private async Task<(LootPrize, string)> Previewed()
	{
		await ToSignal(GetTree().CreateTimer(0.35), SceneTreeTimer.SignalName.Timeout);
		LootPrize prize = Preview();
		prize.BoxesLeft = Mathf.Max(_boxes - 1, 0);
		return (prize, null);
	}

	/// <summary>A caixa abriu: clarão, o estrondo, o som da raridade e o prêmio.</summary>
	private async void OnBurst(int rarity)
	{
		_riser.Stop();
		Sfx.Ui("caixa_abrir");

		Flash(rarity, 0.6f, 0.4f);
		_shake2d = 1f;
		LootPrize prize = _prize;

		await ToSignal(GetTree().CreateTimer(0.16), SceneTreeTimer.SignalName.Timeout);
		if (!IsInsideTree() || prize == null) return;
		_cue.Stream = Exact(RarityCue[rarity]);
		_cue.Play();
		// Do raro para cima, o nome da raridade bate na tela antes do prêmio.
		if (prize.IsItem && rarity >= 2) Slam(UiTokens.RarityNames[rarity], UiTokens.Rarity[rarity]);

		// O prêmio chega junto com o acorde do som da raridade (no lendário,
		// depois de um arpejo mais longo), e com ele o segundo pulso de luz.
		await ToSignal(GetTree().CreateTimer(rarity >= 4 ? 0.56 : 0.34), SceneTreeTimer.SignalName.Timeout);
		if (!IsInsideTree() || _prize != prize) return;
		if (rarity >= 3)
		{
			_stage.Pulse();
			Sfx.Ui("caixa_pulso");
			Flash(rarity, 0.3f, 0.5f);
			_shake2d = 0.7f;
			FadeLoop(_aura, -3f, 1.2f);
		}
		ShowPrize(prize);
	}

	/// <summary>O clarão na tela inteira, na cor da raridade.</summary>
	private void Flash(int rarity, float alpha, float seconds)
	{
		_flash.Color = new Color(UiTokens.Rarity[rarity].Lerp(Colors.White, 0.55f), alpha);
		_flash.CreateTween().TweenProperty(_flash, "color:a", 0f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
	}

	/// <summary>A faixa do alto da tela onde o nome da raridade toca, e onde a linha dele fica nela.</summary>
	private const float SlamStrip = 560f, SlamLine = 88f;

	private VerdictBanner _slam;

	/// <summary>
	/// O nome da raridade no alto da tela, com o golpe do som: a mesma vinheta
	/// do veredito da partida (<see cref="VerdictBanner"/>; Jhon, 11/12: "esses
	/// textos precisam ser melhores também, bem parecido com o de vitória,
	/// derrota e empate") — um clarão, o feixe de luz que rasga a tela e o nome
	/// acendendo do meio para as pontas, em brasa, até assentar na cor da
	/// raridade. Sem o anel de raios: o cartão do prêmio vem logo embaixo.
	/// </summary>
	private void Slam(string text, Color color)
	{
		VerdictBanner.Look look = VerdictBanner.Look.Of(color);
		look.FontSize = 112;
		// As letras mais juntas que no veredito (Jhon, 11/12: "estão muito separadas").
		look.Tracking = 1;
		look.Ring = false;
		look.CenterY = SlamLine / SlamStrip;

		// A vinheta se mede pela altura do retângulo em que está: uma faixa no alto, não a tela toda.
		var strip = new Control { MouseFilter = MouseFilterEnum.Ignore };
		strip.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
		strip.OffsetBottom = SlamStrip;
		_slam = VerdictBanner.Make(Loc.Upper(Loc.T(text)), look);
		strip.AddChild(_slam);
		_prizeLayer.AddChild(strip);

		// O golpe: o som e o tranco quando o nome acende.
		Tween hit = strip.CreateTween();
		hit.TweenInterval(0.17f);
		hit.TweenCallback(Callable.From(() =>
		{
			Sfx.Ui("caixa_titulo");
			_shake2d = Mathf.Max(_shake2d, 0.8f);
		}));
	}

	private async void ShowPrize(LootPrize prize)
	{
		_step = Step.Shown;
		// A conta relida agora: carteira, itens, nível — e as caixas que o nível novo trouxe.
		_ = Reload(prize);

		Color color = UiTokens.Rarity[prize.Rarity];
		VBoxContainer column = UiKit.Column(UiTokens.S4);
		column.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
		column.GrowHorizontal = GrowDirection.Both;
		column.GrowVertical = GrowDirection.Both;
		column.OffsetTop = -128;
		column.OffsetBottom = -128;
		column.MouseFilter = MouseFilterEnum.Ignore;
		_prizeLayer.AddChild(column);

		Control card = Card(prize, color);
		card.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		column.AddChild(card);

		HBoxContainer actions = UiKit.Row(UiTokens.S3);
		actions.Alignment = BoxContainer.AlignmentMode.Center;
		actions.Name = "Actions";
		column.AddChild(actions);
		FillActions(actions, prize);

		// O cartão sai de dentro da caixa: nasce pequeno em cima dela e sobe até o
		// lugar. (Um quadro de espera, invisível: só depois dele o tamanho e o
		// lugar do cartão são os de verdade.)
		column.Modulate = new Color(1, 1, 1, 0);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!IsInsideTree() || !IsInstanceValid(column)) return;
		Vector2 rest = column.Position;
		Vector2 from = _stage.CrateOnScreen() - column.Size / 2f;
		column.PivotOffset = column.Size / 2f;
		column.Position = from;
		column.Scale = new Vector2(0.12f, 0.12f);
		column.Modulate = new Color(1, 1, 1, 0);
		actions.Modulate = new Color(1, 1, 1, 0);

		Tween rise = column.CreateTween().SetParallel();
		rise.TweenProperty(column, "position", rest, 0.5f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		rise.TweenProperty(column, "scale", Vector2.One, 0.5f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
		rise.TweenProperty(column, "modulate:a", 1f, 0.2f);
		rise.Chain().TweenCallback(Callable.From(() =>
		{
			Sfx.Ui("caixa_item");
			actions.CreateTween().TweenProperty(actions, "modulate:a", 1f, UiTokens.Normal);
			if (actions.GetChildCount() > 0 && actions.GetChild(0) is Control first) first.GrabFocus();

			// No lugar, o cartão flutua devagar.
			Tween hover = column.CreateTween().SetLoops();
			hover.TweenProperty(column, "position:y", rest.Y - 7f, 1.3f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
			hover.TweenProperty(column, "position:y", rest.Y, 1.3f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		}));

		// Do épico para cima, faíscas da cor sobem por trás do cartão.
		if (prize.Rarity >= 3)
		{
			CpuParticles2D sparkles = Sparkles(color, prize.Rarity, card.Size);
			sparkles.Position = rest + new Vector2(column.Size.X / 2f, card.Size.Y / 2f);
			_prizeLayer.AddChild(sparkles);
			_prizeLayer.MoveChild(sparkles, 0);
		}
	}

	private static CpuParticles2D Sparkles(Color color, int rarity, Vector2 around)
	{
		var dot = new Gradient();
		dot.SetColor(0, Colors.White);
		dot.SetColor(1, new Color(1f, 1f, 1f, 0f));
		var life = new Gradient();
		life.SetColor(0, new Color(1f, 1f, 1f, 0f));
		life.SetColor(1, new Color(1f, 1f, 1f, 0f));
		life.AddPoint(0.2f, Colors.White);
		life.AddPoint(0.7f, Colors.White);

		return new CpuParticles2D
		{
			Amount = rarity >= 4 ? 90 : 55,
			Lifetime = 2.6,
			Preprocess = 0.6,
			EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
			EmissionRectExtents = around / 2f + new Vector2(40f, 30f),
			Direction = Vector2.Up,
			Spread = 28f,
			Gravity = new Vector2(0f, -26f),
			InitialVelocityMin = 14f,
			InitialVelocityMax = 60f,
			ScaleAmountMin = 0.25f,
			ScaleAmountMax = 0.9f,
			Color = color.Lerp(Colors.White, 0.35f),
			ColorRamp = life,
			Texture = new GradientTexture2D
			{
				Gradient = dot, Width = 24, Height = 24,
				Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f)
			},
			Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
		};
	}

	private async Task Reload(LootPrize prize)
	{
		_boxes = prize.BoxesLeft;
		if (Preview != null) return;
		await AccountSync.Refresh();
		if (!IsInsideTree()) return;
		// Acabaram as deste tipo e há das outras? A próxima é das outras.
		_boxes = Loot.BoxesOf(_boxId) > 0 ? Loot.BoxesOf(_boxId) : Loot.Boxes;
		ShowCount();
		// O nível que o XP da caixa trouxe pode ter dado mais uma: o botão acompanha.
		if (_step == Step.Shown && _prizeLayer.FindChild("Actions", true, false) is HBoxContainer actions) FillActions(actions, prize);
	}

	private void FillActions(HBoxContainer actions, LootPrize prize)
	{
		UiKit.Clear(actions);
		if (_boxes > 0)
		{
			CtaButton again = CtaButton.Make(Loc.F("Abrir outra ({0})", _boxes), CtaKind.Gold, Again, 52, 20);
			again.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			actions.AddChild(again);
		}
		if (prize.IsItem && !prize.Duplicate && !prize.Unknown && LobbyShell.Instance != null)
			actions.AddChild(CtaButton.Make("Ver no inventário", CtaKind.Ghost, () => Close(() => LobbyShell.Instance?.GoInventory(prize.ItemId)), 52, 20));
		// De papel, não só o contorno: por cima do clarão o contorno sumia.
		actions.AddChild(CtaButton.Make("Continuar", CtaKind.Paper, Close, 52, 20));
	}

	/// <summary>Outra caixa: o prêmio some e uma caixa nova cai.</summary>
	private void Again()
	{
		if (_step != Step.Shown) return;
		_step = Step.Arriving;
		_prize = null;
		FadeLoop(_aura, Silent, 0.3f);
		UiKit.Clear(_prizeLayer);
		if (Preview == null && Loot.BoxesOf(_boxId) == 0 && Loot.Boxes > 0)
		{
			// Passa para o outro tipo de caixa: o título e o quadro do canto mudam.
			_boxId = Loot.NextBox;
			_boxes = Loot.BoxesOf(_boxId);
			foreach (Node child in _chrome.GetChildren()) child.QueueFree();
			BuildChrome();
		}
		_open.Disabled = true;
		ShowCount();
		Fade(_chrome, 1f);
		_stage.Drop();
	}

	private void Close() => Close(null);

	private void Close(Action then)
	{
		if (_step is Step.Opening or Step.Closing) return;
		_step = Step.Closing;
		// A vinheta da raridade não segue o Modulate da tela: apaga por conta dela.
		if (IsInstanceValid(_slam)) _slam.Leave(UiTokens.Normal);
		FadeLoop(_aura, Silent, UiTokens.Normal);
		FadeLoop(_hum, Silent, UiTokens.Normal);
		Tween fade = CreateTween();
		fade.TweenProperty(this, "modulate:a", 0f, UiTokens.Normal);
		fade.TweenCallback(Callable.From(() =>
		{
			_closed?.Invoke();
			then?.Invoke();
			QueueFree();
		}));
	}

	private static void Fade(Control control, float alpha) =>
		control.CreateTween().TweenProperty(control, "modulate:a", alpha, UiTokens.Normal);

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
		if (key.Keycode == Key.Escape)
		{
			Close();
			GetViewport().SetInputAsHandled();
		}
		else if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter && _step == Step.Ready)
		{
			Begin();
			GetViewport().SetInputAsHandled();
		}
	}

	// ------------------------------------------------------------------ o cartão do prêmio

	private Control Card(LootPrize prize, Color color)
	{
		CatalogItem item = prize.Catalogued;

		var card = new PanelContainer { CustomMinimumSize = new Vector2(460, 0), MouseFilter = MouseFilterEnum.Ignore };
		StyleBoxFlat box = UiTheme.Box(new Color(0.025f, 0.035f, 0.06f, 0.94f), color, 2, UiTokens.RadiusPanel, 0, 0);
		// O halo da raridade em volta do cartão.
		box.ShadowColor = new Color(color, 0.55f);
		box.ShadowSize = 46 + 10 * prize.Rarity;
		card.AddThemeStyleboxOverride("panel", box);

		// O halo respira.
		int halo = box.ShadowSize;
		Tween pulse = card.CreateTween().SetLoops();
		pulse.TweenMethod(Callable.From<float>(v => box.ShadowSize = Mathf.RoundToInt(v)), (float)halo, halo * 1.45f, 0.9f).SetTrans(Tween.TransitionType.Sine);
		pulse.TweenMethod(Callable.From<float>(v => box.ShadowSize = Mathf.RoundToInt(v)), halo * 1.45f, (float)halo, 0.9f).SetTrans(Tween.TransitionType.Sine);

		VBoxContainer column = UiKit.Column(0);
		card.AddChild(column);

		// A faixa de cima: a raridade (ou o que é), na cor dela.
		var band = new PanelContainer();
		band.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(color, 0.22f), default, 0, 0, UiTokens.S4, UiTokens.S2));
		HBoxContainer bandRow = UiKit.Row(UiTokens.S2);
		band.AddChild(bandRow);
		Label rarity = UiKit.Text(Loc.Upper(Loc.T(prize.IsItem ? UiTokens.RarityNames[prize.Rarity] : prize.Kind == LootPrize.Xp ? "Experiência" : "Cash")), "Subtitle", color);
		rarity.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
		rarity.AddThemeFontOverride("font", UiFonts.Tag);
		bandRow.AddChild(rarity);
		bandRow.AddChild(UiKit.Spacer());
		if (prize.Pity) bandRow.AddChild(UiKit.Chip("Garantia", color));
		column.AddChild(band);

		// A arte: a peça sobre o fundo de vitrine da raridade, ou a moeda.
		var art = new Control { CustomMinimumSize = new Vector2(460, 210), MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
		art.AddChild(UiKit.Fill(ItemBackdrop.Make(color, prize.IsItem ? prize.Rarity : Mathf.Max(prize.Rarity, 2), seedFrom: prize.ItemId ?? prize.Kind)));
		if (item != null)
		{
			WeaponArt photo = UiKit.Fill(WeaponArt.Make(item.Id, new Vector2(400, 180), dim: prize.Duplicate, showcase: true));
			photo.OffsetLeft = photo.OffsetTop = UiTokens.S4;
			photo.OffsetRight = photo.OffsetBottom = -UiTokens.S4;
			art.AddChild(photo);
		}
		else
		{
			var center = UiKit.Fill(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore });
			// Item que o jogo não conhece e não virou Cash: o ícone do inventário, não a moeda.
			bool cash = prize.Kind == LootPrize.Cash || prize.Duplicate;
			center.AddChild(Icon.Make(cash ? IconKind.Presa : prize.IsItem ? IconKind.Inventory : IconKind.Star, 120,
				cash ? CurrencyLabel.ColorOf(Currency.Presas) : color));
			art.AddChild(center);
		}
		column.AddChild(art);

		// Um reflexo que varre o cartão em diagonal de tempos em tempos.
		var sheen = new ColorRect { Color = Colors.White, MouseFilter = MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = SheenCode } } };
		((ShaderMaterial)sheen.Material).SetShaderParameter("tint", color);
		card.AddChild(sheen);

		MarginContainer margin = UiKit.Margin(UiTokens.S4, UiTokens.S3, UiTokens.S4, UiTokens.S4);
		VBoxContainer text = UiKit.Column(UiTokens.S1);
		margin.AddChild(text);
		column.AddChild(margin);

		if (prize.Unknown && !prize.Duplicate)
		{
			// O item saiu e está na conta, mas este jogo não o conhece (versão
			// antiga, ou item criado no painel): diz o que saiu. Antes caía na
			// conta de Cash aqui embaixo e mostrava "+0 Cash" (Jhon, 11/12:
			// "relataram ter ganho 0 cash como item raro").
			Label unknown = UiKit.Wrapped(UiKit.Text(prize.ShownName, "Title", UiTokens.TextPrimary));
			unknown.HorizontalAlignment = HorizontalAlignment.Center;
			unknown.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			text.AddChild(unknown);
			string kind = string.IsNullOrWhiteSpace(prize.ItemType) ? Loot.Term(prize.Days) : $"{Loc.T(prize.ItemType)}  ·  {Loot.Term(prize.Days)}";
			Label about = UiKit.Wrapped(UiKit.Text(kind, "Muted"));
			about.HorizontalAlignment = HorizontalAlignment.Center;
			about.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			text.AddChild(about);
			Label update = UiKit.Wrapped(UiKit.Text(Loc.T("Já está na sua conta. Atualize o jogo para ver e usar."), "Caption", UiTokens.Warning));
			update.HorizontalAlignment = HorizontalAlignment.Center;
			update.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			text.AddChild(update);
			return card;
		}

		if (item != null && !prize.Duplicate)
		{
			// O nome do prêmio quebra linha: o cartão não alarga com ele.
			Label name = UiKit.Wrapped(UiKit.Text(item.Name, "Title", UiTokens.TextPrimary));
			name.HorizontalAlignment = HorizontalAlignment.Center;
			name.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			text.AddChild(name);
			Label term = UiKit.Wrapped(UiKit.Text(item.Consumable ? item.Type : $"{item.Type}  ·  {Loot.Term(prize.Days)}", "Muted"));
			term.HorizontalAlignment = HorizontalAlignment.Center;
			term.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
			text.AddChild(term);
			return card;
		}

		// Cash ou XP (e o Cash do item repetido): o número conta até o valor.
		string unit = prize.Kind == LootPrize.Xp ? "XP" : "Cash";
		Label amount = UiKit.Text("+0", "Display", prize.Kind == LootPrize.Xp ? color : CurrencyLabel.ColorOf(Currency.Presas));
		amount.HorizontalAlignment = HorizontalAlignment.Center;
		amount.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
		text.AddChild(amount);
		Tween count = Motion.Count(amount, 0, prize.Amount, value =>
		{
			amount.Text = $"+{UiTokens.Thousands((long)Math.Round(value))} {unit}";
			Tick();
		}, 0.9f);
		count.SetParallel(false);
		count.TweenCallback(Callable.From(() => Motion.Pop(amount, 1.25f)));

		// (Sem item que sirva na raridade, o servidor manda Cash, não item: a
		// faixa diz Cash e o valor é o da raridade.)
		string note = prize.IsItem && prize.Duplicate
			? Loc.F("Você já tem {0} para sempre: virou Cash.", prize.ShownName)
			: prize.Kind == LootPrize.Xp ? Loc.T("Direto para o seu nível.") : Loc.T("Direto para a sua carteira.");
		Label line = UiKit.Wrapped(UiKit.Text(note, "Muted"));
		line.HorizontalAlignment = HorizontalAlignment.Center;
		line.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
		text.AddChild(line);
		return card;
	}

	private const string SheenCode = @"
shader_type canvas_item;
render_mode blend_add;
uniform vec4 tint : source_color = vec4(1.0);
void fragment() {
	float phase = fract(TIME / 3.2);
	float d = (UV.x * 0.8 + UV.y * 0.5) - (phase * 3.0 - 0.8);
	float band = smoothstep(0.16, 0.0, abs(d)) * 0.5 + smoothstep(0.035, 0.0, abs(d + 0.13)) * 0.6;
	COLOR = vec4(mix(vec3(1.0), tint.rgb, 0.45) * band * 0.5, 1.0);
}";

	/// <summary>O tique da contagem: no máximo um a cada 55 ms, para não virar zumbido.</summary>
	private void Tick()
	{
		double now = Time.GetTicksMsec() / 1000.0;
		if (now - _lastTick < 0.055) return;
		_lastTick = now;
		Sfx.Ui("caixa_moeda", -5f);
	}
}
