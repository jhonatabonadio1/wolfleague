using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Os bots da sala, rodando no servidor de partida (decisão 0022). Até
/// 11/12 eles rodavam na máquina do dono da sala (decisão 0008), o que tinha
/// três defeitos que ajuste de rede nenhum resolve: todos viam os bots com o
/// atraso do dono somado ao próprio; o dono caía e os bots trocavam de dono
/// no meio da partida; e o dono recebia o lugar de todos os inimigos, porque
/// os bots dele precisavam ver todo mundo (um wallhack para o dono da sala).
///
/// Na partida autoritativa com <see cref="HostsBots"/>, o servidor é o dono:
///
/// - **Nascer.** Cada lugar de bot ganha um <see cref="Bot"/> de verdade no
///   <see cref="MatchWorld"/> (<see cref="MatchWorld.SpawnBot"/>), no mesmo
///   ponto da base que o jogo daria (a mesma ordem do <c>MatchSetup</c>), com
///   a dificuldade e a regra de armas da sala. O cérebro, o corpo, a arma e a
///   vida são os de sempre; o que é da partida ele pergunta ao mundo
///   (<see cref="Arena"/>).
/// - **Estado.** 30 vezes por segundo, cada jogador recebe o estado de cada
///   bot que pode ver ou ouvir (<see cref="Knows"/>), pelo mesmo pacote que o
///   dono mandava (<see cref="NetWire.State"/>, com a hora do servidor): o
///   jogo desenha o boneco como já desenhava o bot de outra máquina.
/// - **Ataque.** O tiro, a granada, a faca, a coronhada e os golpes do lobo
///   viram <see cref="NetWire.Attack"/> com o lugar do bot.
/// - **Acerto do bot.** A arma do bot acerta, no mundo daqui, o corpo do
///   jogador (ou de outro bot) e entrega o golpe à partida
///   (<see cref="Weapon.Arbiter"/>): o dano é aplicado no corpo do servidor,
///   a vítima e os outros são avisados e o abate é do juiz.
/// - **Acerto no bot.** O acerto que um jogo diz que deu num bot é conferido
///   como o de jogador em jogador (<see cref="HitCheck"/>), contra onde o bot
///   estava quando o jogo o via (<see cref="PoseHistory"/>), e aplicado na
///   vida dele aqui.
/// - **Morte e renascimento** são do <see cref="Health"/> do bot, aqui.
///
/// Ninguém fala pelos bots: o lugar deles no juiz é do servidor
/// (<see cref="Referee.ServerOwner"/>), e <c>BotState</c>, <c>BotAttack</c>,
/// <c>BotHit</c>, <c>BotDied</c> e <c>Touch</c> de um jogo são recusados.
/// </summary>
public sealed partial class HostedMatch
{
	/// <summary>O servidor roda os bots desta partida (só na autoritativa).
	/// Falso: o dono da sala os move, como antes (o modo de repasse, e a
	/// autoritativa com <c>ALCATEIA_BOTS=dono</c>).</summary>
	public bool HostsBots { get; }

	/// <summary>A dificuldade dos bots e a regra de armas da sala (as regras
	/// que o saguão manda na escalação).</summary>
	public BotLevel BotDifficulty { get; set; } = BotLevel.Medium;
	public WeaponRule Weapons { get; set; } = WeaponRule.Todas;

	private sealed class HostedBot
	{
		public long Id;
		public int Team;
		public Bot Body;
		public Health Health;
		public Weapon Weapon;
		public FormController Form;
		public readonly PoseHistory History = new();

		/// <summary>A partida está aplicando um acerto nele: a morte que vier tem autor.</summary>
		public bool InHit;
	}

	private readonly Dictionary<long, HostedBot> _bots = new();
	private readonly List<HostedBot> _botList = new();
	private readonly Dictionary<Health, long> _botOfHealth = new();
	private readonly Dictionary<int, int> _spawnUsed = new();
	private bool _spawnCounted;

	private readonly HashSet<long> _outdated = new();

