using System.Numerics;

/// <summary>
/// O poder de gelo do lobo da Eve Winter (pedido do Jhon, 07/12), em números
/// e regras puras — o jogo, o servidor da partida e os testes leem daqui.
///
/// - **Bola de gelo**: uma por uivo completo. Botão direito segurado no chão
///   abre a mira; soltar dispara. A bola voa reto para onde a mira aponta e
///   estoura sozinha ao passar a até <see cref="BallFuse"/> m de um inimigo
///   (ou onde bate): não precisa acertar o corpo nem o chão ao lado dele.
///   Quem é inimigo a até <see cref="BallRadius"/> m do estouro fica lento por
///   <see cref="BallSeconds"/> s: anda a <see cref="BallMoveFactor"/> e atira a
///   <see cref="BallFireFactor"/> da cadência.
/// - **Área de gelo** (o especial, Q): o lobo fica onde está; depois de
///   <see cref="AreaWindup"/> s de aviso (o círculo aparece para todos), quem
///   é inimigo dentro de <see cref="AreaRadius"/> m fica parado de vez por
///   <see cref="AreaSeconds"/> s.
/// </summary>
public static class IceRules
{
	/// <summary>O valor de <c>CharacterSkin.WolfPower</c> que liga o poder.</summary>
	public const string PowerId = "gelo";

	/// <summary>Quem é inimigo a até isto (m) do estouro fica lento (Jhon, 08/12:
	/// "se eu atirar no chão, quem tiver ao redor e for inimigo, congela em uma
	/// área maior" — eram 3,5).</summary>
	public const float BallRadius = 5.5f;
	public const float BallSeconds = 3f;
	/// <summary>Quanto da velocidade de andar sobra (60% mais lento; Jhon,
	/// 08/12: "o tiro da bola de gelo deixa os alvos bem mais lentos, ataque,
	/// movimento, tiros e etc" — sobravam 60%).</summary>
	public const float BallMoveFactor = 0.4f;
	/// <summary>Quanto do ritmo de agir sobra (55% mais lento; sobravam 65%, e
	/// só nos tiros): a espera entre um ataque e o seguinte — tiro, faca,
	/// coronhada, garra, granada, troca de arma — passa nesta fração do tempo.</summary>
	public const float BallFireFactor = 0.45f;
	/// <summary>Velocidade da bola, m/s, e até onde ela vai. (Jhon, 07/12:
	/// "bater mais facilmente no alvo, ter um range maior" — eram 38 e 45.)</summary>
	public const float BallSpeed = 60f;
	public const float BallRange = 80f;
	/// <summary>A bola estoura ao passar a até isto (m) de um inimigo, medido
	/// até a linha do corpo em pé, dos pés à cabeça (Jhon, 07/12: "mirou no
	/// alvo, passou perto ou pegou, congelou"; "normalmente o player vai mirar
	/// no meio do corpo do alvo").</summary>
	public const float BallFuse = 1.5f;
	/// <summary>A área congelada ergue uma barreira na borda: paredes de gelo
	/// que fecham o círculo enquanto ele dura (<c>IceWall</c>). A altura e a
	/// grossura dela, em metros.</summary>
	public const bool AreaWall = true;
	public const float AreaWallHeight = 3.4f;
	public const float AreaWallThickness = 0.9f;

	/// <summary>Encostou na barreira, congelou (Jhon, 08/12: "triscou na
	/// barreira, congelou"): o inimigo que toca nela enquanto ela está de pé
	/// fica parado de vez por <see cref="AreaSeconds"/> s, como quem estava
	/// dentro. Tocar é estar a até isto (m) do meio da parede — a metade da
	/// grossura dela, o corpo e uma folga.</summary>
	public const float WallTouch = 1.0f;

	/// <summary>O corpo encosta na barreira: <paramref name="flat"/> é a
	/// distância dele ao centro da área pelo chão, <paramref name="dy"/> a
	/// altura dos pés dele sobre o chão dela.</summary>
	public static bool OnWall(float flat, float dy, float slack = 0f) =>
		System.Math.Abs(flat - AreaRadius) <= WallTouch + slack && dy >= -1.5f - slack && dy <= AreaWallHeight + slack;

