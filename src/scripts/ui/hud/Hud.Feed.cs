using Godot;
using System.Collections.Generic;

/// <summary>
/// Superior direito: o feed de abates. Cada linha diz quem, como e quem:
/// a foto da arma ou o golpe do lobo (garra, o especial, o bote) e as
/// marcas do abate — pelas costas, de cima, na cabeça, vingança — e a
/// sequência de quem matou (×2, ×3…). O seu abate em sequência ganha a
/// chamada grande no meio da tela (<see cref="KillBanner.Announce"/>).
/// </summary>
public partial class Hud
{
	/// <summary>Quanto tempo uma linha fica no feed.</summary>
	[ExportGroup("Feed")]
	[Export] public float FeedLife = 5f;
	[Export] public int FeedLines = 5;

	/// <summary>O feed (px): a altura de todo ícone (o perfil das armas, a faca,
	/// a granada, o lobo, as marcas), o teto da largura do perfil (a SVD e a faca
	/// deitada são compridas), a altura da linha (o perfil e, embaixo, o nome da
	/// arma especial) e o tamanho desse nome.</summary>
	[Export] public int FeedGlyphHeight = 22;
	[Export] public int FeedGlyphMaxWidth = 110;

	/// <summary>O comprimento da faca deitada no feed (px): ela é fina e comprida,
	/// e na altura das outras ficava tão longa quanto a SVD ("ficou muito longa
	/// mesmo, a faca pode ser menor, para ficar proporcional", Jhon, 28/11).</summary>
	[Export] public int FeedKnifeWidth = 60;
	[Export] public int FeedArtHeight = 32;
	[Export] public int FeedSkinText = 8;

	/// <summary>Quanto o nome da pintura sobe do pé da linha (px), por cima da
	/// parte de baixo da arma (o carregador).</summary>
	[Export] public int FeedSkinRaise = 5;

	/// <summary>O espaço entre a frente do carregador (ou do punho) e o nome da pintura (px).</summary>
	[Export] public int FeedSkinGap = 3;

	/// <summary>Onde começa o nome da versão da faca, da ponta do cabo (0) à da
	/// lâmina (1): depois do cabo, embaixo da lâmina.</summary>
	[Export] public float FeedKnifeSkinAt = 0.38f;

	/// <summary>Quanto a faca com nome sobe do meio da linha (px).</summary>
	[Export] public int FeedKnifeSkinLift = 4;

	private VBoxContainer _feed;
	private readonly KillStory _story = new();

	private bool _prefilling;

	/// <summary>
	/// O HUD do espectador entra com o feed que já estava na tela (19/11:
	/// "morto, o feed continua no espectador, com destaque em quem estou
	/// vendo, só para mim"): as linhas dos últimos segundos, com quem se vê
	/// marcado — sem chamada, voz nem marcador de acerto, que já passaram.
	/// </summary>
	private void PrefillFeed()
	{
		ulong now = Time.GetTicksMsec();
		_prefilling = true;
		foreach (var (ms, kill) in KillFeed.Recent)
			if (now - ms < (ulong)((FeedLife - 0.5f) * 1000f)) OnKill(kill);
		_prefilling = false;
	}

	private void OnKill(Kill kill)
	{
		if (_feed == null) return;

		string me = _health?.PublicName;
		bool mine = kill.Killer == me;
		bool died = kill.Victim == me;
		// Morto, quem se vê no espectador também ganha a borda (19/11: "com
		// destaque em quem estou vendo, só para mim").
		string watched = Subject == null ? KillCam.Current?.Watching?.GetNodeOrNull<Health>("Health")?.PublicName : null;
		bool seen = watched != null && (kill.Killer == watched || kill.Victim == watched);

		// Sequência (double, triple…) e vingança, de quem for.
		KillStory.Note note = _story.Add(kill.Killer, kill.Victim, Time.GetTicksMsec() / 1000.0);

		if (mine && kill.Victim != me && !_prefilling)
		{
			_hitMarker?.Flash(kill.Cause == KillCause.Headshot, kill: true);
			// A caveira pulsa na mira (HitMarker); "ELIMINOU <jogador>" embaixo.
			_killBanner?.Add(kill.Victim, kill.Cause == KillCause.Headshot);
			Celebrate(kill, note);
		}

		if (died) _deathBy.Text = KillFeed.HowDied(kill);

		PanelContainer line = FeedLine(kill, note, mine || died || seen);
		_feed.AddChild(line);
		Motion.FadeIn(line, UiTokens.Fast);

		// Só as cinco últimas: um feed que cresce vira parede de texto.
		while (_feed.GetChildCount() > FeedLines)
		{
			Node old = _feed.GetChild(0);
			_feed.RemoveChild(old);
			old.QueueFree();
		}

		Tween life = line.CreateTween();
		life.TweenInterval(FeedLife - 0.4f);
		life.TweenProperty(line, "modulate:a", 0f, 0.4f);
		life.TweenCallback(Callable.From(line.QueueFree));
	}

