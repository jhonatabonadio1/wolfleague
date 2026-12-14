using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Alcateia.Cliente.Core;

/// <summary>Um banner ou uma notícia curta, como o painel publicou.</summary>
/// <param name="Image">O id de um mapa (a capa dele) ou o caminho de uma imagem enviada (<c>/v1/imagens/…</c>).</param>
/// <param name="Url">O link que abre no navegador; vazio se não há.</param>
public sealed record NewsItem(bool IsBanner, string Tag, string Title, string Body, string Image, string Date, string Cta, string Url);

/// <summary>
/// As notícias do jogo no cliente de instalação (Jhon, 11/12: "coloque
/// notícias do game no launcher também, as mesmas que tem no jogo"): os
/// banners e as notícias curtas que o painel publica para a tela inicial do
/// jogo, lidos do mesmo lugar que o jogo lê (<c>/v1/gamedata</c>, a
/// configuração <c>noticias</c>), com a mesma regra — só o que está ligado e
/// tem título, na ordem do painel.
///
/// A imagem de cada item vem do servidor: a enviada pelo painel
/// (<c>/v1/imagens/{id}</c>) ou a capa do mapa (<c>/v1/capas/{arquivo}</c>; o
/// arquivo está no <c>image</c> do mapa, no mesmo <c>gamedata</c>). A enviada
/// tem o nome do conteúdo e fica guardada no disco para sempre; a capa muda
/// com a versão do jogo, então só fica em memória, na sessão.
///
/// Sem servidor (ou sem nada publicado) a lista fica vazia e a aba
/// Novidades mostra só as notas da versão, como antes.
/// </summary>
public sealed class NewsFeed
{
	private readonly Api _api;
	private readonly Dictionary<string, string> _covers = new();
	private readonly Dictionary<string, Task<Bitmap>> _pictures = new();
	private Func<Bitmap> _preview;

	public NewsFeed(Api api) => _api = api;

	public IReadOnlyList<NewsItem> Banners { get; private set; } = Array.Empty<NewsItem>();
	public IReadOnlyList<NewsItem> Stories { get; private set; } = Array.Empty<NewsItem>();

	/// <summary>Já veio alguma resposta do servidor (mesmo sem notícia nenhuma).</summary>
	public bool Loaded { get; private set; }

	/// <summary>A lista mudou. Sai no fio de quem chamou <see cref="Refresh"/> (a interface).</summary>
	public event Action Changed;

	/// <summary>Pede ao servidor e troca a lista se ela mudou.</summary>
	public async Task Refresh()
	{
		if (_preview != null) return;
		Reply reply = await _api.GameData();
		if (!reply.Ok || reply.Body == null) return;
		Apply(reply.Body);
	}

	private void Apply(JsonObject data)
	{
		_covers.Clear();
		foreach (JsonNode map in data["maps"] as JsonArray ?? new JsonArray())
		{
			string id = Text(map, "id"), file = Text(map, "image");
			if (id.Length > 0 && file.Length > 0) _covers[id] = Path.GetFileName(file.Replace('\\', '/'));
		}

		JsonNode news = data["settings"]?["noticias"];
		var banners = Published(news?["banners"]).Select(n => new NewsItem(true, Text(n, "category"), Text(n, "title"), Text(n, "body"),
			Text(n, "image"), "", Text(n, "cta"), Text(n, "go") == "link" ? Text(n, "url") : "")).ToList();
		var stories = Published(news?["noticias"]).Select(n => new NewsItem(false, Text(n, "category"), Text(n, "title"), Text(n, "body"),
			Text(n, "image"), Text(n, "date"), "", Text(n, "url"))).ToList();

		bool same = Loaded && banners.SequenceEqual(Banners) && stories.SequenceEqual(Stories);
		Banners = banners;
		Stories = stories;
		Loaded = true;
		if (!same) Changed?.Invoke();
	}

	/// <summary>Os itens publicados de uma lista: ligados e com título (a regra do jogo, News.Published).</summary>
	private static IEnumerable<JsonNode> Published(JsonNode list) =>
		(list as JsonArray ?? new JsonArray()).Where(n => n is JsonObject && (Flag(n, "on") ?? true) && Text(n, "title").Length > 0);

	private static string Text(JsonNode node, string field)
	{
		try { return node?[field]?.GetValue<string>()?.Trim() ?? ""; }
		catch (Exception e) when (e is InvalidOperationException or FormatException) { return ""; }
	}

	private static bool? Flag(JsonNode node, string field)
	{
		try { return node?[field]?.GetValue<bool>(); }
		catch (Exception e) when (e is InvalidOperationException or FormatException) { return null; }
	}

	// ------------------------------------------------------------------ as imagens

	/// <summary>O caminho no servidor da imagem de um item: a enviada, ou a
	/// capa do mapa. Vazio se o mapa não tem capa (ou não existe mais).</summary>
	public string PicturePath(NewsItem item)
	{
		if (item.Image.StartsWith("/v1/imagens/", StringComparison.Ordinal)) return item.Image;
		return _covers.TryGetValue(item.Image, out string file) ? "/v1/capas/" + file : "";
	}

	/// <summary>A imagem de um item, baixada uma vez por sessão (e, a enviada, uma vez por máquina). Nula se não há como.</summary>
	public Task<Bitmap> Picture(NewsItem item)
	{
		if (_preview != null) return Task.FromResult(_preview());
		string path = PicturePath(item);
		if (path.Length == 0) return Task.FromResult<Bitmap>(null);
		if (!_pictures.TryGetValue(path, out Task<Bitmap> loading))
		{
			loading = Load(path);
			_pictures[path] = loading;
		}
		return loading;
	}

	private async Task<Bitmap> Load(string path)
	{
		bool immutable = path.StartsWith("/v1/imagens/", StringComparison.Ordinal);
		string file = immutable ? CacheFile(path) : null;
		byte[] bytes = null;
		try
		{
			if (file != null && File.Exists(file)) bytes = await File.ReadAllBytesAsync(file);
			if (bytes == null)
			{
				bytes = await _api.Download(path);
				if (bytes != null && file != null)
				{
					Directory.CreateDirectory(Path.GetDirectoryName(file));
					await File.WriteAllBytesAsync(file, bytes);
				}
			}
			if (bytes == null || bytes.Length == 0) return null;
			using var stream = new MemoryStream(bytes);
			return new Bitmap(stream);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
		{
			// Arquivo que não é imagem, disco cheio, pasta sem permissão: o cartão fica sem foto.
			_pictures.Remove(path);
			return null;
		}
	}

	/// <summary>Onde a imagem enviada fica no disco: pelo hash do caminho, para o nome nunca ter nada estranho.</summary>
	private static string CacheFile(string path) =>
		Path.Combine(AppInfo.DataDir, "cache", "imagens", Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(path)))[..24].ToLowerInvariant());

	/// <summary>Só para fotografar as telas: estas notícias, com esta imagem em todas, sem servidor.</summary>
	public void Preview(JsonObject noticias, Func<Bitmap> picture)
	{
		_preview = picture;
		Apply(new JsonObject { ["maps"] = new JsonArray(), ["settings"] = new JsonObject { ["noticias"] = noticias } });
	}
}
