using Godot;
using System.Collections.Generic;

/// <summary>
/// A faca: saída silenciosa e último recurso. Não faz ruído para os bots.
///
/// Dois golpes (Jhon, 24/11): o clique esquerdo, rápido, e a
/// <b>estocada</b> no botão direito — mais lenta e mais forte, e mata
/// quem é pego pelas costas (<see cref="CombatRules.KnifeStab"/>). A
/// estocada é o começo do "inspecionar" do conjunto (a mão sobe, crava
/// para a frente e volta); a tecla F, que tocava o inspecionar, saiu.
///
/// O machado (12/12) usa os mesmos dois golpes com os tempos dele
/// (<see cref="Arsenal.KnifeStats"/>): a machadada pega um instante depois
/// do clique (a cabeça tem de descer: <see cref="TickSwing"/>), e a de duas
/// mãos, no botão direito, demora mais que a estocada.
/// </summary>
public partial class Weapon
{
	[ExportGroup("Faca")]
	[Export] public float KnifeDamage = 85f;

	/// <summary>Velocidade com a faca na mão, sobre a do humano com a arma.
	/// 1,28 desde 26/11 (era 1,037: 3,58 m/s com o humano a 3,46; Jhon:
	/// "aumentar velocidade de movimento com faca equipada"): 3,84 m/s com o
	/// humano a 3,0, ainda abaixo do lobo a pé (4,15 no Bruto).</summary>
	[Export] public float KnifeSpeedMultiplier = 1.28f;
	[Export] public float KnifeRange = 2.2f;
	/// <summary>Tempo entre dois golpes. 0,40 s desde 19/11 (era 0,55: "o
	/// ataque da faca precisa responder clique a clique, sendo um pouco
	/// mais rápido"). O clique dado no meio de um golpe não se perde: fica
	/// guardado e sai quando o golpe acaba (<see cref="TryAttack"/>).</summary>
	[Export] public float KnifeCooldown = 0.40f;

	/// <summary>O tempo entre golpes da faca na mão: o comum vezes o da
	/// versão (o machado, o dobro).</summary>
	public float MeleeCooldown => KnifeCooldown * Arsenal.KnifeStats(MeleeId).Cooldown;

	/// <summary>A estocada (botão direito): o dano de frente, quanto vale
	/// pelas costas, o cone das costas (graus entre o golpe e a frente do
	/// alvo), quando o dano sai (a lâmina chega à frente no quadro 6 do
	/// clipe) e quanto a faca fica ocupada. Pelas costas, 240 mata um humano
	/// de vida cheia (200); de frente, 120 não mata sozinho.</summary>
	[ExportGroup("Faca: estocada")]
	[Export] public float KnifeStabDamage = 120f;
	[Export] public float KnifeStabBehind = 2f;
	[Export] public float KnifeStabCone = 60f;
	[Export] public float KnifeStabHitDelay = 0.2f;
	[Export] public float KnifeStabCooldown = 0.8f;

	/// <summary>A estocada começou (a mão anima, o som sai).</summary>
	[Signal] public delegate void StabbedEventHandler();

	private double _stabHitIn = -1, _swingHitIn = -1;

	/// <summary>No meio da estocada: o dano ainda vai sair.</summary>
	public bool IsStabbing => _stabHitIn >= 0;

	/// <summary>A machadada ainda está descendo: o dano vai sair em <see cref="Arsenal.KnifeStats"/>.HitDelay.</summary>
	public bool IsSwinging => _swingHitIn >= 0;

	/// <summary>Botão direito com a faca: a estocada, se a faca está livre.</summary>
	public bool TryStab()
	{
		if (_form == null || _form.IsWolf || !_form.CanAttack || _health.IsDead) return false;
		if (HumanSlot != Slot.Knife || _cooldown > 0 || _stabHitIn >= 0 || !Arena.IsLive(_body)) return false;

		var knife = Arsenal.KnifeStats(MeleeId);
		_cooldown = KnifeStabCooldown * knife.Cooldown;
		_attackQueue = 0;
		_swingHitIn = -1;
		_stabHitIn = KnifeStabHitDelay * knife.StabDelay;
		EmitSignal(SignalName.Stabbed);
		return true;
	}