	/// <summary>
	/// Um jogo falando por um bot numa partida em que os bots são do servidor:
	/// é um jogo de antes da decisão 0022, que ainda cria e move os bots da
	/// sala na máquina dele — ele veria bots que não existem para mais ninguém.
	/// Sai da partida com o recado de atualizar (o cliente de instalação
	/// atualiza sozinho; isto pega quem abriu o jogo por fora).
	/// </summary>
	private void RefuseOutdated(long peer, long account)
	{
		if (!_outdated.Add(account)) return;
		GD.Print($"Match {Key}: account {account} speaks for a bot, but the server runs the bots: outdated game, refused.");
		BinaryWriter w = NetWire.Begin(NetWire.Refused, out MemoryStream stream);
		w.Write("jogo desatualizado: feche e abra pelo cliente para atualizar");
		_link.Send(peer, stream.ToArray(), true);
		_link.Kick(peer);
	}

	/// <summary>Bots que o servidor roda agora.</summary>
	public int HostedBots => _botList.Count;

	/// <summary>O bot deste lugar, no mundo do servidor (nulo se o servidor não o roda).</summary>
	public Bot BotOf(long id) => _bots.TryGetValue(id, out HostedBot bot) ? bot.Body : null;

	/// <summary>Estados de bot mandados aos jogos (para o relatório e o teste).</summary>
	public long BotStatesSent { get; private set; }

	/// <summary>Põe no mundo os bots que ainda não estão: no primeiro passo
	/// com o mapa montado, e quando um lugar de bot entra com a partida em curso.</summary>
	private void SpawnBots()
	{
		if (!World.MapReady) return;
		Referee.HostBots();

		// O ponto de cada lugar na base do time, na ordem do jogo (MatchSetup.Place):
		// pelo número, cada time gastando os pontos dele em ordem. Os jogadores
		// gastam os deles também, para ninguém nascer em cima de ninguém.
		var seats = Referee.Seats.OrderBy(s => s.Id).ToList();
		foreach (Referee.Seat seat in seats)
		{
			bool isNew = seat.IsBot && !_bots.ContainsKey(seat.Id);
			if (_spawnCounted && !isNew) continue;
			List<Vector3> points = World.SpawnsFor(seat.Team).ToList();
			_spawnUsed.TryGetValue(seat.Team, out int next);
			_spawnUsed[seat.Team] = next + 1;
			if (!isNew) continue;
			Vector3 at = points.Count > 0 ? points[next % points.Count] : Vector3.Up;
			AddBot(seat, at);
		}
		_spawnCounted = true;
	}

	private void AddBot(Referee.Seat seat, Vector3 at)
	{
		int team = seat.Team;
		Bot body = World.SpawnBot(seat.Id, seat.Name, team, at, BotDifficulty, () => RuleNow(team));
		var bot = new HostedBot
		{
			Id = seat.Id,
			Team = team,
			Body = body,
			Health = body.GetNode<Health>("Health"),
			Weapon = body.GetNode<Weapon>("Weapon"),
			Form = body.GetNode<FormController>("FormController")
		};
		_bots[seat.Id] = bot;
		_botList.Add(bot);
		_botOfHealth[bot.Health] = seat.Id;

		Weapon weapon = bot.Weapon;
		weapon.RulesScoreToWin = Referee.ScoreToWin;
		weapon.RulesDuration = (float)Referee.Duration;
		// A regra de armas da sala vale para os bots (RoomRules.EquipBot).
		if (Weapons == WeaponRule.SoPistolas)
		{
			WeaponDefinition pistol = Arsenal.Get(Arsenal.DefaultSecondary);
			weapon.Equip(pistol, pistol, 0);
		}

		weapon.Arbiter = (target, hit) => BotStrikes(bot, target, hit);
		weapon.DropSink = (def, ammo, reserve, from, velocity) => BotDropped(bot, def, ammo, reserve, from, velocity);
		weapon.Fired += () => { if (!bot.Form.IsWolf) BotAttacked(bot, (byte)weapon.CurrentSlot); };
		weapon.Thrown += () => BotAttacked(bot, (byte)Slot.Grenade);
		weapon.Stabbed += () => BotAttacked(bot, (byte)Slot.Knife, NetWire.KnifeStabMove);
		weapon.Butted += () => BotAttacked(bot, (byte)weapon.CurrentSlot, NetWire.ButtMove);
		// O golpe do lobo vai no fim do quadro: é quando a arma já tem os
		// números dele (o voo do salto, a chegada do bote).
		weapon.WolfMoveStarted += move =>
		{
			if ((WolfMove)move != WolfMove.Howl) Callable.From(() => BotMoved(bot, (WolfMove)move)).CallDeferred();
		};

		// Morte sem autor (queda, a própria granada): conta para ele, sem
		// pontuar ninguém, e entra no feed de todos com o que matou.
		bot.Health.Died += _ =>
		{
			if (bot.InHit) return;
			if (Referee.SelfDeath(bot.Id))
				Announce(new RefKill(bot.Id, bot.Id, false, Array.Empty<long>()), (byte)bot.Health.LastSelfCause, bot.Health.LastSelfWeapon);
		};
		GD.Print($"Bot hosted in {Key}: {seat.Name} (team {team}) at ({at.X:0.0}, {at.Y:0.0}, {at.Z:0.0}).");
	}

