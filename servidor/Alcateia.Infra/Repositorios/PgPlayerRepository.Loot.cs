using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Alcateia.Aplicacao.Jogo;
using Alcateia.Aplicacao.Portas;
using Alcateia.Dominio;
using Alcateia.Dominio.Loja;
using Alcateia.Infra.Banco;

namespace Alcateia.Infra.Repositorios;

/// <summary>As caixas de recompensa no banco: abrir (tabela loot_openings e
/// as contagens da garantia, em profiles) e o que o painel mostra delas.</summary>
public sealed partial class PgPlayerRepository
{
	/// <summary>Quantas caixas cada nível alcançado rende — a configuração
	/// <c>caixas</c> do painel, ligada na composição do servidor. Sem ela
	/// (um repositório montado sozinho), nenhuma.</summary>
	public static Func<int> BoxesPerLevel { get; set; }

	public Task<LootReceipt> OpenBox(long accountId, string boxId, string requestId, Func<BoxContext, LootPrize> decide) =>
		_db.Transaction(async c =>
		{
			// A conta fica travada até o fim: o segundo pedido espera o primeiro.
			PgResult profile = await c.Query("select xp, loot_dry_epic, loot_dry_legendary from profiles where account_id = $1 for update", accountId);
			if (profile.Empty) throw new Failure(FailureKind.NotFound, "conta_inexistente", "Essa conta não existe.");

			// O mesmo pedido de novo (duplo clique, a rede mandando outra vez):
			// o prêmio da primeira vez, sem gastar outra caixa.
			if (requestId != null)
			{
				PgResult done = await c.Query("select * from loot_openings where account_id = $1 and request_id = $2", accountId, requestId);
				if (!done.Empty) return await Receipt(c, accountId, boxId, PrizeOf(done, 0));
			}

			PgResult used = await c.Query(
				"update inventory set uses = uses - 1 where account_id = $1 and item_id = $2 and uses > 0 returning uses", accountId, boxId);
			if (used.Empty) throw new Failure(FailureKind.Conflict, "sem_caixa", "Você não tem caixa para abrir.");
			if (used.Int(0, "uses") == 0) await c.Query("delete from inventory where account_id = $1 and item_id = $2", accountId, boxId);

			PgResult has = await c.Query("select * from inventory where account_id = $1", accountId);
			var owned = new Dictionary<string, OwnedItem>();
			for (int i = 0; i < has.Rows.Count; i++) owned[has.Text(i, "item_id")] = Owned(has, i);

			long xp = profile.Long(0, "xp");
			LootPrize prize = decide(new BoxContext(xp, profile.Int(0, "loot_dry_epic"), profile.Int(0, "loot_dry_legendary"), owned));

			PgResult opened = await c.Query(
				"insert into loot_openings (account_id, box_id, request_id, kind, rarity, item_id, days, amount, duplicate, pity, expires_at) " +
				"values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11) returning id",
				accountId, boxId, requestId, prize.Kind, prize.Rarity, prize.ItemId, prize.Days, prize.Amount, prize.Duplicate, prize.Pity, prize.ExpiresAt);
			string reference = "caixa/" + opened.Long(0, "id");

			if (prize.Cash > 0) await Adjust(c, accountId, Currency.Presas, prize.Cash, "caixa", reference, null);
			if (prize.GrantsItem) await Grant(c, accountId, prize.ItemId, prize.ExpiresAt, "caixa", prize.Uses);
			if (prize.Xp > 0)
			{
				await c.Query("update profiles set xp = xp + $2, updated_at = now() where account_id = $1", accountId, prize.Xp);
				// O XP da caixa também sobe de nível — e o nível novo traz outra caixa.
				await PayPromotions(c, accountId, xp, xp + prize.Xp, reference);
			}

			await c.Query("update profiles set loot_dry_epic = $2, loot_dry_legendary = $3 where account_id = $1", accountId, prize.DryEpic, prize.DryLegendary);
			return await Receipt(c, accountId, boxId, prize);
		});

	public Task<bool> GrantOnce(long accountId, string periodKey, string itemId, int uses) => _db.Transaction(async c =>
	{
		// A chave (conta, período) é do banco: dois pedidos ao mesmo tempo dão uma caixa só.
		PgResult marked = await c.Query(
			"insert into loot_gifts (account_id, period_key, item_id) values ($1, $2, $3) on conflict (account_id, period_key) do nothing",
			accountId, periodKey, itemId);
		if (marked.Affected == 0) return false;
		await Grant(c, accountId, itemId, null, "brinde", uses);
		return true;
	});

	/// <summary>O prêmio e como a conta ficou depois dele.</summary>
	private static async Task<LootReceipt> Receipt(PgConnection c, long accountId, string boxId, LootPrize prize)
	{
		PgResult now = await c.Query(
			"select p.xp, p.presas, coalesce((select uses from inventory i where i.account_id = p.account_id and i.item_id = $2), 0) as boxes " +
			"from profiles p where p.account_id = $1", accountId, boxId);
		return new LootReceipt(prize, now.Long(0, "presas"), now.Long(0, "xp"), now.Int(0, "boxes"));
	}

	private static LootPrize PrizeOf(PgResult r, int i) =>
		new(r.Text(i, "kind"), r.Int(i, "rarity"), r.Text(i, "item_id"), r.Int(i, "days"), r.Long(i, "amount"))
		{
			Duplicate = r.Bool(i, "duplicate"), Pity = r.Bool(i, "pity"), ExpiresAt = r.Date(i, "expires_at")
		};

	public async Task<LootReport> LootReport(int days, int recent)
	{
		PgResult waiting = await _db.Query("select coalesce(sum(uses), 0) as boxes from inventory where item_id in ($1, $2)", LootRules.BoxId, LootRules.GiftId);

		PgResult by = await _db.Query(
			"select kind, rarity, count(*) as boxes, coalesce(sum(amount), 0) as amount from loot_openings " +
			"where at > now() - make_interval(days => $1::int) group by kind, rarity order by kind, rarity", days);
		var counts = new List<LootCount>();
		for (int i = 0; i < by.Rows.Count; i++)
			counts.Add(new LootCount(by.Text(i, "kind"), by.Int(i, "rarity"), by.Int(i, "boxes"), by.Long(i, "amount")));

		PgResult last = await _db.Query(
			"select o.*, a.name, a.tag from loot_openings o join accounts a on a.id = o.account_id order by o.id desc limit $1", Math.Clamp(recent, 1, 200));
		var list = new List<LootOpening>();
		for (int i = 0; i < last.Rows.Count; i++)
			list.Add(new LootOpening(last.Long(i, "id"), last.Date(i, "at").Value, last.Long(i, "account_id"), last.Text(i, "name"), last.Int(i, "tag"), PrizeOf(last, i)));

		return new LootReport(waiting.Long(0, "boxes"), counts, list);
	}
}
