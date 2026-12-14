using Godot;
using System.Collections.Generic;

/// <summary>
/// Fotos dos lobos lado a lado (descartável; 11/12): o lobo de base (o do Barut), o de gelo (a Eve Winter)
/// e o de fogo (o Barut Darkness), bonecos de rede no campo de treino sem jogador, passando pelos mesmos
/// estados — parado, andando, de quatro, agachado, na mira da bola, uivando —, fotografados de costas, de
/// frente e de lado. Serve para conferir um lobo novo contra os que já existem (Jhon, 11/12, do lobo de
/// fogo: "os braços estão esquisitos, apertados, não está igual aos outros lobos, o andar dele também").
/// Abra <c>scenes/debug/fotos_lobos.tscn -- --fotos=pasta</c>; sem <c>--fotos</c>, os três ficam andando.
/// </summary>
public partial class FotosLobos : Node3D
{
	[Export] public PackedScene Field = GD.Load<PackedScene>("res://src/scenes/treino.tscn");
	[Export] public PackedScene Puppet = GD.Load<PackedScene>("res://src/scenes/bot.tscn");
	/// <summary>A distância entre um lobo e o outro (m).</summary>
	[Export] public float Gap = 1.9f;

	private static readonly (string Name, string Skin, int Team)[] Who =
	{
		("base", "res://src/assets/personagens/barut/personagem.tres", Teams.Orange),
		("gelo", "res://src/assets/personagens/eve_winter/personagem.tres", Teams.Blue),
		("fogo", "res://src/assets/personagens/barut_darkness/personagem.tres", Teams.Orange),
	};

	private string _photos;
	private Camera3D _camera;
	private readonly List<Bot> _wolves = new();
	private Vector3 _velocity;
	/// <summary>Para onde os lobos olham (0: para -Z, de costas para a câmera de trás).</summary>
	private float _yaw;
	private bool _sprint, _crouch, _howl, _aim, _charged;