	/// <summary>A forma que o modo da sala deixa o time ter agora, para o
	/// <see cref="FormController"/> do bot (a mesma conta de <see cref="LimitFor"/>).</summary>
	private FormRule RuleNow(int team)
	{
		bool secondHalf = Referee.Phase != RefPhase.Countdown && Referee.TimeLeft <= Referee.Duration / 2.0;
		return PlayModes.RuleFor(Play, team, secondHalf);
	}

	/// <summary>Um passo dos bots: o que o mundo diz a eles da partida, o
	/// passo de cada um (<see cref="Bot.HostedStep"/>), onde ficou (para a
	/// vista, o gelo e a conferência do tiro) e, a cada dois passos, o estado
	/// deles para os jogos.</summary>
	private void StepBots(uint tick, double delta)
	{
		World.Live = Referee.Phase == RefPhase.Live;
		World.Over = Referee.Phase == RefPhase.Ended;
		World.FriendlyFire = Referee.FriendlyFire;
		if (_botList.Count < Referee.Seats.Count(s => s.IsBot)) SpawnBots();

		foreach (HostedBot bot in _botList)
		{
			// O bot pensa e anda neste passo, como os corpos dos jogadores.
			bot.Body.HostedStep(delta);
			Vector3 at = bot.Body.GlobalPosition;
			_botPoses[bot.Id] = (at, tick);
			if (bot.Health.IsDead) _botDead.Add(bot.Id);
			else
			{
				_botDead.Remove(bot.Id);
				bot.History.Record(tick, at.ToNumerics(), bot.Body.Rotation.Y, bot.Body.HeadPitch, StandingHeight);
			}
		}

		if (tick % NetRates.SnapshotEvery == 0) SendBotStates(tick);
	}

	/// <summary>A altura do corpo do bot (ele não agacha).</summary>
	private const float StandingHeight = 1.75f;

	private readonly MemoryStream _botStream = new(160);
	private BinaryWriter _botWriter;

	/// <summary>O estado de cada bot, a quem pode saber dele: o mesmo pacote
	/// que o dono mandava, com a hora do servidor (os jogos interpolam por ela).</summary>
	private void SendBotStates(uint tick)
	{
		if (_accountOf.Count == 0) return;
		_botWriter ??= new BinaryWriter(_botStream, System.Text.Encoding.UTF8);

		foreach (HostedBot bot in _botList)
		{
			NetState state = bot.Body.NetSnapshot();
			state.HasTime = true;
			state.Time = tick * NetRates.TickSeconds;
			_botStream.SetLength(0);
			_botWriter.Write(NetWire.State);
			_botWriter.Write(bot.Id);
			state.Write(_botWriter);
			_botWriter.Flush();

			byte[] packet = null;
			foreach (var (peer, account) in _accountOf)
			{
				if (!Knows(account, bot.Id)) continue;
				packet ??= _botStream.ToArray();
				_link.Send(peer, packet, false);
				BotStatesSent++;
			}
		}
	}

