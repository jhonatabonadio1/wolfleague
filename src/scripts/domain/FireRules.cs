using System.Collections.Generic;

/// <summary>
/// O poder de fogo do lobo do Barut Darkness (pedido do Jhon, 11/12: "o lobo dele tem chamas nas mãos ao
/// invés de gelo… ao invés de congelar, ele queima: não deixa lento, mas dá dano enquanto a pessoa queima";
/// "ultimate é chão de fogo… muitíssimo dano a quem está dentro do círculo ou encosta nas labaredas ao redor;
/// quem encostar nas labaredas toma muito mais dano, quase morrendo"), em números e regras puras.
///
/// O gesto é o do gelo — a mesma mira, a mesma bola (uma por uivo), o mesmo aviso da ultimate, o mesmo
/// círculo e o mesmo anel na borda (<see cref="IceRules"/>: alcance, raio, tempos, quem está dentro, quem
/// encosta). O que muda é o que acontece em quem é pego:
///
/// - **Bola de fogo**: quem é inimigo no raio do estouro leva <see cref="BallImpact"/> na hora e queima por
///   <see cref="BallBurnSeconds"/> s a <see cref="BallBurnDps"/> por segundo. Anda e atira normalmente.
/// - **Chão de fogo** (o especial, Q): no golpe, quem está dentro do círculo leva <see cref="AreaImpact"/>, e
///   enquanto o chão arde (<see cref="IceRules.AreaSeconds"/>) quem está dentro queima a
///   <see cref="AreaDps"/> por segundo.
/// - **As labaredas da borda**: não são parede (o fogo não segura ninguém), mas quem as atravessa leva
///   <see cref="WallTouchDamage"/> de uma vez — uma vez por labareda e por pessoa: quase morre.
///
/// O dano é do lobo de quem lançou (o abate conta para ele, "queimado" no feed). Offline quem o aplica é a
/// arma dele; online, o servidor da partida (<c>HostedMatch.Fire</c>), conferindo onde está cada um.
/// </summary>
public static class FireRules
{
	/// <summary>O valor de <c>CharacterSkin.WolfPower</c> que liga o poder.</summary>
	public const string PowerId = "fogo";

	/// <summary>O id do que matou, no feed e nas estatísticas.</summary>
	public const string KillId = "lobo_fogo";

	/// <summary>A bola: o estouro (na hora) e a queima depois (Jhon: "dá dano enquanto a pessoa queima").
	/// Juntos, 63 — um terço da vida de um humano: a bola abre a luta, não a decide.</summary>
	public const float BallImpact = 15f;
	public const float BallBurnSeconds = 4f;
	public const float BallBurnDps = 12f;

	/// <summary>O chão de fogo: o golpe em quem está dentro, e quanto arde por segundo enquanto se fica
	/// dentro (Jhon: "muitíssimo dano"). Quem fica dentro do círculo inteiro leva 50 + 4,5 × 40 = 230 — mais
	/// que a vida de um humano (200): ficar é morrer, a saída é atravessar as labaredas.</summary>
	public const float AreaImpact = 50f;
	public const float AreaDps = 40f;

	/// <summary>Encostar nas labaredas da borda (Jhon: "toma muito mais dano, quase morrendo"): 170 de uma
	/// vez, 85% da vida de um humano. Quem estava inteiro sai com 30; o lobo, com o escudo, sai com 130.</summary>
	public const float WallTouchDamage = 170f;

	/// <summary>A queima não sai a cada passo: junta e sai em parcelas deste tamanho (cada parcela é um
	/// acerto — o som, o número, a seta), no máximo a cada <see cref="TickSeconds"/>.</summary>
	public const float TickSeconds = 0.25f;

	/// <summary>Quanto tempo quem foi pego aparece pegando fogo depois de sair do chão de fogo (s).</summary>
	public const float AfterglowSeconds = 1.2f;

	/// <summary>O tempo (s) que o corpo aparece em chamas: pela bola, a queima; pelo chão, o tempo dele.</summary>
	public static float BurnSeconds(bool area) => area ? IceRules.AreaSeconds : BallBurnSeconds;
}

