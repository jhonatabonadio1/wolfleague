using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// Vitrine da terceira pessoa (descartável): o campo de treino com uma Eve
/// por arma, lado a lado, cada uma repetindo o que a arma dela faz — saque,
/// parado, mira com tiros, recarga; a faca com os quatro golpes e o saque; a
/// granada armando, lançando e sacando a arma de volta. Para ver as
/// animações feitas no Blender (assets/personagens/eve/animacoes) no jogo
/// sem montar partida: abra scenes/debug/vitrine_eve.tscn e rode (F6), ou
/// <c>godot --path . res://src/scenes/debug/vitrine_eve.tscn</c>.
///
/// Com <see cref="Running"/> (cena <c>scenes/debug/vitrine_corrida.tscn</c>) é a
/// corrida do Shift em terceira pessoa: as Eves numa roda de dentro e os Baruts
/// numa de fora, um por arma, correndo em volta; P para a roda no lugar (os
/// passos seguem) e o jogador corre e olha por onde quiser.
///
/// Com <see cref="Crouching"/> (cena <c>scenes/debug/vitrine_agachado.tscn</c>) é o agachado:
/// a Eve na frente e o Barut atrás, de fuzil, um parado, um andando de lado (para a direita e
/// para a esquerda) e um de costas (para trás e de volta para a frente), na velocidade do
/// agachado do jogo.
///
/// Com <see cref="Grenades"/> (cena <c>scenes/debug/vitrine_granada.tscn</c>) é a granada: a Eve
/// na frente e o Barut atrás, cada um três vezes — de frente, de lado e de costas para o jogador —,
/// armando, segurando armada, lançando e sacando a arma de volta.
///
/// As Eves são bonecos de rede (<see cref="Bot.Remote"/>), tocados pelos
/// mesmos recados que chegam numa partida online: não ferem ninguém, e a
/// granada delas é só de enfeite.
/// </summary>
public partial class VitrineEve : Node3D
{
	[Export] public PackedScene Field = GD.Load<PackedScene>("res://src/scenes/treino.tscn");
	[Export] public PackedScene Puppet = GD.Load<PackedScene>("res://src/scenes/bot.tscn");

	/// <summary>Distância entre duas Eves e da fila até onde o jogador nasce (m).</summary>
	[Export] public float Spacing = 1.7f;
	[Export] public float Ahead = 4.5f;

	/// <summary>Quanto elas viram de lado (graus): de três quartos pelo lado da arma.</summary>
	[Export] public float TurnAway = 60f;

	/// <summary>1 = Eve, 2 = Barut.</summary>
	[Export] public int Team = 1;

	/// <summary>Em vez da fila, as duas rodas correndo.</summary>
	[Export] public bool Running;

	/// <summary>A fila só com as armas de fogo, dando a coronhada (V) de tempo em tempo: as Eves na
	/// frente e os Baruts atrás (cena <c>scenes/debug/vitrine_coronhada.tscn</c>).</summary>
	[Export] public bool Butts;
	[Export] public float ButtEvery = 1.6f;

	/// <summary>A granada vista de frente, de lado e de costas, Eves na frente e Baruts atrás.</summary>
	[Export] public bool Grenades;
	/// <summary>Na vitrine da granada, todos parados com ela na mão (para ver e fotografar a pose).</summary>
	[Export] public bool GrenadeStill;

	/// <summary>O agachado: parado, de lado e de costas, Eves na frente e Baruts atrás.</summary>
	[Export] public bool Crouching;

	/// <summary>
	/// As armas de 07/12 (SKS, Timberwolf, MP-153; cena <c>scenes/debug/vitrine_armas_novas.tscn</c>,
	/// pedido do Jhon: "gere um mapa para eu testar 1ª e 3ª pessoa de todas as armas que você colocou,
	/// incluindo animações gerais"). Terceira pessoa: as Eves na frente e os Baruts atrás, uma por arma,
	/// passando por tudo o que o corpo faz com ela — saque, parado, andar, correr, agachar, mira, tiros
	/// na mira e da cintura, recarga com bala e vazia, coronhada (<see cref="NewWeapon"/>). Primeira
	/// pessoa: F1, F2 e F3 põem a SKS, o Timberwolf e a MP-153 na mão do jogador, com munição sem fim.
	/// </summary>
	[Export] public bool NewWeapons;
	/// <summary>Com <see cref="NewWeapons"/>: em vez de uma estação por arma passando pelo roteiro inteiro, uma estação
	/// por animação de cada arma, todas ao mesmo tempo, em laço (a cena para ver a terceira pessoa).</summary>
	[Export] public bool NewGrid;
	/// <summary>A velocidade do humano agachado (m/s; a tabela do CLAUDE.md) e quanto cada ida dura (s).</summary>
	[Export] public float CrouchSpeed = 1.27f;
	[Export] public float CrouchLeg = 1.6f;
	[Export] public float CrouchRest = 1.0f;
	[Export] public float RunSpeed = 4.91f;
	/// <summary>O meio das rodas (m à frente do jogador) e os raios.</summary>
	[Export] public float RingAhead = 10f;
	[Export] public float InnerRing = 4f;
	[Export] public float OuterRing = 7f;

	private Vector3 _center;
	private float _lap;
	private bool _held, _holdKey;

	private enum Kind { Firearm, Knife, Grenade }

	private sealed class Station
	{
		public string Title, Primary, Secondary;
		public Slot Slot;
		public Kind Kind;
		public Bot Body;
		public Label3D Label;
		public Vector3 At;
		public float Yaw, Clock, Offset, Radius, Angle;
		public int Step;
		/// <summary>Nas armas novas: o roteiro só desta estação (sem ele, o roteiro inteiro da arma).</summary>
		public List<(string what, float seconds, string kind)> Steps;
		/// <summary>No agachado: 0 parado, 1 de lado, 2 de costas.</summary>
		public int Move;
	}

	private readonly List<Station> _stations = new();

	public override void _Ready()
	{
		Node field = Field.Instantiate();
		// Só a fila: os bots e os alvos do treino ficam de fora, e o menu do nível dos bots
		// também — tirados antes de a cena entrar no jogo: o menu pausa o jogo ao entrar, e
		// tirado depois disso o jogo ficava pausado para sempre (a física parada: os pentes
		// soltos na recarga ficavam no ar). As Eves animam mesmo com o jogo pausado (o menu de
		// conjunto).
		foreach (string name in new[] { "Bots", "Dummies", "Menu" })
			field.GetNodeOrNull(name)?.Free();
		// As fotos da terceira pessoa (-- --fotos=pasta): sem jogador (nada pega o mouse nem o
		// teclado de quem está no computador), sem HUD, sem paredes na frente da câmera.
		foreach (string arg in OS.GetCmdlineUserArgs())
			if (arg.StartsWith("--fotos=")) _photos = arg["--fotos=".Length..];
		if (_photos != null)
			foreach (string name in new[] { "Player", "LoadoutMenu", "HUD", "Walls" })
				field.GetNodeOrNull(name)?.Free();
		// As rodas não cabem entre as paredes do treino.
		if (Running) field.GetNodeOrNull("Walls")?.Free();
		AddChild(field);
		ProcessMode = ProcessModeEnum.Always;
		GetTree().Paused = false;
		CallDeferred(MethodName.Build, field);
	}