	/// <summary>O dono do boneco estocou: o boneco repete (o dano é da
	/// máquina do dono; aqui o golpe só anima e tira sangue).</summary>
	public void RemoteStab()
	{
		if (_form.IsWolf || _health.IsDead) return;
		if (HumanSlot != Slot.Knife)
		{
			HumanSlot = Slot.Knife;
			AnnounceHeld();
		}
		_cooldown = 0;
		_stabHitIn = -1;
		TryStab();
	}

	private void TickStab(double delta)
	{
		if (_stabHitIn < 0) return;
		_stabHitIn -= delta;
		if (_stabHitIn > 0) return;
		_stabHitIn = -1;
		if (_health.IsDead || _form.IsWolf || HumanSlot != Slot.Knife) return;

		var knife = Arsenal.KnifeStats(MeleeId);
		Vector3 from = _head.GlobalPosition;
		Vector3 forward = -_head.GlobalTransform.Basis.Z;
		Vector3 to = from + forward * (KnifeRange * knife.Range);
		Health hit = Trace(from, to, Targets(), false, out Vector3 impact, out Node wall, out bool headshot);
		if (hit == null)
		{
			KnifeMark(wall, impact, stab: true);
			return;
		}

		// As costas: a frente do corpo de quem levou (o giro dele) contra o golpe.
		bool behind = false;
		if (hit.GetParent() is Node3D target)
		{
			Vector3 facing = -target.GlobalTransform.Basis.Z;
			behind = CombatRules.FromBehind(facing.X, facing.Z, forward.X, forward.Z, KnifeStabCone);
		}
		float damage = CombatRules.KnifeStab(KnifeStabDamage * knife.Damage, behind, KnifeStabBehind, headshot, HeadshotMultiplier);
		Bleed(hit, impact, forward, behind ? 1.6f : 1.2f);
		Damage(hit, damage, from, headshot);
	}

	/// <summary>A faca pegou na parede (Jhon, 27/11: "assim como os tiros marcam as paredes, as facas
	/// devem dar umas cortadas e o botão direito da faca furar"): o corte ou o furo fica marcado, e o
	/// estalo do material toca, como o da bala. Só o que se vê e ouve: no servidor (sem tela), nada.</summary>
	private void KnifeMark(Node wall, Vector3 impact, bool stab)
	{
		if (wall == null || _body is Player { Driven: true }) return;
		BulletMarks.AddKnife(_body.GetParent(), impact, _lastNormal, wall, stab);
		EmitSignal(SignalName.WorldHit, impact, _lastNormal, wall);
	}

	/// <summary>
	/// Facada. Não faz ruído de tiro: é a arma de quem está se movendo
	/// em silêncio e não quer entregar a posição por um abate.
	/// </summary>
	private void Knife()
	{
		// A versão da faca muda um pouco o dano, o ritmo e o alcance (Arsenal.KnifeStats).
		var knife = Arsenal.KnifeStats(MeleeId);
		_cooldown = KnifeCooldown * knife.Cooldown;
		EmitSignal(SignalName.Fired);

		// O machado: a cabeça leva um instante para chegar (o clipe da mão desce nesse
		// tempo); o dano sai quando ela chega (TickSwing). A faca pega no clique.
		if (knife.HitDelay > 0f)
		{
			_swingHitIn = knife.HitDelay;
			return;
		}
		KnifeHit();
	}

	private void TickSwing(double delta)
	{
		if (_swingHitIn < 0) return;
		_swingHitIn -= delta;
		if (_swingHitIn > 0) return;
		_swingHitIn = -1;
		if (_health.IsDead || _form.IsWolf || HumanSlot != Slot.Knife) return;
		KnifeHit();
	}

	/// <summary>O golpe rápido pegando: o raio da faca, o sangue e o dano.</summary>
	private void KnifeHit()
	{
		var knife = Arsenal.KnifeStats(MeleeId);
		Vector3 from = _head.GlobalPosition;
		Vector3 to = from - _head.GlobalTransform.Basis.Z * (KnifeRange * knife.Range);

		Health hit = Trace(from, to, Targets(), false, out Vector3 impact, out Node wall, out bool headshot);
		if (hit == null)
		{
			KnifeMark(wall, impact, stab: false);
			return;
		}

		float damage = KnifeDamage * knife.Damage * (headshot ? HeadshotMultiplier : 1f);
		// A facada tira sangue, como o tiro e a garra (Jhon, 24/11: "as facadas tiram sangue do oponente?").
		Bleed(hit, impact, (to - from).Normalized(), headshot ? 1.4f : 1f);

		Damage(hit, damage, from, headshot);
	}
}