	/// <summary>O bot atacou: os jogos encenam no boneco dele (e ouvem de longe).</summary>
	private void BotAttacked(HostedBot bot, byte slot, byte move = 0, float a = 0f, float b = 0f)
	{
		MarkLoud(bot.Id);
		BinaryWriter w = NetWire.Begin(NetWire.Attack, out MemoryStream stream);
		w.Write(bot.Id);
		w.Write(slot);
		w.Write(bot.Body.Rotation.Y);
		w.Write(bot.Body.HeadPitch);
		w.Write(move);
		w.Write(a);
		w.Write(b);
		w.Write(bot.Body.GlobalPosition);
		byte[] packet = stream.ToArray();
		foreach (var (peer, account) in _accountOf)
			if (Knows(account, bot.Id)) _link.Send(peer, packet, true);
	}

	/// <summary>O golpe do lobo do bot, com os números dele (como o jogo manda o dele: NetMatch.SendMove).</summary>
	private void BotMoved(HostedBot bot, WolfMove move)
	{
		if (!GodotObject.IsInstanceValid(bot.Body) || !bot.Body.IsInsideTree()) return;
		float a = 0f, b = 0f;
		if (move == WolfMove.Pounce)
		{
			a = bot.Weapon.PounceSkip;
			b = bot.Weapon.PounceFlightRate;
		}
		else if (move == WolfMove.Leap) a = bot.Weapon.DiveEta;
		BotAttacked(bot, (byte)Slot.Wolf, (byte)((int)move + 1), a, b);
	}

	/// <summary>
	/// A arma de um bot acertou alguém no mundo daqui (<see cref="Weapon.Arbiter"/>).
	/// Não há o que conferir — foi a física do servidor que achou o alvo —, só
	/// o que o juiz confere de todo acerto (partida valendo, inimigo). Verdadeiro
	/// se tirou vida.
	/// </summary>
	private bool BotStrikes(HostedBot attacker, Health target, RemoteHit strike)
	{
		if (!float.IsFinite(strike.Amount) || strike.Amount <= 0f) return false;
		long targetId = _botOfHealth.TryGetValue(target, out long botId) ? botId : AccountOfHealth(target);
		if (targetId == 0 || targetId == attacker.Id) return false;

		float amount = Math.Min(strike.Amount, Referee.MaxHit);
		var hit = new ClaimedHit
		{
			Shooter = attacker.Id, Target = targetId, Amount = amount, Headshot = strike.Headshot,
			Cause = strike.Cause, Weapon = strike.Weapon ?? "", From = strike.From, ViewTick = double.NaN
		};

		if (_bots.TryGetValue(targetId, out HostedBot bot)) return HitBot(hit, bot, amount, strike.Headshot);
		if (!_bodies.TryGetValue(targetId, out ServerBody victim) || !victim.Alive || victim.Health.IsProtected) return false;
		float before = victim.Health.Hp + victim.Health.Shield;
		victim.Health.NoteAttacker(attacker.Body);
		ApplyHit(hit, victim, amount, strike.Headshot);
		return victim.Health.Hp + victim.Health.Shield < before;
	}

	/// <summary>De que jogador é esta vida (0 se não é de um corpo desta partida).</summary>
	private long AccountOfHealth(Health health)
	{
		foreach (ServerBody body in _bodyList)
			if (body.Health == health) return body.Account;
		return 0;
	}

	/// <summary>
	/// Um acerto aceito num bot que o servidor roda (de um jogador, depois de
	/// conferido, ou de outro bot): o dano é aplicado na vida dele aqui, todos
	/// ficam sabendo na hora (<see cref="NetWire.Hurt"/>) e, se caiu, o juiz
	/// anuncia o abate. Verdadeiro se tirou vida.
	/// </summary>
	private bool HitBot(in ClaimedHit hit, HostedBot bot, float amount, bool headshot)
	{
		Health h = bot.Health;
		if (h.IsDead || h.IsProtected) return false;
		if (!Referee.Hit(hit.Shooter, hit.Target, amount)) return false;

		// Quem bateu, para a vida do bot (a morte tem autor) — o corpo do
		// jogador ou do bot que acertou.
		Node attacker = _bots.TryGetValue(hit.Shooter, out HostedBot by) ? by.Body
			: _bodies.TryGetValue(hit.Shooter, out ServerBody player) ? player.Body : null;
		if (attacker != null) h.NoteAttacker(attacker);

		float before = h.Hp + h.Shield;
		bot.InHit = true;
		h.TakeDamage(amount, 0, hit.From, headshot);
		bot.InHit = false;
		float dealt = before - (h.Hp + h.Shield);
		if (dealt <= 0) return false;

		TellHurt(hit, h, dealt, headshot, except: 0);
		return true;
	}