	/// <summary>Uma linha do feed: quem matou, a arma ou o golpe com as marcas,
	/// e quem morreu. <paramref name="highlight"/> é a borda dourada da linha em
	/// que você (ou quem você assiste) aparece.</summary>
	internal PanelContainer FeedLine(Kill kill, KillStory.Note note, bool highlight)
	{
		// Placa chapada (sem borrar o fundo). A linha em que você aparece
		// leva borda dourada: é a que importa.
		var line = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
		line.AddThemeStyleboxOverride("panel", HudStyle.Plate(highlight ? UiTokens.Accent : new Color(1, 1, 1, 0.25f),
			padH: UiTokens.S3, padV: 3, accentWidth: highlight ? 3 : 1));

		// Toda linha com a mesma altura, a da arma (Jhon, 28/11: "os abates devem
		// ficar todos na mesma altura"): faca, granada, lobo e queda, com ícone
		// menor, não encolhem a linha.
		HBoxContainer row = UiKit.Row(UiTokens.S2);
		row.CustomMinimumSize = new Vector2(0, FeedArtHeight);
		line.AddChild(row);

		if (kill.KillerTeam != 0 && kill.Killer != kill.Victim)
		{
			row.AddChild(TeamName(kill.Killer, kill.KillerTeam));
			// A sequência de quem matou: ×2, ×3…
			if (note.Streak >= 2)
			{
				Label times = HudStyle.Number(UiKit.Text($"×{note.Streak}", "Numeric"), 17, UiTokens.Accent);
				times.TooltipText = KillStory.StreakName(note.Streak);
				row.AddChild(times);
			}
		}

		// Como foi: a arma ou o golpe, e as marcas do abate.
		row.AddChild(Glyph(kill));
		if (kill.FromBehind) row.AddChild(Mark(IconKind.Behind, UiTokens.TextPrimary));
		if (kill.FromAbove && kill.Wolf != WolfHit.Dive) row.AddChild(Mark(IconKind.FromAbove, UiTokens.TextPrimary));
		if (kill.Cause == KillCause.Headshot) row.AddChild(Mark(IconKind.Headshot, UiTokens.Danger.Lightened(0.2f)));
		if (note.Revenge) row.AddChild(Mark(IconKind.Revenge, UiTokens.Warning));
		row.AddChild(TeamName(kill.Victim, kill.VictimTeam));

		// Tudo no meio da altura da linha: nome, arma e marcas na mesma reta.
		foreach (Node child in row.GetChildren())
			if (child is Control control) control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

		return line;
	}

	/// <summary>A chamada grande e a fala do seu abate: TEAM KILL quando
	/// o time inimigo inteiro caiu nesta sequência; senão DOUBLE, TRIPLE…;
	/// e VINGANÇA quando a vítima era quem tinha te matado.</summary>
	private void Celebrate(Kill kill, KillStory.Note note)
	{
		int enemies = EnemiesAlive(out int total);
		if (note.Streak >= 2 && total >= 2 && enemies == 0 && note.Streak >= total)
		{
			_streakCall?.Announce(KillStory.TeamKillName, note.Streak + 1);
			Say(KillStory.TeamKillVoice);
		}
		else if (note.Streak >= 2)
		{
			_streakCall?.Announce(KillStory.StreakName(note.Streak), note.Streak);
			Say(KillStory.StreakVoice(note.Streak));
		}
		else if (note.Revenge)
		{
			_streakCall?.Announce("VINGANÇA", 1, UiTokens.Warning);
			Say(KillStory.RevengeVoice);
		}
	}

