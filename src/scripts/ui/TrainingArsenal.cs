using Godot;
using System.Collections.Generic;

/// <summary>
/// O arsenal livre do campo de treino (Jhon, 12/12: "libere para eu pegar qualquer
/// arma"): a tecla B abre uma tela com todas as armas do jogo — as primárias, as
/// secundárias, as armas brancas e as granadas, com as versões —, e um clique põe a
/// arma na mão na hora, sem custo e sem precisar ter. É para testar armas e
/// animações; na partida a escolha continua sendo o conjunto, pago no renascer
/// (<see cref="LoadoutMenu"/>).
///
/// A escolha vale até sair do treino: morrer e renascer com um conjunto do perfil
/// põe de novo o que foi escolhido aqui. Clicar na granada escolhida tira a granada.
/// Pausa o treino enquanto está aberta, como o menu de dificuldade, e só abre com o
/// jogador vivo e nenhum outro menu na tela. Só existe em <c>treino.tscn</c>.
/// </summary>
public partial class TrainingArsenal : CanvasLayer
{
	/// <summary>A tecla que abre e fecha (a do menu de compra do CS; o B saiu do
	/// "soltar arma" em 18/11 e ficou livre).</summary>
	[Export] public Key OpenKey = Key.B;

	private const int Columns = 7;
	private static readonly Vector2 ArtSize = new(150, 58);

	private Control _root;
	private bool _open;
	private Weapon _weapon;
	private Health _health;
	private FormController _form;

	// A escolha (nulo: ainda não escolheu nada aqui; a granada nula é "sem granada").
	private bool _chosen;
	private string _primary, _secondary, _melee, _grenade;
	private readonly Dictionary<string, Button> _buttons = new();

	public override void _Ready()
	{
		Layer = 11;
		ProcessMode = ProcessModeEnum.Always;

		Node player = Groups.LocalPlayer(GetTree());
		if (player == null) return;
		_weapon = player.GetNode<Weapon>("Weapon");
		_health = player.GetNode<Health>("Health");
		_form = player.GetNode<FormController>("FormController");
		_health.Respawned += OnRespawned;

		Build();
	}

	public override void _Input(InputEvent @event)
	{
		if (_root == null) return;
		bool key = @event is InputEventKey { Pressed: true, Echo: false } press && press.PhysicalKeycode == OpenKey;
		if (_open && (key || @event.IsActionPressed("menu")))
		{
			Close();
			GetViewport().SetInputAsHandled();
			return;
		}
		// Só por cima do jogo: morto, a tela de conjunto é a do renascer; com outro menu
		// aberto (o de dificuldade pausa o treino), este espera.
		if (!key || _open || UiState.AnyOpen || GetTree().Paused || _health.IsDead) return;
		Open();
		GetViewport().SetInputAsHandled();
	}

	private void Open()
	{
		if (!_chosen)
		{
			_primary = _weapon.PrimaryDef?.Id ?? Arsenal.DefaultPrimary;
			_secondary = _weapon.SecondaryDef?.Id ?? Arsenal.DefaultSecondary;
			_melee = _weapon.MeleeId;
			_grenade = _weapon.MaxGrenades > 0 ? _weapon.GrenadeModelId : null;
		}
		Mark();
		Show(true);
	}

	private void Close() => Show(false);

	/// <summary>Na tela e com o treino pausado, ou fora dela e o jogo andando (o cursor
	/// solto só enquanto algum menu está aberto: <see cref="UiState"/>).</summary>
	private void Show(bool on)
	{
		_open = _root.Visible = on;
		GetTree().Paused = on;
		if (on) UiState.Push();
		else UiState.Pop();
	}

	/// <summary>Uma arma escolhida: entra na mão já, com o pente e a reserva cheios.</summary>
	private void Choose(Slot slot, string id)
	{
		switch (slot)
		{
			case Slot.Primary: _primary = id; break;
			case Slot.Secondary: _secondary = id; break;
			case Slot.Knife: _melee = id; break;
			case Slot.Grenade: _grenade = _grenade == id ? null : id; break;
		}
		_chosen = true;
		Apply();
		// A arma escolhida na mão (o lobo continua lobo: ela espera ele voltar a humano).
		if (!_form.IsWolf && (slot != Slot.Grenade || _grenade != null)) _weapon.SelectSlot(slot);
		Mark();
		Sfx.Ui("ui_clique");
	}

