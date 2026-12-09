using Godot;

/// <summary>
/// A geada que abre no chão em volta do lobo de gelo enquanto ele ruge
/// (<see cref="IceFx.HowlFrost"/>). Cresce com o tempo que ele segura o R
/// (Jhon, 08/12: "o círculo que cresce no chão até o fim não deve aumentar se
/// eu soltar o R antes da hora"): quem desenha o lobo diz o quanto do uivo já
/// foi (<see cref="Progress"/>) e, ao fim, se ele chegou ao escudo cheio
/// (<see cref="End"/>). Soltou antes: o círculo para onde estava e some
/// depressa. Até o fim: fica um instante e some devagar, como o escudo.
/// </summary>
public partial class HowlFrostDisc : Node3D
{
	/// <summary>Do tamanho de quando o uivo começa (fração do círculo cheio).</summary>
	public const float StartScale = 0.15f;

	/// <summary>Quanto o círculo fica depois do uivo completo (s), e quanto leva para sumir.</summary>
	public const float HoldComplete = 0.5f, FadeComplete = 0.7f;

	/// <summary>Quanto leva para sumir quando o uivo foi cortado (s).</summary>
	public const float FadeCut = 0.3f;

	/// <summary>Sem ninguém dizer o quanto do uivo foi por este tempo (s), o
	/// círculo se dá por cortado (o dono saiu de cena).</summary>
	private const float Watchdog = 1f;

	private ShaderMaterial _floor;
	private MeshInstance3D _plane;
	private float _progress, _idle, _since;
	private bool _ended, _complete;

	public void Setup(ShaderMaterial floor, MeshInstance3D plane)
	{
		_floor = floor;
		_plane = plane;
		Apply();
	}

	/// <summary>O quanto do uivo já foi, de 0 a 1. Só sobe: o círculo nunca encolhe nem cresce depois de cortado.</summary>
	public float Progress
	{
		get => _progress;
		set
		{
			_idle = 0f;
			if (_ended) return;
			_progress = Mathf.Max(_progress, Mathf.Clamp(value, 0f, 1f));
			Apply();
		}
	}

	/// <summary>O uivo acabou: <paramref name="complete"/> é ter chegado ao escudo cheio.</summary>
	public void End(bool complete)
	{
		if (_ended) return;
		_ended = true;
		_complete = complete;
		if (complete) _progress = 1f;
		_since = 0f;
		Apply();
	}

	public bool Ended => _ended;
	public bool Complete => _complete;

	private void Apply()
	{
		if (_plane == null || !IsInstanceValid(_plane)) return;
		float ease = 1f - (1f - _progress) * (1f - _progress);
		float size = Mathf.Lerp(StartScale, 1f, ease);
		_plane.Scale = new Vector3(size, 1f, size);
		_floor?.SetShaderParameter("congelado", _progress);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		if (!_ended)
		{
			_idle += dt;
			if (_idle > Watchdog) End(false);
			return;
		}

		_since += dt;
		float hold = _complete ? HoldComplete : 0f;
		float fade = _complete ? FadeComplete : FadeCut;
		if (_since <= hold) return;
		float gone = Mathf.Clamp((_since - hold) / fade, 0f, 1f);
		_floor?.SetShaderParameter("some", gone);
		if (gone >= 1f) QueueFree();
	}
}
