using Godot;
using System.Collections.Generic;

/// <summary>
/// Fotos do poder de fogo (descartável; 11/12): o campo de treino sem jogador, um lobo do Barut Darkness
/// (boneco de rede, com o personagem dele) e inimigos humanos parados, e cada efeito do <see cref="FireFx"/>
/// posto à mão, um de cada vez, com o tempo parado na hora da foto. Sem tela de jogo de verdade: ninguém
/// pega o mouse nem o teclado. Abra <c>scenes/debug/fotos_fogo.tscn -- --fotos=pasta</c>; sem
/// <c>--fotos</c>, a cena fica de pé com tudo em laço, para olhar no editor.
/// <c>--parte=bracos|bola|resto</c> tira só uma parte das fotos, e <c>--elemento=gelo</c> põe o lobo da Eve
/// Winter e os efeitos de gelo nas mesmas câmeras (para pôr a bola de fogo ao lado da de gelo).
/// </summary>
public partial class FotosFogo : Node3D
{
	[Export] public PackedScene Field = GD.Load<PackedScene>("res://src/scenes/treino.tscn");
	[Export] public PackedScene Puppet = GD.Load<PackedScene>("res://src/scenes/bot.tscn");

	private const string Darkness = "res://src/assets/personagens/barut_darkness/personagem.tres";
	private const string Winter = "res://src/assets/personagens/eve_winter/personagem.tres";

	private string _part = "tudo";
	private bool _ice, _aiming;
	private float _shield;

	private string _photos;
	private Camera3D _camera;
	private Bot _wolf;
	private readonly List<Bot> _foes = new();
	private Vector3 _origin;
	private bool _howling, _charged;

