using Godot;
using System.Collections.Generic;

/// <summary>
/// O aviso de granada inimiga perto (Jhon, 28/11: "na primeira pessoa, se
/// cair uma granada do inimigo, deve avisar com o ícone de granada —
/// vermelho se eu estiver muito perto, e branco se estiver em distância boa
/// para não tomar dano — e uma seta mostrando a direção").
///
/// Para cada granada inimiga a até <see cref="WarnRange"/>, um ícone de
/// granada em volta da mira, do lado de onde ela está, e uma seta por fora
/// apontando para ela. **Vermelho** (pulsando): a explosão pega você onde
/// está — dentro do raio dela (<see cref="Grenade.Radius"/>) e sem parede no
/// meio, a mesma conta que a explosão faz (<see cref="Grenade.Exposed"/>).
/// **Branco**: perto, mas a explosão não chega (longe o bastante ou atrás de
/// algo). Como o arco de dano (<see cref="DamageIndicator"/>), guarda a
/// posição no mundo e gira com a câmera: virar para o lado da seta é a
/// reação natural.
///
/// A granada do próprio time não avisa (não fere, salvo fogo amigo), nem a
/// sua. Vale humano e lobo — o lobo também leva o estouro. Só aparece no HUD
/// de quem joga (não no da câmera de abate).
/// </summary>
public partial class GrenadeWarning : Control
{
	/// <summary>Até onde, além do raio da explosão, a granada ainda aparece (em branco): dá
	/// tempo de saber que ela está ali sem poluir a tela com a do outro lado do mapa (m).</summary>
	[Export] public float SafeMargin = 6f;

	/// <summary>Distância do ícone até o centro da tela (px).</summary>
	[Export] public float IconRadius = 96f;

	/// <summary>Tamanho do ícone (px).</summary>
	[Export] public int IconSize = 30;

	/// <summary>A seta: a ponta fica este tanto além do ícone (px), com este comprimento e largura.</summary>
	[Export] public float ArrowGap = 26f;
	[Export] public float ArrowLength = 16f;
	[Export] public float ArrowWidth = 18f;

	/// <summary>Quantas vezes por segundo o vermelho pulsa.</summary>
	[Export] public float PulseRate = 4f;

	/// <summary>De quanto em quanto tempo se refaz a conta da parede (s): são raios, não
	/// precisa ser a cada quadro.</summary>
	[Export] public float SightEvery = 0.1f;

	[Export] public Color DangerColor = new("ff2f2f");
	[Export] public Color SafeColor = new("f2f2f2");

	private Node3D _body;
	private Health _health;
	private double _clock, _sightIn;

	private sealed class Mark
	{
		public Grenade Grenade;
		public bool Danger;
		public Icon Icon;
	}

	private readonly List<Mark> _marks = new();

	/// <summary>Quantas granadas estão sendo avisadas, e quantas em vermelho. Para os testes.</summary>
	public int Shown => _marks.Count;
	public int ShownDanger => _marks.FindAll(m => m.Danger).Count;

	public override void _Ready()
	{
		AnchorRight = 1f;
		AnchorBottom = 1f;
		MouseFilter = MouseFilterEnum.Ignore;
		_body = Groups.LocalPlayer(GetTree()) as Node3D;
		_health = _body?.GetNodeOrNull<Health>("Health");
	}

	public override void _Process(double delta)
	{
		_clock += delta;
		_sightIn -= delta;
		bool sight = _sightIn <= 0;
		if (sight) _sightIn = SightEvery;

		Refresh(sight);
		QueueRedraw();
	}

	/// <summary>Acha as granadas inimigas perto e decide a cor de cada uma.</summary>
	private void Refresh(bool sight)
	{
		var seen = new HashSet<Grenade>();
		if (_body != null && _health != null && !_health.IsDead && IsInstanceValid(_body))
			foreach (Node node in GetTree().GetNodesInGroup(Groups.Grenades))
			{
				if (node is not Grenade grenade || !IsInstanceValid(grenade) || grenade.IsQueuedForDeletion() || !grenade.IsInsideTree()) continue;
				if (!Hostile(grenade)) continue;
				float distance = grenade.GlobalPosition.DistanceTo(_body.GlobalPosition);
				if (distance > grenade.Radius + SafeMargin) continue;
				seen.Add(grenade);

				Mark mark = _marks.Find(m => m.Grenade == grenade);
				if (mark == null)
				{
					mark = new Mark { Grenade = grenade, Icon = Icon.Make(IconKind.Grenade, IconSize, SafeColor) };
					AddChild(mark.Icon);
					_marks.Add(mark);
					sight = true;     // granada nova: a cor certa já no primeiro quadro
				}
				// Dentro do raio, a parede decide (a mesma conta da explosão); fora, branco.
				if (distance >= grenade.Radius) mark.Danger = false;
				else if (sight) mark.Danger = grenade.Exposed(_body);
			}

		for (int i = _marks.Count - 1; i >= 0; i--)
			if (!seen.Contains(_marks[i].Grenade))
			{
				_marks[i].Icon.QueueFree();
				_marks.RemoveAt(i);
			}
	}

	/// <summary>A granada é do outro time (ou, com fogo amigo, de outra pessoa).</summary>
	private bool Hostile(Grenade grenade)
	{
		Health thrower = grenade.Thrower;
		if (thrower == null || !IsInstanceValid(thrower)) return true;
		if (thrower == _health) return false;
		return thrower.Team != _health.Team || RoomConfig.Rules.FriendlyFire;
	}

	public override void _Draw()
	{
		Camera3D camera = GetViewport().GetCamera3D();
		if (camera == null) return;

		Vector2 center = Size * 0.5f;
		float pulse = 0.65f + 0.35f * Mathf.Sin((float)_clock * Mathf.Tau * PulseRate);

		foreach (Mark mark in _marks)
		{
			// A direção no plano do chão, no referencial da câmera: zero é "para a frente",
			// que na tela é para cima (como no arco de dano).
			Vector3 local = camera.GlobalTransform.Basis.Inverse() * (mark.Grenade.GlobalPosition - camera.GlobalPosition);
			float angle = Mathf.Atan2(local.X, -local.Z);
			var dir = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));

			Color color = mark.Danger ? new Color(DangerColor, pulse) : new Color(SafeColor, 0.9f);
			Vector2 at = center + dir * IconRadius;

			// O ícone, centrado no ponto (com uma bolinha escura atrás para ler sobre qualquer fundo).
			mark.Icon.Tint = new Color(color, 1f);
			mark.Icon.Modulate = new Color(1, 1, 1, color.A);
			mark.Icon.Size = new Vector2(IconSize, IconSize);
			mark.Icon.Position = at - mark.Icon.Size * 0.5f;
			DrawCircle(at, IconSize * 0.62f, new Color(0, 0, 0, 0.35f * color.A));

			// A seta por fora, apontando para a granada.
			Vector2 tip = center + dir * (IconRadius + ArrowGap + ArrowLength);
			Vector2 baseMid = center + dir * (IconRadius + ArrowGap);
			Vector2 side = new Vector2(-dir.Y, dir.X) * (ArrowWidth * 0.5f);
			DrawColoredPolygon(new[] { tip, baseMid + side, baseMid - side }, color);
		}
	}
}
