using Godot;
using System.Collections.Generic;

/// <summary>
/// Campo de teste das habilidades do lobo (descartável; Jhon, 08/12: "crie uma
/// cena com ultimate infinita e inimigos parados sem atirar para eu testar
/// essas habilidades" e "coloque um seletor de personagem para eu mudar entre
/// Eve Winter, Barut e Eve"; e o Barut Darkness, de fogo, na F7, 11/12). Abra <c>scenes/debug/vitrine_gelo.tscn</c> e rode
/// (F6), ou <c>godot --path . res://src/scenes/debug/vitrine_gelo.tscn</c>.
///
/// É o campo de treino sem os bots, os bonecos e as paredes, com um chão
/// grande, e:
///
/// - **o especial (Q) sem fim**: sempre pronto e sem gastar
///   (<see cref="Weapon.SpecialFree"/>), e WP cheio para virar lobo quando
///   quiser — o jogador já entra de lobo;
/// - **inimigos parados, que não atiram**: bonecos de rede
///   (<see cref="Bot.Remote"/>) do outro time, que ninguém move. Levam o gelo
///   como numa partida (a crosta, as lascas nos pés, o arrepio) e não morrem.
///   Ficam em volta de onde o jogador nasce (para o Q), numa fila perto, num
///   grupo junto (para ver a área da bola) e sozinhos a 30, 50 e 70 m (para o
///   alcance). A placa em cima de cada um diz a distância;
/// - **o seletor de personagem**: F1 Eve Winter, F2 Eve, F3 Barut. A cena
///   recomeça com ele (o corpo monta o modelo ao nascer), e os inimigos são
///   sempre do outro time;
/// - **B** troca de arma (Shift+B volta): passa pelos seus quatro conjuntos e
///   depois por toda arma do jogo, sem KP e sem ter o item no inventário
///   (Jhon, 08/12: "deixa todos os conjuntos livres, mesmo o item fora do
///   inventário" e "trocar facilmente de arma apertando B");
/// - **F4** dá a bola de gelo carregada sem precisar uivar (só a Eve Winter),
///   **F5** troca os inimigos entre humanos e lobos e **F6** mostra o gelo e o
///   escudo como os de um inimigo (avermelhados).
/// </summary>
public partial class VitrineGelo : Node3D
{
	[Export] public PackedScene Field = GD.Load<PackedScene>("res://src/scenes/treino.tscn");
	[Export] public PackedScene Puppet = GD.Load<PackedScene>("res://src/scenes/bot.tscn");

	private static readonly (string Title, string Skin)[] Cast =
	{
		("Eve Winter", "res://src/assets/personagens/eve_winter/personagem.tres"),
		("Eve", "res://src/assets/personagens/eve/personagem.tres"),
		("Barut", "res://src/assets/personagens/barut/personagem.tres"),
		// O lobo de fogo (11/12), na F7: o F4 a F6 já eram de outra coisa.
		("Barut Darkness", "res://src/assets/personagens/barut_darkness/personagem.tres"),
	};

	/// <summary>Quem o jogador é, e a forma dos inimigos: ficam de uma
	/// rodada da cena para a outra (ela recomeça ao trocar de personagem).</summary>
	private static int _who;
	private static bool _wolves;

	private sealed class Target
	{
		public Bot Body;
		public Vector3 At;
		public float Yaw;
	}

	private readonly List<Target> _targets = new();
	private Player _player;
	private Weapon _weapon;
	private FormController _form;
	private int _enemyTeam;
	private double _clock, _toWolf = 0.6;
	private int _key = -1;
	private Label _help, _kitLabel;

	/// <summary>As armas da tecla B: os conjuntos do jogador como estão salvos
	/// (sem conferir o que ele tem nem o que custa), e depois cada primária e
	/// cada pistola do jogo. O que está na mão fica de uma rodada da cena para
	/// a outra.</summary>
	private readonly List<LoadoutSet> _kits = new();
	private static int _kit = -1;
	private bool _bDown;

	public override void _Ready()
	{
		Node field = Field.Instantiate();
		// Sem os bots, os bonecos e o menu do nível deles (tirado antes de
		// entrar no jogo: ele pausa ao entrar), e sem as paredes e a caixa.
		foreach (string name in new[] { "Bots", "Dummies", "Menu", "Walls", "Box" })
			field.GetNodeOrNull(name)?.Free();

		// O personagem e o time, antes de o corpo entrar na árvore: ele monta
		// o modelo ao nascer.
		var skin = GD.Load<CharacterSkin>(Cast[_who].Skin);
		_player = field.GetNodeOrNull<Player>("Player");
		if (_player != null && skin != null)
		{
			_player.Character = skin;
			if (_player.GetNodeOrNull<Health>("Health") is Health health) health.Team = skin.Team;
		}
		_enemyTeam = skin != null && skin.Team == Teams.Orange ? Teams.Blue : Teams.Orange;

		AddChild(field);
		AddFloor();
		BuildHelp();
		ProcessMode = ProcessModeEnum.Always;
		GetTree().Paused = false;
		CallDeferred(MethodName.Populate);
	}

