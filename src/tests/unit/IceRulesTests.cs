namespace Alcateia.UnitTests;

/// <summary>O poder de gelo do lobo da Eve Winter (scripts/domain/IceRules.cs).</summary>
public static class IceRulesTests
{
	[Test("a bola de gelo deixa 60% mais lento para andar e 55% para atacar, por 3 s")]
	public static void BallSlows()
	{
		var chill = new ChillState();
		Check.Near(1.0, chill.MoveFactor, 1e-6, "sem gelo, anda inteiro");
		Check.Near(1.0, chill.FireIntervalScale, 1e-6, "sem gelo, atira inteiro");
		Check.Near(1.0, chill.ActionRate, 1e-6, "sem gelo, ataca inteiro");

		chill.Slow(IceRules.BallSeconds);
		Check.Near(0.4, chill.MoveFactor, 1e-6, "lento: 40% da velocidade");
		Check.Near(1.0 / 0.45, chill.FireIntervalScale, 1e-6, "lento: o intervalo entre ataques cresce 1/0,45");
		Check.Near(0.45, chill.ActionRate, 1e-6, "lento: a espera entre ataques passa a 45% do tempo");

		chill.Tick(2.9);
		Check.True(chill.Slowed, "aos 2,9 s ainda está lento");
		chill.Tick(0.2);
		Check.True(!chill.Any, "aos 3,1 s o gelo passou");
		Check.Near(1.0, chill.MoveFactor, 1e-6, "e anda inteiro de novo");
	}

	[Test("a área de gelo para de vez por 4,5 s; parado vale por cima de lento, e o mais longo vence")]
	public static void AreaFreezes()
	{
		var chill = new ChillState();
		chill.Slow(IceRules.AreaSeconds + 1f);
		chill.Freeze(IceRules.AreaSeconds);
		Check.True(chill.Frozen, "parado");
		Check.Near(0.0, chill.MoveFactor, 1e-6, "parado não anda");

		chill.Freeze(1f);
		Check.Near(IceRules.AreaSeconds, chill.FrozenLeft, 1e-6, "um gelo mais curto não encurta o que já está");

		chill.Tick(IceRules.AreaSeconds + 0.1);
		Check.True(!chill.Frozen && chill.Slowed, "saiu do gelo da área e segue lento pelo resto da bola");
		Check.Near(0.4, chill.MoveFactor, 1e-6, "lento");
		Check.Near(4.5, IceRules.AreaSeconds, 1e-6, "a ultimate dura 4,5 s");

		chill.Clear();
		Check.True(!chill.Any, "nasceu de novo: sem gelo");
	}

	[Test("a área pega quem está a até 6 m no chão e 2,5 m de altura")]
	public static void AreaReach()
	{
		Check.True(IceRules.InArea(5.9f, 0f), "a 5,9 m");
		Check.True(!IceRules.InArea(6.1f, 0f), "a 6,1 m, fora");
		Check.True(IceRules.InArea(3f, -2.4f), "um andar abaixo, dentro da altura");
		Check.True(!IceRules.InArea(3f, 3f), "3 m acima, fora");
		Check.True(IceRules.InArea(7f, 0f, slack: 1.5f), "a folga do servidor alarga o círculo");
	}

	[Test("a bola voa a 60 m/s e não passa de 80 m")]
	public static void BallFlight()
	{
		Check.Near(0.5, IceRules.BallTravel(30f), 1e-6, "30 m em meio segundo");
		Check.Near(80.0 / 60.0, IceRules.BallTravel(200f), 1e-6, "o alcance corta o voo");
	}