	/// <summary>Toca a fala da sequência, na voz da Iris: cada uma tem o seu
	/// arquivo (voz_double_kill…; docs/SONS_IA.md). Sem o arquivo, cai na
	/// fala genérica (voz_multi_kill) se existir, senão fica em silêncio —
	/// melhor que outra voz.</summary>
	private void Say(string voice)
	{
		// A voz é só de quem fez (19/11): o HUD de quem se vê (a câmera de
		// abate, o espectador num aliado) mostra a chamada, mas não fala.
		if (string.IsNullOrEmpty(voice) || Subject != null) return;
		WorldAudio.Say(Sfx.Has(voice) ? voice : voice == KillStory.RevengeVoice ? "" : KillStory.FallbackVoice);
	}

	/// <summary>Quantos inimigos estão de pé, e quantos há no outro time.</summary>
	private int EnemiesAlive(out int total)
	{
		total = 0;
		int alive = 0;
		foreach (string group in Groups.Fighters)
			foreach (Node fighter in GetTree().GetNodesInGroup(group))
			{
				if (fighter.GetNodeOrNull<Health>("Health") is not Health health || health.Team == _health.Team) continue;
				total++;
				if (!health.IsDead) alive++;
			}
		return alive;
	}

	private Icon Mark(IconKind kind, Color color) => Icon.Make(kind, FeedGlyphHeight, color);

	private static Label TeamName(string name, int team)
	{
		Label label = UiKit.Text(name, null, Teams.ColorOf(team));
		label.AddThemeFontOverride("font", UiFonts.SemiBold);
		return label;
	}