	private void Apply()
	{
		var set = new LoadoutSet { Name = "Arsenal livre", Primary = _primary, Secondary = _secondary, Melee = _melee };
		if (_grenade != null) set.Utilities.Add(_grenade);
		_weapon.Equip(set);
	}

	/// <summary>Renasceu com um conjunto do perfil: põe de volta o que foi escolhido aqui
	/// (no quadro seguinte, depois de a tela de conjunto equipar o dela).</summary>
	private void OnRespawned()
	{
		if (_chosen) Callable.From(Apply).CallDeferred();
	}

	// ------------------------------------------------------------------ a tela

	private void Build()
	{
		_root = UiTheme.Apply(UiKit.Fill(new ColorRect { Color = UiTokens.Bg, Material = HudStyle.Backdrop(0.78f) }));
		_root.MouseFilter = Control.MouseFilterEnum.Stop;
		AddChild(_root);

		var scroll = UiKit.Fill(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
		_root.AddChild(scroll);
		var center = new CenterContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		scroll.AddChild(center);
		MarginContainer margin = UiKit.Margin(UiTokens.S6);
		center.AddChild(margin);
		VBoxContainer box = UiKit.Column(UiTokens.S4);
		margin.AddChild(box);

		HBoxContainer head = UiKit.Row(UiTokens.S4);
		VBoxContainer titles = UiKit.Column(0);
		titles.AddChild(UiKit.Text("Arsenal livre", "Title"));
		titles.AddChild(UiKit.Text("Só no treino: qualquer arma, sem custo. Clique e ela vai para a mão. B ou Esc fecha.", "Muted"));
		head.AddChild(titles);
		head.AddChild(UiKit.Spacer());
		head.AddChild(UiKit.Button("Fechar", ButtonKind.Secondary, Close));
		box.AddChild(head);

		Section(box, "PRIMÁRIA", Slot.Primary, Arsenal.Primaries, allowNone: false);
		Section(box, "SECUNDÁRIA", Slot.Secondary, Arsenal.Secondaries, allowNone: false);
		Section(box, "ARMA BRANCA", Slot.Knife, Arsenal.Knives, allowNone: false);
		Section(box, "GRANADA (clique de novo para tirar)", Slot.Grenade, Arsenal.Grenades, allowNone: true);

		_root.Visible = false;
	}

	private void Section(VBoxContainer box, string title, Slot slot, string[] ids, bool allowNone)
	{
		box.AddChild(UiKit.Caption(title, UiTokens.Accent));
		var grid = new GridContainer { Columns = Columns };
		grid.AddThemeConstantOverride("h_separation", UiTokens.S2);
		grid.AddThemeConstantOverride("v_separation", UiTokens.S2);
		box.AddChild(grid);
		var group = new ButtonGroup { AllowUnpress = allowNone };
		foreach (string id in ids)
		{
			var button = new Button
			{
				ToggleMode = true,
				ButtonGroup = group,
				CustomMinimumSize = new Vector2(ArtSize.X + 2 * UiTokens.S2, ArtSize.Y + 34),
				MouseDefaultCursorShape = Control.CursorShape.PointingHand,
				FocusMode = Control.FocusModeEnum.None
			};
			VBoxContainer face = UiKit.Column(2);
			face.MouseFilter = Control.MouseFilterEnum.Ignore;
			UiKit.Fill(face);
			button.AddChild(face);
			face.AddChild(WeaponArt.Make(id, ArtSize));
			Label name = UiKit.Truncated(Loc.T(Catalog.NameOf(id)), "Caption");
			name.HorizontalAlignment = HorizontalAlignment.Center;
			face.AddChild(name);
			string chosen = id;
			button.Pressed += () => Choose(slot, chosen);
			grid.AddChild(button);
			_buttons[Tag(slot, id)] = button;
		}
	}

	/// <summary>Acende o que está escolhido em cada seção.</summary>
	private void Mark()
	{
		foreach (var (key, button) in _buttons)
		{
			bool on = key == Tag(Slot.Primary, _primary) || key == Tag(Slot.Secondary, _secondary)
				|| key == Tag(Slot.Knife, _melee) || (_grenade != null && key == Tag(Slot.Grenade, _grenade));
			button.SetPressedNoSignal(on);
		}
	}

	private static string Tag(Slot slot, string id) => $"{(int)slot}:{id}";
}
