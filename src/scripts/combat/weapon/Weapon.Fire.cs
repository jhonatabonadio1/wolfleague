using Godot;
using System.Collections.Generic;

/// <summary>
/// O poder de fogo do lobo (o Barut Darkness; pedido do Jhon, 11/12): o que a bola e o chão de fogo fazem em
/// quem pegam. O gesto — a mira, a bola, o uivo que a carrega, o aviso, o golpe no chão e as labaredas na
/// borda — é o do gelo (Weapon.Ice.cs); os números são de <see cref="FireRules"/>.
///
/// - A bola estoura: <see cref="FireRules.BallImpact"/> na hora em quem está no raio, e a queima depois.
/// - O chão de fogo: <see cref="FireRules.AreaImpact"/> no golpe em quem está dentro, e
///   <see cref="FireRules.AreaDps"/> por segundo enquanto se fica dentro.
/// - As labaredas da borda: quem as atravessa leva <see cref="FireRules.WallTouchDamage"/> de uma vez.
///
/// **Quem aplica o dano**: offline (e no repasse), a arma de quem lançou, pelo caminho de todo golpe
/// (<see cref="Damage"/>: o abate, o feed e a carga do especial vêm junto). Na partida autoritativa o jogo
/// de quem lançou só conta onde pegou (os mesmos pacotes do gelo, NetMatch) e quem aplica é o servidor, que
/// confere onde cada um está (HostedMatch.Fire.cs). As chamas no corpo de quem foi pego
/// (<see cref="FireCatch"/>) aparecem em todo jogo.
/// </summary>
public partial class Weapon
{
	/// <summary>Na partida autoritativa o dano do fogo é do servidor: daqui só sai o que se vê.</summary>
	private static bool FireByServer => NetMatch.Current is { Authoritative: true };

	/// <summary>As queimas da bola em andamento (offline): a vida de quem queima, pelo id do corpo.</summary>
	private readonly BurnLedger<ulong> _fireBurns = new();
	private readonly Dictionary<ulong, (Health Health, Node3D Body)> _fireTargets = new();

	/// <summary>O chão de fogo aceso (offline): quem fica dentro queima.</summary>
	private FireZone<ulong> _fireZone;

	/// <summary>A bola estourou ou o chão de fogo pegou (Weapon.Ice: LandIce). As chamas em quem foi pego, em
	/// todo jogo; o dano, aqui, se não é o servidor quem aplica.</summary>
	private void FireLanded(bool area, Vector3 point, List<Node3D> victims)
	{
		float seconds = FireRules.BurnSeconds(area);
		foreach (Node3D victim in victims) FireCatch.Apply(victim, seconds, _health.Team);
		if (area) _fireZone = new FireZone<ulong>(N(point), IceRules.AreaSeconds);
		if (FireByServer) return;

		foreach (Node3D victim in victims)
		{
			if (victim.GetNodeOrNull<Health>("Health") is not Health health) continue;
			ulong id = victim.GetInstanceId();
			_fireTargets[id] = (health, victim);
			FireDamage(health, area ? FireRules.AreaImpact : FireRules.BallImpact, point);
			if (area) _fireZone.Touched.Add(id);
			else _fireBurns.Ignite(id, FireRules.BallBurnDps, FireRules.BallBurnSeconds);
		}
	}

	/// <summary>Estes atravessaram as labaredas da borda (Weapon.Ice: a barreira de pé).</summary>
	private void FireTouched(List<Node3D> victims)
	{
		foreach (Node3D victim in victims)
		{
			FireCatch.Apply(victim, FireRules.AfterglowSeconds + 1f, _health.Team);
			if (FireByServer || victim.GetNodeOrNull<Health>("Health") is not Health health) continue;
			FireDamage(health, FireRules.WallTouchDamage, victim.GlobalPosition);
		}
	}

	/// <summary>O chão de fogo arde em quem está dentro, a cada passo enquanto ele está aceso.</summary>
	private void BurnInside(double delta)
	{
		if (_fireZone == null || !_fireZone.Lit) return;
		foreach (CharacterBody3D enemy in IceEnemies())
		{
			if (!_fireZone.Holds(N(enemy.GlobalPosition))) continue;
			ulong id = enemy.GetInstanceId();
			// Quem entrou depois (ou segue dentro) aparece pegando fogo enquanto está ali.
			FireCatch.Apply(enemy, FireRules.AfterglowSeconds, _health.Team);
			if (FireByServer || enemy.GetNodeOrNull<Health>("Health") is not Health health) continue;
			_fireTargets[id] = (health, enemy);
			// Uma queima de um passo e pouco: arde enquanto ele está dentro, para quando sai.
			_fireZone.Inside.Ignite(id, FireRules.AreaDps, delta * 1.5);
		}
	}

	/// <summary>O passo das queimas: as parcelas que saem agora viram golpes.</summary>
	private void TickFire(double delta)
	{
		if (_fireZone != null)
		{
			_fireZone.Left -= delta;
			foreach (var (id, amount) in _fireZone.Inside.Tick(delta)) BurnHit(id, amount);
			if (!_fireZone.Lit && _fireZone.Inside.Count == 0) _fireZone = null;
		}
		if (_fireBurns.Count == 0) return;
		foreach (var (id, amount) in _fireBurns.Tick(delta)) BurnHit(id, amount);
	}

	private void BurnHit(ulong id, float amount)
	{
		if (!_fireTargets.TryGetValue(id, out var target) || !IsInstanceValid(target.Health) || target.Health.IsDead)
		{
			_fireBurns.Remove(id);
			return;
		}
		FireDamage(target.Health, amount, IsInstanceValid(target.Body) ? target.Body.GlobalPosition + Vector3.Up * 0.3f : _body.GlobalPosition);
	}

	/// <summary>Um golpe de fogo, pelo caminho de todo golpe (o abate e o feed: "lobo_fogo"). Cada parcela da
	/// queima é um acerto para quem lançou: o marcador e o X na mira, até a queima acabar
	/// (<see cref="PowerHit"/>).</summary>
	private void FireDamage(Health target, float amount, Vector3 from)
	{
		if (target == null || target.IsDead || amount <= 0) return;
		string before = _wolfHit;
		_wolfHit = FireRules.KillId;
		_powerDamage = true;
		Damage(target, amount, from, false);
		_powerDamage = false;
		_wolfHit = before;
	}
}

/// <summary>O fogo num corpo qualquer: as chamas em volta dele até passar (<see cref="FireFx.Burning"/>).
/// Não deixa lento: quem queima anda e atira como antes — o fogo é dano, que vem pela vida.</summary>
public static class FireCatch
{
	public static void Apply(Node3D body, float seconds, int casterTeam = 0)
	{
		if (body == null || !GodotObject.IsInstanceValid(body)) return;
		FireFx.Burning(body, seconds, IceFx.IsFoe(body, casterTeam));
	}
}
