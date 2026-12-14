using Godot;
using System.Collections.Generic;

/// <summary>
/// Quem anda no mapa, e o que faz barulho nele.
///
/// A gramática dos corpos: você é a seta branca; aliado é um disco azul;
/// inimigo é um losango vermelho — forma diferente, não só cor, para quem
/// não distingue as cores (relato do Jhon, 18/11: o ponto do time sumia em
/// cima dos contêineres). Lobo, de qualquer lado, leva o aro laranja do
/// lobo. Todo corpo tem o cone de visão: o seu grande, o dos aliados menor
/// — é assim que se vê, de relance, que a lateral está sem ninguém olhando.
/// Quem está acima de você aparece maior; é a única dica de verticalidade
/// que um mapa de cima consegue dar.
///
/// O som entra no mapa como onda: o uivo (laranja) e a explosão (branca),
/// de quem for, se você estaria no raio em que ele é ouvido — o mapa
/// mostra o que os seus ouvidos já sabem, nunca mais que isso.
/// </summary>
public partial class Minimap
{
	[ExportGroup("Corpos")]
	/// <summary>Aliado no mapa: sempre azul. Inimigo: sempre vermelho.</summary>
	[Export] public Color AllyColor = new("4d9bff");
	[Export] public Color EnemyColor = new("ff2d3d");
	[Export] public Color SelfColor = Colors.White;

	/// <summary>A abertura do cone de visão, em graus (o campo da câmera é 75).</summary>
	[Export] public float ConeDegrees = 70f;

	/// <summary>Até onde vai o seu cone e o dos aliados, em metros.</summary>
	[Export] public float SelfConeMeters = 11f;
	[Export] public float AllyConeMeters = 6f;

	/// <summary>O anel pontilhado de até onde o seu passo é ouvido
	/// (<see cref="BodyNoiseProfile"/>): some agachado.</summary>
	[Export] public bool ShowNoiseRing = true;

	/// <summary>Quanto dura a onda de um som no mapa, em segundos.</summary>
	[Export] public float WaveSeconds = 1.2f;

	private readonly List<(Vector3 At, float Radius, double When, NoiseKind Kind)> _waves = new();

	/// <summary>Um som do mundo (<see cref="NoiseBus"/>): o uivo e a
	/// explosão viram onda, se você os ouviria.</summary>
	private void OnNoise(Noise noise)
	{
		if (noise.Kind != NoiseKind.Howl && noise.Kind != NoiseKind.Explosion) return;
		if (_player == null || !IsInstanceValid(_player)) return;
		if (noise.Position.DistanceTo(_player.GlobalPosition) > noise.Radius) return;
		if (_waves.Count >= 32) _waves.RemoveAt(0);
		_waves.Add((noise.Position, noise.Radius, _spotClock, noise.Kind));
	}

	private void DrawWaves(Layer c)
	{
		for (int i = _waves.Count - 1; i >= 0; i--)
		{
			var wave = _waves[i];
			float t = (float)((_spotClock - wave.When) / WaveSeconds);
			if (t >= 1f) { _waves.RemoveAt(i); continue; }
			float eased = 1f - (1f - t) * (1f - t);
			float r = wave.Radius * Ppm * eased;
			Color tone = wave.Kind == NoiseKind.Howl ? UiTokens.WolfOrange : Colors.White;
			Vector2 at = ToMapUnclamped(wave.At);
			c.DrawArc(at, r, 0, Mathf.Tau, 64, new Color(tone, (1f - t) * 0.75f), 2f, true);
			if (wave.Kind == NoiseKind.Howl)
				c.DrawArc(at, r * 0.62f, 0, Mathf.Tau, 48, new Color(tone, (1f - t) * 0.35f), 1.2f, true);
		}
	}

