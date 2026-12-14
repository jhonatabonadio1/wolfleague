using System;
using System.Threading.Tasks;
using Alcateia.Aplicacao.Portas;
using Alcateia.Infra.Banco;

namespace Alcateia.Infra.Repositorios;

/// <summary>As imagens das notícias (tabela images). O protocolo do
/// <see cref="PgConnection"/> é só texto: os bytes vão e voltam em
/// hexadecimal (<c>decode</c> e <c>encode</c> do próprio Postgres).</summary>
public sealed class PgImageRepository : IImageRepository
{
	private readonly PgPool _db;

	public PgImageRepository(PgPool db) => _db = db;

	public Task Save(StoredImage image, long adminId) => _db.Exec(
		"insert into images (id, mime, bytes, size, created_by) values ($1, $2, decode($3, 'hex'), $4, $5) on conflict (id) do nothing",
		image.Id, image.Mime, Convert.ToHexString(image.Bytes), image.Bytes.Length, adminId);

	public async Task<StoredImage> Get(string id)
	{
		PgResult r = await _db.Query("select mime, encode(bytes, 'hex') as hex from images where id = $1", id);
		if (r.Empty) return null;
		return new StoredImage(id, r.Text(0, "mime"), Convert.FromHexString(r.Text(0, "hex")));
	}
}
