using System.Collections.Concurrent;
using System.Threading.Tasks;
using Alcateia.Aplicacao.Portas;
using Alcateia.Dominio.Painel;

namespace Alcateia.Aplicacao.Painel;

/// <summary>
/// As imagens que o painel envia para as notícias (Jhon, 11/12). Quem
/// publica notícia (permissão de conteúdo) envia; o jogo, o cliente de
/// instalação e o painel pedem pelo nome, sem login. O nome é o hash dos
/// bytes (<see cref="ImageRules.IdOf"/>): nunca muda de conteúdo, então
/// quem pede guarda para sempre, e aqui também fica uma cópia em memória
/// das últimas pedidas — a tela inicial de cada jogador que abre o jogo
/// não vai ao banco.
/// </summary>
public sealed class ImageService
{
	private readonly IImageRepository _repository;
	private readonly Auditor _audit;

	/// <summary>Quantas imagens ficam em memória; passou disso, esvazia (são
	/// imutáveis, então esvaziar só custa uma ida ao banco a mais).</summary>
	private const int CacheSize = 48;
	private readonly ConcurrentDictionary<string, StoredImage> _cache = new();

	public ImageService(IImageRepository repository, Auditor audit)
	{
		_repository = repository;
		_audit = audit;
	}

	/// <summary>Guarda uma imagem e devolve o caminho dela para pôr no campo
	/// <c>image</c> da notícia (<c>/v1/imagens/{id}</c>).</summary>
	public async Task<(string Id, string Path)> Upload(AdminContext who, byte[] bytes)
	{
		who.Require(Permission.Content);
		string mime = ImageRules.Check(bytes);
		string id = ImageRules.IdOf(bytes);
		var image = new StoredImage(id, mime, bytes);
		await _repository.Save(image, who.Admin.Id);
		_cache[id] = image;
		await _audit.Note(who, "imagem.enviou", id, $"{mime}, {bytes.Length / 1024} kB");
		return (id, ImageRules.PathOf(id));
	}

	/// <summary>A imagem pelo nome; nula se não existe (ou o nome não é um nome).</summary>
	public async Task<StoredImage> Get(string id)
	{
		if (!ImageRules.IsId(id)) return null;
		if (_cache.TryGetValue(id, out StoredImage cached)) return cached;
		StoredImage image = await _repository.Get(id);
		if (image == null) return null;
		if (_cache.Count >= CacheSize) _cache.Clear();
		_cache[id] = image;
		return image;
	}
}
