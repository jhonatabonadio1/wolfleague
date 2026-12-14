using Godot;
using static AnimationKit;
using System.Collections.Generic;

/// <summary>
/// A locomoção por quadro: o ponto da mistura sai da velocidade pela
/// passada de cada clipe (o clipe nunca acelera), a postura de pé ou
/// agachada, o pulo e a queda.
/// </summary>
public partial class CharacterAnimator
{
	/// <summary>
	/// Velocidade que corresponde ao clipe de caminhada.
	///
	/// O espaço de mistura tem a caminhada no raio 1 e a corrida no
	/// raio 2, então este número é a metade da velocidade máxima: a
	/// pé solto o personagem cai exatamente em cima do clipe de
	/// corrida, e qualquer coisa no meio mistura os dois.
	/// </summary>
	[ExportGroup("Locomoção")]
	[Export] public float WalkReference = 2.1f;

	/// <summary>
	/// A passada de cada clipe, em m/s a 1× — medida no quadril do X Bot.
	/// O ponto da mistura sai da velocidade por estes números, trecho a
	/// trecho: a 1,0 m/s para a frente é a caminhada pura, a 3,0 a corrida
	/// pura, e no meio a mistura anda o que o corpo anda. O clipe nunca
	/// acelera (decisão do Jhon): quem acompanha as pernas é o corpo.
	/// Antes a caminhada ficava em 2,1 m/s e a corrida em 4,2, e o pé
	/// patinava o dobro na caminhada.
	/// </summary>
	[Export] public float WalkClip = 1.0f;
	[Export] public float RunClip = 3.02f;
	[Export] public float BackWalkClip = 1.1f;
	[Export] public float BackRunClip = 2.59f;
	[Export] public float StrafeClip = 1.03f;

	/// <summary>
	/// A corrida do Shift ("sprint_fwd", o "Rifle Run" do Mixamo): 3,35 m/s
	/// a 1×, medido no quadril. Fica no raio 3 da mistura, depois da corrida
	/// normal, e só entra para quem está correndo (o humano normal anda
	/// 2,56 m/s, abaixo da passada dele; era 3,46: pela velocidade sozinha, entraria
	/// sem o Shift). A cadência acompanha o corpo: a corrida do jogo é
	/// 4,91 m/s (desde 27/11; era 3,71) e o clipe toca a 1,47×.
	/// </summary>
	[Export] public float SprintClip = 3.35f;

	/// <summary>Até quanto o clipe de correr acelera (e desacelera).</summary>
	[Export] public float SprintPaceMax = 1.6f;

	/// <summary>
	/// O ritmo da corrida para a frente (run_fwd), × o do arquivo. Medido no
	/// corpo do jogo (Eve e Barut, 26/11): o pé de apoio da corrida anda 3,41
	/// m/s a 1× — o 3,02 do <see cref="RunClip"/> é a passada do X Bot, menor.
	/// Com o humano a 3,0 m/s (Player.HumanSpeedBonus, 26/11), a 1× as pernas
	/// corriam 0,4 m/s mais que o corpo; a 0,88× a passada dá 3,0 e o pé fica
	/// no chão. Mais lento, não mais rápido: o clipe nunca acelera (regra 9).
	/// Os bots do nível difícil correm a 3,5 e ficam um pouco à frente das
	/// pernas.
	/// </summary>
	[Export] public float RunClipRate = 0.88f;

	/// <summary>
	/// Inverte o eixo lateral do espaço de mistura.
	///
	/// Os clipes de strafe do Mixamo vieram com o nome trocado e
	/// foram renomeados pela medição do deslocamento no arquivo. O
	/// que a medição não resolve é a conversão de eixo do importador,
	/// que pode espelhar Z. Se no jogo o strafe sair para o lado
	/// errado, é só marcar isto — os pares estão certos entre si.
	///
	/// Marcado: medido no pé apoiado, sem isto o strafe tocava ao
	/// contrário — o pé andava junto com o corpo, 4 m/s de patinada.
	/// </summary>
	[Export] public bool InvertStrafe = true;

	/// <summary>Suavização da entrada do espaço de mistura. Sem ela a
	/// troca de direção pisca entre clipes.</summary>
	[Export] public float BlendSmoothing = 9f;

	/// <summary>A mesma suavização ao entrar na corrida do Shift e ao sair
	/// dela: mais depressa, para o corpo acompanhar a tecla (Jhon, 27/11: "ao
	/// clicar em Shift a animação de iniciar a correr deve ser mais rápida, e
	/// ao parar também"). Com 9 o corpo levava uns 0,33 s para chegar a 95%
	/// da pose de correr; com 16, 0,19 s — o tempo de os braços abaixarem a
	/// arma (<see cref="ViewModel.RigSprintIn"/>). 24 desde o fim de 27/11 ("sinto um leve delay para
	/// começar a correr"): 95% em 0,12 s (6 quadros; com 16, 0,17 s, 10 quadros).</summary>
	[Export] public float SprintBlendSmoothing = 24f;