/// <summary>
/// As queimas em andamento, de um lançador (offline: a arma dele) ou da partida inteira (o servidor): quem
/// queima, a quanto por segundo e até quando, e o que já se juntou para sair na próxima parcela. Quem
/// carrega isto dá o passo (<see cref="Tick"/>) e aplica o que ele devolve.
/// </summary>
public sealed class BurnLedger<TKey> where TKey : notnull
{
	private sealed class Burn
	{
		public double Left, Since;
		public float Dps, Pending;
	}

	private readonly Dictionary<TKey, Burn> _burns = new();

	public int Count => _burns.Count;

	public bool Burning(TKey key) => _burns.ContainsKey(key);

	/// <summary>Começa (ou renova) uma queima. Uma pessoa queima uma vez só: a mais forte vale, e o tempo é o
	/// mais longo dos dois.</summary>
	public void Ignite(TKey key, float dps, double seconds)
	{
		if (_burns.TryGetValue(key, out Burn burn))
		{
			burn.Dps = System.Math.Max(burn.Dps, dps);
			burn.Left = System.Math.Max(burn.Left, seconds);
			return;
		}
		_burns[key] = new Burn { Left = seconds, Dps = dps };
	}

	/// <summary>A pessoa morreu ou saiu: a queima dela acaba sem sair o resto.</summary>
	public void Remove(TKey key) => _burns.Remove(key);

	public void Clear() => _burns.Clear();

	/// <summary>Um passo de <paramref name="delta"/> s. Devolve as parcelas que saem agora: a cada
	/// <see cref="FireRules.TickSeconds"/>, e o resto quando a queima acaba.</summary>
	public List<(TKey Key, float Amount)> Tick(double delta)
	{
		var due = new List<(TKey, float)>();
		var done = new List<TKey>();
		foreach (var (key, burn) in _burns)
		{
			double step = System.Math.Min(delta, System.Math.Max(burn.Left, 0));
			burn.Pending += burn.Dps * (float)step;
			burn.Left -= delta;
			burn.Since += delta;
			bool over = burn.Left <= 0;
			if ((burn.Since >= FireRules.TickSeconds || over) && burn.Pending > 0.01f)
			{
				due.Add((key, burn.Pending));
				burn.Pending = 0;
				burn.Since = 0;
			}
			if (over) done.Add(key);
		}
		foreach (TKey key in done) _burns.Remove(key);
		return due;
	}
}

/// <summary>
/// Um chão de fogo aceso: o centro, quanto falta para apagar, o time de quem lançou, e quem já atravessou as
/// labaredas (cada um leva o golpe delas uma vez). Quem estava dentro no golpe conta como já tocado: as
/// labaredas são para quem entra ou sai, não para quem foi pego no meio.
/// </summary>
public sealed class FireZone<TKey> where TKey : notnull
{
	public System.Numerics.Vector3 Center;
	public double Left;
	public readonly HashSet<TKey> Touched = new();
	/// <summary>Quem está dentro agora (para a queima de quem fica): o que se juntou por pessoa.</summary>
	public readonly BurnLedger<TKey> Inside = new();

	public FireZone(System.Numerics.Vector3 center, double seconds)
	{
		Center = center;
		Left = seconds;
	}

	public bool Lit => Left > 0;

	/// <summary>Um corpo com o meio em <paramref name="at"/> está dentro do círculo (pelo chão e na altura).</summary>
	public bool Holds(System.Numerics.Vector3 at, float slack = 0f)
	{
		float flat = new System.Numerics.Vector2(at.X - Center.X, at.Z - Center.Z).Length();
		return IceRules.InArea(flat, at.Y - IceRules.BodyHalfHeight - Center.Y, slack);
	}

	/// <summary>Um corpo com o meio em <paramref name="at"/> está nas labaredas da borda.</summary>
	public bool OnFlames(System.Numerics.Vector3 at, float slack = 0f)
	{
		float flat = new System.Numerics.Vector2(at.X - Center.X, at.Z - Center.Z).Length();
		return IceRules.OnWall(flat, at.Y - IceRules.BodyHalfHeight - Center.Y, slack);
	}
}