	/// <summary>Um chão grande por baixo do treino: a bola vai a 80 m.</summary>
	private void AddFloor()
	{
		var floor = new StaticBody3D { Name = "ChaoDoTeste", CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(0f, -0.52f, 0f) };
		floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(260f, 1f, 260f) } });
		floor.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3(260f, 1f, 260f) },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.34f, 0.36f, 0.4f), Roughness = 0.9f },
		});
		AddChild(floor);
	}

	private void Populate()
	{
		if (_player == null || !IsInstanceValid(_player)) return;
		_weapon = _player.GetNodeOrNull<Weapon>("Weapon");
		_form = _player.GetNodeOrNull<FormController>("FormController");
		if (_weapon != null) _weapon.SpecialFree = true;
		BuildKits();
		if (_kit >= 0) EquipKit(_kit);

		Vector3 origin = _player.GlobalPosition with { Y = 0f };
		Vector3 forward = (-_player.GlobalBasis.Z) with { Y = 0f };
		forward = forward.Normalized();
		Vector3 right = forward.Cross(Vector3.Up).Normalized();

		// Em volta de onde se nasce, a 4,5 m: dentro do círculo do Q (6 m).
		for (int k = 0; k < 5; k++)
		{
			float angle = Mathf.DegToRad(110f + 35f * k);
			Add(origin + (forward * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * 4.5f, origin);
		}
		// Um logo fora do círculo, para ver quem a barreira deixa de fora.
		Add(origin - forward * 7.5f + right * 2f, origin);
		// A fila perto, a 10 m: o tiro em um, o que pega nos vizinhos.
		for (int k = -1; k <= 1; k++) Add(origin + forward * 10f + right * (k * 2.4f), origin);
		// O grupo junto, a 18 m: seis numa roda de 2,5 m (a área da bola é de 3,5 m).
		for (int k = 0; k < 6; k++)
		{
			float angle = Mathf.Tau * k / 6f;
			Add(origin + forward * 18f + (forward * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * 2.5f, origin);
		}
		// O alcance: sozinhos a 30, 50 e 70 m (a bola vai a 80).
		foreach (float far in new[] { 30f, 50f, 70f }) Add(origin + forward * far - right * 5f, origin);
	}

	private void Add(Vector3 at, Vector3 origin)
	{
		var body = Puppet.Instantiate<Bot>();
		body.Name = "Alvo" + _targets.Count;
		body.Team = _enemyTeam;
		body.Remote = true;
		AddChild(body);
		at.Y = 0.9f;
		body.GlobalPosition = at;

		Vector3 look = origin - at;
		float distance = new Vector2(look.X, look.Z).Length();
		AddChild(new Label3D
		{
			Text = $"{distance:0} m",
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.004f,
			OutlineSize = 10,
			NoDepthTest = true,
			Position = at + Vector3.Up * 1.5f,
		});
		_targets.Add(new Target { Body = body, At = at, Yaw = Mathf.Atan2(-look.X, -look.Z) });
	}

	private void BuildKits()
	{
		_kits.Clear();
		// Os conjuntos salvos, como estão: sem o filtro do que o jogador tem.
		foreach (LoadoutSet saved in Profile.Sets)
			if (Arsenal.Get(saved.Primary) != null && Arsenal.Get(saved.Secondary) != null) _kits.Add(saved.Clone());
		// Toda primária do jogo, com a pistola comum e a granada.
		foreach (string id in Arsenal.Primaries)
			if (Arsenal.Get(id) != null)
				_kits.Add(new LoadoutSet { Name = "Arma", Primary = id, Secondary = Arsenal.DefaultSecondary, Utilities = new List<string> { Arsenal.GrenadeId } });
		// E cada pistola, com a primária comum.
		foreach (string id in Arsenal.Secondaries)
			if (Arsenal.Get(id) != null)
				_kits.Add(new LoadoutSet { Name = "Pistola", Primary = Arsenal.DefaultPrimary, Secondary = id, Utilities = new List<string> { Arsenal.GrenadeId } });
		if (_kit >= _kits.Count) _kit = -1;
		ShowKit();
	}

	/// <summary>Põe o conjunto <paramref name="index"/> na mão, de graça e sem
	/// conferir o inventário (a arma é a do jogo, tenha o jogador o item ou não).</summary>
	private void EquipKit(int index)
	{
		if (_weapon == null || !IsInstanceValid(_weapon) || _kits.Count == 0) return;
		_kit = ((index % _kits.Count) + _kits.Count) % _kits.Count;
		_weapon.Equip(_kits[_kit]);
		ShowKit();
	}

	private void ShowKit()
	{
		if (_kitLabel == null || !IsInstanceValid(_kitLabel)) return;
		if (_kit < 0 || _kit >= _kits.Count)
		{
			_kitLabel.Text = "Na mão: a do jogo";
			return;
		}
		LoadoutSet kit = _kits[_kit];
		string guns = Arsenal.NameOf(kit.Primary) + " + " + Arsenal.NameOf(kit.Secondary)
			+ (kit.HasSecondPrimary ? " + " + Arsenal.NameOf(kit.Primary2) : "");
		_kitLabel.Text = $"Na mão ({_kit + 1}/{_kits.Count}): {kit.Name} — {guns}";
	}

	public override void _PhysicsProcess(double delta)
	{
		// Os alvos, parados onde estão, de arma na mão ou de lobo, sempre vivos.
		foreach (Target t in _targets)
		{
			if (!IsInstanceValid(t.Body)) continue;
			t.Body.RemoteUpdate(t.At, Vector3.Zero, t.Yaw, 0f, true, _wolves ? Form.Wolf : Form.Human, Slot.Primary, "ak74", "deagle", 200f, 200f, 0f, 0f, false);
			t.Body.RemoteMotion(false, false, false, false, false);
			t.Body.RemoteGear(30, false, 2, 0f, 0f);
		}

		if (_form == null || !IsInstanceValid(_form)) return;
		// WP sempre cheio e sem espera: vira lobo quando quiser.
		_clock -= delta;
		if (_clock <= 0)
		{
			_clock = 0.5;
			_form.AddWp(_form.MaxWp);
			if (_form.Current == Form.Human) _form.ResetWolfClock();
		}
		// Entra de lobo.
		if (_toWolf > 0 && (_toWolf -= delta) <= 0 && _form.Current == Form.Human) _form.ToggleForm();
	}

	public override void _Process(double delta)
	{
		int key = Input.IsPhysicalKeyPressed(Key.F1) ? 0 : Input.IsPhysicalKeyPressed(Key.F2) ? 1 : Input.IsPhysicalKeyPressed(Key.F3) ? 2
			: Input.IsPhysicalKeyPressed(Key.F4) ? 3 : Input.IsPhysicalKeyPressed(Key.F5) ? 4 : Input.IsPhysicalKeyPressed(Key.F6) ? 5
			: Input.IsPhysicalKeyPressed(Key.F7) ? 6 : -1;
		if (key >= 0 && key != _key)
		{
			int who = key <= 2 ? key : key == 6 ? 3 : -1;
			if (who >= 0 && who != _who)
			{
				// Outro personagem: a cena recomeça com ele.
				_who = who;
				GetTree().ReloadCurrentScene();
				return;
			}
			if (key == 3 && _weapon != null && IsInstanceValid(_weapon)) _weapon.GrantIceShot();
			if (key == 4) _wolves = !_wolves;
			// O gelo e o escudo na cor do inimigo (avermelhados): a cena recomeça para tudo nascer na cor.
			if (key == 5)
			{
				IceFx.TestAsFoe = !IceFx.TestAsFoe;
				GetTree().ReloadCurrentScene();
				return;
			}
		}
		_key = key;

		// B: a próxima arma (com Shift, a anterior).
		bool b = Input.IsPhysicalKeyPressed(Key.B);
		if (b && !_bDown && _kits.Count > 0)
			EquipKit(_kit < 0 ? (Input.IsPhysicalKeyPressed(Key.Shift) ? _kits.Count - 1 : 0) : _kit + (Input.IsPhysicalKeyPressed(Key.Shift) ? -1 : 1));
		_bDown = b;
	}

	private void BuildHelp()
	{
		var layer = new CanvasLayer { Layer = 20, Name = "AjudaDoTeste" };
		var panel = new PanelContainer { Position = new Vector2(16f, 150f), MouseFilter = Control.MouseFilterEnum.Ignore };
		var box = new StyleBoxFlat { BgColor = new Color(0.04f, 0.06f, 0.1f, 0.72f) };
		box.SetCornerRadiusAll(8);
		box.SetContentMarginAll(12f);
		panel.AddThemeStyleboxOverride("panel", box);
		var lines = new List<string> { "TESTE DAS HABILIDADES DO LOBO", "" };
		for (int k = 0; k < Cast.Length; k++) lines.Add($"{(k == _who ? "▶" : "   ")} F{(k < 3 ? k + 1 : 7)}  {Cast[k].Title}");
		lines.AddRange(new[]
		{
			"",
			"Q   ultimate (sem fim)",
			"R segurado   uivo: escudo e a bola (de gelo ou de fogo)",
			"Botão direito segurado   mira; soltar lança",
			"B   próxima arma (Shift+B volta): conjuntos e armas livres, só aparecem de humano",
			"F4   bola carregada sem uivar (Eve Winter, Barut Darkness)",
			"F5   inimigos humanos / lobos",
			$"F6   ver o gelo e o escudo como os de um inimigo: {(IceFx.TestAsFoe ? "LIGADO" : "desligado")}",
		});
		_help = new Label { Text = string.Join("\n", lines), MouseFilter = Control.MouseFilterEnum.Ignore };
		_help.AddThemeFontSizeOverride("font_size", 17);
		_kitLabel = new Label { Text = "Na mão: a do jogo", MouseFilter = Control.MouseFilterEnum.Ignore };
		_kitLabel.AddThemeFontSizeOverride("font_size", 17);
		_kitLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.85f, 1f));
		var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		column.AddChild(_help);
		column.AddChild(_kitLabel);
		panel.AddChild(column);
		layer.AddChild(panel);
		AddChild(layer);
	}
}