	public override void _Ready()
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
		{
			if (arg.StartsWith("--fotos=")) _photos = arg["--fotos=".Length..];
			if (arg.StartsWith("--parte=")) _part = arg["--parte=".Length..];
			if (arg == "--elemento=gelo") _ice = true;
		}
		PhotoBooth.Field(this, Field);
		CallDeferred(MethodName.Build);
	}

	private void Build()
	{
		_origin = new Vector3(0f, 0f, 0f);
		var skin = GD.Load<CharacterSkin>(_ice ? Winter : Darkness);
		_wolf = Puppet.Instantiate<Bot>();
		_wolf.Name = "LoboDeFogo";
		_wolf.Team = Teams.Orange;
		_wolf.Remote = true;
		_wolf.Character = skin;
		if (_wolf.GetNodeOrNull<CharacterAnimator>("Human") is CharacterAnimator human) human.ModelOverride = skin.HumanModel;
		if (_wolf.GetNodeOrNull<WolfVisual>("WolfVisual") is WolfVisual wolf) wolf.ModelOverride = skin.WolfModel;
		AddChild(_wolf);
		_wolf.GlobalPosition = _origin + Vector3.Up * 0.9f;

		for (int k = 0; k < 3; k++)
		{
			var foe = Puppet.Instantiate<Bot>();
			foe.Name = "Inimigo" + k;
			foe.Team = Teams.Blue;
			foe.Remote = true;
			AddChild(foe);
			foe.GlobalPosition = new Vector3(-3f + k * 3f, 0.9f, -9f);
			_foes.Add(foe);
		}
		_camera = new Camera3D { Fov = 55f, Current = true };
		AddChild(_camera);
		if (_photos != null) Photograph();
		else Loop();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_wolf == null || !IsInstanceValid(_wolf)) return;
		// (sem escudo nas fotos dos braços e da bola: a casca dele fica na frente do que se quer ver)
		_wolf.RemoteUpdate(_origin + Vector3.Up * 0.9f, Vector3.Zero, Mathf.Pi, 0f, true, Form.Wolf, Slot.Primary, "ar15", "deagle", 300f, 300f, _shield, 100f, false);
		_wolf.RemoteMotion(false, false, _howling, false, false, _aiming);
		if (_wolf.GetNodeOrNull<Weapon>("Weapon") is Weapon w) w.RemoteIceReady = _charged;
		for (int k = 0; k < _foes.Count; k++)
		{
			Bot foe = _foes[k];
			if (!IsInstanceValid(foe)) continue;
			foe.RemoteUpdate(new Vector3(-3f + k * 3f, 0.9f, -9f), Vector3.Zero, 0f, 0f, true, Form.Human, Slot.Primary, "ak74", "deagle", 200f, 200f, 0f, 0f, false);
			foe.RemoteGear(30, false, 2, 0f, 0f);
		}
	}

	private Node World => this;

	private async void Loop()
	{
		while (IsInsideTree())
		{
			_charged = true;
			Look(new Vector3(4f, 2.2f, -5f), _origin + Vector3.Up * 1.1f);
			await Wait(2.5);
			FireFx.Ball(World, _origin + new Vector3(0f, 1.3f, -1f), new Vector3(0f, 1f, -9f), 0.15f);
			await Wait(1.5);
			FireFx.Area(World, new Vector3(0f, 0f, -9f));
			await Wait(6);
		}
	}

	private void Look(Vector3 from, Vector3 to)
	{
		_camera.LookAtFromPosition(from, to, Vector3.Up);
	}

	private System.Threading.Tasks.Task Wait(double seconds) => PhotoBooth.Wait(this, seconds);

	private System.Threading.Tasks.Task Shot(string name) => PhotoBooth.Shot(this, $"{_photos}/{name}.png");

	private async void Photograph()
	{
		DirAccess.MakeDirRecursiveAbsolute(_photos);
		await Wait(2.0);
		if (_part == "labareda") await Tongues();
		if (_part is "tudo" or "bracos") await Arms();
		if (_part is "tudo" or "bola") await BallShots();
		if (_part is "tudo" or "resto") await Rest();
		GetTree().Quit();
	}

	private string Tag => _ice ? "gelo" : "fogo";

	/// <summary>Só a labareda (fogo_labareda), grande, contra o céu e contra o chão claro: a forma dela.</summary>
	private async System.Threading.Tasks.Task Tongues()
	{
		QuadMesh card = FireFx.Card();
		for (int k = 0; k < 5; k++)
		{
			var tongue = new MeshInstance3D { Mesh = card, MaterialOverride = FireFx.Tongue(k == 4, k < 2 ? 0.8f : 0.95f), ExtraCullMargin = 2f };
			AddChild(tongue);
			tongue.GlobalTransform = new Transform3D(Basis.FromScale(new Vector3(FireFx.FlameWidth * 1.6f, 1.6f, 1f)), new Vector3(8f + k * 0.9f, 0.2f, -6f));
			tongue.SetInstanceShaderParameter("fase", k * 0.37f);
			tongue.SetInstanceShaderParameter("nivel", 1f);
			if (k == 2) tongue.SetInstanceShaderParameter("puxa", new Vector3(0.5f, -0.1f, 0f));
		}
		for (int k = 0; k < 3; k++)
		{
			await Wait(0.35);
			Look(new Vector3(9.8f, 1.6f, -1.9f), new Vector3(9.8f, 0.6f, -6f));
			await Shot($"labareda_{k}");
		}
	}

	/// <summary>O lobo de costas (como quem joga o vê), de perto num braço, de lado e de frente: sem a
	/// bola, com ela guardada e na mira.</summary>
	private async System.Threading.Tasks.Task Arms()
	{
		Vector3 chest = _origin + Vector3.Up * 1.1f;
		var views = new (string Name, Vector3 From, Vector3 To)[]
		{
			("costas", chest + new Vector3(0.4f, 0.5f, -2.6f), chest + Vector3.Down * 0.15f),
			("perto", chest + new Vector3(-1.25f, 0f, -1.0f), chest + new Vector3(-0.55f, -0.35f, 0.15f)),
			("lado", chest + new Vector3(-2.6f, 0.1f, 0.3f), chest + Vector3.Down * 0.15f),
			("frente", chest + new Vector3(0.5f, 0.2f, 2.6f), chest + Vector3.Down * 0.15f),
		};
		foreach (var (state, charged, aiming) in new[] { ("1_sem_bola", false, false), ("2_com_bola", true, false), ("3_mira", true, true) })
		{
			_charged = charged;
			_aiming = aiming;
			await Wait(1.3);
			foreach (var (name, from, to) in views)
			{
				Look(from, to);
				await Shot($"{Tag}_bracos_{state}_{name}");
			}
		}
		_aiming = false;
		await Wait(0.6);
	}

	/// <summary>A bola armada (posta à mão, de perto), voando de lado e o estouro em quatro instantes.</summary>
	private async System.Threading.Tasks.Task BallShots()
	{
		Vector3 chest = _origin + Vector3.Up * 1.1f;
		_charged = true;
		Node3D orb = _ice ? IceFx.Orb(World) : FireFx.Orb(World);
		orb.Visible = true;
		orb.GlobalPosition = new Vector3(3.5f, 1.2f, -3f);
		for (int k = 0; k < 2; k++)
		{
			await Wait(0.45);
			if (_ice) IceFx.AnimateOrb(orb, 1f, 0.3f + k * 0.45f);
			else FireFx.AnimateOrb(orb, 1f, 0.3f + k * 0.45f);
			Look(orb.GlobalPosition + new Vector3(0.6f, 0.3f, 2.4f), orb.GlobalPosition);
			await Shot($"{Tag}_bola_1_armada_{k}");
		}
		orb.QueueFree();

		// De longe: a bola voando de lado.
		Vector3 from = new(-4f, 1.3f, -5f), to = new(5f, 1.3f, -5f);
		Look(new Vector3(0.5f, 1.6f, 0.5f), new Vector3(0.5f, 1.2f, -5f));
		Node3D ball = _ice ? IceFx.Ball(World, from, to, 0.6f) : FireFx.Ball(World, from, to, 0.6f);
		await Wait(0.3);
		await Shot($"{Tag}_bola_2_voando");
		await Wait(0.12);
		Look(new Vector3(2.2f, 1.5f, -1.8f), ball.GlobalPosition);
		await Shot($"{Tag}_bola_2_voando_perto");
		await Wait(1.6);

		// O estouro, no ar à altura do peito e depois junto do chão (não pode ficar marca nele).
		foreach (var (place, at) in new[] { ("ar", new Vector3(0f, 1.2f, -9f)), ("chao", new Vector3(0f, 0.15f, -9f)) })
		{
			Look(new Vector3(6f, 3.2f, -1f), new Vector3(0f, 1.0f, -9f));
			if (_ice) IceFx.Burst(World, at, IceRules.BallRadius, sound: false);
			else FireFx.Burst(World, at, IceRules.BallRadius, sound: false);
			double before = 0;
			foreach (double when in new[] { 0.04, 0.14, 0.32, 0.6, 1.3 })
			{
				await Wait(when - before);
				before = when;
				await Shot($"{Tag}_bola_3_estouro_{place}_{(int)(when * 100):000}");
			}
			await Wait(0.8);
		}
	}

	private async System.Threading.Tasks.Task Rest()
	{
		Vector3 chest = _origin + Vector3.Up * 1.1f;
		_charged = true;
		_shield = 100f;

		// O uivo.
		_howling = true;
		await Wait(0.8);
		Look(chest + new Vector3(2.6f, 1.2f, -4.2f), chest);
		await Shot("3_uivo");
		await Wait(0.9);
		await Shot("3_uivo_cheio");
		_howling = false;
		await Wait(1.2);

		// A bola de verdade nos inimigos, e eles pegando fogo.
		Vector3 to = new(0f, 1.0f, -9f);
		FireFx.Ball(World, chest + new Vector3(0f, 0.2f, -1f), to, 0.5f);
		Look(new Vector3(5.5f, 2.6f, -2f), to);
		await Wait(0.62);
		await Shot("6_estouro_1");
		foreach (Bot foe in _foes) FireCatch.Apply(foe, 3f, Teams.Orange);
		await Wait(0.9);
		Look(new Vector3(2.2f, 1.7f, -6.4f), new Vector3(0f, 1.0f, -9f));
		await Shot("7_pegando_fogo");
		await Wait(3.2);

		// O chão de fogo: o aviso, o golpe, aceso de cima e de perto, e apagando.
		Vector3 center = new(0f, 0f, -9f);
		FireFx.Area(World, center);
		Look(center + new Vector3(0f, 9f, 11f), center);
		await Wait(0.25);
		await Shot("8_area_aviso");
		await Wait(0.3);
		FireFx.Slam(World, center + new Vector3(0f, 0.3f, 0.8f), Vector3.Forward, center);
		await Wait(0.12);
		await Shot("8_area_golpe");
		await Wait(0.8);
		await Shot("9_area_acesa_cima");
		Look(center + new Vector3(8.5f, 1.8f, 4f), center + Vector3.Up * 1.2f);
		await Shot("9_area_acesa_lado");
		Look(center + new Vector3(2f, 1.6f, 1f), center + new Vector3(-2f, 1.4f, -4f));
		await Shot("9_area_acesa_dentro");
		await Wait(3.2);
		Look(center + new Vector3(0f, 9f, 11f), center);
		await Shot("10_area_apagando");
	}
}
