using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Vitrine do minimapa (descartável): um mapa de verdade, corpos de mentira
/// nos lugares certos e o minimapa do HUD por cima, para ver cada estado
/// dele sem jogar — parado, inimigo à vista, o rastro depois de perdê-lo,
/// o lobo uivando, um aliado caído. Não tem jogador: não pega mouse nem
/// teclado. Abra <c>scenes/debug/vitrine_minimapa.tscn</c> e rode, ou:
///
/// <code>
/// godot --path . res://src/scenes/debug/vitrine_minimapa.tscn -- --mapa=cidade --fotos=pasta
///     --mapa=id       o mapa (padrão armazem_estendido)
///     --fotos=pasta   grava um PNG de cada estado (e um recorte ampliado) e fecha
/// </code>
/// </summary>
public partial class VitrineMinimapa : Node3D
{
	private Minimap _map;
	private CharacterBody3D _me, _nearEnemy, _howler;
	private Health _fallen;
	private FormController _myForm;
	private Vector3 _toward;
	private string _shots;
	private double _clock;
	private int _shot;

	private static readonly (double At, string Name)[] Shots =
	{
		(0.7, "0_parado"), (1.7, "1_inimigo_visto"), (3.3, "2_rastro"), (4.7, "3_lobo_uivando"), (5.9, "4_aliado_caido")
	};

	public override void _Ready()
	{
		string id = Arg("mapa") ?? "armazem_estendido";
		MapInfo info = Maps.Get(id);
		var slot = new Node3D { Name = "Map" };
		AddChild(slot);
		slot.AddChild(ResourceLoader.Load<PackedScene>(info.Scene).Instantiate());

		List<Vector3> blue = SpawnPoints.PointsFor(Teams.Blue);
		List<Vector3> red = SpawnPoints.PointsFor(Teams.Orange);
		if (blue.Count < 3 || red.Count < 2) { GD.PushError("VitrineMinimapa: o mapa não tem pontos dos dois times"); return; }
		Vector3 home = Middle(blue), away = Middle(red);
		_toward = (away - home) with { Y = 0 };
		_toward = _toward.Normalized();
		float facing = Mathf.Atan2(-_toward.X, -_toward.Z);

		// A casa de cada corpo é o ponto de nascer do time dele (é dela que
		// saem as áreas no mapa); o lugar onde está agora é outro.
		Vector3 side = new Vector3(_toward.Z, 0, -_toward.X);
		_me = Body("Voce", Teams.Blue, blue[0], blue[0] + _toward * 7f, facing);
		_myForm = _me.GetNode<FormController>("FormController");
		CharacterBody3D ally = Body("Aliado", Teams.Blue, blue[1], _me.Position + side * 5f - _toward * 3f, facing + 0.6f);
		_fallen = ally.GetNode<Health>("Health");
		_howler = Body("AliadoLobo", Teams.Blue, blue[2], _me.Position - side * 4f - _toward * 4f, facing - 0.9f);
		_howler.GetNode<FormController>("FormController").ToggleForm();
		_nearEnemy = Body("Inimigo", Teams.Orange, red[0], _me.Position + _toward * 9f + side * 2f, facing + Mathf.Pi);
		Body("Inimigo2", Teams.Orange, red[1], red[1], facing + Mathf.Pi);
		Body("Inimigo3", Teams.Orange, red[red.Count - 1], red[red.Count - 1], facing + Mathf.Pi + 0.5f);

		var camera = new Camera3D { Position = new Vector3(0, 1.6f, 0), Fov = 75f, Current = true };
		_me.AddChild(camera);

		var layer = new CanvasLayer { Layer = 5 };
		AddChild(layer);
		VBoxContainer box = UiKit.Column(UiTokens.S1);
		box.Position = new Vector2(UiTokens.S5, UiTokens.S5);
		layer.AddChild(box);
		_map = new Minimap { Side = 240, Subject = _me, MouseFilter = Control.MouseFilterEnum.Ignore };
		box.AddChild(_map);
		Label where = HudStyle.Outlined(UiKit.Caption($"{info.Name}  ·  {RoomSettings.ModeName(GameMode.Equipe)}", UiTokens.TextPrimary));
		where.AddThemeFontOverride("font", HudStyle.Slanted(UiFonts.DisplaySemi));
		where.AddThemeFontSizeOverride("font_size", 16);
		box.AddChild(where);

		_shots = Arg("fotos");
	}

	/// <summary>Um corpo de mentira: a cápsula, a vida e a forma, no grupo
	/// dos bots — é o que o minimapa lê.</summary>
	private CharacterBody3D Body(string name, int team, Vector3 home, Vector3 at, float yaw)
	{
		var body = new CharacterBody3D { Name = name, Position = at, Rotation = new Vector3(0, yaw, 0) };
		body.AddChild(new Health { Name = "Health", Team = team });
		body.AddChild(new FormController { Name = "FormController", Breed = GD.Load<WolfBreed>("res://src/resources/breeds/lobo.tres") });
		var mesh = new MeshInstance3D
		{
			Mesh = new CapsuleMesh { Radius = 0.35f, Height = 1.8f },
			Position = new Vector3(0, 0.9f, 0),
			MaterialOverride = new StandardMaterial3D { AlbedoColor = Teams.ColorOf(team) }
		};
		body.AddChild(mesh);
		body.AddToGroup(Groups.Bots);
		AddChild(body);
		SpawnPoints.SetHome(body, home);
		return body;
	}

	private static Vector3 Middle(List<Vector3> points)
	{
		Vector3 sum = Vector3.Zero;
		foreach (Vector3 p in points) sum += p;
		return sum / points.Count;
	}

	private static string Arg(string name) =>
		OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}="))?[(name.Length + 3)..];

	private bool _howled, _killed;

	public override void _Process(double delta)
	{
		if (_me == null) return;
		_clock += Math.Min(delta, 0.05);

		// 1 a 2 s: o inimigo perto está à vista. Depois ele anda para longe e
		// fica só o rastro onde foi visto.
		if (_clock >= 1.0 && _clock < 2.0) _map.Reveal(_nearEnemy);
		if (_clock >= 2.0 && _clock < 3.0) _nearEnemy.Position += _toward * (float)delta * 4f;

		if (_clock >= 3.6 && !_howled)
		{
			_howled = true;
			_myForm.ToggleForm();
			NoiseBus.Emit(_howler.GlobalPosition, 45f, NoiseKind.Howl, _howler);
		}
		if (_clock >= 4.1 && _clock < 4.15) NoiseBus.Emit(_howler.GlobalPosition, 45f, NoiseKind.Howl, _howler);

		if (_clock >= 5.0 && !_killed)
		{
			_killed = true;
			_fallen.TakeDamage(9999f, 0, Vector3.Zero, false, true);
		}

		if (_shots == null) return;
		if (_shot < Shots.Length && _clock >= Shots[_shot].At)
		{
			RenderingServer.ForceDraw(true, delta);
			Image image = GetViewport().GetTexture().GetImage();
			image.SavePng($"{_shots}/{Shots[_shot].Name}.png");
			Image zoom = image.GetRegion(new Rect2I(16, 16, 300, 310));
			zoom.Resize(600, 620, Image.Interpolation.Lanczos);
			zoom.SavePng($"{_shots}/{Shots[_shot].Name}_zoom.png");
			GD.Print($"foto {Shots[_shot].Name} em {_clock:0.00}s");
			_shot++;
		}
		else if (_shot >= Shots.Length) GetTree().Quit();
	}
}