	[Test("a bola pega quem ela passa perto: mirar no meio do corpo, errar por um metro ou passar por cima ainda congela")]
	public static void BallGrazes()
	{
		var from = new System.Numerics.Vector3(0f, 1f, 0f);
		var ahead = new System.Numerics.Vector3(0f, 0f, -1f);

		// Reto no meio do corpo, a 20 m.
		var (along, distance) = IceRules.Approach(from, ahead, 80f, new System.Numerics.Vector3(0f, 1f, -20f));
		Check.Near(20.0, along, 1e-4, "estoura no corpo");
		Check.Near(0.0, distance, 1e-4, "em cheio");

		// O alvo um metro para o lado: a bola passa ao lado dele e pega.
		(along, distance) = IceRules.Approach(from, ahead, 80f, new System.Numerics.Vector3(1f, 1f, -20f));
		Check.Near(20.0, along, 1e-4, "estoura ao lado dele");
		Check.Near(1.0, distance, 1e-4, "a 1 m");
		Check.True(distance <= IceRules.BallFuse, "dentro da espoleta");

		// A bola passa 1 m acima da cabeça (o corpo vai de 0,125 a 1,875 m): pega.
		(_, distance) = IceRules.Approach(new System.Numerics.Vector3(0f, 2.875f, 0f), ahead, 80f, new System.Numerics.Vector3(0f, 1f, -20f));
		Check.Near(1.0, distance, 1e-4, "a distância é até a cabeça, não até o meio do corpo");

		// Três metros para o lado: passa direto.
		(_, distance) = IceRules.Approach(from, ahead, 80f, new System.Numerics.Vector3(3f, 1f, -20f));
		Check.True(distance > IceRules.BallFuse, "a 3 m não pega");

		// O alvo está além do pedaço que a bola andou: ainda está chegando.
		(along, distance) = IceRules.Approach(from, ahead, 5f, new System.Numerics.Vector3(1f, 1f, -20f));
		Check.Near(5.0, along, 1e-4, "o mais perto é o fim do pedaço");
		Check.True(distance > IceRules.BallFuse, "e ainda está longe");

		// Atrás de quem lança: não conta como passagem.
		(along, _) = IceRules.Approach(from, ahead, 80f, new System.Numerics.Vector3(0f, 1f, 6f));
		Check.Near(0.0, along, 1e-4, "o mais perto é a saída");

		// Tiro para baixo, do alto, num alvo no chão.
		var down = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0f, -1f, -1f));
		(_, distance) = IceRules.Approach(new System.Numerics.Vector3(0f, 11f, 0f), down, 80f, new System.Numerics.Vector3(0.5f, 1f, -10f));
		Check.True(distance <= 0.51f, "tiro inclinado: conta a distância até a linha do corpo");
	}

	[Test("o comando leva o 'lento pelo gelo' no bit alto da arma na mão, sem crescer nem estragar a arma")]
	public static void ChilledInTheCommand()
	{
		var buffer = new byte[InputCommand.MaxSize];
		foreach (bool chilled in new[] { false, true })
			foreach (byte slot in new byte[] { 0, 2, 4 })
			{
				var sent = new InputCommand { Seq = 7, HeldSlot = slot, Chilled = chilled, Frozen = !chilled, Form = 1 };
				var w = new PacketWriter(buffer);
				sent.Write(ref w);
				int size = w.Length;
				var r = new PacketReader(buffer, 0);
				InputCommand got = InputCommand.Read(ref r);
				Check.True(got.Chilled == chilled, $"lento = {chilled} chega igual");
				Check.True(got.HeldSlot == slot, $"a arma {slot} chega igual");
				Check.True(got.Frozen == !chilled && got.Form == 1 && got.Seq == 7, "o resto do comando não muda");

				var plain = new InputCommand { Seq = 7, HeldSlot = slot, Frozen = !chilled, Form = 1 };
				var w2 = new PacketWriter(new byte[InputCommand.MaxSize]);
				plain.Write(ref w2);
				Check.True(w2.Length == size, "o comando tem o mesmo tamanho com e sem gelo");
			}
	}

	[Test("o servidor só aceita uma bola por uivo, e o gelo dela uma vez")]
	public static void PaceOfTheBall()
	{
		var pace = new IcePace();
		Check.True(!pace.ShotLands(10), "gelo sem disparo não vale");
		Check.True(pace.Shot(10), "o primeiro disparo vale");
		Check.True(!pace.Shot(10.5), "outro meio segundo depois, não (não deu tempo de uivar)");
		Check.True(pace.ShotLands(10.6), "a bola bateu");
		Check.True(!pace.ShotLands(10.7), "a mesma bola não pega duas vezes");
		Check.True(pace.Shot(12), "depois de um uivo, outra");
		Check.True(!pace.ShotLands(12 + IcePace.ShotLandWindow + 0.1), "bateu tarde demais para ser essa bola");
	}

	[Test("a área só congela depois dos 2 s de aviso, uma vez, e não se repete antes de 4 s")]
	public static void PaceOfTheArea()
	{
		var pace = new IcePace();
		Check.True(!pace.AreaLands(5), "área sem aviso não vale");
		Check.True(pace.AreaBegins(5), "o aviso começa");
		Check.True(!pace.AreaLands(5.1), "com 0,1 s de aviso ainda não congela");
		Check.True(pace.AreaLands(5.4), "com 0,4 s, congela");
		Check.True(!pace.AreaLands(5.5), "uma vez só");
		Check.True(pace.WallUp(6.0), "a barreira está de pé enquanto a área dura");
		Check.True(!pace.WallUp(5.0 + IceRules.AreaWindup + IceRules.AreaSeconds + IcePace.AreaLate + 0.1), "e caiu depois");
		Check.True(IceRules.OnWall(6.4f, 0f), "encostado por fora, toca");
		Check.True(IceRules.OnWall(5.3f, 0f), "encostado por dentro, toca");
		Check.True(!IceRules.OnWall(8f, 0f), "a 2 m dela, não");
		Check.True(!IceRules.OnWall(6f, 5f), "passando por cima, não");
		Check.True(!pace.AreaBegins(8), "outra área antes de 4 s, não");
		Check.True(pace.AreaBegins(9.5), "depois, sim");
		Check.True(!pace.AreaLands(9.5 + IceRules.AreaWindup + IcePace.AreaLate + 0.1), "tarde demais para ser esse aviso");
	}

	[Test("mirando a bola o lobo anda a um teto fixo, bem abaixo de andar; a bola pega a 5,5 m do estouro")]
	public static void AimSpeedAndBlast()
	{
		Check.True(IceRules.AimMoveSpeed > 0f && IceRules.AimMoveSpeed < 1.5f, "bem abaixo de andar (4 m/s), sem correr");
		Check.Near(5.5, IceRules.BallRadius, 1e-6, "raio do estouro");
		Check.True(IceRules.BallRadius > IceRules.BallFuse, "o estouro pega além do pavio");
		Check.True(IceRules.BallRadius < IceRules.AreaRadius, "e continua menor que a área da ultimate");
	}

	[Test("a ultimate lançada no ar congela no pouso: o aviso é só o golpe das garras")]
	public static void LandingCastIsShort()
	{
		var pace = new IcePace();
		Check.True(pace.AreaBegins(5, landing: true), "o aviso do pouso começa");
		Check.True(pace.WallUp(5.0), "a barreira conta já no pouso");
		Check.True(pace.AreaLands(5 + IceRules.AreaLandWindup), "congela no fim do golpe");
		Check.True(!pace.AreaLands(5.2), "uma vez só");

		var whole = new IcePace();
		Check.True(whole.AreaBegins(5), "o aviso inteiro");
		Check.True(!whole.AreaLands(5 + IceRules.AreaLandWindup), "com o aviso inteiro, o pouso não vale");
		Check.True(IceRules.AreaLandWindup < IceRules.AreaWindup, "o do pouso é mais curto");
	}

	[Test("a ultimate no ar: o gesto vai aos outros uma vez por carga, e o aviso do pouso vale depois dele")]
	public static void AirCastIsRelayedOnce()
	{
		var pace = new IcePace();
		Check.True(pace.AirBegins(10.0), "o gesto no ar passa");
		Check.True(!pace.AirBegins(10.5), "de novo logo em seguida, não");
		Check.True(pace.AreaBegins(11.0, landing: true), "o aviso do pouso vale: o gesto não gastou a vez dele");
		Check.True(!pace.AirBegins(12.0), "com a área recém-lançada, outro gesto no ar não passa");
		Check.True(pace.AirBegins(11.0 + IcePace.AreaGap + 0.1), "passada a recarga, passa");
	}
}