	public override void _Ready()
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
			if (arg.StartsWith("--fotos=")) _photos = arg["--fotos=".Length..];
		PhotoBooth.Field(this, Field);
		CallDeferred(MethodName.Build);
	}

	private Vector3 Place(int k) => new((k - (Who.Length - 1) * 0.5f) * Gap, 0.9f, 0f);

	private void Build()
	{
		for (int k = 0; k < Who.Length; k++)
		{
			var skin = GD.Load<CharacterSkin>(Who[k].Skin);
			var wolf = Puppet.Instantiate<Bot>();
			wolf.Name = "Lobo_" + Who[k].Name;
			wolf.Team = Who[k].Team;
			wolf.Remote = true;
			wolf.Character = skin;
			if (wolf.GetNodeOrNull<CharacterAnimator>("Human") is CharacterAnimator human) human.ModelOverride = skin.HumanModel;
			if (wolf.GetNodeOrNull<WolfVisual>("WolfVisual") is WolfVisual visual) visual.ModelOverride = skin.WolfModel;
			AddChild(wolf);
			wolf.GlobalPosition = Place(k);
			_wolves.Add(wolf);
		}
		_camera = new Camera3D { Fov = 36f, Current = true };
		AddChild(_camera);
		if (_photos != null) Photograph();
		else
		{
			_velocity = new Vector3(0f, 0f, -4.3f);
			Look(new Vector3(0f, 1.6f, 5.6f));
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		for (int k = 0; k < _wolves.Count; k++)
		{
			Bot wolf = _wolves[k];
			if (!IsInstanceValid(wolf)) continue;
			// (parados no lugar: a velocidade é só para o corpo tocar o passo)
			// (sem escudo: a casca de hexágonos dele esconderia o corpo)
			wolf.RemoteUpdate(Place(k), _velocity.Rotated(Vector3.Up, _yaw), _yaw, 0f, true, Form.Wolf, Slot.Primary, "ar15", "deagle", 300f, 300f, 0f, 100f, false);
			wolf.RemoteMotion(_sprint, _crouch, _howl, false, false, _aim);
			if (wolf.GetNodeOrNull<Weapon>("Weapon") is Weapon weapon) weapon.RemoteIceReady = _charged;
		}
	}

	private void Look(Vector3 from, float height = 0.95f) => _camera.LookAtFromPosition(from, new Vector3(0f, height, 0f), Vector3.Up);

	private System.Threading.Tasks.Task Wait(double seconds) => PhotoBooth.Wait(this, seconds);

	private System.Threading.Tasks.Task Shot(string name) => PhotoBooth.Shot(this, $"{_photos}/{name}.png");

	private async void Photograph()
	{
		DirAccess.MakeDirRecursiveAbsolute(_photos);
		await Wait(3.5);
		var states = new (string Name, Vector3 Velocity, bool Sprint, bool Crouch, bool Howl, bool Aim, bool Charged, double Settle)[]
		{
			("1_parado", Vector3.Zero, false, false, false, false, false, 1.2),
			("2_andando", new Vector3(0f, 0f, -4.3f), false, false, false, false, false, 1.0),
			("3_de_quatro", new Vector3(0f, 0f, -7.4f), true, false, false, false, false, 1.2),
			("4_agachado", Vector3.Zero, false, true, false, false, false, 1.0),
			("5_agachado_andando", new Vector3(0f, 0f, -1.9f), false, true, false, false, false, 1.0),
			("6_de_lado", new Vector3(4.3f, 0f, 0f), false, false, false, false, false, 1.0),
			("7_carregado", Vector3.Zero, false, false, false, false, true, 1.4),
			("8_mira", Vector3.Zero, false, false, false, true, true, 1.2),
			("9_uivo", Vector3.Zero, false, false, true, false, false, 1.3),
		};
		var views = new (string Name, Vector3 From)[]
		{
			("costas", new Vector3(0f, 1.7f, 5.6f)),
			("frente", new Vector3(0f, 1.3f, -5.6f)),
			("tres", new Vector3(3.6f, 1.9f, 4.6f)),
		};
		foreach (var state in states)
		{
			_velocity = state.Velocity;
			_sprint = state.Sprint;
			_crouch = state.Crouch;
			_howl = state.Howl;
			_aim = state.Aim;
			_charged = state.Charged;
			await Wait(state.Settle);
			// Dois instantes do passo em cada vista (parado: um só).
			int moments = state.Velocity == Vector3.Zero && !state.Howl ? 1 : 2;
			for (int m = 0; m < moments; m++)
			{
				foreach (var view in views)
				{
					Look(view.From);
					await Shot($"{state.Name}_{m}_{view.Name}");
				}
				// De lado: os três viram de perfil para a câmera de trás (lado a lado, nenhum esconde o outro).
				_yaw = Mathf.Pi * 0.5f;
				await Wait(0.45);
				Look(views[0].From);
				await Shot($"{state.Name}_{m}_lado");
				_yaw = 0f;
				await Wait(0.45 + 0.17 * m);
			}
			// De perto, um lobo de cada vez: o peito (as tatuagens), as costas e o braço.
			if (state.Velocity == Vector3.Zero && !state.Crouch)
			{
				for (int k = 0; k < Who.Length; k++)
				{
					Vector3 chest = new(Place(k).X, 1.15f, 0f);
					foreach (var (name, from) in new[] { ("peito", new Vector3(0.5f, 0.25f, -2.3f)), ("dorso", new Vector3(0.6f, 0.45f, 2.4f)), ("braco", new Vector3(2.3f, 0.1f, 0.9f)) })
					{
						_camera.LookAtFromPosition(chest + from, chest, Vector3.Up);
						await Shot($"perto_{state.Name}_{Who[k].Name}_{name}");
					}
				}
			}
			_howl = false;
			if (state.Howl) await Wait(1.5);
		}
		GetTree().Quit();
	}
}