	/// <summary>A bola só estoura se bater em algo ou passar perto de alguém:
	/// a que chega ao fim do alcance no ar some sem pegar ninguém (Jhon,
	/// 08/12: "a área deve ser maior, mas somente se pegar em algo ou
	/// alguém"). O caminho mais curto que o alcance é o que bateu.</summary>
	public static bool BallHits(float length) => length < BallRange - 0.5f;

	/// <summary>Mirando a bola, o lobo anda no máximo a isto (m/s), sem correr
	/// (Jhon, 08/12: "deve andar bem lento e na manha", e de novo: "no andar
	/// fica muito rápido ainda"). É um teto fixo, não uma fração do passo dele:
	/// as melhorias de velocidade do lobo não mexem nisto. (Antes eram 0,3 do
	/// passo, uns 1,2 a 1,4 m/s conforme as melhorias.)</summary>
	public const float AimMoveSpeed = 1.0f;

	/// <summary>Do meio do corpo aos pés e à cabeça (m).</summary>
	public const float BodyHalfHeight = 0.875f;

	public const float AreaRadius = 6f;
	/// <summary>Quem está acima ou abaixo do círculo mais que isto (m) fica de fora.</summary>
	public const float AreaHeight = 2.5f;
	/// (Jhon, 08/12: "a ultimate deve reagir mais rápido: apertou, congelou" —
	/// eram 2 s de aviso. Ficou o tempo do gesto: os braços sobem e as garras
	/// cravam no chão.)
	public const float AreaWindup = 0.4f;
	/// <summary>O aviso da ultimate lançada no ar (Jhon, 08/12: "quando ele
	/// triscar no chão já deve pôr a bola, sem o pequeno delay, pois ele
	/// começou a ultar no ar"): os braços já estão no alto, então ao pousar
	/// só falta o golpe das garras no chão.</summary>
	public const float AreaLandWindup = 0.14f;
	/// <summary>Quanto a área congela (s), e quanto a barreira fica de pé (Jhon,
	/// 08/12: "a ult do lobo dura mais 2 seg" — eram 2,5).</summary>
	public const float AreaSeconds = 4.5f;

	/// <summary>Dentro da área: distância no chão e diferença de altura.</summary>
	public static bool InArea(float flatDistance, float heightDifference, float slack = 0f) =>
		flatDistance <= AreaRadius + slack && System.Math.Abs(heightDifference) <= AreaHeight + slack;

	/// <summary>
	/// Por onde a bola passa mais perto de um corpo em pé: ela sai de
	/// <paramref name="from"/> no rumo <paramref name="heading"/> (de tamanho
	/// 1) e anda <paramref name="length"/> m; o corpo é a linha vertical em
	/// volta de <paramref name="body"/> (o meio dele). Devolve quanto a bola
	/// andou até esse ponto e a que distância do corpo ele fica.
	/// </summary>
	public static (float Along, float Distance) Approach(Vector3 from, Vector3 heading, float length, Vector3 body, float halfHeight = BodyHalfHeight)
	{
		Vector3 r = from - body;
		float b = heading.Y, c = Vector3.Dot(heading, r), f = r.Y;
		float denom = 1f - b * b;
		float along = denom > 1e-5f ? System.Math.Clamp((b * f - c) / denom, 0f, length) : 0f;
		float up = b * along + f;
		if (up < -halfHeight || up > halfHeight)
		{
			up = System.Math.Clamp(up, -halfHeight, halfHeight);
			along = System.Math.Clamp(b * up - c, 0f, length);
		}
		Vector3 gap = from + heading * along - (body + Vector3.UnitY * up);
		return (along, gap.Length());
	}

	/// <summary>Quanto a bola leva para chegar a <paramref name="distance"/> m.</summary>
	public static float BallTravel(float distance) =>
		System.Math.Clamp(distance, 0f, BallRange) / BallSpeed;
}

/// <summary>
/// O gelo num corpo: lento (a bola) e parado de vez (a área). O mais longo
/// vence; parado conta por cima de lento. Quem carrega isto dá o passo dele
/// (<see cref="Tick"/>) uma vez por passo de física.
/// </summary>
public struct ChillState
{
	public double SlowLeft, FrozenLeft;

	public readonly bool Frozen => FrozenLeft > 0;
	public readonly bool Slowed => SlowLeft > 0;
	public readonly bool Any => Frozen || Slowed;

