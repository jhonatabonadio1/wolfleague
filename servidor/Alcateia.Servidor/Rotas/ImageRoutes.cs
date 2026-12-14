using System;
using System.IO;
using System.Text.RegularExpressions;
using Alcateia.Aplicacao.Portas;
using Alcateia.Dominio.Painel;
using Alcateia.Servidor.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Alcateia.Servidor.Rotas;

/// <summary>
/// As imagens das notícias, para o jogo, o cliente de instalação e o painel
/// (11/12). Sem login: são as mesmas para todo mundo.
///
/// | Rota | O quê |
/// |---|---|
/// | GET /v1/imagens/{id} | uma imagem enviada pelo painel. O nome é o hash do conteúdo: pode ficar guardada para sempre |
/// | GET /v1/capas/{arquivo} | a capa de um mapa (o <c>image</c> do mapa em <c>/v1/gamedata</c>, sem a pasta): o arquivo que o painel já tem, servido também na porta do jogo para o cliente de instalação mostrar a notícia com a capa, como o jogo |
/// </summary>
public static class ImageRoutes
{
	/// <summary>Um nome de arquivo de capa como o gerador os faz (<c>neon_foto.png</c>): sem pasta, sem truque.</summary>
	private static readonly Regex CoverName = new("^[a-z0-9_-]+\\.(png|jpe?g|webp)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

	public static void Map(IEndpointRouteBuilder app, Services s)
	{
		app.MapGet(ImageRules.PathPrefix + "{id}", async ctx =>
		{
			StoredImage image = await s.Images.Get((string)ctx.Request.RouteValues["id"]);
			if (image == null)
			{
				await Api.Fail(ctx, 404, "imagem_inexistente", "Essa imagem não existe.");
				return;
			}
			ctx.Response.ContentType = image.Mime;
			ctx.Response.Headers.ETag = "\"" + image.Id + "\"";
			// O nome é o conteúdo: nunca muda, então vale para sempre.
			ctx.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
			ctx.Response.ContentLength = image.Bytes.Length;
			await ctx.Response.Body.WriteAsync(image.Bytes);
		});

		app.MapGet("/v1/capas/{file}", async ctx =>
		{
			string name = (string)ctx.Request.RouteValues["file"] ?? "";
			string root = Path.GetFullPath(Path.Combine(s.Config.AdminUi, "jogo", "mapas"));
			string file = Path.GetFullPath(Path.Combine(root, name));
			if (!CoverName.IsMatch(name) || !file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(file))
			{
				await Api.Fail(ctx, 404, "capa_inexistente", "Essa capa não existe.");
				return;
			}
			ctx.Response.ContentType = Path.GetExtension(name).ToLowerInvariant() switch
			{
				".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg"
			};
			// A capa muda com a versão do jogo (um lançamento novo refaz a foto): uma hora de cópia basta.
			ctx.Response.Headers.CacheControl = "public, max-age=3600";
			await ctx.Response.SendFileAsync(file);
		});
	}
}
