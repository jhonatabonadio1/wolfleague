using System;
using System.Security.Cryptography;

namespace Alcateia.Dominio.Painel;

/// <summary>
/// A imagem que o painel envia para uma notícia (Jhon, 11/12: "quero poder
/// fazer upload da imagem que eu quiser na notícia"). O que é uma imagem
/// aceita, o nome que ela ganha e como se reconhece esse nome no campo
/// <c>image</c> de um banner ou de uma notícia — tudo sem banco e sem HTTP.
///
/// O nome é o começo do SHA-256 dos bytes: a mesma imagem enviada duas
/// vezes é um arquivo só, e um nome nunca passa a apontar para outra
/// imagem — por isso o jogo, o cliente de instalação e o navegador podem
/// guardá-la para sempre.
/// </summary>
public static class ImageRules
{
	/// <summary>O maior arquivo aceito. Um PNG de 1920 × 1080 bem comprimido
	/// cabe; uma foto de câmera, não — e nem devia: ela ia inteira para
	/// cada jogador que abre o jogo.</summary>
	public const int MaxBytes = 2 * 1024 * 1024;

	/// <summary>Onde o jogo e o cliente a pedem: <c>GET /v1/imagens/{id}</c>.</summary>
	public const string PathPrefix = "/v1/imagens/";

	private const int IdLength = 24;

	/// <summary>O tipo da imagem pelos primeiros bytes (PNG, JPEG ou WebP);
	/// nulo para qualquer outra coisa. A extensão e o Content-Type que o
	/// navegador manda não valem: só o conteúdo.</summary>
	public static string Sniff(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
			&& bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A) return "image/png";
		if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "image/jpeg";
		if (bytes.Length >= 12 && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
			&& bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P') return "image/webp";
		return null;
	}

	/// <summary>Confere o arquivo e diz o tipo dele; recusa o que não é
	/// imagem, está vazio ou passa do tamanho.</summary>
	public static string Check(byte[] bytes)
	{
		if (bytes == null || bytes.Length == 0) throw new Failure(FailureKind.Invalid, "imagem_vazia", "Nenhum arquivo chegou.");
		if (bytes.Length > MaxBytes) throw new Failure(FailureKind.TooLarge, "imagem_grande", $"A imagem passa de {MaxBytes / (1024 * 1024)} MB.");
		return Sniff(bytes) ?? throw new Failure(FailureKind.Invalid, "imagem_invalida", "O arquivo não é PNG, JPEG nem WebP.");
	}

	/// <summary>O nome da imagem: 24 dígitos hexadecimais do SHA-256 dela.</summary>
	public static string IdOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..IdLength].ToLowerInvariant();

	public static string PathOf(string id) => PathPrefix + id;

	/// <summary>Um nome que este servidor pode ter dado: só dígitos hexadecimais, no tamanho certo.</summary>
	public static bool IsId(string id)
	{
		if (id == null || id.Length != IdLength) return false;
		foreach (char c in id)
			if (!(c is >= '0' and <= '9' or >= 'a' and <= 'f')) return false;
		return true;
	}

	/// <summary>O campo <c>image</c> de uma notícia aponta para uma imagem
	/// enviada (e não para a capa de um mapa)?</summary>
	public static bool IsPath(string image) => TryId(image, out _);

	public static bool TryId(string path, out string id)
	{
		id = null;
		if (path == null || !path.StartsWith(PathPrefix, StringComparison.Ordinal)) return false;
		string rest = path[PathPrefix.Length..];
		if (!IsId(rest)) return false;
		id = rest;
		return true;
	}

	/// <summary>O maior link aceito num botão ou numa notícia.</summary>
	public const int MaxLinkLength = 300;

	/// <summary>Um link que o jogo e o cliente de instalação abrem no
	/// navegador: só <c>http</c> e <c>https</c>, absoluto. Vazio fica vazio;
	/// o resto é recusado.</summary>
	public static string Link(string text)
	{
		text = (text ?? "").Trim();
		if (text.Length == 0) return "";
		if (text.Length > MaxLinkLength) throw new Failure(FailureKind.Invalid, "link_invalido", $"O link passa de {MaxLinkLength} letras.");
		if (!Uri.TryCreate(text, UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
			throw new Failure(FailureKind.Invalid, "link_invalido", "O link precisa começar com http:// ou https://.");
		return text;
	}
}