	private void DrawActors(Layer c)
	{
		int mine = _playerHealth?.Team ?? 0;

		// Aliados primeiro, inimigos por cima.
		for (int pass = 0; pass < 2; pass++)
			foreach (string group in Groups.Fighters)
				foreach (Node node in GetTree().GetNodesInGroup(group))
				{
					if (node is not Node3D body || body == _player) continue;

					var health = body.GetNodeOrNull<Health>("Health");
					if (health == null || health.IsDead) continue;

					bool enemy = mine == 0 || health.Team != mine;
					if (enemy != (pass == 1)) continue;
					bool wolf = body.GetNodeOrNull<FormController>("FormController")?.IsWolf ?? false;

					// Altura relativa: quem está acima aparece maior.
					float height = body.GlobalPosition.Y - _player.GlobalPosition.Y;
					float size = Mathf.Clamp(5f + height * 0.6f, 3.5f, 8f);

					if (!enemy)
					{
						if (!ToMap(body.GlobalPosition, out Vector2 point)) continue;
						DrawCone(c, point, LookOnMap(body), AllyConeMeters, new Color(AllyColor, 0.16f));
						DrawDisc(c, point, size, AllyColor, 1f, wolf);
						DrawRadio(c, point, Radio.Talking(body));
						continue;
					}

					float seen = SpottedAlpha(body);
					if (seen <= 0f) continue;   // inimigo que nenhum aliado vê não aparece
					if (SeenNow(body))
					{
						if (!ToMap(body.GlobalPosition, out Vector2 point)) continue;
						DrawDiamond(c, point, size + 1f, EnemyColor, 1f, wolf, true);
					}
					else if (_lastSeen.TryGetValue(body, out Vector3 last) && ToMap(last, out Vector2 ghost))
					{
						// O rastro: onde ele foi visto por último, não onde está.
						DrawDiamond(c, ghost, size + 1f, EnemyColor, seen, false, false);
						var pen = ghost + new Vector2(-8, 4);
						c.DrawStringOutline(UiFonts.LabelBold, pen, "?", HorizontalAlignment.Center, 16, 11, 3, new Color(0, 0, 0, 0.7f * seen));
						c.DrawString(UiFonts.LabelBold, pen, "?", HorizontalAlignment.Center, 16, 11, new Color(1, 1, 1, seen));
					}
				}
	}

	/// <summary>O disco do aliado, com o contorno escuro e, de lobo, o aro laranja.</summary>
	private static void DrawDisc(Layer c, Vector2 at, float r, Color color, float alpha, bool wolf)
	{
		c.DrawCircle(at, r + 1.8f, new Color(0, 0, 0, 0.75f * alpha));
		c.DrawCircle(at, r, new Color(color, alpha));
		if (wolf) c.DrawArc(at, r + 3.4f, 0, Mathf.Tau, 32, new Color(UiTokens.WolfOrange, alpha), 1.8f, true);
	}

	/// <summary>O losango do inimigo: cheio quando visto, vazio no rastro.</summary>
	private static void DrawDiamond(Layer c, Vector2 at, float r, Color color, float alpha, bool wolf, bool filled)
	{
		float tall = r * 1.25f;
		Vector2[] Shape(float grow) => new[]
		{
			at + new Vector2(0, -tall - grow), at + new Vector2(r + grow, 0),
			at + new Vector2(0, tall + grow), at + new Vector2(-r - grow, 0)
		};
		if (filled)
		{
			c.DrawColoredPolygon(Shape(1.8f), new Color(0, 0, 0, 0.75f * alpha));
			c.DrawColoredPolygon(Shape(0f), new Color(color, alpha));
		}
		else
		{
			Vector2[] pts = Shape(0f);
			var loop = new[] { pts[0], pts[1], pts[2], pts[3], pts[0] };
			c.DrawPolyline(loop, new Color(0, 0, 0, 0.6f * alpha), 3.4f, true);
			c.DrawPolyline(loop, new Color(color, alpha), 1.6f, true);
		}
		if (wolf) c.DrawArc(at, r + 4f, 0, Mathf.Tau, 32, new Color(UiTokens.WolfOrange, alpha), 1.8f, true);
	}

	/// <summary>O cone de visão: um leque que some na ponta.</summary>
	private void DrawCone(Layer c, Vector2 at, Vector2 dir, float meters, Color color)
	{
		if (dir == Vector2.Zero) return;
		const int steps = 12;
		float r = meters * Ppm;
		float half = Mathf.DegToRad(ConeDegrees * 0.5f);
		var points = new Vector2[steps + 2];
		var colors = new Color[steps + 2];
		points[0] = at;
		colors[0] = color;
		var rim = new Color(color, 0f);
		for (int i = 0; i <= steps; i++)
		{
			float a = -half + half * 2f * i / steps;
			points[i + 1] = at + dir.Rotated(a) * r;
			colors[i + 1] = rim;
		}
		c.DrawPolygon(points, colors);
	}

	/// <summary>O jogador é uma seta apontando para onde ele olha: ele é a
	/// referência, não um ponto entre outros. Branca sempre (pedido do Jhon,
	/// 19/11): a cor do time é dos outros pontos; a seta branca se acha de
	/// relance. O contorno escuro a separa do mapa claro.</summary>
	private void DrawSelf(Layer c)
	{
		Vector2 self = ToMapUnclamped(_player.GlobalPosition);
		Vector2 dir = LookOnMap(_player);
		if (dir == Vector2.Zero) dir = new Vector2(0, -1);
		var side = new Vector2(-dir.Y, dir.X);

		if (ShowNoiseRing) DrawNoiseRing(c, self);
		DrawCone(c, self, dir, SelfConeMeters, new Color(1f, 1f, 1f, 0.2f));

		// Uma ponta de seta com o entalhe atrás: lê-se a direção mesmo pequena.
		var points = new[]
		{
			self + dir * 9.5f,
			self - dir * 6f + side * 7f,
			self - dir * 1.5f,
			self - dir * 6f - side * 7f
		};
		c.DrawPolyline(new[] { points[0], points[1], points[2], points[3], points[0] }, new Color(0, 0, 0, 0.8f), 2.6f, true);
		c.DrawColoredPolygon(points, SelfColor);
		// De lobo, o mesmo aro laranja dos outros: a gramática é uma só.
		if (_playerForm?.IsWolf ?? false) c.DrawArc(self, 11.5f, 0, Mathf.Tau, 36, UiTokens.WolfOrange, 1.8f, true);
		DrawRadio(c, self, Radio.Talking(_player));
	}