	/// <summary>Ícone da arma no meio da linha: silhueta pequena para arma
	/// de fogo, garra para lobo, faca, granada, queda.</summary>
	private Control Glyph(Kill kill)
	{
		// Todo ícone do feed com a mesma altura (Jhon, 28/11: "verifique se todos
		// os ícones estão com a mesma altura").
		int side = FeedGlyphHeight;
		switch (kill.Cause)
		{
			// O lobo: garra, o especial (o salto) ou o bote, que vem de cima.
			case KillCause.Wolf:
				// O especial aparece para todo mundo como aparece para quem
				// o tem pronto: o disco laranja com raios e brilhos (o disco tem 24 px).
				if (kill.Wolf == WolfHit.Pounce) return new SpecialBadge();
				return Icon.Make(kill.Wolf switch
				{
					WolfHit.Pounce => IconKind.Pounce,
					WolfHit.Dive => IconKind.FromAbove,
					WolfHit.Fire => IconKind.Flame,
					_ => IconKind.Claw
				}, side, UiTokens.WolfOrange);
			case KillCause.Fall: return Icon.Make(IconKind.Fall, side, UiTokens.TextSecondary);
		}

		// A faca e a granada também de perfil, como as armas ("a faca também deve
		// ser exibida de perfil, igual às outras armas").
		string id = kill.Cause switch
		{
			KillCause.Knife => Arsenal.IsKnife(kill.Weapon) ? kill.Weapon : Arsenal.KnifeId,
			KillCause.Grenade => Arsenal.IsGrenade(kill.Weapon) ? kill.Weapon : Arsenal.GrenadeId,
			_ => kill.Weapon
		};
		CatalogItem item = Catalog.Get(id);
		var (_, profile, _, lowFront) = WeaponArt.ProfileOf(id);
		if (item == null || profile.Y <= 0) return Icon.Make(kill.Cause == KillCause.Knife ? IconKind.Knife : IconKind.Gun, side, UiTokens.TextPrimary);

		// O perfil da arma, chapado na cor do time de quem matou (Jhon, 28/11:
		// "sólido, com a mesma cor para todos, azul e vermelho"), na altura de
		// todos; a comprida (a SVD, a faca deitada) para no teto da largura.
		int team = kill.KillerTeam != 0 && kill.Killer != kill.Victim ? kill.KillerTeam : kill.VictimTeam;
		Color color = team != 0 ? Teams.ColorOf(team) : UiTokens.TextPrimary;
		float width = Mathf.Min(side * profile.X / profile.Y, kill.Cause == KillCause.Knife ? FeedKnifeWidth : FeedGlyphMaxWidth);
		var box = new Control { CustomMinimumSize = new Vector2(width, FeedArtHeight), MouseFilter = Control.MouseFilterEnum.Ignore };
		box.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		WeaponArt art = WeaponArt.Solid(id, Vector2.Zero, color);
		art.SizeFlagsHorizontal = art.SizeFlagsVertical = Control.SizeFlags.Fill;
		box.AddChild(art);

		// A arma especial (uma pintura: o AR-15 Ouro) diz o nome no canto de
		// baixo à direita ("Ex: ar15 gold").
		bool skin = Sfx.ModelOf(id) != id;
		bool knife = kill.Cause == KillCause.Knife;
		// A faca (e a SVD), mais curtas que a altura pede, ficam mais baixas: no meio igual.
		float tall = Mathf.Min(side, width * profile.Y / profile.X);
		// Todo perfil no meio da linha, a pintura também: o nome dela sobe por cima
		// da parte de baixo da arma ("um pouco mais à frente do carregador e um
		// pouco mais acima").
		float top = (FeedArtHeight - tall) / 2f;
		// A faca com nome sobe um pouco, para o nome não colar no pé da linha.
		if (knife && skin) top -= FeedKnifeSkinLift;
		float boxWidth = width;
		if (skin)
		{
			// Pequeno, em negrito, sem contorno, todo em maiúsculas e espaçado (Jhon,
			// 28/11: "quero o texto menor, sem borda preta, 100% caixa alta, e letter
			// spacing"; "pode diminuir mais um pouco, texto bold"): a fonte dos
			// rótulos, que já vem com o espaço entre as letras.
			Label name = UiKit.Text(SkinName(item, id), null, color);
			name.AddThemeFontOverride("font", UiFonts.LabelBold);
			name.AddThemeFontSizeOverride("font_size", FeedSkinText);
			name.AddThemeConstantOverride("outline_size", 0);
			name.VerticalAlignment = VerticalAlignment.Bottom;
			name.MouseFilter = Control.MouseFilterEnum.Ignore;
			// Começa à frente do carregador (na pistola, do punho), sem encostar nele,
			// e pode passar do fim da arma: a linha se alarga ("o texto não pode
			// encostar assim no carregador; se precisar, ele pode passar a área da
			// arma e aumentar o tamanho do kill total", Jhon, 28/11).
			// A largura pela própria fonte (fora da árvore, o Label media o texto
			// mais largo e a linha crescia sem precisar); a altura, a do Label.
			Font font = UiFonts.LabelBold;
			var text = new Vector2(Mathf.Ceil(font.GetStringSize(name.Text, HorizontalAlignment.Left, -1, FeedSkinText).X) + 1,
				name.GetMinimumSize().Y);
			// A faca é fina e não tem carregador: o nome vai logo embaixo da lâmina,
			// acabando com ela; o comprido começa antes, embaixo do cabo, em vez de
			// alargar a linha. (O Label é mais alto que a letra: o pé dele é que se
			// põe no lugar.)
			float left = knife ? Mathf.Clamp(width - text.X, 0f, width * FeedKnifeSkinAt) : lowFront * width + FeedSkinGap;
			float bottom = knife ? Mathf.Min(top + tall + font.GetHeight(FeedSkinText), FeedArtHeight) : FeedArtHeight - FeedSkinRaise;
			name.Position = new Vector2(left, bottom - text.Y);
			name.Size = text;
			box.AddChild(name);
			boxWidth = Mathf.Max(width, left + text.X);
		}
		box.CustomMinimumSize = new Vector2(boxWidth, FeedArtHeight);
		art.Position = new Vector2(0, top);
		art.Size = new Vector2(width, tall);
		return box;
	}

	/// <summary>Só o nome da pintura, em maiúsculas: "FÊNIX", não "Desert Eagle
	/// Fênix" (Jhon, 28/11). É o nome do item, no idioma do jogo, sem as palavras
	/// do começo que ele divide com o da arma de base ("SVD Tempestade" e "SVD
	/// Dragunov" dividem o "SVD").</summary>
	private static string SkinName(CatalogItem item, string id)
	{
		string[] full = Loc.T(item.Name).Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
		string[] weapon = Catalog.Get(Sfx.ModelOf(id)) is { } baseItem
			? Loc.T(baseItem.Name).Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
			: System.Array.Empty<string>();
		int shared = 0;
		while (shared < full.Length - 1 && shared < weapon.Length && full[shared] == weapon[shared]) shared++;
		return string.Join(" ", full[shared..]).ToUpperInvariant();
	}
}