	/// <summary>
	/// Conta a todos, na hora, como um corpo ficou depois de um acerto
	/// (<see cref="NetWire.Hurt"/>) e, se ele caiu, anuncia o abate pelo juiz.
	/// O acerto num jogador e o acerto num bot terminam aqui.
	/// </summary>
	private void TellHurt(in ClaimedHit hit, Health h, float dealt, bool headshot, long except)
	{
		BinaryWriter hurt = NetWire.Begin(NetWire.Hurt, out MemoryStream stream);
		hurt.Write(hit.Target);
		hurt.Write(hit.Shooter);
		hurt.Write(dealt);
		hurt.Write(h.Hp);
		hurt.Write(h.Shield);
		hurt.Write(h.IsDead);
		hurt.Write(hit.From);
		// (no fim: o jogo de antes lê o pacote sem ele)
		hurt.Write(hit.Unseen);
		Broadcast(stream.ToArray(), reliable: true, except: except);

		if (!h.IsDead) return;
		KillCause cause = CauseOf(hit, headshot);
		if (Referee.Death(hit.Target, hit.Shooter, headshot, Referee.RecentHitters(hit.Target), killerWasWolf: cause == KillCause.Wolf) is RefKill kill)
			Announce(kill, (byte)cause, hit.Weapon ?? "");
	}

	/// <summary>A causa do abate, com a cabeça que o servidor conferiu (não a que o jogo disse).</summary>
	private static KillCause CauseOf(in ClaimedHit hit, bool headshot) =>
		hit.Cause == KillCause.Headshot && !headshot ? KillCause.Gun
		: hit.Cause == KillCause.Gun && headshot ? KillCause.Headshot
		: hit.Cause;

	/// <summary>O servidor decidiu um abate (ou uma assistência) de um bot: o
	/// WP e a carga do especial dele enchem aqui.</summary>
	private void BotScored(long id, bool kill, bool asWolf = false)
	{
		if (!_bots.TryGetValue(id, out HostedBot bot)) return;
		if (kill) bot.Form.OnKill(asWolf);
		else bot.Form.OnAssist();
	}

	// ------------------------------------------------------------ a arma do bot no chão

	/// <summary>O primeiro número das armas que o servidor põe no chão (as dos
	/// jogos saem do número da conta: <see cref="NetWire.DropIdBase"/>).</summary>
	public const long ServerDropBase = 8_000_000_000_000_000;
	private long _serverDrops;

	/// <summary>O bot morreu: a arma dele vai para o chão de todos (no jogo, é
	/// a máquina de quem morreu que avisa; o bot não tem máquina).</summary>
	private void BotDropped(HostedBot bot, WeaponDefinition def, int ammo, int reserve, Vector3 from, Vector3 velocity)
	{
		if (def == null || !from.IsFinite() || !velocity.IsFinite()) return;
		var loose = new LooseWeapon
		{
			Id = ServerDropBase + ++_serverDrops, Owner = bot.Id, Weapon = def.Id, Born = _now,
			Ammo = (short)Math.Clamp(ammo, 0, def.Magazine),
			Reserve = (short)Math.Clamp(reserve, 0, def.Reserve),
			From = from, Velocity = velocity
		};
		_loose[loose.Id] = loose;
		_looseOrder.Add(loose.Id);
		Broadcast(DropPacket(loose));
		while (_looseOrder.Count > WeaponPickup.MaxOnMap) Vanish(_looseOrder[0]);
	}
}
