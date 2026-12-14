using Godot;
using System.Threading.Tasks;

/// <summary>
/// O que as cenas de fotos sem jogador dividem (descartável; <see cref="FotosFogo"/>, <see cref="FotosLobos"/>):
/// o campo de treino sem jogador, bots, menu nem HUD — ninguém pega o mouse nem o teclado —, a espera que
/// anda com o tempo do jogo e a foto com o tempo parado.
/// </summary>
public static class PhotoBooth
{
	/// <summary>O campo de treino vazio, com um chão largo, posto em <paramref name="stage"/>.</summary>
	public static void Field(Node3D stage, PackedScene scene)
	{
		Node field = scene.Instantiate();
		foreach (string name in new[] { "Bots", "Dummies", "Menu", "Walls", "Box", "Player", "HUD", "LoadoutMenu" })
			field.GetNodeOrNull(name)?.Free();
		stage.AddChild(field);
		var floor = new StaticBody3D { Name = "Chao", CollisionLayer = 1, Position = new Vector3(0f, -0.5f, 0f) };
		floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(120f, 1f, 120f) } });
		stage.AddChild(floor);
		stage.ProcessMode = Node.ProcessModeEnum.Always;
	}

	public static async Task Wait(Node stage, double seconds) =>
		await stage.ToSignal(stage.GetTree().CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);

	/// <summary>A foto da tela em <paramref name="path"/>, com o tempo parado enquanto ela é tirada.</summary>
	public static async Task Shot(Node stage, string path)
	{
		Engine.TimeScale = 0;
		await stage.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		await stage.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		stage.GetViewport().GetTexture().GetImage().SavePng(path);
		Engine.TimeScale = 1;
	}
}
