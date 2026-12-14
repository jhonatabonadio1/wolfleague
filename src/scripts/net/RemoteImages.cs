using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// As imagens que o painel envia para as notícias (11/12) e que não vêm
/// com o jogo: baixadas do servidor (<c>GET /v1/imagens/{id}</c>) e postas
/// num <see cref="TextureRect"/> quando chegam. O nome de cada uma é o hash
/// do conteúdo, então o que foi baixado uma vez vale para sempre: fica em
/// <c>user://cache/imagens/</c> e, na sessão, em memória — como bytes, não
/// como textura (cache estático de recurso montado em runtime derruba a
/// saída do jogo; a textura é feita na hora, por quem a mostra).
/// </summary>
public static class RemoteImages
{
	private const string Dir = "user://cache/imagens/";

	/// <summary>Os bytes já baixados nesta sessão, pelo caminho.</summary>
	private static readonly Dictionary<string, byte[]> Bytes = new();

	/// <summary>Os downloads em curso: dois cartões com a mesma imagem pedem uma vez só.</summary>
	private static readonly Dictionary<string, Task<byte[]>> Loading = new();

	/// <summary>Põe a imagem desse caminho no <paramref name="target"/>
	/// quando ela chegar. Se o nó já foi embora (a tela trocou), não faz nada.</summary>
	public static void Into(TextureRect target, string path) => _ = Fill(target, path);

	private static async Task Fill(TextureRect target, string path)
	{
		byte[] bytes = await Fetch(path);
		if (bytes == null || !GodotObject.IsInstanceValid(target)) return;
		Texture2D texture = Decode(bytes);
		if (texture != null && GodotObject.IsInstanceValid(target)) target.Texture = texture;
	}

	/// <summary>Os bytes da imagem: da memória, do disco ou do servidor. Nulo se não há como.</summary>
	public static async Task<byte[]> Fetch(string path)
	{
		if (string.IsNullOrEmpty(path)) return null;
		if (Bytes.TryGetValue(path, out byte[] known)) return known;
		if (!Loading.TryGetValue(path, out Task<byte[]> loading))
		{
			loading = Load(path);
			Loading[path] = loading;
		}
		return await loading;
	}

	private static async Task<byte[]> Load(string path)
	{
		string file = Dir + path.Replace('/', '_').Trim('_');
		byte[] bytes = null;
		if (FileAccess.FileExists(file))
		{
			using FileAccess f = FileAccess.Open(file, FileAccess.ModeFlags.Read);
			if (f != null) bytes = f.GetBuffer((long)f.GetLength());
		}
		else
		{
			bytes = await Backend.Download(path);
			if (bytes != null && bytes.Length > 0)
			{
				DirAccess.MakeDirRecursiveAbsolute(Dir);
				using FileAccess f = FileAccess.Open(file, FileAccess.ModeFlags.Write);
				f?.StoreBuffer(bytes);
			}
		}
		Loading.Remove(path);
		if (bytes == null || bytes.Length == 0) return null;
		Bytes[path] = bytes;
		return bytes;
	}

	/// <summary>Uma textura a partir dos bytes de um PNG, JPEG ou WebP (pelo conteúdo, não pelo nome). Nula se não deu.</summary>
	public static Texture2D Decode(byte[] bytes)
	{
		if (bytes == null || bytes.Length < 12) return null;
		var image = new Image();
		Error error;
		if (bytes[0] == 0x89 && bytes[1] == 0x50) error = image.LoadPngFromBuffer(bytes);
		else if (bytes[0] == 0xFF && bytes[1] == 0xD8) error = image.LoadJpgFromBuffer(bytes);
		else if (bytes[0] == (byte)'R' && bytes[8] == (byte)'W') error = image.LoadWebpFromBuffer(bytes);
		else return null;
		if (error != Error.Ok || image.IsEmpty()) return null;
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>Esquece o que está em memória (os testes).</summary>
	public static void Reset()
	{
		Bytes.Clear();
		Loading.Clear();
	}
}