	/// <summary>Quanto da pose de mira em pé entra no tronco agachado: 1 é
	/// o fuzil no ombro, como de pé; 0, o fuzil baixo dos clipes
	/// agachados.</summary>
	[Export(PropertyHint.Range, "0,1")] public float CrouchAim = 0f;

	private Vector2 _blend;
	private double _jumpGrace;
	private bool _airborne;
	private bool _crouched;
	private float _crouchPhase;

	/// <summary>Velocidade para o raio da mistura: 0 parado, 1 na
	/// caminhada, 2 na corrida, em linha reta entre os clipes.</summary>
	private static float Axis(float speed, float walk, float run)
	{
		if (speed <= walk) return speed / Mathf.Max(walk, 0.01f);
		return 1f + (speed - walk) / Mathf.Max(run - walk, 0.01f);
	}

	/// <summary>
	/// Traz o ponto para dentro do losango da mistura (andar no raio 1, correr
	/// no 2, de lado nos dois). Fora dele a mistura escorregava para a aresta
	/// que liga o andar de lado à corrida do Shift: andando na diagonal o corpo
	/// tocava 68% do passo de lado com 32% da corrida do Shift (que ninguém
	/// tinha pedido), e as pernas iam as duas para o mesmo lado do quadril,
	/// com o tronco reto em cima (Jhon, 11/12: "andando de lado e para frente
	/// fica estranho, parece que está em itálico"; medido, os joelhos 18 cm e os
	/// pés 10 cm para a direita do quadril, e o quadril caído 6°). Dentro do
	/// losango a diagonal mistura o passo de lado com a corrida normal.
	/// </summary>
	private static Vector2 InsideBlend(Vector2 target)
	{
		float reach = Mathf.Abs(target.X) + Mathf.Abs(target.Y);
		return reach > 2f ? target * (2f / reach) : target;
	}

	/// <summary>Correndo (Shift): a velocidade em que o clipe de correr
	/// toca agora (1 = como foi gravado). 0 fora da corrida. A arma na mão
	/// (<see cref="HeldWeapon"/>) toca o "correr" dela no mesmo passo.</summary>
	public float SprintPace { get; private set; }

	/// <summary>Correndo (Shift): quanto dura agora um ciclo do clipe de correr (dois passos), em
	/// segundos, no ritmo em que ele toca pela velocidade de agora; 0 fora da corrida. É a cadência
	/// firme da corrida desde o primeiro quadro: os braços na tela correm nela (<see cref="ViewModel"/>),
	/// sem esperar as pisadas assentarem.</summary>
	public float SprintCycle => SprintPace > 0f && _sprintLength > 0f ? _sprintLength / SprintPace : 0f;

	/// <summary>Quem está correndo (o dono diz, <see cref="BodyMotion.HumanSprinting"/>)
	/// sai da corrida normal (raio 2) para a do Shift (raio 3), pela
	/// velocidade à frente.</summary>
	private Vector2 TowardSprint(Vector2 target, float ahead)
	{
		if (!_hasSprint || !BodyMotion.HumanSprinting(_body)) return target;
		float beyond = Mathf.Clamp((ahead - RunClip) / Mathf.Max(SprintClip - RunClip, 0.01f), 0f, 1f);
		return new Vector2(target.X, Mathf.Max(target.Y, 2f + beyond));
	}

	/// <summary>O clipe de correr acompanha o corpo: quanto mais da mistura
	/// está nele, mais a locomoção toca na cadência da velocidade de agora.</summary>
	private void PaceSprint(Vector3 local)
	{
		if (!_hasSprint) return;
		float weight = Mathf.Clamp(_blend.Y - 2f, 0f, 1f);
		float speed = new Vector2(local.X, local.Z).Length();
		float pace = Mathf.Clamp(speed / Mathf.Max(SprintClip, 0.01f), 1f / SprintPaceMax, SprintPaceMax);
		_tree.Set("parameters/Machine/Locomotion/Pace/scale", Mathf.Lerp(1f, pace, weight));
		SprintPace = BodyMotion.HumanSprinting(_body) ? pace : 0f;
	}

