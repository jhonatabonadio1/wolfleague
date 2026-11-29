using Godot;
using System.Collections.Generic;

/// <summary>
/// Todas as bordas de nível, numa tela só (Jhon, 28/11: "em algum lugar no
/// menu deve ter a lista de bordas para ele acompanhar o que ele pode
/// conquistar"). Abre do perfil ("Todas as bordas").
///
/// À esquerda, uma borda grande com a sua foto dentro: a sua, ou a que você
/// clicou na lista, com o nível em que ela vem e quanto falta. À direita, a
/// lista por metal — as dez de cada um, na ordem em que se ganham, com o
/// nível de cada uma embaixo; as que ainda não são suas ficam apagadas e
/// paradas, a atual leva a etiqueta. No fim, a Coral, do nível 3000, sozinha
/// na seção dela: é a única borda que não se repete.
/// </summary>
public partial class FramesScreen : LobbyScreen
{
	public override IconKind NavIcon => IconKind.Profile;

	protected override bool FollowsAccount => true;

	private const int Cell = 112;

	/// <summary>A borda mostrada grande: a sua até clicar numa da lista.</summary>
	private int _preview = -1;
	private bool _shown;
	/// <summary>Onde a lista estava: o redesenho (clique, conta que chega) não a leva de volta ao topo.</summary>
	private int _scrolled;
	private ScrollContainer _scroll;
	private int _settle;

	public override void _Process(double delta)
	{
		if (_settle <= 0 || !IsInstanceValid(_scroll)) return;
		_scroll.ScrollVertical = _scrolled;
		_settle--;
	}

	public FramesScreen() { }

	/// <summary>Para fotografar sem clicar (<c>--tela=bordas --foco=coral</c> ou
	/// <c>--foco=1690</c>): abre já com essa borda grande.</summary>
	public FramesScreen(string focus)
	{
		if (focus == "coral") _preview = Ranks.Count - 1;
		else if (int.TryParse(focus, out int level)) _preview = Ranks.Clamp(level - 1);
	}

	protected override void Build()
	{
		VBoxContainer page = Page(UiTokens.S3);

		HBoxContainer head = UiKit.Row(UiTokens.S3);
		head.AddChild(Deco.Title("Bordas", "Perfil"));
		head.AddChild(UiKit.Spacer());
		CtaButton back = CtaButton.Make("Voltar ao perfil", CtaKind.Ghost, () => Shell.GoProfile(), 40, 17);
		back.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		head.AddChild(back);
		page.AddChild(head);

		HBoxContainer split = UiKit.Row(UiTokens.S4);
		split.SizeFlagsVertical = SizeFlags.ExpandFill;
		page.AddChild(split);

		Control preview = Preview(_preview < 0 ? Profile.Rank : _preview);
		split.AddChild(preview);

		PanelContainer panel = UiKit.Card(out VBoxContainer column, UiTokens.S4, UiTokens.S3);
		panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		split.AddChild(panel);

		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		VBoxContainer inside = UiKit.Column(UiTokens.S3);
		inside.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.AddChild(inside);
		column.AddChild(scroll);
		// A rolagem só assenta uns quadros depois do layout (a lista é
		// grande e o conteúdo cresce enquanto monta): segura onde estava (0
		// na primeira vez) por alguns quadros, e só depois passa a guardar o
		// que o jogador rolar.
		_scroll = scroll;
		_settle = 4;
		scroll.GetVScrollBar().ValueChanged += v => { if (_settle == 0) _scrolled = (int)v; };

		for (int metal = Ranks.FirstMetal; metal <= Ranks.LastMetal; metal++)
		{
			var ranks = new List<int>();
			for (int tier = 0; tier < Ranks.TiersPerFamily; tier++) ranks.Add(Ranks.FirstRankOf(metal, tier));
			int first = Ranks.LevelOf(ranks[0]), last = metal < Ranks.LastMetal ? Ranks.LevelOf(Ranks.FirstRankOf(metal + 1, 0)) - 1 : Ranks.Count - 1;
			inside.AddChild(Section(Ranks.MetalNames[metal - 1], Ranks.MetalColors[metal - 1], Loc.F("Níveis {0} a {1}", first, last), Owned(ranks), ranks.Count));
			inside.AddChild(Grid(ranks));
		}
		// A Coral: a única que não se repete.
		int coral = Ranks.Count - 1;
		inside.AddChild(Section(Ranks.CoralName, Ranks.CoralColor, Loc.F("Nível {0}", Ranks.Count), Owned(new[] { coral }), 1));
		HBoxContainer last_ = UiKit.Row(UiTokens.S4);
		last_.AddChild(Grid(new[] { coral }));
		Label about = UiKit.Paragraph("Uma só, para quem chega ao fim: a faixa coral da liga. Preta, de obsidiana e ouro, com as luzes em vermelho e um brilho que não para.", "Caption");
		about.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		last_.AddChild(about);
		inside.AddChild(last_);
		inside.AddChild(UiKit.Gap(UiTokens.S2));
		Label note = UiKit.Paragraph("As dez bordas de cada metal se repetem a cada 100 níveis; a estrela embaixo conta as centenas.", "Caption");
		inside.AddChild(note);

		if (_shown) return;
		_shown = true;
		Motion.Rise(preview, 0.04f, new Vector2(-28, 0));
		Motion.Rise(panel, 0.1f, new Vector2(0, 28));
	}