	/// <summary>Multiplicador da velocidade de andar.</summary>
	public readonly float MoveFactor => Frozen ? 0f : Slowed ? IceRules.BallMoveFactor : 1f;

	/// <summary>Multiplicador do intervalo entre ataques (1 sem gelo).</summary>
	public readonly float FireIntervalScale => Slowed ? 1f / IceRules.BallFireFactor : 1f;

	/// <summary>A que fração do tempo a espera entre ataques passa (1 sem gelo).</summary>
	public readonly float ActionRate => Slowed ? IceRules.BallFireFactor : 1f;

	public void Slow(float seconds)
	{
		if (seconds > SlowLeft) SlowLeft = seconds;
	}

	public void Freeze(float seconds)
	{
		if (seconds > FrozenLeft) FrozenLeft = seconds;
	}

	public void Tick(double delta)
	{
		if (SlowLeft > 0) SlowLeft = System.Math.Max(0, SlowLeft - delta);
		if (FrozenLeft > 0) FrozenLeft = System.Math.Max(0, FrozenLeft - delta);
	}

	public void Clear() => SlowLeft = FrozenLeft = 0;
}

/// <summary>
/// O ritmo do poder de gelo de um jogador, como o servidor da partida o
/// confere: a bola não sai mais rápido que um uivo, o gelo só "pega" depois
/// de um disparo ou de um aviso de área que o servidor viu, e cada um vale
/// uma vez. Os tempos são do relógio de quem confere, em segundos.
/// </summary>
public sealed class IcePace
{
	/// <summary>Menos que um uivo inteiro (1,53 s), com folga de rede.</summary>
	public const double ShotGap = 1.1;
	/// <summary>Do disparo ao gelo pegar: o voo mais longo, com folga.</summary>
	public const double ShotLandWindow = IceRules.BallRange / IceRules.BallSpeed + 1.0;
	/// <summary>A carga do especial não volta antes disto.</summary>
	public const double AreaGap = 4.0;
	/// <summary>Folga do aviso da área, para menos e para mais.</summary>
	public const double AreaEarly = 0.15, AreaLate = 1.5;

	private double _shotAt = double.NegativeInfinity, _areaAt = double.NegativeInfinity;
	private bool _shotOpen, _areaOpen;
	/// <summary>O aviso da área que está valendo: o inteiro, ou o do pouso depois de uma ultimate no ar.</summary>
	private float _areaWindup = IceRules.AreaWindup;

	/// <summary>Um disparo da bola: vale se o anterior já tem um uivo de idade.</summary>
	public bool Shot(double now)
	{
		if (now - _shotAt < ShotGap) return false;
		_shotAt = now;
		_shotOpen = true;
		return true;
	}

	/// <summary>A bola bateu: vale uma vez por disparo, dentro do tempo de voo.</summary>
	public bool ShotLands(double now)
	{
		if (!_shotOpen || now - _shotAt > ShotLandWindow) return false;
		_shotOpen = false;
		return true;
	}

	private double _airAt = double.NegativeInfinity;

	/// <summary>A ultimate saiu no ar (só o gesto vai aos outros): uma por
	/// carga do especial, como o aviso — mas sem gastar a vez dele, que vem no pouso.</summary>
	public bool AirBegins(double now)
	{
		if (now - _airAt < AreaGap || now - _areaAt < AreaGap) return false;
		_airAt = now;
		return true;
	}

	/// <summary>O aviso da área começou.</summary>
	public bool AreaBegins(double now, bool landing = false)
	{
		if (now - _areaAt < AreaGap) return false;
		_areaAt = now;
		_areaOpen = true;
		_areaWindup = landing ? IceRules.AreaLandWindup : IceRules.AreaWindup;
		return true;
	}

	/// <summary>A área congelou: uma vez por aviso, e só depois do aviso inteiro.</summary>
	public bool AreaLands(double now)
	{
		double since = now - _areaAt;
		if (!_areaOpen || since < _areaWindup - AreaEarly || since > _areaWindup + AreaLate) return false;
		_areaOpen = false;
		return true;
	}

	/// <summary>A barreira desta área está de pé: do fim do aviso até ela
	/// cair, com folga. É quando encostar nela congela.</summary>
	public bool WallUp(double now)
	{
		double since = now - _areaAt;
		return since >= _areaWindup - AreaEarly && since <= _areaWindup + IceRules.AreaSeconds + AreaLate;
	}
}
