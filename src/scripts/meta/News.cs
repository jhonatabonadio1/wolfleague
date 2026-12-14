using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

/// <summary>
/// O que a tela inicial anuncia (Jhon, 27/11: "a tela inicial ao logar não
/// será mais salas, e sim uma área de banners e notícias"): os banners
/// grandes, que giram sozinhos, e as notícias curtas embaixo.
///
/// **Quem publica é o painel** (Jhon, 27/11: "essas notícias precisam estar
/// no backoffice para publicarmos: título, descrição, categoria"): a página
/// Notícias do painel grava a configuração <c>noticias</c> do servidor, que
/// chega ao jogo com o resto dos dados (<see cref="ServerData.News"/>, em
/// <c>/v1/gamedata</c>). Cada item tem categoria, título, descrição, imagem
/// e se está publicado; o banner tem ainda o texto do botão e para onde ele
/// leva. A imagem é o id de um mapa (a capa dele) ou, desde 11/12, um
/// arquivo enviado pelo painel (<c>/v1/imagens/{id}</c>, baixado por
/// <see cref="RemoteImages"/>); e um item pode trazer um link (Jhon, 11/12:
/// "colocar o link que eu quiser"), que o jogo abre no navegador: no banner,
/// pelo botão (<see cref="Target.Link"/>); na notícia curta, clicando no cartão.
/// O cliente de instalação mostra as mesmas notícias na aba Novidades.
///
/// Sem nada publicado (ou sem servidor), valem as daqui, para a tela nunca
/// abrir vazia.
/// </summary>
public static class News
{
	/// <summary>Para onde o botão de um banner leva. <see cref="Link"/> abre
	/// o <see cref="Banner.Url"/> no navegador.</summary>
	public enum Target { Play, Shop, Inventory, Missions, Link, None }

	/// <param name="Url">O endereço que o botão abre quando <paramref name="Go"/> é <see cref="Target.Link"/> (senão, vazio).</param>
	public sealed record Banner(string Tag, string Title, string Body, string Image, string Cta, Target Go, string Url = "");

	/// <param name="Url">Opcional: clicar no cartão abre este endereço no navegador.</param>
	public sealed record Story(string Tag, string Title, string Body, string Image, string Date, string Url = "");

	private static readonly Banner[] DefaultBanners =
	{
		new("Alpha 16", "Seis campos de caça",
			"Do galpão de contêineres às ruas de neon: seis mapas na rotação. Escolha o seu ao criar a sala.",
			"neon", "Jogar agora", Target.Play),
		new("Lobo", "Trinta segundos de fera",
			"Virar lobo não custa nada e mata em duas garradas. São 30 segundos de cada vez: faça valer.",
			"cidade", "Ver as melhorias de lobo", Target.Inventory),
		new("Corrida", "Fôlego no Shift",
			"O humano corre sete segundos e precisa respirar. A corrida longa continua sendo do lobo.",
			"deserto", "Ver as salas", Target.Play),
		new("Loja", "Vitrine do dia",
			"Armas, visuais e fotos de perfil em promoção, trocando todo dia.",
			"estacao", "Abrir a loja", Target.Shop),
	};

	private static readonly Story[] DefaultStories =
	{
		new("Som", "Granada com som de bomba",
			"As dez explosões foram refeitas: de perto, de longe e de dentro de casa.", "obra", "27/11"),
		new("Mapas", "Cidade com calçadas novas",
			"As calçadas em cacos saíram e as seis capas dos mapas foram fotografadas de novo.", "cidade", "27/11"),
		new("Partida", "Espectador dentro do mapa",
			"Quem cai do precipício continua caindo, e a câmera de quem assiste não sai mais dos limites.", "armazem_estendido", "27/11"),
	};

	/// <summary>Quantos banners e quantas notícias a tela mostra, no máximo.</summary>
	public const int MaxBanners = 6, MaxStories = 3;

	/// <summary>Os banners publicados no painel; sem nenhum, os daqui.</summary>
	public static Banner[] Banners
	{
		get
		{
			Banner[] published = Published("banners").Take(MaxBanners).Select(n => new Banner(
				Text(n, "category"), Text(n, "title"), Text(n, "body"), Text(n, "image"), Text(n, "cta"),
				Text(n, "go") switch
				{
					"jogar" => Target.Play,
					"loja" => Target.Shop,
					"inventario" => Target.Inventory,
					"missoes" => Target.Missions,
					// Link sem endereço não leva a lugar nenhum: o botão nem aparece.
					"link" when Text(n, "url").Length > 0 => Target.Link,
					_ => Target.None
				}, Text(n, "url"))).ToArray();
			return published.Length > 0 ? published : DefaultBanners;
		}
	}

	/// <summary>As notícias publicadas no painel, as mais novas primeiro
	/// (a ordem do painel); sem nenhuma, as daqui.</summary>
	public static Story[] Stories
	{
		get
		{
			Story[] published = Published("noticias").Take(MaxStories).Select(n => new Story(
				Text(n, "category"), Text(n, "title"), Text(n, "body"), Text(n, "image"), Text(n, "date"), Text(n, "url"))).ToArray();
			return published.Length > 0 ? published : DefaultStories;
		}
	}

	/// <summary>Os itens publicados de uma das listas: ligados e com título.</summary>
	private static IEnumerable<JsonNode> Published(string list) =>
		(ServerData.News?[list] as JsonArray ?? new JsonArray())
			.Where(n => n != null && (n["on"]?.GetValue<bool>() ?? true) && Text(n, "title").Length > 0);

	private static string Text(JsonNode node, string field)
	{
		// O painel grava texto; um valor de outro tipo (arquivo editado à mão) vira vazio.
		try { return node[field]?.GetValue<string>()?.Trim() ?? ""; }
		catch (Exception e) when (e is InvalidOperationException or FormatException) { return ""; }
	}

	/// <summary>A imagem de um item é um arquivo enviado pelo painel, que se
	/// baixa do servidor (<see cref="RemoteImages"/>), e não a capa de um mapa.</summary>
	public static bool IsRemote(string image) => !string.IsNullOrEmpty(image) && image.StartsWith("/v1/imagens/", StringComparison.Ordinal);

	/// <summary>O arquivo da imagem de um item que mora no jogo: a capa do mapa
	/// com esse id (sem id, ou id que não existe mais: a do primeiro mapa).
	/// Para uma imagem enviada (<see cref="IsRemote"/>), nulo: ela não está no
	/// jogo, quem a mostra pede ao <see cref="RemoteImages"/>.</summary>
	public static string Picture(string image) =>
		IsRemote(image) ? null : !string.IsNullOrEmpty(image) && image.StartsWith("res://") ? image : Maps.Get(image).Picture;
}
