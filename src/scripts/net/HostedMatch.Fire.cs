using Godot;
using System.Collections.Generic;

/// <summary>
/// O poder de fogo na partida autoritativa (o lobo do Barut Darkness; <see cref="FireRules"/>; 11/12). O
/// jogo de quem lança conta o que o gelo conta (a bola, o aviso, em quem pegou, quem encostou nas
/// labaredas: <see cref="ReadIce"/>), e o servidor, que confere o ritmo e onde cada um está, aplica o dano
/// aqui: o estouro e a queima da bola, o golpe do chão de fogo, a queima de quem fica dentro dele e o golpe
/// das labaredas. Cada parcela é um acerto como os outros (o abate, o feed, a barra de vida de todos), de
/// quem lançou, "lobo_fogo".
/// </summary>
public partial class HostedMatch
{
	/// <summary>As queimas da bola em andamento: (quem lançou, quem queima).</summary>
	private readonly BurnLedger<(long Caster, long Victim)> _fireBurns = new();

	/// <summary>O chão de fogo aceso de cada lançador.</summary>
	private readonly Dictionary<long, FireZone<long>> _fireZones = new();

	/// <summary>A bola estourou (<paramref name="area"/> falso) ou o chão de fogo acendeu, em
	/// <paramref name="point"/>, nestes (já conferidos: do outro time, ao alcance).</summary>
	private void FireLand(long caster, bool area, Vector3 point, List<long> victims)
	{
		if (area)
		{
			var zone = new FireZone<long>(new System.Numerics.Vector3(point.X, point.Y, point.Z), IceRules.AreaSeconds);
			foreach (long id in victims) zone.Touched.Add(id);
			_fireZones[caster] = zone;
		}
		foreach (long id in victims)
		{
			FireHit(caster, id, area ? FireRules.AreaImpact : FireRules.BallImpact, point);
			if (!area) _fireBurns.Ignite((caster, id), FireRules.BallBurnDps, FireRules.BallBurnSeconds);
		}
	}

	/// <summary>Estes atravessaram as labaredas do chão de fogo de <paramref name="caster"/> (conferido):
	/// o golpe delas, uma vez por pessoa e por chão.</summary>
	private void FireTouch(long caster, List<long> victims)
	{
		if (!_fireZones.TryGetValue(caster, out FireZone<long> zone)) return;
		foreach (long id in victims)
			if (zone.Touched.Add(id))
				FireHit(caster, id, FireRules.WallTouchDamage, ToGodot(zone.Center));
	}

	/// <summary>O passo do fogo (de <see cref="Tick"/>): as parcelas das queimas e quem está dentro de um
	/// chão de fogo aceso.</summary>
	private void TickFire(double delta)
	{
		if (_fireBurns.Count > 0)
			foreach (var ((caster, victim), amount) in _fireBurns.Tick(delta))
				FireHit(caster, victim, amount, FirePlace(victim) ?? Vector3.Zero, unseen: true);

		if (_fireZones.Count == 0) return;
		var over = new List<long>();
		foreach (var (caster, zone) in _fireZones)
		{
			zone.Left -= delta;
			if (zone.Lit && Referee.Find(caster) is { } seat)
				foreach (Referee.Seat other in Referee.Seats)
				{
					if (other.Id == caster || other.Team == seat.Team || FirePlace(other.Id) is not Vector3 at) continue;
					if (zone.Holds(new System.Numerics.Vector3(at.X, at.Y, at.Z), 0.25f))
						zone.Inside.Ignite(other.Id, FireRules.AreaDps, delta * 1.5);
				}
			foreach (var (victim, amount) in zone.Inside.Tick(delta))
				FireHit(caster, victim, amount, ToGodot(zone.Center), unseen: true);
			if (!zone.Lit && zone.Inside.Count == 0) over.Add(caster);
		}
		foreach (long caster in over) _fireZones.Remove(caster);
	}

	/// <summary>Onde está o meio do corpo de alguém, vivo, para o servidor (o jogador, o bot que ele roda, o
	/// bot que um jogo move); nulo se não está vivo ou não se sabe.</summary>
	private Vector3? FirePlace(long id)
	{
		if (_bodies.TryGetValue(id, out ServerBody body)) return body.Alive ? body.Body.GlobalPosition : null;
		if (_bots.TryGetValue(id, out HostedBot bot)) return bot.Health.IsDead ? null : bot.Body.GlobalPosition;
		if (_botPoses.TryGetValue(id, out var pose)) return pose.Position;
		return null;
	}

	private static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

	/// <summary>Uma parcela de fogo de <paramref name="caster"/> em <paramref name="target"/>, pelo caminho de
	/// todo acerto aceito: o jogador (ApplyHit), o bot que o servidor roda (HitBot) ou o que um jogo move (vai
	/// para o dono). <paramref name="unseen"/>: a parcela de uma queima, que o jogo de quem lançou não vê sair
	/// (o estouro e as labaredas ele já viu pegar, e já deu o retorno).</summary>
	private void FireHit(long caster, long target, float amount, Vector3 from, bool unseen = false)
	{
		if (amount <= 0) return;
		Referee.Seat seat = Referee.Find(target);
		if (seat == null || Referee.Find(caster) == null || !Referee.CanHit(caster, target, System.Math.Min(amount, Referee.MaxHit))) return;
		var hit = new ClaimedHit { Shooter = caster, Target = target, Amount = amount, Cause = KillCause.Wolf, Weapon = FireRules.KillId, From = from, ViewTick = double.NaN, Unseen = unseen };
		if (_bots.TryGetValue(target, out HostedBot hosted))
		{
			if (!hosted.Health.IsDead) HitBot(hit, hosted, amount, false);
			return;
		}
		if (seat.IsBot)
		{
			SendHitToOwner(hit, seat, amount, false);
			return;
		}
		if (!_bodies.TryGetValue(target, out ServerBody victim) || !victim.Alive || victim.Health.IsProtected) return;
		HitsAccepted++;
		ApplyHit(hit, victim, amount, false);
	}
}