	private static int Owned(IEnumerable<int> ranks)
	{
		int n = 0;
		foreach (int rank in ranks) if (Profile.Rank >= rank) n++;
		return n;
	}

	private static Control Section(string name, Color color, string range, int owned, int total)
	{
		HBoxContainer row = UiKit.Row(UiTokens.S2);
		row.AddChild(Deco.Kicker(name, color));
		row.AddChild(UiKit.Text(range, "Caption", UiTokens.TextSecondary));
		Control line = Deco.Hairline();
		line.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		row.AddChild(line);
		row.AddChild(UiKit.Text($"{owned}/{total}", "Numeric", owned == total ? UiTokens.Success : UiTokens.TextDisabled));
		return row;
	}

	// ------------------------------------------------------------------ a borda grande

	private Control Preview(int rank)
	{
		PanelContainer panel = UiKit.Card(out VBoxContainer column, UiTokens.S5, UiTokens.S3);
		panel.CustomMinimumSize = new Vector2(420, 0);
		column.Alignment = BoxContainer.AlignmentMode.Center;

		bool mine = Profile.Rank >= rank;
		bool current = Ranks.FrameId(Profile.Rank) == Ranks.FrameId(rank);
		// A foto só entra na borda que já é sua: a que falta fica com o miolo escuro.
		RankBadge badge = RankBadge.Make(rank, 260, avatar: mine ? Avatars.Selected : null);
		badge.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		column.AddChild(badge);
		column.AddChild(UiKit.Gap(UiTokens.S3));

		Label name = Deco.Big(Ranks.FamilyName(rank), 34, Ranks.ColorOf(rank));
		name.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild(name);

		HBoxContainer level = UiKit.Row(UiTokens.S2);
		level.Alignment = BoxContainer.AlignmentMode.Center;
		level.AddChild(LevelChip.Make(rank, 22));
		level.AddChild(UiKit.Text(Loc.F("A partir do nível {0}", Ranks.LevelOf(rank)), "Subtitle", UiTokens.TextSecondary));
		column.AddChild(level);

		Control state;
		if (current) state = Deco.Tag("Sua borda", UiTokens.Accent, UiTokens.AccentText);
		else if (mine) state = Deco.Tag("Conquistada", UiTokens.Success, UiTokens.AccentText);
		else
		{
			long missing = Ranks.XpFor(rank) - Profile.RankXp;
			state = UiKit.Text(Loc.F("faltam {0} XP", UiTokens.Thousands(missing)), "Numeric", UiTokens.TextSecondary);
		}
		state.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		column.AddChild(state);

		column.AddChild(UiKit.Spacer());
		Label note = UiKit.Paragraph("Clique numa borda da lista para vê-la aqui, com a sua foto. É a borda que todos veem no seu retrato: na sala, no placar e no HUD.", "Caption");
		note.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild(note);
		return panel;
	}