	/// <summary>O perfil de ruído de um corpo sem o seu (o boneco da câmera
	/// de abate, a vitrine): o do jogo.</summary>
	private static BodyNoiseProfile DefaultNoise => _defaultNoise ??= ResourceLoader.Exists(NoisePath) ? GD.Load<BodyNoiseProfile>(NoisePath) : null;
	private static BodyNoiseProfile _defaultNoise;
	private const string NoisePath = "res://src/resources/body/ruido.tres";

	/// <summary>Até onde o seu passo é ouvido agora, em metros: zero
	/// agachado (o passo é silencioso), o do lobo de lobo, o da corrida
	/// correndo.</summary>
	private float AudibleRadius()
	{
		BodyNoiseProfile profile = (_player as Player)?.Noise ?? (_player as Bot)?.Noise ?? DefaultNoise;
		if (profile == null) return 0f;
		if ((_player as Player)?.IsCrouching ?? false) return 0f;
		bool wolf = _playerForm?.IsWolf ?? false;
		bool sprint = (_player as Player)?.IsSprinting ?? ((_player as Bot)?.IsSprinting ?? false);
		return wolf ? profile.StepWolf : sprint ? profile.StepHumanSprint : profile.StepHuman;
	}

	/// <summary>O anel pontilhado do seu barulho; mais vivo andando.</summary>
	private void DrawNoiseRing(Layer c, Vector2 self)
	{
		float meters = AudibleRadius();
		if (meters <= 0f) return;
		float r = meters * Ppm;
		Vector3 v = (_player as CharacterBody3D)?.Velocity ?? Vector3.Zero;
		bool moving = new Vector2(v.X, v.Z).Length() > 0.3f;
		var color = new Color(1f, 1f, 1f, moving ? 0.3f : 0.14f);
		const int dashes = 40;
		for (int k = 0; k < dashes; k++)
		{
			float a0 = Mathf.Tau * k / dashes;
			c.DrawArc(self, r, a0, a0 + Mathf.Tau / (dashes * 2f), 3, color, 1.2f, true);
		}
	}

	/// <summary>Quem morreu deixa um X onde caiu, na cor do lado dele, que
	/// esmaece no fim.</summary>
	private void DrawDeaths(Layer c)
	{
		foreach (var death in _deaths)
		{
			float t = (float)((_spotClock - death.When) / DeathMarkTime);
			float alpha = Mathf.Clamp(1f - (t - 0.7f) / 0.3f, 0f, 1f);
			if (!ToMap(death.At, out Vector2 at)) continue;
			Color color = death.Enemy ? EnemyColor : AllyColor;
			const float arm = 5f;
			var a = at + new Vector2(-arm, -arm); var b = at + new Vector2(arm, arm);
			var d = at + new Vector2(arm, -arm); var e = at + new Vector2(-arm, arm);
			c.DrawLine(a, b, new Color(0, 0, 0, 0.7f * alpha), 3.6f, true);
			c.DrawLine(d, e, new Color(0, 0, 0, 0.7f * alpha), 3.6f, true);
			c.DrawLine(a, b, new Color(color, alpha), 1.8f, true);
			c.DrawLine(d, e, new Color(color, alpha), 1.8f, true);
		}
	}

	/// <summary>Quem está falando no rádio pulsa no mapa: duas ondas
	/// abrindo em volta do ponto, enquanto o ícone está em cima dele.</summary>
	private static void DrawRadio(Layer c, Vector2 point, float talking)
	{
		if (talking <= 0f) return;
		float beat = Time.GetTicksMsec() / 450f;
		for (int i = 0; i < 2; i++)
		{
			float wave = beat + i * 0.5f; wave -= Mathf.Floor(wave);
			c.DrawArc(point, 6f + wave * 12f, 0, Mathf.Tau, 24, new Color(1f, 1f, 1f, (1f - wave) * 0.9f * Mathf.Min(talking * 4f, 1f)), 1.6f, true);
		}
	}
}
