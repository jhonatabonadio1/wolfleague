using Godot;

/// <summary>
/// O rastro da bola de fogo que voa (<see cref="FireFx.Ball"/>). Jhon, 12/12: "o rastro da bola de fogo deve
/// ser mais bem feito, como se o fogo empurrasse indo na direção do ataque". Antes eram chamas de pé soltas
/// pelo caminho (partículas, viradas para o cima do mundo): fogueirinhas em fila, paradas, sem dizer para
/// onde a bola ia. Agora o rastro é fogo deitado no caminho: a cada <see cref="Spacing"/> m a bola larga
/// uma língua de fogo comprida (<see cref="FireFx.Streak"/>) com o pé onde ela passou e a ponta para trás —
/// o fogo da folha corre do pé para a ponta, então o rastro inteiro escorre para trás, como o jato de quem
/// empurra a bola para a frente —, que esfria, sobe um pouco na ponta e some.
///
/// As línguas nascem pela distância andada, não pelo quadro: a bola anda 1 m por quadro (60 m/s), e pelo
/// quadro o rastro saía em tufos. Ficam no mundo (não na bola): a bola estoura e o rastro termina de apagar
/// sozinho. Cosmético e local, como o resto do <see cref="FireFx"/>.
/// </summary>
public partial class FireTrail : Node3D
{
	/// <summary>De quantos em quantos metros de voo nasce uma língua do rastro.</summary>
	[Export] public float Spacing = 0.7f;

	/// <summary>O comprimento do cartão de cada língua (m; o fogo ocupa uns dois terços), a largura em vezes
	/// o comprimento (estreita: fogo esticado pela velocidade) e quanto ela leva para apagar (s).</summary>
	[Export] public float Length = 2.6f;
	[Export] public float Width = 0.2f;
	[Export] public float Life = 0.38f;

	/// <summary>A que distância do eixo do voo os pés das línguas se espalham (m), e o quanto a ponta sobe
	/// e fica para trás enquanto a língua apaga (m): o fogo largado sobe.</summary>
	[Export] public float Scatter = 0.09f;
	[Export] public float Rise = 0.45f;

	private Node _world;
	private ShaderMaterial _fire;
	private Vector3 _back, _side, _up, _last;
	private int _count;

	/// <summary>O rastro de uma bola que voa para <paramref name="way"/>, posto nela.</summary>
	public static FireTrail On(Node3D ball, Vector3 way, bool foe)
	{
		if (way.LengthSquared() < 1e-4f) return null;
		Vector3 back = -way.Normalized();
		Vector3 side = back.Cross(Mathf.Abs(back.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
		var trail = new FireTrail
		{
			Name = "Rastro", _world = ball.GetParent(), _back = back, _side = side, _up = side.Cross(back),
			_fire = FireFx.Tongue(foe, 0.75f, 2.6f),
		};
		// (as línguas se cruzam umas com as outras e com o chão: macias contra o que está atrás)
		trail._fire.SetShaderParameter("macio", 0.2f);
		ball.AddChild(trail);
		trail._last = ball.GlobalPosition;
		return trail;
	}

	public override void _Process(double delta)
	{
		if (_world == null || !IsInstanceValid(_world)) return;
		Vector3 at = GlobalPosition;
		// Uma língua a cada passo do caminho andado desde a última (num quadro lento saem várias).
		int guard = 64;
		while (_last.DistanceTo(at) >= Spacing && guard-- > 0)
		{
			_last = _last.MoveToward(at, Spacing);
			Lay(_last);
		}
	}

	private void Lay(Vector3 at)
	{
		// Cada língua um pouco diferente da vizinha (o lugar no eixo, o tamanho, a ponta), sem sorteio:
		// o número dela na fila dá a variação.
		float a = Mathf.PosMod(_count * 0.61803f, 1f), b = Mathf.PosMod(_count * 0.41421f + 0.3f, 1f);
		_count++;
		float turn = a * Mathf.Tau;
		Vector3 off = (_side * Mathf.Cos(turn) + _up * Mathf.Sin(turn)) * Scatter;
		// A ponta abre um pouco para fora do eixo (o fogo se espalha atrás da bola) e sobe ao apagar.
		Vector3 axis = (_back + off * 1.2f).Normalized();
		float length = Length * (0.75f + 0.5f * b);
		FireFx.Streak(_world, _fire, at + off, axis, length, Width, a, Life * (0.85f + 0.3f * b), Vector3.Up * Rise + _back * Rise * 0.5f);
	}
}
