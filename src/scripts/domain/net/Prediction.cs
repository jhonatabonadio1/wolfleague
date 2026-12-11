using System.Numerics;

/// <summary>
/// O que o jogo previu em cada passo do próprio jogador, para comparar com
/// o que o servidor diz depois (<see cref="Reconcile"/>).
///
/// A correção é por deslocamento: se no passo N o servidor diz que o
/// corpo estava um palmo à esquerda do previsto, o corpo de agora vai um
/// palmo à esquerda, e os passos previstos depois de N também (para a
/// próxima comparação partir do lugar certo). O desenho não pula: quem
/// chama esconde a correção e a solta aos poucos.
///
/// Diferença menor que <see cref="Tolerance"/> é ruído (o ângulo em 2
/// bytes, a física em outra máquina) e fica como está.
/// </summary>
public sealed class Prediction
{
	public const int Capacity = 128;

	/// <summary>Abaixo disto (metros) não corrige.</summary>
	public const float Tolerance = 0.03f;

	/// <summary>
	/// Até isto (metros), a diferença só é corrigida se aparece igual em
	/// <see cref="SmallPersist"/> estados seguidos (10/12). Encostado numa
	/// parede, num canto, o corpo daqui e o do servidor param em lugares que
	/// diferem uns centímetros (a física desfaz a sobreposição de um jeito em
	/// cada máquina, e o lugar vai em centímetros): a correção empurrava o
	/// corpo 3 a 4 cm, a física o devolvia, e o próximo estado corrigia de
	/// novo — 20 a 34 vezes por segundo, as mãos e a tela tremendo ao
	/// encostar (Jhon, 10/12; medido na Cidade, ParedeComBarreiraOnline). A
	/// diferença que vai e volta não se repete igual: fica. A que fica (o
	/// corpo de fato num lugar um pouco diferente) é corrigida uma vez.
	/// </summary>
	public const float SmallError = 0.15f;

	/// <summary>Em quantos estados seguidos a diferença pequena tem de aparecer.</summary>
	public const int SmallPersist = 3;

	private Vector3 _lastSmall;
	private int _smallSeen;

	/// <summary>Acima disto (metros) a correção não é suave: o corpo vai.</summary>
	public const float SnapDistance = 2f;

	private readonly (uint Seq, Vector3 Position, Vector3 Velocity)[] _ring = new (uint, Vector3, Vector3)[Capacity];

	public int Corrections { get; private set; }
	public float LastError { get; private set; }

	/// <summary>A soma e a maior das correções feitas, em metros (para medir).</summary>
	public float ErrorSum { get; private set; }
	public float ErrorMax { get; private set; }

	public void Record(uint seq, Vector3 position, Vector3 velocity) =>
		_ring[seq % Capacity] = (seq, position, velocity);

	/// <summary>
	/// O servidor simulou até o comando <paramref name="seq"/> e o corpo
	/// ficou em <paramref name="server"/>. Devolve o quanto o corpo de agora
	/// deve andar para ficar certo (zero se não precisa).
	/// </summary>
	public Vector3 Reconcile(uint seq, uint newest, Vector3 server)
	{
		var entry = _ring[seq % Capacity];
		if (entry.Seq != seq) return Vector3.Zero;

		Vector3 error = server - entry.Position;
		LastError = error.Length();
		if (LastError < Tolerance)
		{
			_smallSeen = 0;
			return Vector3.Zero;
		}
		if (LastError < SmallError)
		{
			bool same = _smallSeen > 0 && Vector3.Distance(error, _lastSmall) < Tolerance;
			_smallSeen = same ? _smallSeen + 1 : 1;
			_lastSmall = error;
			if (_smallSeen < SmallPersist) return Vector3.Zero;
		}
		_smallSeen = 0;

		Corrections++;
		ErrorSum += LastError;
		if (LastError > ErrorMax) ErrorMax = LastError;
		for (uint s = seq; s <= newest && newest - s < Capacity; s++)
		{
			ref var e = ref _ring[s % Capacity];
			if (e.Seq == s) e.Position += error;
		}
		return error;
	}

	/// <summary>Abaixo disto (m/s) a velocidade não é corrigida.</summary>
	public const float VelocityTolerance = 0.75f;

	/// <summary>Quantas vezes a velocidade foi corrigida (para medir).</summary>
	public int VelocityCorrections { get; private set; }

	/// <summary>
	/// A velocidade que o servidor tinha no passo <paramref name="seq"/>
	/// (10/12). Só a posição era corrigida: quando o corpo daqui e o do
	/// servidor seguiam caminhos diferentes (o servidor subindo a parede, o
	/// jogo caindo), cada estado do mundo puxava o corpo de volta e o passo
	/// seguinte o levava de novo para longe — 25 a 30 correções por segundo, de
	/// 10 a 48 cm, a tela e as mãos tremendo (o registro do Jhon, 10/12). Com a
	/// velocidade certa, o próximo passo já sai do jeito do servidor. Devolve
	/// o quanto a velocidade de agora deve mudar (zero se não precisa).
	/// </summary>
	public Vector3 ReconcileVelocity(uint seq, uint newest, Vector3 server)
	{
		var entry = _ring[seq % Capacity];
		if (entry.Seq != seq) return Vector3.Zero;
		Vector3 error = server - entry.Velocity;
		if (error.Length() < VelocityTolerance) return Vector3.Zero;
		VelocityCorrections++;
		for (uint s = seq; s <= newest && newest - s < Capacity; s++)
		{
			ref var e = ref _ring[s % Capacity];
			if (e.Seq == s) e.Velocity += error;
		}
		return error;
	}

	public void Clear() => System.Array.Clear(_ring);
}
