using Godot;
using System.Collections.Generic;

/// <summary>
/// O lado de cada time no mapa: o giro que põe a sua base embaixo e as
/// duas áreas de nascimento, tingidas e com o nome do time.
/// </summary>
public partial class Minimap
{
	[ExportGroup("Times")]
	/// <summary>A folga em volta dos pontos onde um time nasce (m).</summary>
	[Export] public float EnemyZonePad = 7f;

	private bool _yawKnown;
	private float _teamYaw;

	/// <summary>A área do inimigo no mapa (onde o time dele nasce), em
	/// metros: pintada de vermelho no minimapa (pedido do Jhon, 18/11).</summary>
	private Rect2? _enemyZone;

	/// <summary>A nossa área, do mesmo jeito, na nossa cor (11/12).</summary>
	private Rect2? _homeZone;

	/// <summary>A área do inimigo está marcada. Para os testes.</summary>
	public bool HasEnemyZone => _enemyZone.HasValue;

	/// <summary>O meio da área do inimigo cai na metade de cima. Para os testes.</summary>
	public bool EnemyZoneOnTop
	{
		get
		{
			if (_enemyZone is not Rect2 zone || _player == null) return false;
			Vector2 c = zone.GetCenter();
			return ToMapUnclamped(new Vector3(c.X, 0, c.Y)).Y < Side * 0.5f + 1f;
		}
	}

	/// <summary>
	/// O mapa fica virado para o time de quem joga: **a nossa base
	/// embaixo, a do inimigo em cima** (pedido do Jhon, 18/11: "começamos
	/// sempre de baixo, o inimigo vem sempre de cima"). É um giro de 0,
	/// 90, 180 ou 270 graus, fixo na partida, tirado das duas bases; sem
	/// bases separadas (treino), o mapa fica como está.
	/// </summary>
	private float TeamYaw()
	{
		if (_yawKnown) return _teamYaw;
		if (_playerHealth == null || _playerHealth.Team == 0) return 0f;

		// As bases são onde cada time largou (o ponto de cada corpo); sem
		// isso, os conjuntos de pontos do mapa marcados por time.
		int mine = _playerHealth.Team;
		int other = mine == Teams.Blue ? Teams.Orange : Teams.Blue;
		var homePoints = new List<Vector3>();
		var awayPoints = new List<Vector3>();
		foreach (string group in Groups.Fighters)
			foreach (Node node in GetTree().GetNodesInGroup(group))
			{
				if (node is not Node3D body || body.GetNodeOrNull<Health>("Health") is not Health health) continue;
				if (!SpawnPoints.TryHome(body, out Vector3 at)) continue;
				(health.Team == mine ? homePoints : awayPoints).Add(at);
			}
		if (homePoints.Count == 0) homePoints.AddRange(SpawnPoints.PointsFor(mine));
		if (awayPoints.Count == 0) awayPoints.AddRange(SpawnPoints.PointsFor(other));

		_enemyZone = ZoneOf(awayPoints);
		_homeZone = ZoneOf(homePoints);

		Vector3 home = Middle(homePoints), away = Middle(awayPoints);
		var toward = new Vector2(away.X - home.X, away.Z - home.Z);
		// Ainda sem as duas bases (a partida está montando): tenta de novo.
		if (toward.Length() < 6f) return 0f;

		// O giro que leva "da nossa base à deles" para cima na tela.
		_yawKnown = true;
		float yaw = -Mathf.Pi * 0.5f - toward.Angle();
		return _teamYaw = Mathf.Round(yaw / (Mathf.Pi * 0.5f)) * (Mathf.Pi * 0.5f);
	}

	/// <summary>A área em volta de um conjunto de pontos, com a folga.</summary>
	private Rect2? ZoneOf(List<Vector3> points)
	{
		if (points.Count == 0) return null;
		var zone = new Rect2(points[0].X, points[0].Z, 0, 0);
		foreach (Vector3 p in points) zone = zone.Expand(new Vector2(p.X, p.Z));
		return zone.Grow(EnemyZonePad);
	}

	private static Vector3 Middle(List<Vector3> points)
	{
		if (points == null || points.Count == 0) return Vector3.Zero;
		Vector3 sum = Vector3.Zero;
		foreach (Vector3 p in points) sum += p;
		return sum / points.Count;
	}

	/// <summary>As duas áreas: a do inimigo mais forte (é para lá que se
	/// olha), a nossa só um sopro, cada uma com o nome do time.</summary>
	private void DrawZones(Layer c)
	{
		int mine = _playerHealth?.Team ?? 0;
		int other = mine == Teams.Blue ? Teams.Orange : Teams.Blue;
		if (_homeZone is Rect2 home && mine != 0) DrawZone(c, home, Teams.ColorOf(mine), Teams.NameOf(mine), 0.10f, 0.35f);
		if (_enemyZone is Rect2 away) DrawZone(c, away, EnemyColor, Teams.NameOf(other), 0.20f, 0.65f);
	}

	private void DrawZone(Layer c, Rect2 zone, Color color, string name, float fill, float edge)
	{
		var corners = new[]
		{
			ToMapUnclamped(new Vector3(zone.Position.X, 0, zone.Position.Y)),
			ToMapUnclamped(new Vector3(zone.End.X, 0, zone.Position.Y)),
			ToMapUnclamped(new Vector3(zone.End.X, 0, zone.End.Y)),
			ToMapUnclamped(new Vector3(zone.Position.X, 0, zone.End.Y))
		};
		c.DrawColoredPolygon(corners, new Color(color, fill));
		c.DrawPolyline(new[] { corners[0], corners[1], corners[2], corners[3], corners[0] }, new Color(color, edge), 1.4f, true);

		// O nome do time, pequeno e espaçado, no meio da parte da área que
		// está no quadro: a área pode entrar só pela beirada.
		var box = new Rect2(corners[0], Vector2.Zero);
		foreach (Vector2 corner in corners) box = box.Expand(corner);
		Rect2 shown = box.Intersection(new Rect2(0, 0, Side, Side));
		if (shown.Size.X < 24f || shown.Size.Y < 14f) return;
		Vector2 mid = shown.GetCenter();
		const int width = 160;
		Vector2 pen = mid + new Vector2(-width * 0.5f, 4);
		c.DrawStringOutline(UiFonts.LabelBold, pen, name, HorizontalAlignment.Center, width, 10, 3, new Color(0, 0, 0, 0.6f));
		c.DrawString(UiFonts.LabelBold, pen, name, HorizontalAlignment.Center, width, 10, new Color(color.Lightened(0.35f), 0.9f));
	}
}
