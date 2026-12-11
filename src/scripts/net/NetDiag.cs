using Godot;
using System;

/// <summary>
/// O registro da rede de uma partida online, num arquivo só dela
/// (<c>user://logs/rede-AAAAMMDD-HHMMSS.log</c>): no Mac,
/// <c>~/Library/Application Support/WolfLeague/logs/</c>; no Windows,
/// <c>%APPDATA%\WolfLeague\logs\</c>. Feito para, depois de uma partida ruim,
/// cruzar o que cada jogo viu com o que o servidor fez (Jhon, 09/12: "logs
/// completos e detalhados para diagnosticar de uma vez").
///
/// Cada linha começa com a hora em UTC (a mesma do registro do servidor no
/// Fly). Ficam os 20 registros mais recentes. O que vai nele:
/// - o cabeçalho: versão, conta, partida, máquina, placa de vídeo;
/// - os acontecimentos, na hora: entrar, carregar, fases da partida, cair,
///   travadas do jogo (quadro acima de 150 ms), correções grandes, bonecos que
///   pulam, somem e voltam;
/// - um resumo a cada segundo: ping, perda, irregularidade da rede, atraso do
///   desenho, estados do mundo recebidos, correções, onde estou e onde o
///   servidor diz que estou, quadros por segundo e o pior quadro, coleta de
///   lixo e memória; e cada boneco: onde está desenhado, onde o último estado
///   o põe, há quanto tempo, se está visível, a forma e a parede.
///
/// Fecha sozinho quando a partida acaba. Nunca derruba o jogo: qualquer erro
/// de arquivo só desliga o registro.
/// </summary>
public static class NetDiag
{
	private static FileAccess _file;
	private static object _owner;

	/// <summary>Quantos registros de partidas antigas ficam na pasta.</summary>
	public const int Keep = 20;

	/// <summary>Onde está o arquivo da partida (ou nulo).</summary>
	public static string Path { get; private set; }

	public static bool On => _file != null;

	/// <summary>Se o registro aberto é deste dono (num teste, há vários jogos no mesmo processo).</summary>
	public static bool Mine(object owner) => _file != null && _owner == owner;

	public static void Open(object owner, string matchKey, long account)
	{
		Close();
		try
		{
			DirAccess.MakeDirRecursiveAbsolute("user://logs");
			Prune();
			Path = $"user://logs/rede-{DateTime.Now:yyyyMMdd-HHmmss}.log";
			_file = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
			if (_file == null) return;
			_owner = owner;
			string exe = OS.GetExecutablePath();
			string build = DateTimeOffset.FromUnixTimeSeconds((long)FileAccess.GetModifiedTime(exe)).UtcDateTime.ToString("yyyy-MM-dd HH:mm");
			Line($"WolfLeague (executável de {build} UTC{(OS.IsDebugBuild() ? ", depuração" : "")}) — partida {matchKey}, conta {account}");
			Line($"máquina: {OS.GetName()} {OS.GetVersion()}, {OS.GetProcessorName()} ({OS.GetProcessorCount()} núcleos), " +
				$"vídeo {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}), " +
				$"tela {DisplayServer.ScreenGetRefreshRate():0} Hz, física {Engine.PhysicsTicksPerSecond}/s");
			Line($"hora local {DateTime.Now:yyyy-MM-dd HH:mm:ss} (UTC{TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalHours:+0;-0})");
			GD.Print($"net diag: writing {ProjectSettings.GlobalizePath(Path)}");
		}
		catch (Exception e)
		{
			GD.Print($"net diag: off ({e.Message})");
			_file = null;
		}
	}

	public static void Line(string text)
	{
		if (_file == null) return;
		try
		{
			_file.StoreLine($"{DateTime.UtcNow:HH:mm:ss.fff} {text}");
			_file.Flush();
		}
		catch
		{
			_file = null;
		}
	}

	/// <summary>Um acontecimento: vai no arquivo e no registro geral do jogo.</summary>
	public static void Event(string text)
	{
		Line(text);
		GD.Print(text);
	}

	/// <summary>Fecha o registro, se for deste dono (nulo: qualquer um).</summary>
	public static void Close(object owner = null)
	{
		if (_file == null || owner != null && owner != _owner) return;
		Line("fim do registro");
		_file.Close();
		_file = null;
		_owner = null;
	}

	/// <summary>Apaga os registros mais velhos, deixando espaço para o novo.</summary>
	private static void Prune()
	{
		string[] old = DirAccess.GetFilesAt("user://logs");
		System.Collections.Generic.List<string> mine = new();
		foreach (string f in old)
			if (f.StartsWith("rede-") && f.EndsWith(".log")) mine.Add(f);
		mine.Sort(StringComparer.Ordinal);
		for (int i = 0; i < mine.Count - (Keep - 1); i++) DirAccess.RemoveAbsolute($"user://logs/{mine[i]}");
	}

	/// <summary>
	/// O nome do que é sólido no mapa no ponto (na altura do peito de um
	/// corpo cujo centro é <paramref name="center"/>), ou nulo se está livre.
	/// Gente, áreas e os limites invisíveis do mapa não contam.
	/// </summary>
	public static string Inside(Node3D from, Vector3 center)
	{
		if (from == null || !from.IsInsideTree()) return null;
		var query = new PhysicsPointQueryParameters3D
		{
			Position = center + Vector3.Up * 0.3f,
			CollideWithAreas = false,
			CollideWithBodies = true
		};
		foreach (var hit in from.GetWorld3D().DirectSpaceState.IntersectPoint(query, 4))
		{
			if (hit["collider"].Obj is not StaticBody3D body) continue;
			string name = body.Name;
			if (name.StartsWith("Limite") || name.StartsWith("Barreira")) continue;
			return name;
		}
		return null;
	}

	public static string V(Vector3 v) => $"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})";
	public static string V(System.Numerics.Vector3 v) => $"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})";
}