	private void Build(Node field)
	{
		var player = field.GetNodeOrNull<Node3D>("Player");
		Vector3 origin = player?.GlobalPosition ?? Vector3.Zero;
		Vector3 forward = player != null ? -player.GlobalBasis.Z : Vector3.Forward;
		forward.Y = 0;
		forward = forward.Normalized();
		Vector3 right = forward.Cross(Vector3.Up).Normalized();

		var list = new (string title, string primary, string secondary, Slot slot, Kind kind)[]
		{
			("AK-74", "ak74", "deagle", Slot.Primary, Kind.Firearm),
			("AR-15", "ar15", "deagle", Slot.Primary, Kind.Firearm),
			("M4A4", "m4a4", "deagle", Slot.Primary, Kind.Firearm),
			("SCAR-H", "scar", "deagle", Slot.Primary, Kind.Firearm),
			("SVD", "svd", "deagle", Slot.Primary, Kind.Firearm),
			("Desert Eagle", "ar15", "deagle", Slot.Secondary, Kind.Firearm),
			("Faca", "ar15", "deagle", Slot.Knife, Kind.Knife),
			("Granada", "ar15", "deagle", Slot.Grenade, Kind.Grenade),
		};

		if (NewWeapons)
		{
			BuildNewWeapons(field, origin, forward, right);
			return;
		}

		if (Running)
		{
			_center = OnFloor(origin + forward * RingAhead);
			for (int i = 0; i < list.Length; i++)
			{
				var (title, primary, secondary, slot, kind) = list[i];
				float angle = i * Mathf.Tau / list.Length;
				AddStation(title, primary, secondary, slot, kind, Teams.Blue, _center, InnerRing, angle);
				AddStation(title, primary, secondary, slot, kind, Teams.Orange, _center, OuterRing, angle);
			}
			return;
		}

		if (Grenades)
		{
			int row = 0;
			foreach (int team in new[] { Teams.Blue, Teams.Orange })
			{
				Vector3 line = origin + forward * (Ahead + row * 3f);
				string who = team == Teams.Blue ? "Eve" : "Barut";
				// de frente para o jogador, de lado (o braço direito, o da granada, para ele) e de costas
				(string name, float turn)[] views = { ("de frente", 0f), ("de lado", 90f), ("de costas", 180f) };
				for (int m = 0; m < views.Length; m++)
				{
					Vector3 at = OnFloor(line + right * ((m - 1) * 2.6f));
					Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(views[m].turn));
					Station station = AddStation(who + " — " + views[m].name, "ar15", "deagle", Slot.Grenade, Kind.Grenade, team, at, 0f, 0f);
					station.Yaw = Mathf.Atan2(-look.X, -look.Z);
					station.Offset = row * 0.5f;
				}
				row++;
			}
			return;
		}