	/// <summary>
	/// Agachado é um estado à parte, não um ponto do espaço de
	/// mistura: a pose não é a caminhada mais devagar, é outra postura.
	///
	/// Sem o clipe de andar agachado, mover-se agachado mostra a pose
	/// parada. É feio e é honesto — melhor do que o corpo levantar
	/// sozinho porque o jogador andou.
	/// </summary>
	private void UpdateStance()
	{
		if (_airborne) return;

		// O boneco de outro jogador agacha quando o dono agacha (21/11: não aparecia).
		bool crouching = _owner != null ? _owner.IsCrouching : _body is Bot { RemoteCrouching: true };
		if (crouching == _crouched) return;

		_crouched = crouching;
		_playback?.Travel(crouching ? "Crouch" : "Locomotion");
	}

	/// <summary>
	/// O ponto do ciclo do andar agachado (28/11, <see cref="AnimationKit.CrouchCycle"/>): anda na velocidade
	/// do corpo — o pé de apoio fica parado no chão —, para trás andando de costas (o ciclo tocado ao
	/// contrário: o pé que sai vai para trás), e de lado o passo para a frente. Parado, o ciclo termina o
	/// meio passo até o parado (o começo ou a metade, o parado com as pernas trocadas) e fica nele.
	/// </summary>
	private void UpdateCrouchCycle(double delta)
	{
		if (_crouchAim) _tree.Set("parameters/Machine/Crouch/AimBlend/blend_amount", CrouchAim);
		if (!_crouchWalk) return;
		if (_crouched)
		{
			Vector3 local = _body.GlobalTransform.Basis.Inverse() * _body.Velocity;
			float speed = new Vector2(local.X, local.Z).Length();
			float step = (float)delta / Mathf.Max(_crouchCycleLength, 0.05f);
			CrouchWalkWeight = Mathf.MoveToward(CrouchWalkWeight, speed > 0.1f ? Mathf.Min(speed / Mathf.Max(CrouchStepSpeed, 0.05f), 1f) : 0f, 4f * (float)delta);
			if (speed > 0.1f)
			{
				float pace = Mathf.Min(speed / Mathf.Max(CrouchStepSpeed, 0.05f), 1f);
				_crouchPhase += (-local.Z < -0.3f * speed ? -1f : 1f) * pace * step;
			}
			else
			{
				float rest = Mathf.Round(_crouchPhase * 2f) * 0.5f;
				_crouchPhase = Mathf.MoveToward(_crouchPhase, rest, step);
			}
			_crouchPhase = Mathf.PosMod(_crouchPhase, 1f);
		}
		_tree.Set("parameters/Machine/Crouch/Pose/Hold/scale", 0f);
		_tree.Set("parameters/Machine/Crouch/Pose/Seek/seek_request", _crouchPhase * _crouchCycleLength);
	}

	/// <summary>
	/// Entra e sai do ar sozinho.
	///
	/// Isto continua sendo leitura de estado, não decisão: quem
	/// decide que o corpo está no ar é a física. O animador só
	/// percebe a borda — e precisa percebê-la, porque cair de um
	/// telhado não passa por Jump() e sem isso o boneco desceria os
	/// dezessete metros do Arrival andando.
	/// </summary>
	private void UpdateAir(double delta)
	{
		if (_jumpGrace > 0) _jumpGrace -= delta;

		bool grounded = _body.IsOnFloor();

		if (!grounded && !_airborne)
		{
			_airborne = true;

			// Só vai para a queda se não estiver saltando: o salto
			// entrega para ela sozinho quando termina.
			// E só se o estado existe: sem o clipe "fall" (ainda falta) ele
			// não é montado, e pedir a viagem dava três erros no Output a
			// cada corpo que saía do chão.
			if (_jumpGrace <= 0 && _hasFall && _playback?.GetCurrentNode().ToString() != "Jump")
				_playback?.Travel("Fall");
		}
		else if (grounded && _airborne)
		{
			_airborne = false;
			_crouched = false;

			// Pousa se houver clipe de pouso; o estado devolve para a
			// locomoção sozinho quando acaba.
			_playback?.Travel(_player.HasAnimation("alcateia/land") ? "Land" : "Locomotion");
		}
	}

	/// <summary>
	/// Dispara o estado do pulo. Chamado por quem pula, e não
	/// adivinhado aqui a partir de estar no ar — sair do chão também
	/// acontece ao cair de um telhado, e as duas coisas não são a
	/// mesma animação.
	///
	/// A carência existe porque o pulo e a saída do chão acontecem no
	/// mesmo quadro: sem ela, a detecção de ar via o corpo subindo e
	/// mandava para a queda antes de o pulo aparecer.
	/// </summary>
	public void Jump()
	{
		if (_dead) return;

		_jumpGrace = 0.35;
		_playback?.Travel("Jump");

		if (Debug && _playback == null)
			GD.Print($"{_body.Name}: Jump() called before the tree was built");
	}
}