	// ------------------------------------------------------------------ a lista

	private Control Grid(IEnumerable<int> ranks)
	{
		var flow = new HFlowContainer();
		flow.AddThemeConstantOverride("h_separation", UiTokens.S2);
		flow.AddThemeConstantOverride("v_separation", UiTokens.S2);
		foreach (int rank in ranks) flow.AddChild(CellOf(rank));
		return flow;
	}

	private Control CellOf(int rank)
	{
		bool mine = Profile.Rank >= rank;
		bool current = Ranks.FrameId(Profile.Rank) == Ranks.FrameId(rank);
		bool chosen = (_preview < 0 ? Profile.Rank : _preview) == rank;
		var cell = new Button
		{
			CustomMinimumSize = new Vector2(Cell, Cell + 26),
			FocusMode = FocusModeEnum.All,
			MouseDefaultCursorShape = CursorShape.PointingHand,
			TooltipText = $"{Ranks.FamilyName(rank)} · {Ranks.NameOf(rank)}"
		};
		Color edge = chosen ? UiTokens.Accent : current ? new Color(UiTokens.Accent, 0.6f) : UiTokens.Border;
		cell.AddThemeStyleboxOverride("normal", UiTheme.Box(new Color(0, 0, 0, 0.3f), edge, chosen ? 2 : 1, 0, 0, 0));
		cell.AddThemeStyleboxOverride("hover", UiTheme.Box(new Color(UiTokens.Paper, 0.08f), chosen ? UiTokens.Accent : new Color(UiTokens.Paper, 0.7f), chosen ? 2 : 1, 0, 0, 0));
		cell.AddThemeStyleboxOverride("pressed", UiTheme.Box(new Color(UiTokens.Paper, 0.12f), UiTokens.Accent, 2, 0, 0, 0));
		Sfx.Wire(cell);

		// A borda, sem a placa (o nível vai escrito embaixo): a que é sua com a
		// sua foto e o brilho; a que falta apagada, parada e com o miolo escuro.
		RankBadge badge = RankBadge.Make(rank, Cell - 20, bare: true, avatar: mine ? Avatars.Selected : null, still: !mine);
		badge.Position = new Vector2(10, 6);
		badge.Size = new Vector2(Cell - 20, Cell - 20);
		badge.MouseFilter = MouseFilterEnum.Ignore;
		// Apagada, mas não a ponto de o metal não se ler: é o que se quer conquistar.
		if (!mine) badge.Modulate = new Color(0.66f, 0.68f, 0.74f);
		cell.AddChild(badge);

		Label under = UiKit.Truncated(Loc.F("Nível {0}", Ranks.LevelOf(rank)), "Caption",
			current ? UiTokens.Accent : mine ? UiTokens.TextSecondary : UiTokens.TextDisabled);
		under.AddThemeFontSizeOverride("font_size", 12);
		under.HorizontalAlignment = HorizontalAlignment.Center;
		under.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
		under.OffsetTop = -24;
		under.OffsetBottom = -4;
		under.OffsetLeft = 4;
		under.OffsetRight = -4;
		cell.AddChild(under);

		if (!mine)
		{
			Icon lockIcon = Icon.Make(IconKind.Lock, 18, UiTokens.TextPrimary);
			lockIcon.SetAnchorsPreset(LayoutPreset.TopLeft);
			lockIcon.Position = new Vector2(Cell / 2f - 9, Cell / 2f - 4);
			lockIcon.Size = new Vector2(18, 18);
			cell.AddChild(lockIcon);
		}
		if (current)
		{
			PanelContainer tag = Deco.Tag("Atual", UiTokens.Accent, UiTokens.AccentText);
			tag.Position = new Vector2(4, 4);
			cell.AddChild(tag);
		}

		cell.Pressed += () =>
		{
			_preview = rank;
			Refresh();
		};
		return cell;
	}
}
