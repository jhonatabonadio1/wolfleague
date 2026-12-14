using Godot;
using System.Collections.Generic;

/// <summary>
/// Aquece, atrás da tela de carregamento, o que costumava travar o jogo na
/// primeira vez que aparecia: os efeitos do gelo (a bola, o aviso da área, a
/// barreira, a crosta, o estouro, a neve), a explosão, o rastro do tiro e o
/// corpo e o lobo de cada personagem. O jogo só compila os shaders de um
/// material e prepara o desenho dele na primeira vez que o desenha; numa máquina
/// mais fraca isso parava a tela por segundos no meio da partida — a primeira
/// ultimate (Jhon, 09/12: "quando eu ulto, trava tudo, ele só entra na partida
/// depois"; parado mais de 5 s, a ligação caía). Aqui tudo é desenhado alguns
/// quadros à frente da câmera, com a tela de carregamento por cima e o som
/// mudo, e some antes de a partida aparecer.
/// </summary>
public partial class FxWarmup : Node3D
{
	/// <summary>Quantos quadros desenhados o aquecimento espera depois de pôr
	/// tudo na frente da câmera (o compilador do Godot pode levar mais de um
	/// quadro para soltar um material).</summary>
	public const int Frames = 10;

	/// <summary>Terminou (ou não havia o que aquecer: sem tela, sem câmera).</summary>
	public bool Done { get; private set; }

	private int _frames;
	private int _bus = -1;
	private bool _wasMuted;
	private readonly List<Node3D> _bodies = new();

	/// <summary>Começa o aquecimento na cena da partida, na frente da câmera
	/// dela. Nulo (nada a fazer) sem tela de verdade ou sem câmera.</summary>
	public static FxWarmup Start(Node scene)
	{
		if (DisplayServer.GetName() == "headless" || scene == null || !scene.IsInsideTree()) return null;
		Camera3D camera = scene.GetViewport()?.GetCamera3D();
		if (camera == null) return null;
		var warm = new FxWarmup { Name = "AquecimentoDosEfeitos" };
		scene.AddChild(warm);
		warm.GlobalTransform = camera.GlobalTransform;
		return warm;
	}

	public override void _Ready()
	{
		_bus = AudioServer.GetBusIndex("Master");
		if (_bus >= 0)
		{
			_wasMuted = AudioServer.IsBusMute(_bus);
			AudioServer.SetBusMute(_bus, true);
		}

		// Tudo na frente da câmera, a uns metros, espalhado na tela.
		Vector3 ahead = -GlobalBasis.Z, right = GlobalBasis.X, up = GlobalBasis.Y;
		Vector3 spot = GlobalPosition + ahead * 6f - up * 1f;

		foreach (bool foe in new[] { false, true })
		{
			Vector3 side = right * (foe ? 1.5f : -1.5f);
			IceFx.Ball(this, spot + side - right, spot + side + right, 0.4f, foe);
			IceFx.Area(this, spot + side, windup: 0.15f, hold: 0.3f, foe: foe);
			IceFx.Burst(this, spot + side + up, 1.2f, sound: false, foe: foe);
			IceFx.SnowBurst(this, spot + side + up * 0.5f, 1f, foe);
			IceFx.HowlFrost(this, spot + side, foe);
			// O fogo do lobo do Barut Darkness (11/12): a bola, o chão, o estouro, o uivo, quem queima.
			FireFx.Ball(this, spot + side - right + up * 0.3f, spot + side + right + up * 0.3f, 0.4f, foe);
			FireFx.Area(this, spot + side, windup: 0.15f, hold: 0.3f, foe: foe);
			FireFx.Burst(this, spot + side + up * 1.4f, 1.2f, foe, sound: false);
			FireFx.HowlBurst(this, spot + side + up * 0.5f, 1f, foe);
			FireFx.HowlGround(this, spot + side, foe);
		}
		if (IceWall.Raise(this, spot, 0f, 0.5f) is IceWall wall) wall.Ghost = true;
		Explosion.Spawn(this, spot + up, 2f);
		ShockBlast.Spawn(this, spot + up, 2f);
		BulletTracer.Spawn(this, spot - right * 3f + up, spot + right * 3f + up, Colors.White);
		// O impacto da bala (faíscas, poeira, lascas, brilho e as luzes dele).
		ImpactFx.Warm(this, spot + up * 0.5f);

		// O corpo e o lobo de cada personagem (o modelo, os materiais, a crosta de
		// gelo por cima de um deles), carregados num fio à parte: a tela de
		// carregamento segue andando, e a ligação com a partida também.
		_spot = spot;
		foreach (CharacterSkin skin in CharacterSkin.All())
			foreach (string path in new[] { skin.HumanModel, skin.WolfModel })
				if (!string.IsNullOrEmpty(path) && !_models.Contains(path)
					&& (ResourceLoader.HasCached(path) || ResourceLoader.LoadThreadedRequest(path) == Error.Ok))
					_models.Add(path);
	}

	private Vector3 _spot;
	private readonly List<string> _models = new();

	/// <summary>Põe na frente da câmera os modelos que já carregaram. Falso
	/// enquanto algum ainda carrega.</summary>
	private bool PlaceModels()
	{
		Vector3 right = GlobalBasis.X, up = GlobalBasis.Y;
		for (int i = _models.Count - 1; i >= 0; i--)
		{
			string path = _models[i];
			if (!ResourceLoader.HasCached(path)
				&& ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress) continue;
			Resource loaded = ResourceLoader.HasCached(path) ? ResourceLoader.Load(path)
				: ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.Loaded ? ResourceLoader.LoadThreadedGet(path) : null;
			_models.RemoveAt(i);
			if (loaded is not PackedScene scene || scene.Instantiate() is not Node3D model) continue;
			AddChild(model);
			model.GlobalPosition = _spot + right * (_bodies.Count % 6 - 2.5f) * 1.2f - up * 0.5f;
			_bodies.Add(model);
			if (_bodies.Count == 1) IceCrust.On(model, 1f, frozen: true);
			_frames = 0;
		}
		return _models.Count == 0;
	}

	public override void _Process(double delta)
	{
		if (Done) return;
		bool placed = PlaceModels();
		if (++_frames < Frames || !placed) return;
		Finish();
	}

	private void Finish()
	{
		Done = true;
		if (_bus >= 0) AudioServer.SetBusMute(_bus, _wasMuted);
		QueueFree();
	}

	public override void _ExitTree()
	{
		if (!Done && _bus >= 0) AudioServer.SetBusMute(_bus, _wasMuted);
		Done = true;
	}
}
