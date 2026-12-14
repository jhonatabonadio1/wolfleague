using Godot;
using System.Collections.Generic;

/// <summary>
/// Quem enxerga quem, e quem caiu onde.
///
/// Inimigo entra no mapa quando algum aliado vivo (você inclusive) tem
/// linha de visão livre até ele, dentro do campo de visão e do alcance. O
/// ponto onde foi visto pela última vez fica guardado: é lá que o losango
/// vazio com "?" fica enquanto ninguém o vê mais — não em cima dele.
/// </summary>
public partial class Minimap
{
	[ExportGroup("Visão")]
	/// <summary>Segundos que o inimigo continua no mapa depois que o último
	/// aliado o perdeu de vista (o último segundo é um esmaecer).</summary>
	[Export] public float SpotLinger = 3f;

	/// <summary>Até onde um aliado enxerga um inimigo, em metros.</summary>
	[Export] public float SpotRange = 45f;

	/// <summary>Campo de visão de quem avista, em graus.</summary>
	[Export] public float SpotFov = 140f;

	/// <summary>Quanto tempo o X de quem morreu fica no mapa, em segundos.</summary>
	[Export] public float DeathMarkTime = 7f;

	/// <summary>De quanto em quanto tempo se confere quem enxerga quem.</summary>
	private const double SpotEvery = 0.12;

	private readonly Dictionary<Node3D, double> _spottedAt = new();
	private readonly Dictionary<Node3D, Vector3> _lastSeen = new();
	private double _spotClock, _spotTimer;

	/// <summary>Quem estava vivo na última conferência: é a troca para
	/// morto que deixa a marca no chão.</summary>
	private readonly HashSet<Node3D> _alive = new();
	private readonly List<(Vector3 At, double When, bool Enemy)> _deaths = new();

	/// <summary>Quanto o inimigo ainda está visível no mapa, de 0 a 1
	/// (zero: nunca visto ou já esquecido).</summary>
	private float SpottedAlpha(Node3D enemy)
	{
		if (!_spottedAt.TryGetValue(enemy, out double seen)) return 0f;
		float left = SpotLinger - (float)(_spotClock - seen);
		return Mathf.Clamp(left, 0f, 1f);
	}

	/// <summary>Algum aliado o viu neste instante? Senão o que há é o
	/// rastro: o "?" onde ele esteve.</summary>
	private bool SeenNow(Node3D enemy) =>
		_spottedAt.TryGetValue(enemy, out double seen) && _spotClock - seen < SpotEvery * 2.5;

	/// <summary>O inimigo está no mapa agora? Para os testes.</summary>
	public bool ShowsEnemy(Node3D enemy) => IsInstanceValid(enemy) && SpottedAlpha(enemy) > 0f;

	/// <summary>Marca o inimigo como visto agora, onde ele está. Para a
	/// vitrine e os testes, que não têm um aliado olhando.</summary>
	public void Reveal(Node3D enemy)
	{
		_spottedAt[enemy] = _spotClock;
		_lastSeen[enemy] = enemy.GlobalPosition;
	}

	/// <summary>Marca os inimigos que algum aliado vivo (ou o próprio
	/// jogador) enxerga neste instante, e anota quem morreu desde a
	/// última vez.</summary>
	private void UpdateSpotted()
	{
		int mine = _playerHealth?.Team ?? 0;
		var allies = new List<Node3D>();
		var enemies = new List<Node3D>();
		var living = new HashSet<Node3D>();
		foreach (string group in Groups.Fighters)
			foreach (Node node in GetTree().GetNodesInGroup(group))
			{
				if (node is not Node3D body || body.GetNodeOrNull<Health>("Health") is not Health health) continue;
				bool enemy = body != _player && (mine == 0 || health.Team != mine);
				if (health.IsDead)
				{
					// Caiu agora: um X onde caiu. O inimigo só se algum aliado o via —
					// senão a morte entregaria onde ele estava.
					if (_alive.Contains(body) && (!enemy || SpottedAlpha(body) > 0f))
						_deaths.Add((body.GlobalPosition, _spotClock, enemy));
					continue;
				}
				living.Add(body);
				if (enemy) enemies.Add(body);
				else allies.Add(body);
			}
		_alive.Clear();
		_alive.UnionWith(living);
		_deaths.RemoveAll(d => _spotClock - d.When > DeathMarkTime);

		PhysicsDirectSpaceState3D space = _player.GetWorld3D().DirectSpaceState;
		float half = Mathf.DegToRad(SpotFov * 0.5f);
		foreach (Node3D enemy in enemies)
		{
			Vector3 chest = enemy.GlobalPosition + Vector3.Up * 1.0f;
			foreach (Node3D ally in allies)
			{
				Vector3 eye = ally.GlobalPosition + Vector3.Up * 1.6f;
				Vector3 to = chest - eye;
				if (to.Length() > SpotRange) continue;
				Vector3 look = -ally.GlobalBasis.Z; look.Y = 0f;
				Vector3 flat = new Vector3(to.X, 0f, to.Z);
				if (look.LengthSquared() > 0.001f && flat.LengthSquared() > 0.001f
					&& look.Normalized().AngleTo(flat.Normalized()) > half) continue;
				// Só o mapa (camada 1) tapa a visão: corpo não.
				var query = PhysicsRayQueryParameters3D.Create(eye, chest, 1);
				query.CollideWithAreas = false;
				if (space.IntersectRay(query).Count > 0) continue;
				_spottedAt[enemy] = _spotClock;
				_lastSeen[enemy] = enemy.GlobalPosition;
				break;
			}
		}

		// Esquece quem saiu da partida.
		foreach (Node3D gone in new List<Node3D>(_spottedAt.Keys))
			if (!IsInstanceValid(gone))
			{
				_spottedAt.Remove(gone);
				_lastSeen.Remove(gone);
			}
	}
}