		if (Crouching)
		{
			int row = 0;
			foreach (int team in new[] { Teams.Blue, Teams.Orange })
			{
				Vector3 line = origin + forward * (Ahead + row * 3f);
				string who = team == Teams.Blue ? "Eve" : "Barut";
				string[] moves = { "parado", "de lado", "de costas" };
				for (int m = 0; m < 3; m++)
				{
					Vector3 at = OnFloor(line + right * ((m - 1) * 3.2f));
					Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(TurnAway));
					Station station = AddStation(who + " — " + moves[m], "ar15", "deagle", Slot.Primary, Kind.Firearm, team, at, 0f, 0f);
					station.Yaw = Mathf.Atan2(-look.X, -look.Z);
					station.Move = m;
				}
				row++;
			}
			return;
		}

		if (Butts)
		{
			int row = 0;
			foreach (int team in new[] { Teams.Blue, Teams.Orange })
			{
				Vector3 line = origin + forward * (Ahead + row * 2.6f);
				int n = 0;
				for (int i = 0; i < list.Length; i++)
				{
					var (title, primary, secondary, slot, kind) = list[i];
					if (kind != Kind.Firearm) continue;
					Vector3 at = OnFloor(line + right * ((n - 2.5f) * Spacing));
					Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(TurnAway));
					Station station = AddStation(title, primary, secondary, slot, kind, team, at, 0f, 0f);
					station.Yaw = Mathf.Atan2(-look.X, -look.Z);
					station.Offset = n * 0.27f + row * 0.13f;
					n++;
				}
				row++;
			}
			return;
		}

		Vector3 middle = origin + forward * Ahead;
		for (int i = 0; i < list.Length; i++)
		{
			var (title, primary, secondary, slot, kind) = list[i];
			Vector3 at = OnFloor(middle + right * ((i - (list.Length - 1) * 0.5f) * Spacing));
			// Viradas 60° para o lado de fora (de frente para o jogador, os braços esticados para a
			// câmera pareciam curtos e a arma colada no peito); a da granada lança para fora da fila.
			Vector3 look = kind == Kind.Grenade ? right : (-forward).Rotated(Vector3.Up, Mathf.DegToRad(TurnAway));
			float yaw = Mathf.Atan2(-look.X, -look.Z);

			Station station = AddStation(title, primary, secondary, slot, kind, Team, at, 0f, 0f);
			station.Yaw = yaw;
			// Cada uma num ponto do ciclo, para não andarem todas juntas.
			station.Offset = i * 0.37f;
		}
	}

	private Station AddStation(string title, string primary, string secondary, Slot slot, Kind kind,
		int team, Vector3 at, float radius, float angle, CharacterSkin skin = null)
	{
		var body = Puppet.Instantiate<Bot>();
		body.Name = "Vitrine_" + primary + "_" + _stations.Count;
		body.Team = team;
		body.Remote = true;
		// (o personagem pedido, como na partida online; sem ele, o do time)
		if (skin != null)
		{
			body.Character = skin;
			if (body.GetNodeOrNull<CharacterAnimator>("Human") is CharacterAnimator human) human.ModelOverride = skin.HumanModel;
		}
		AddChild(body);
		body.GlobalPosition = at;

		var label = new Label3D
		{
			Text = title,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.004f,
			OutlineSize = 10,
			NoDepthTest = true,
			Position = at + Vector3.Up * 2.25f,
		};
		AddChild(label);

		var station = new Station
		{
			Title = title, Primary = primary, Secondary = secondary, Slot = slot, Kind = kind,
			Body = body, Label = label, At = at, Radius = radius, Angle = angle,
		};
		_stations.Add(station);
		return station;
	}

	/// <summary>Um passo da roda: o lugar no círculo, correndo para a frente.</summary>
	private void Run(Station s)
	{
		float angle = s.Angle + _lap / s.Radius;
		var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
		var tangent = new Vector3(-radial.Z, 0f, radial.X);
		Vector3 at = _center + radial * s.Radius;
		float yaw = Mathf.Atan2(-tangent.X, -tangent.Z);
		Bot b = s.Body;
		b.RemoteUpdate(at, tangent * RunSpeed, yaw, 0f, true, Form.Human, s.Slot, s.Primary, s.Secondary, 200f, 200f, 0f, 0f, false);
		b.RemoteMotion(true, false, false, false, false);
		b.RemoteGear(30, false, 2, 0f, 0f);
		b.CollisionLayer = 0;
		s.Label.Position = at + Vector3.Up * 2.25f;
	}

	/// <summary>O ponto no chão embaixo de onde o jogador nasce (ele nasce no alto e cai: na
	/// altura dele, as Eves ficavam com os pés a 2 m do chão).</summary>
	private Vector3 OnFloor(Vector3 at)
	{
		var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 2f, at + Vector3.Down * 50f, 1);
		var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
		return hit.Count > 0 ? hit["position"].AsVector3() : new Vector3(at.X, 0f, at.Z);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Running)
		{
			bool key = Input.IsPhysicalKeyPressed(Key.P);
			if (key && !_holdKey) _held = !_held;
			_holdKey = key;
			if (!_held) _lap += RunSpeed * (float)delta;
			foreach (Station s in _stations)
				if (IsInstanceValid(s.Body)) Run(s);
			return;
		}

		foreach (Station s in _stations)
		{
			if (!IsInstanceValid(s.Body)) continue;
			s.Clock += (float)delta;
			float t = s.Clock - s.Offset;
			if (NewWeapons) { NewWeapon(s, t); continue; }
			if (Butts) { Butt(s, t); continue; }
			if (Crouching) { Crouch(s, s.Clock); continue; }
			switch (s.Kind)
			{
				case Kind.Firearm: Firearm(s, t); break;
				case Kind.Knife: Knife(s, t); break;
				default: Grenade(s, t); break;
			}
		}
	}

	/// <summary>Agachado: vai <see cref="CrouchLeg"/> s, para, volta, para — a posição sai do relógio
	/// (somar a velocidade quadro a quadro escorregava a estação para longe).</summary>
	private void Crouch(Station s, float t)
	{
		float cycle = 2f * (CrouchLeg + CrouchRest);
		float c = Mathf.PosMod(t, cycle);
		float sign, along;
		string what;
		if (c < CrouchLeg) { sign = 1f; along = c; }
		else if (c < CrouchLeg + CrouchRest) { sign = 0f; along = CrouchLeg; }
		else if (c < 2f * CrouchLeg + CrouchRest) { sign = -1f; along = 2f * CrouchLeg + CrouchRest - c; }
		else { sign = 0f; along = 0f; }
		if (s.Move == 0) { sign = 0f; along = 0f; }

		var facing = new Vector3(-Mathf.Sin(s.Yaw), 0f, -Mathf.Cos(s.Yaw));
		Vector3 dir = s.Move == 1 ? facing.Cross(Vector3.Up).Normalized() : -facing;
		// A ida da roda centrada no lugar da estação.
		Vector3 at = s.At + dir * (along - CrouchLeg * 0.5f) * CrouchSpeed * (s.Move == 0 ? 0f : 1f);
		Vector3 velocity = dir * sign * CrouchSpeed;

		if (s.Move == 0) what = "parado";
		else if (sign == 0f) what = "parado (entre as idas)";
		else if (s.Move == 1) what = sign > 0 ? "para a direita" : "para a esquerda";
		else what = sign > 0 ? "para trás" : "para a frente";

		Bot b = s.Body;
		// A posição que chega é o centro da cápsula do dono, que desce ao agachar: o desenho sobe
		// RemoteCrouchDrop, então desce-se o mesmo aqui para os pés ficarem no chão.
		b.RemoteUpdate(at + Vector3.Down * b.RemoteCrouchDrop, velocity, s.Yaw, 0f, true, Form.Human, s.Slot, s.Primary, s.Secondary, 200f, 200f, 0f, 0f, false);
		b.RemoteMotion(false, true, false, false, false);
		b.RemoteGear(30, false, 2, 0f, 0f);
		b.CollisionLayer = 0;
		s.Label.Position = at + Vector3.Up * 1.9f;
		s.Label.Text = s.Title + "\n" + what;
	}

	/// <summary>Parado com a arma, e a coronhada a cada <see cref="ButtEvery"/> segundos.</summary>
	private void Butt(Station s, float t)
	{
		int beat = t < 0.8f ? 0 : (int)((t - 0.8f) / ButtEvery) + 1;
		Send(s, s.Slot, false, false, false, "coronhada");
		if (beat > 0 && beat != s.Step)
		{
			s.Step = beat;
			s.Body.RemoteAttack(s.Slot, s.Yaw, 0f, NetWire.ButtMove);
		}
	}

	/// <summary>Sacar (vem da faca), parado, mira com três tiros, recarga.</summary>
	private void Firearm(Station s, float t)
	{
		const float Cycle = 9.5f;
		float c = Mathf.PosMod(t, Cycle);
		Slot slot = c < 0.8f ? Slot.Knife : s.Slot;
		bool aiming = c >= 3.2f && c < 5.6f;
		bool reloading = c >= 6.0f && c < 9.0f;
		string what = c < 0.8f ? "faca" : c < 2.0f ? "sacar" : c < 3.2f ? "parado" : aiming ? "mira e tiro" : reloading ? "recarga" : "parado";
		Send(s, slot, aiming, false, reloading, what);
		// três tiros na mira
		int shot = c >= 4.0f && c < 5.2f ? (int)((c - 4.0f) / 0.4f) + 1 : 0;
		if (shot > 0 && shot != s.Step && aiming)
		{
			s.Step = shot;
			s.Body.RemoteAttack(s.Slot, s.Yaw, 0f);
		}
		if (c < 4.0f) s.Step = 0;
	}

	/// <summary>Os quatro golpes, um por um, e o saque da faca (vem do fuzil).</summary>
	private void Knife(Station s, float t)
	{
		const float Cycle = 7.5f;
		float c = Mathf.PosMod(t, Cycle);
		Slot slot = c >= 5.0f && c < 5.8f ? Slot.Primary : Slot.Knife;
		int swing = c >= 1.0f && c < 4.2f ? (int)((c - 1.0f) / 0.8f) + 1 : 0;
		string[] names = { "estocada", "corte", "estocada alta", "corte deitado" };
		string what = swing > 0 ? names[(swing - 1) % 4] : slot == Slot.Primary ? "fuzil" : c >= 5.8f && c < 7.0f ? "sacar" : "guarda";
		Send(s, slot, false, false, false, what);
		if (swing > 0 && swing != s.Step)
		{
			s.Step = swing;
			s.Body.RemoteAttack(Slot.Knife, s.Yaw, 0f);
		}
		if (swing == 0) s.Step = 0;
	}

	/// <summary>Arma (puxa o pino e engatilha), segura armada, lança e saca a arma de volta.</summary>
	private void Grenade(Station s, float t)
	{
		if (GrenadeStill)
		{
			Send(s, Slot.Grenade, false, false, false, "parada");
			return;
		}
		const float Cycle = 7.5f;
		float c = Mathf.PosMod(t, Cycle);
		bool ready = c >= 1.0f && c < 3.0f;
		bool thrown = c >= 3.0f;
		Slot slot = c >= 3.6f && c < 6.2f ? Slot.Primary : Slot.Grenade;
		string what = c < 1.0f ? "granada" : ready ? "armar" : c < 3.6f ? "arremesso" : slot == Slot.Primary ? "saca o fuzil" : "saca a granada";
		Send(s, slot, false, ready, false, what);
		if (thrown && s.Step == 0)
		{
			s.Step = 1;
			s.Body.RemoteAttack(Slot.Grenade, s.Yaw, -0.15f);
		}
		if (!thrown) s.Step = 0;
	}

	// ------------------------------------------------------------ as armas de 07/12

	private static readonly (string title, string id)[] NewOnes = { ("SKS", "sks"), ("Timberwolf", "timberwolf"), ("MP-153", "mp153") };

	private Weapon _playerWeapon;
	private int _newKey = -1;

	private string _photos;
	private Camera3D _photoCamera;

	/// <summary>
	/// As fotos da terceira pessoa das armas novas: a Eve e o Barut com cada arma, cada um no seu
	/// canto, todos no mesmo instante do roteiro; a cada passo, quatro vistas de cada um (três
	/// quartos pela frente, os dois perfis e de cima). Grava em
	/// <c>pasta/arma_NN_passo_personagem_vista.png</c> e fecha.
	/// </summary>
	private async void PhotographNewWeapons(Vector3 origin, Vector3 forward, Vector3 right)
	{
		Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(50f));
		float yaw = Mathf.Atan2(-look.X, -look.Z);
		Vector3 side = look.Cross(Vector3.Up).Normalized();
		string[] who = { "eve", "barut" };
		// Por padrão as armas novas; -- --armas=svd,m4a4 fotografa outras (para comparar com as
		// que já estavam aprovadas).
		var ids = new List<string>();
		foreach (var (_, id) in NewOnes) ids.Add(id);
		foreach (string arg in OS.GetCmdlineUserArgs())
			if (arg.StartsWith("--armas=")) ids = new List<string>(arg["--armas=".Length..].Split(','));
		var spots = new Vector3[ids.Count, 2];
		for (int i = 0; i < ids.Count; i++)
			for (int n = 0; n < 2; n++)
			{
				spots[i, n] = OnFloor(origin + forward * (6f + n * 6f) + right * (i * 7f));
				Station station = AddStation("", ids[i], Arsenal.DefaultSecondary, Slot.Primary, Kind.Firearm,
					n == 0 ? Teams.Blue : Teams.Orange, spots[i, n], 0f, 0f);
				station.Yaw = yaw;
				station.Label.Visible = false;
			}
		_photoCamera = new Camera3D { Fov = 38f, Current = true };
		AddChild(_photoCamera);
		DirAccess.MakeDirRecursiveAbsolute(_photos);

		var shots = new List<(float at, int weapon, string name)>();
		for (int i = 0; i < ids.Count; i++)
		{
			float start = 0f;
			int k = 0;
			foreach (var (what, seconds, kind) in NewScript(ids[i]))
			{
				float[] fractions = seconds < 0.9f ? new[] { 0.6f } : seconds < 2.6f ? new[] { 0.32f, 0.74f } : new[] { 0.2f, 0.5f, 0.8f };
				for (int f = 0; f < fractions.Length; f++)
					shots.Add((start + seconds * fractions[f], i, $"{ids[i]}_{k:00}{(char)('a' + f)}_{kind}"));
				start += seconds;
				k++;
			}
		}
		shots.Sort((a, b) => a.at.CompareTo(b.at));
		foreach (var (at, weapon, name) in shots)
		{
			while (_stations[0].Clock < at) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
			// O tempo para enquanto fotografa (a cena processa mesmo em pausa, então é a escala do
			// tempo): as vistas todas levam mais que o passo do roteiro, e a foto saía do passo
			// seguinte.
			await Freeze();
			for (int n = 0; n < 2; n++)
			{
				// O alvo vai um palmo à frente do corpo: a arma longa cabe inteira nos perfis.
				Vector3 target = spots[weapon, n] + Vector3.Up * 1.05f + look * 0.22f;
				foreach (var (view, from) in new[] { ("frente", target + (look * 0.8f + side * 0.6f).Normalized() * 2.9f + Vector3.Up * 0.2f),
					("direita", target + side * 2.9f + Vector3.Up * 0.2f), ("esquerda", target - side * 2.9f + Vector3.Up * 0.2f),
					("cima", target - look * 0.3f + Vector3.Up * 2.6f) })
				{
					_photoCamera.LookAtFromPosition(from, target + (view == "cima" ? Vector3.Up * 0.3f : Vector3.Zero), view == "cima" ? look : Vector3.Up);
					if (!await NextDraw() || !await NextDraw()) return;
					GetViewport().GetTexture().GetImage().SavePng($"{_photos}/{name}_{who[n]}_{view}.png");
				}
			}
			Engine.TimeScale = 1;
		}
		GetTree().Quit();
	}

	// ------------------------------------------------------------ a revisão da terceira pessoa (todas as armas)

	/// <summary>Quanto a cabeça olha para cima e para baixo nos passos "_cima" e "_baixo" da revisão (rad).</summary>
	[Export] public float ReviewPitch = 0.6f;

	private static bool HasArg(string name)
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
			if (arg == name) return true;
		return false;
	}

	/// <summary>Onde está a mão de um boneco (o osso dela no esqueleto humano que se vê), ou nulo.</summary>
	private static Vector3? HandOf(Node body, string bone)
	{
		foreach (Node node in body.FindChildren("*", "Skeleton3D", true, false))
		{
			if (node is not Skeleton3D skeleton || !skeleton.IsVisibleInTree()) continue;
			int index = skeleton.FindBone("mixamorig_" + bone);
			if (index < 0) index = skeleton.FindBone("mixamorig:" + bone);
			if (index >= 0) return skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(index).Origin;
		}
		return null;
	}

	private static string ArgOr(string name, string fallback)
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
			if (arg.StartsWith(name + "=")) return arg[(name.Length + 1)..];
		return fallback;
	}

	/// <summary>Todas as armas da revisão: (id, o espaço em que ela vai).</summary>
	private static readonly (string id, Slot slot)[] ReviewOnes =
	{
		("ak74", Slot.Primary), ("ar15", Slot.Primary), ("m4a4", Slot.Primary), ("scar", Slot.Primary), ("svd", Slot.Primary),
		("sks", Slot.Primary), ("timberwolf", Slot.Primary), ("mp153", Slot.Primary),
		("deagle", Slot.Secondary), ("ucp", Slot.Secondary), ("faca", Slot.Knife), ("granada", Slot.Grenade),
		// as cômicas de 11/12: a pistola d'água (secundária) e o machado (no espaço da faca, com o conjunto dele)
		("agua", Slot.Secondary), ("machado", Slot.Knife),
	};

	/// <summary>O roteiro da revisão de uma arma: os passos (como em <see cref="NewScript"/>) e, de cada passo, os
	/// instantes (s desde o começo dele) em que se fotografa.</summary>
	private static List<(string what, float seconds, string kind, float[] shots)> ReviewScript(string id, Slot slot)
	{
		var common = new List<(string, float, string, float[])>
		{
			("parado", 1.2f, "parado", new[] { 0.9f }), ("cima", 0.8f, "parado_cima", new[] { 0.6f }), ("baixo", 0.8f, "parado_baixo", new[] { 0.6f }),
			("andar", 1.6f, "andar", new[] { 0.8f, 1.3f }), ("correr", 1.6f, "correr", new[] { 0.8f, 1.3f }),
			("agachado", 1.4f, "agachar", new[] { 1.1f }), ("agachado_andando", 1.6f, "agachar_andar", new[] { 0.8f, 1.3f }),
		};
		if (slot == Slot.Knife)
		{
			var knife = new List<(string, float, string, float[])> { ("arma", 0.8f, "arma", System.Array.Empty<float>()), ("sacar", 1.2f, "parado", new[] { 0.1f, 0.25f }) };
			knife.AddRange(common);
			// (o golpe sai 0,3 s depois do começo do passo; o machado, 13/12: a machadada pega em 0,07 s e a forte, de duas
			// mãos, em 0,32 — as fotos na armada, no contato e na volta; na forte também lá em cima)
			bool axe = Arsenal.IsAxe(id);
			float[] chop = axe ? new[] { 0.335f, 0.37f, 0.43f, 0.56f } : new[] { 0.36f, 0.45f, 0.56f };
			for (int g = 1; g <= 4; g++) knife.Add(("golpe" + g, 0.8f, "golpe", chop));
			knife.Add(("parado", 0.8f, "parado", System.Array.Empty<float>()));
			if (axe) knife.Add(("estocada", 1.4f, "estocada", new[] { 0.47f, 0.55f, 0.62f, 0.72f, 0.9f }));
			else knife.Add(("estocada", 1.2f, "estocada", new[] { 0.38f, 0.5f, 0.65f }));
			return knife;
		}
		if (slot == Slot.Grenade)
		{
			var grenade = new List<(string, float, string, float[])> { ("arma", 0.8f, "arma", System.Array.Empty<float>()), ("sacar", 1.2f, "parado", new[] { 0.1f, 0.25f }) };
			grenade.AddRange(common);
			grenade.Add(("armar", 1.6f, "armar", new[] { 0.15f, 0.3f, 0.6f, 1.3f }));
			grenade.Add(("arremesso", 1.2f, "arremesso", new[] { 0.36f, 0.45f, 0.55f, 0.75f }));
			return grenade;
		}
		var (_, gap, _, tactical, empty) = Timing(id);
		float[] Along(float total) => new[] { total * 0.12f, total * 0.27f, total * 0.42f, total * 0.57f, total * 0.72f, total * 0.88f };
		var list = new List<(string, float, string, float[])> { ("faca", 0.8f, "faca", System.Array.Empty<float>()), ("sacar", 1.2f, "parado", new[] { 0.1f, 0.25f }) };
		list.AddRange(common);
		list.AddRange(new (string, float, string, float[])[]
		{
			("agachado_mira", 1.0f, "agachar_mira", new[] { 0.8f }),
			("mira", 1.0f, "mira", new[] { 0.8f }), ("mira_cima", 0.8f, "mira_cima", new[] { 0.6f }), ("mira_baixo", 0.8f, "mira_baixo", new[] { 0.6f }),
			("mira_andando", 1.2f, "mira_andar", new[] { 0.8f }),
			("tiro_mira", gap * 2 + 0.4f, "tiro_mira", new[] { 0.34f, 0.42f }), ("parado", 0.7f, "parado", System.Array.Empty<float>()),
			("tiro", gap * 2 + 0.4f, "tiro", new[] { 0.34f, 0.42f }),
			("recarga", tactical + 0.4f, "recarga", Along(tactical)), ("parado", 0.7f, "parado", System.Array.Empty<float>()),
			("recarga_vazia", empty + 0.4f, "vazia", Along(empty)),
			("coronhada", 1.3f, "coronhada", new[] { 0.34f, 0.40f, 0.48f, 0.60f }), ("parado", 0.6f, "parado", System.Array.Empty<float>()),
		});
		return list;
	}

	/// <summary>
	/// As fotos da revisão (<c>-- --fotos=pasta --revisao [--armas=a,b] [--personagens=eve,barut,eve_winter] [--passos=parado,mira] [--vistas=frente,mao_d_fora]</c>): um
	/// boneco por arma e por personagem, todos no mesmo relógio, cada um no roteiro da arma dele
	/// (<see cref="ReviewScript"/>: tudo o que o corpo faz com ela, mais o agachado e a cabeça para cima e para baixo);
	/// em cada instante marcado, o tempo para e saem as vistas: de corpo inteiro (três quartos, os dois perfis, as
	/// costas) e de perto em cada mão (por fora e pela frente). Grava
	/// <c>pasta/personagem_arma/NN_passo_k_vista.png</c> e fecha.
	/// </summary>
	private async void PhotographReview(Vector3 origin, Vector3 forward, Vector3 right)
	{
		Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(50f));
		float yaw = Mathf.Atan2(-look.X, -look.Z);
		Vector3 side = look.Cross(Vector3.Up).Normalized();
		string[] who = ArgOr("--personagens", "eve,barut,eve_winter").Split(',');
		var wanted = new List<string>(ArgOr("--armas", "").Split(',', System.StringSplitOptions.RemoveEmptyEntries));
		var ids = new List<(string id, Slot slot)>();
		foreach (var one in ReviewOnes)
			if (wanted.Count == 0 || wanted.Contains(one.id)) ids.Add(one);

		var spots = new Vector3[ids.Count, who.Length];
		var scripts = new List<List<(string what, float seconds, string kind, float[] shots)>>();
		for (int i = 0; i < ids.Count; i++)
		{
			var script = ReviewScript(ids[i].id, ids[i].slot);
			scripts.Add(script);
			var steps = new List<(string what, float seconds, string kind)>();
			foreach (var (what, seconds, kind, _) in script) steps.Add((what, seconds, kind));
			for (int n = 0; n < who.Length; n++)
			{
				CharacterSkin skin = GD.Load<CharacterSkin>($"res://src/assets/personagens/{who[n]}/personagem.tres");
				spots[i, n] = OnFloor(origin + forward * (6f + n * 6f) + right * (i * 7f));
				bool gun = ids[i].slot is Slot.Primary or Slot.Secondary;
				Station station = AddStation("", ids[i].slot == Slot.Primary ? ids[i].id : "ar15", ids[i].slot == Slot.Secondary ? ids[i].id : Arsenal.DefaultSecondary,
					ids[i].slot, gun ? Kind.Firearm : ids[i].slot == Slot.Knife ? Kind.Knife : Kind.Grenade, skin.Team == 0 ? Teams.Blue : skin.Team, spots[i, n], 0f, 0f, skin);
				station.Yaw = yaw;
				station.Steps = steps;
				station.Label.Visible = false;
				// Uma versão da faca (o machado): o boneco segura a pedida, não a faca comum (o RemoteUpdate só leva a primária e a secundária).
				if (ids[i].slot == Slot.Knife && Arsenal.IsKnife(ids[i].id) && ids[i].id != Arsenal.KnifeId)
					station.Body.GetNode<Weapon>("Weapon").Equip(new LoadoutSet { Primary = "ar15", Secondary = Arsenal.DefaultSecondary, Melee = ids[i].id });
			}
		}
		_photoCamera = new Camera3D { Fov = 38f, Current = true };
		AddChild(_photoCamera);

		// --passos=parado,mira e --vistas=frente,mao_d_fora: só esses passos e essas vistas (a rodada inteira é longa)
		var onlySteps = new List<string>(ArgOr("--passos", "").Split(',', System.StringSplitOptions.RemoveEmptyEntries));
		var onlyViews = new List<string>(ArgOr("--vistas", "").Split(',', System.StringSplitOptions.RemoveEmptyEntries));
		var shots = new List<(float at, int weapon, string name, bool low)>();
		for (int i = 0; i < ids.Count; i++)
		{
			float start = 0f;
			int k = 0;
			foreach (var (what, seconds, kind, moments) in scripts[i])
			{
				for (int f = 0; f < moments.Length; f++)
					if (onlySteps.Count == 0 || onlySteps.Contains(what))
						shots.Add((start + moments[f], i, $"{k:00}_{what}_{f}", kind.StartsWith("agachar")));
				start += seconds;
				k++;
			}
			for (int n = 0; n < who.Length; n++) DirAccess.MakeDirRecursiveAbsolute($"{_photos}/{who[n]}_{ids[i].id}");
		}
		shots.Sort((a, b) => a.at.CompareTo(b.at));
		foreach (var (at, weapon, name, low) in shots)
		{
			while (_stations[0].Clock < at) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
			await Freeze();
			for (int n = 0; n < who.Length; n++)
			{
				Vector3 chest = spots[weapon, n] + Vector3.Up * (low ? 0.8f : 1.05f) + look * 0.22f;
				Vector3 fallback = spots[weapon, n] + Vector3.Up * (low ? 0.95f : 1.3f) + look * 0.3f;
				Bot body = _stations[weapon * who.Length + n].Body;
				Vector3 handR = HandOf(body, "RightHand") ?? fallback, handL = HandOf(body, "LeftHand") ?? fallback;
				foreach (var (view, from, target, fov) in new[]
				{
					("frente", chest + (look * 0.8f + side * 0.6f).Normalized() * 2.9f + Vector3.Up * 0.2f, chest, 38f),
					("direita", chest + side * 2.9f + Vector3.Up * 0.2f, chest, 38f),
					("esquerda", chest - side * 2.9f + Vector3.Up * 0.2f, chest, 38f),
					("costas", chest + (-look * 0.9f + side * 0.45f).Normalized() * 2.9f + Vector3.Up * 0.35f, chest, 38f),
					// de perto, cada mão (o lugar do osso dela): por fora e pela frente
					("mao_d_fora", handR + (side * 0.9f + look * 0.3f).Normalized() * 0.7f + Vector3.Up * 0.12f, handR + look * 0.06f, 30f),
					("mao_d_frente", handR + (look * 0.9f + side * 0.35f).Normalized() * 0.7f + Vector3.Up * 0.1f, handR + look * 0.06f, 30f),
					("mao_e_fora", handL + (-side * 0.9f + look * 0.3f).Normalized() * 0.7f + Vector3.Up * 0.12f, handL + look * 0.06f, 30f),
					("mao_e_frente", handL + (look * 0.9f - side * 0.35f).Normalized() * 0.7f + Vector3.Up * 0.1f, handL + look * 0.06f, 30f),
				})
				{
					if (onlyViews.Count > 0 && !onlyViews.Contains(view)) continue;
					_photoCamera.Fov = fov;
					_photoCamera.LookAtFromPosition(from, target, Vector3.Up);
					if (!await NextDraw() || !await NextDraw()) return;
					GetViewport().GetTexture().GetImage().SavePng($"{_photos}/{who[n]}_{ids[weapon].id}/{name}_{view}.png");
				}
			}
			Engine.TimeScale = 1;
		}
		GetTree().Quit();
	}

	/// <summary>
	/// Para o tempo para a foto e espera o corpo parar de verdade: a animação ainda anda um quadro depois de
	/// <c>Engine.TimeScale = 0</c> (o passo do processo desta iteração já estava calculado), e lendo a mão antes disso
	/// a câmera de perto mirava onde ela estava, não onde ficou — nos golpes rápidos, meio metro ao lado (12/12).
	/// </summary>
	private async Task Freeze()
	{
		Engine.TimeScale = 0;
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
	}

	/// <summary>Quanto tempo de relógio (segundos) uma foto espera a tela desenhar um quadro antes de desistir.</summary>
	[Export] public double DrawTimeout = 60.0;

	/// <summary>
	/// Espera o próximo quadro desenhado, com prazo. A tela para de desenhar quando o monitor dorme ou a janela some,
	/// e aí o FramePostDraw nunca vem: em 12/12 uma rodada de fotos ficou nove horas parada, à meia-noite, esperando
	/// por ele. Passado o prazo, avisa e fecha o jogo com erro, em vez de esperar para sempre. (Conta pelo relógio de
	/// parede e pelo ProcessFrame, que seguem andando com o tempo do jogo parado nas fotos.)
	/// </summary>
	private async Task<bool> NextDraw()
	{
		bool drawn = false;
		void Mark() => drawn = true;
		RenderingServer.Singleton.FramePostDraw += Mark;
		ulong start = Time.GetTicksMsec();
		while (!drawn && Time.GetTicksMsec() - start < (ulong)(DrawTimeout * 1000))
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		RenderingServer.Singleton.FramePostDraw -= Mark;
		if (drawn) return true;
		GD.Print($"Vitrine: a tela não desenhou um quadro em {DrawTimeout:0} s (monitor dormindo? janela escondida?); fotos interrompidas.");
		GetTree().Quit(1);
		return false;
	}

	private double _giveIn = -1;

	/// <summary>As animações de uma arma nova, uma por estação: (o nome na placa, o roteiro em laço).</summary>
	private static List<(string name, List<(string what, float seconds, string kind)> steps)> NewAnimations(string id)
	{
		var (shells, gap, aimed, tactical, empty) = Timing(id);
		List<(string, float, string)> One(string what, float seconds, string kind) => new() { (what, seconds, kind) };
		List<(string, float, string)> After(string before, float wait, string what, float seconds, string kind) =>
			new() { (before == "mira" ? "mira" : "parado", wait, before), (what, seconds, kind), (before == "mira" ? "mira" : "parado", 0.5f, before) };
		return new List<(string, List<(string, float, string)>)>
		{
			("parado", One("parado", 3f, "parado")), ("andar", One("andar", 3f, "andar")), ("correr (Shift)", One("correr", 3f, "correr")),
			("agachado", One("agachado", 3f, "agachar")), ("agachado andando", One("agachado andando", 3f, "agachar_andar")),
			("mira", One("mira", 3f, "mira")), ("mira andando", One("mira andando", 3f, "mira_andar")),
			("tiro", After("parado", 0.5f, "tiro", gap * 2 + 0.4f, "tiro")), ("tiro mirando", After("mira", 0.6f, "tiro mirando", gap * aimed + 0.4f, "tiro_mira")),
			("recarga", After("parado", 0.5f, shells ? "recarga (3 cartuchos)" : "recarga", tactical + 0.4f, "recarga")),
			("recarga vazia", After("parado", 0.5f, shells ? "recarga vazia (5 cartuchos)" : "recarga vazia", empty + 0.4f, "vazia")),
			("coronhada", After("parado", 0.7f, "coronhada", 1.0f, "coronhada")),
			("sacar", new() { ("faca", 0.9f, "faca"), ("sacar", 1.5f, "parado") }),
		};
	}

	/// <summary>
	/// A terceira pessoa das armas novas, animação por animação (Jhon, 08/12: "crie uma cena para eu ver o 3ª pessoa de
	/// todas as animações dessas armas novas"): uma fileira por arma e uma estação por animação, todas tocando ao mesmo
	/// tempo, em laço, com o nome em cima. O jogador anda entre elas. F4 passa de personagem (Eve, Barut, Eve Winter); T liga e desliga a
	/// câmera lenta (30%); F1, F2 e F3 põem a arma na mão dele.
	/// </summary>
	private void BuildNewGrid(Node field, Vector3 origin, Vector3 forward, Vector3 right)
	{
		field.GetNodeOrNull("Walls")?.Free();
		_gridOrigin = origin; _gridForward = forward; _gridRight = right;
		SpawnGrid(0);
		_playerWeapon = field.GetNodeOrNull<Weapon>("Player/Weapon");
		if (_playerWeapon != null)
		{
			_playerWeapon.InfiniteAmmo = true;
			_giveIn = 1.2;
		}
		var layer = new CanvasLayer { Layer = 50 };
		var help = new Label
		{
			Text = "TERCEIRA PESSOA DAS ARMAS NOVAS  ·  uma fileira por arma (SKS, Timberwolf, MP-153), uma estação por animação, em laço\nF4 troca o personagem (Eve → Barut → Eve Winter)  ·  T câmera lenta  ·  F1 SKS   F2 Timberwolf   F3 MP-153 na sua mão",
			Position = new Vector2(24, 96),
		};
		help.AddThemeFontSizeOverride("font_size", 18);
		help.AddThemeColorOverride("font_outline_color", Colors.Black);
		help.AddThemeConstantOverride("outline_size", 6);
		layer.AddChild(help);
		AddChild(layer);
	}

	private bool _slowKey, _slow, _teamKey;
	private int _gridWho;

	/// <summary>Os personagens da grade, na ordem do F4: (a pasta, o nome na placa).</summary>
	private static readonly (string folder, string name)[] GridWho = { ("eve", "Eve"), ("barut", "Barut"), ("eve_winter", "Eve Winter"), ("barut_darkness", "Barut Darkness") };
	private Vector3 _gridOrigin, _gridForward, _gridRight;

	/// <summary>As estações da grade com um personagem só (39 bonecos; os dois de uma vez, 78, pesavam): tira as que
	/// houver e põe as do personagem pedido (o índice em <see cref="GridWho"/>). F4 passa ao seguinte.</summary>
	private void SpawnGrid(int who)
	{
		var (folder, name) = GridWho[who];
		CharacterSkin skin = GD.Load<CharacterSkin>($"res://src/assets/personagens/{folder}/personagem.tres");
		int team = skin.Team == 0 ? Teams.Blue : skin.Team;
		foreach (Station old in _stations)
		{
			if (IsInstanceValid(old.Body)) old.Body.QueueFree();
			if (IsInstanceValid(old.Label)) old.Label.QueueFree();
		}
		_stations.Clear();
		_gridWho = who;
		Vector3 look = (-_gridForward).Rotated(Vector3.Up, Mathf.DegToRad(TurnAway));
		int row = 0;
		foreach (var (title, id) in NewOnes)
		{
			var animations = NewAnimations(id);
			for (int k = 0; k < animations.Count; k++)
			{
				Vector3 at = OnFloor(_gridOrigin + _gridForward * (Ahead + 2f + row * 3.4f) + _gridRight * ((k - (animations.Count - 1) * 0.5f) * 2.3f));
				Station station = AddStation(name + " · " + title + "\n" + animations[k].name, id, Arsenal.DefaultSecondary,
					Slot.Primary, Kind.Firearm, team, at, 0f, 0f, skin);
				station.Yaw = Mathf.Atan2(-look.X, -look.Z);
				station.Steps = animations[k].steps;
				station.Label.FontSize = 36;
				station.Label.NoDepthTest = false;
			}
			row++;
		}
	}

	/// <summary>Com <c>-- --fotos=pasta</c>: três fotos da grade (de cima, a fileira da frente, de perto) e fecha — para
	/// conferir a cena sem jogador.</summary>
	private async void PhotographGrid(Vector3 origin, Vector3 forward, Vector3 right)
	{
		_photoCamera = new Camera3D { Fov = 60f, Current = true };
		AddChild(_photoCamera);
		DirAccess.MakeDirRecursiveAbsolute(_photos);
		Vector3 middle = OnFloor(origin + forward * (Ahead + 12f));
		var views = new (string name, Vector3 from, Vector3 to, double wait)[]
		{
			("grade_de_cima", middle - forward * 26f + Vector3.Up * 16f, middle, 2.5),
			("grade_frente", origin + Vector3.Up * 1.7f - right * 6f, origin + forward * (Ahead + 2f) - right * 3f + Vector3.Up * 1.1f, 1.2),
			("grade_perto", origin + forward * (Ahead - 1.2f) + right * 9f + Vector3.Up * 1.6f, origin + forward * (Ahead + 2f) + right * 11f + Vector3.Up * 1.1f, 1.2),
		};
		foreach (var (name, from, to, wait) in views)
		{
			_photoCamera.LookAtFromPosition(from, to, Vector3.Up);
			await ToSignal(GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
			if (!await NextDraw()) return;
			GetViewport().GetTexture().GetImage().SavePng($"{_photos}/{name}.png");
		}
		GetTree().Quit();
	}

	public override void _ExitTree()
	{
		// (a câmera lenta da grade não fica ligada para a cena seguinte)
		if (_slow) Engine.TimeScale = 1.0;
	}

	private void BuildNewWeapons(Node field, Vector3 origin, Vector3 forward, Vector3 right)
	{
		if (NewGrid)
		{
			BuildNewGrid(field, origin, forward, right);
			if (_photos != null) PhotographGrid(origin, forward, right);
			return;
		}
		if (_photos != null)
		{
			if (HasArg("--revisao")) PhotographReview(origin, forward, right);
			else PhotographNewWeapons(origin, forward, right);
			return;
		}

		// Terceira pessoa: duas filas, a Eve na frente e o Barut atrás, uma estação por arma.
		int row = 0;
		foreach (int team in new[] { Teams.Blue, Teams.Orange })
		{
			for (int i = 0; i < NewOnes.Length; i++)
			{
				Vector3 at = OnFloor(origin + forward * (Ahead + 1.5f + row * 3.2f) + right * ((i - (NewOnes.Length - 1) * 0.5f) * 2.6f));
				Vector3 look = (-forward).Rotated(Vector3.Up, Mathf.DegToRad(TurnAway));
				Station station = AddStation((team == Teams.Blue ? "Eve — " : "Barut — ") + NewOnes[i].title, NewOnes[i].id, Arsenal.DefaultSecondary,
					Slot.Primary, Kind.Firearm, team, at, 0f, 0f);
				station.Yaw = Mathf.Atan2(-look.X, -look.Z);
				// O Barut meio ciclo depois da Eve: sempre há uma das duas em cada metade.
				station.Offset = row * NewCycle(NewOnes[i].id) * 0.5f;
			}
			row++;
		}

		// Primeira pessoa: a arma na mão do jogador, trocada por tecla; munição sem fim.
		_playerWeapon = field.GetNodeOrNull<Weapon>("Player/Weapon");
		if (_playerWeapon != null)
		{
			_playerWeapon.InfiniteAmmo = true;
			// Daqui a um instante: ao nascer o jogador recebe o conjunto dele, por cima do que se
			// puser agora (a primeira vez o Jhon abriu a cena e estava com a M4A4 na mão).
			_giveIn = 1.2;
		}
		var layer = new CanvasLayer { Layer = 50 };
		var help = new Label
		{
			Text = "ARMAS NOVAS  ·  F1 SKS   F2 Timberwolf   F3 MP-153\nbotão esquerdo atira · direito mira · R recarrega · V coronhada · Shift corre · Ctrl agacha\n(esvazie o pente e aperte R para a recarga vazia; munição de reserva sem fim)",
			Position = new Vector2(24, 96),
		};
		help.AddThemeFontSizeOverride("font_size", 18);
		help.AddThemeColorOverride("font_outline_color", Colors.Black);
		help.AddThemeConstantOverride("outline_size", 6);
		layer.AddChild(help);
		AddChild(layer);
	}

	private void GiveNew(int index)
	{
		if (_playerWeapon == null || !IsInstanceValid(_playerWeapon)) return;
		_playerWeapon.Equip(Arsenal.Get(NewOnes[index].id), Arsenal.Get(Arsenal.DefaultSecondary), 2);
		_playerWeapon.SelectSlot(Slot.Primary);
	}

	public override void _Process(double delta)
	{
		if (!NewWeapons || _photos != null) return;
		if (NewGrid)
		{
			bool slowKey = Input.IsPhysicalKeyPressed(Key.T);
			if (slowKey && !_slowKey) { _slow = !_slow; Engine.TimeScale = _slow ? 0.3 : 1.0; }
			_slowKey = slowKey;
			bool teamKey = Input.IsPhysicalKeyPressed(Key.F4);
			if (teamKey && !_teamKey) SpawnGrid((_gridWho + 1) % GridWho.Length);
			_teamKey = teamKey;
		}
		if (_giveIn > 0 && (_giveIn -= delta) <= 0) GiveNew(0);
		int key = Input.IsPhysicalKeyPressed(Key.F1) ? 0 : Input.IsPhysicalKeyPressed(Key.F2) ? 1 : Input.IsPhysicalKeyPressed(Key.F3) ? 2 : -1;
		if (key >= 0 && key != _newKey) GiveNew(key);
		_newKey = key;
	}

	/// <summary>Os tempos de uma arma para os roteiros: se recarrega cartucho a cartucho, o intervalo entre dois tiros
	/// do roteiro, quantos tiros na mira, e quanto duram a recarga com bala e a vazia (s).</summary>
	private static (bool shells, float gap, int aimed, float tactical, float empty) Timing(string id)
	{
		WeaponDefinition def = Arsenal.Get(id);
		bool shells = def?.ShellByShell == true;
		return (shells, Mathf.Max(def?.Interval ?? 0.3f, 0.3f) + 0.12f, def?.Mode == FireMode.Bolt ? 2 : 3,
			shells ? def.ShellEnter + 3 * def.ShellTime : def?.ReloadTactical ?? 2.5f,
			shells ? def.ShellEnter + 5 * def.ShellTime : def?.ReloadEmpty ?? 3f);
	}

	/// <summary>O roteiro de uma estação das armas novas: (o que é, quanto dura, o tipo do passo).</summary>
	private static List<(string what, float seconds, string kind)> NewScript(string id)
	{
		var (shells, gap, aimed, tactical, empty) = Timing(id);
		return new List<(string, float, string)>
		{
			("faca", 0.8f, "faca"), ("sacar", 1.3f, "parado"), ("parado", 1.5f, "parado"),
			("andar", 2.2f, "andar"), ("correr (Shift)", 2.2f, "correr"), ("agachado", 1.6f, "agachar"),
			("mira", 1.0f, "mira"), ("tiros na mira", gap * aimed + 0.4f, "tiro_mira"), ("parado", 0.7f, "parado"),
			("tiros da cintura", gap * 2 + 0.4f, "tiro"), ("recarga (com bala)", tactical + 0.4f, "recarga"), ("parado", 0.7f, "parado"),
			(shells ? "recarga vazia (ferrolho aberto)" : "recarga vazia", empty + 0.4f, "vazia"), ("coronhada", 1.3f, "coronhada"), ("parado", 0.8f, "parado"),
		};
	}

	private static float NewCycle(string id)
	{
		float total = 0f;
		foreach (var step in NewScript(id)) total += step.seconds;
		return total;
	}

	/// <summary>Uma estação das armas novas: anda pelo roteiro (<see cref="NewScript"/>) em laço.</summary>
	private void NewWeapon(Station s, float t)
	{
		List<(string what, float seconds, string kind)> script = s.Steps ?? NewScript(s.Primary);
		WeaponDefinition def = Arsenal.Get(s.Slot == Slot.Secondary ? s.Secondary : s.Primary);
		float cycle = 0f;
		foreach (var step in script) cycle += step.seconds;
		float c = Mathf.PosMod(t, cycle);
		int index = 0;
		while (index < script.Count - 1 && c >= script[index].seconds) { c -= script[index].seconds; index++; }
		var (what, seconds, kind) = script[index];
		// "_cima" e "_baixo" no fim do passo: o mesmo passo com a cabeça olhando para cima ou para baixo (o peito
		// dobra junto, HeldWeapon.PitchChest).
		float pitch = kind.EndsWith("_cima") ? ReviewPitch : kind.EndsWith("_baixo") ? -ReviewPitch : 0f;
		if (pitch != 0f) kind = kind[..kind.LastIndexOf('_')];

		Bot b = s.Body;
		var facing = new Vector3(-Mathf.Sin(s.Yaw), 0f, -Mathf.Cos(s.Yaw));
		Slot slot = kind == "faca" ? Slot.Knife : kind == "arma" ? Slot.Primary : s.Slot;
		bool aiming = kind is "mira" or "tiro_mira" or "mira_andar" or "agachar_mira";
		bool sprinting = kind == "correr", crouching = kind is "agachar" or "agachar_andar" or "agachar_mira";
		// Andando e correndo no lugar: a velocidade diz ao corpo o que tocar, a posição não sai.
		Vector3 velocity = kind is "andar" or "mira_andar" ? facing * 2.82f : sprinting ? facing * RunSpeed : kind == "agachar_andar" ? facing * 1.27f : Vector3.Zero;
		bool reloading = kind is "recarga" or "vazia" && c < seconds - 0.4f;
		int ammo = def?.Magazine ?? 30;
		if (kind is "recarga" or "vazia")
		{
			int start = kind == "vazia" ? 0 : Mathf.Max(1, ammo / 2);
			// Cartucho a cartucho, o pente sobe um a cada cartucho (é o que o boneco de rede recebe).
			ammo = !reloading ? ammo : def?.ShellByShell == true
				? start + Mathf.Max(0, Mathf.FloorToInt((c - def.ShellEnter) / def.ShellTime)) : start;
		}

		b.RemoteUpdate(s.At + (crouching ? Vector3.Down * b.RemoteCrouchDrop : Vector3.Zero), velocity, s.Yaw, pitch, true, Form.Human, slot,
			s.Primary, s.Secondary, 200f, 200f, 0f, 0f, false);
		b.RemoteMotion(sprinting, crouching, false, false, kind == "armar", aiming);
		b.RemoteGear(ammo, reloading, 2, 0f, 0f);
		b.CollisionLayer = 0;
		s.Label.Text = s.Steps == null ? s.Title + "\n" + what : s.Title;

		// Os tiros e a coronhada: um recado por golpe, como numa partida.
		int beat = 0;
		if (kind is "tiro_mira" or "tiro")
		{
			float gap = Mathf.Max(def?.Interval ?? 0.3f, 0.3f) + 0.12f;
			int shots = kind == "tiro" ? 2 : def?.Mode == FireMode.Bolt ? 2 : 3;
			if (c >= 0.3f) beat = Mathf.Min(shots, (int)((c - 0.3f) / gap) + 1);
		}
		else if (kind is "coronhada" or "golpe" or "estocada" or "arremesso" && c >= 0.3f) beat = 1;
		int stamp = index * 10 + beat;
		if (beat > 0 && stamp != s.Step)
		{
			if (kind == "coronhada") b.RemoteAttack(s.Slot, s.Yaw, 0f, NetWire.ButtMove);
			else if (kind == "estocada") b.RemoteAttack(Slot.Knife, s.Yaw, 0f, NetWire.KnifeStabMove);
			else if (kind == "arremesso") b.RemoteAttack(Slot.Grenade, s.Yaw, -0.15f);
			else b.RemoteAttack(s.Slot, s.Yaw, pitch);
		}
		s.Step = stamp;
	}

	private void Send(Station s, Slot slot, bool aiming, bool grenadeReady, bool reloading, string what)
	{
		Bot b = s.Body;
		b.RemoteUpdate(s.At, Vector3.Zero, s.Yaw, 0f, true, Form.Human, slot, s.Primary, s.Secondary, 200f, 200f, 0f, 0f, false);
		b.RemoteMotion(false, false, false, false, grenadeReady, aiming);
		b.RemoteGear(30, reloading, 2, 0f, 0f);
		b.CollisionLayer = 0;
		s.Label.Text = s.Title + "\n" + what;
	}
}
