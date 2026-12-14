using Godot;
using System;

/// <summary>Os três níveis de botão do guia: um primário por tela, o
/// resto secundário ou terciário.</summary>
public enum ButtonKind
{
	Primary,
	Secondary,
	Tertiary,
	Danger,
	Tab,
	Icon
}

/// <summary>
/// Fábrica dos controles básicos, já com o tema certo. As telas montam
/// a interface por código, então em vez de cenas-componente o kit
/// oferece funções: <c>UiKit.Button("Entrar", ButtonKind.Primary, Entrar)</c>.
///
/// Toda tela nova usa isto. Controle criado "na mão" com tamanho e cor
/// próprios é o caminho mais curto para a interface perder a grade.
/// </summary>
public static class UiKit
{
	// ------------------------------------------------------------------ texto

	/// <summary>Rótulo numa das variações do tema (Display, Title,
	/// Subtitle, Caption, Muted, Numeric, NumericLarge) ou corpo, se
	/// <paramref name="variation"/> vier vazio.</summary>
	public static Label Text(string text, string variation = null, Color? color = null)
	{
		Label label = Dress(new Label(), text, variation, color);
		label.MouseFilter = Control.MouseFilterEnum.Ignore;
		return label;
	}

	private static T Dress<T>(T label, string text, string variation, Color? color) where T : Label
	{
		label.Text = text ?? "";
		label.ThemeTypeVariation = variation ?? "";
		if (color.HasValue) label.AddThemeColorOverride("font_color", color.Value);
		return label;
	}

	/// <summary>Rótulo pequeno em caixa alta, para cabeçalho de coluna e
	/// nome de campo. Com <paramref name="truncated"/>, corta com
	/// reticências na largura que tiver (<see cref="Truncated"/>).</summary>
	public static Label Caption(string text, Color? color = null, bool truncated = false)
	{
		Label label = truncated ? Truncated(Loc.Upper(text), "Caption", color) : Text(Loc.Upper(text), "Caption", color);
		// Nos menus, a letra de etiqueta (afastada): é rótulo, não frase.
		if (UiTokens.Menu) label.AddThemeFontOverride("font", UiFonts.Tag);
		return label;
	}

	/// <summary>Texto de uma linha que corta com reticências em vez de
	/// empurrar o resto; cortado, mostra o texto inteiro numa dica ao
	/// passar o mouse (<see cref="TrimLabel"/>). É o rótulo de todo texto
	/// que vem de fora da tela: nome de item, de conjunto, de jogador, de
	/// sala. Ocupa a largura que sobrar: num <c>HBox</c>, o que vem depois
	/// dele fica na ponta.</summary>
	public static Label Truncated(string text, string variation = null, Color? color = null) =>
		Dress(new TrimLabel(), text, variation, color);

	/// <summary>Parágrafo que quebra linha dentro da largura que tiver.</summary>
	public static Label Paragraph(string text, string variation = "Muted") => Wrapped(Text(text, variation));

	/// <summary>Faz o rótulo quebrar linha na largura que tiver, em vez de
	/// alargar a caixa em que está. Com <paramref name="maxLines"/>, não passa
	/// desse tanto de linhas (a última acaba em "…", e o texto inteiro vai
	/// para a dica): para aviso com nome dentro num painel de altura contada.</summary>
	public static Label Wrapped(Label label, int maxLines = 0)
	{
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		if (maxLines > 0)
		{
			label.MaxLinesVisible = maxLines;
			label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
			label.TooltipText = label.Text;
			label.MouseFilter = Control.MouseFilterEnum.Pass;
		}
		return label;
	}

	/// <summary>A largura do texto numa linha, na letra do controle.</summary>
	public static float TextWidth(Control control, string text, bool uppercase = false)
	{
		if (string.IsNullOrEmpty(text)) return 0f;
		// O Godot traduz o texto fixo ao desenhar: mede-se o que aparece.
		string shown = control.Tr(text);
		if (uppercase) shown = shown.ToUpperInvariant();
		return control.GetThemeFont("font").GetStringSize(shown, HorizontalAlignment.Left, -1, control.GetThemeFontSize("font_size")).X;
	}

	/// <summary>O texto, na letra do controle, é mais largo que o controle?</summary>
	public static bool Overflows(Control control, string text, bool uppercase = false) =>
		control.IsInsideTree() && TextWidth(control, text, uppercase) > control.Size.X + 0.5f;

	// ------------------------------------------------------------------ botões

	public static Button Button(string text, ButtonKind kind = ButtonKind.Secondary, Action pressed = null)
	{
		var button = new Button
		{
			Text = text,
			ThemeTypeVariation = kind switch
			{
				ButtonKind.Primary => "PrimaryButton",
				ButtonKind.Tertiary => "TertiaryButton",
				ButtonKind.Danger => "DangerButton",
				ButtonKind.Tab => "TabButton",
				ButtonKind.Icon => "IconButton",
				_ => ""
			},
			CustomMinimumSize = new Vector2(0, kind == ButtonKind.Tab ? 36 : UiTokens.ButtonHeight),
			FocusMode = Control.FocusModeEnum.All,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand
		};

		if (kind == ButtonKind.Tab) button.Text = Loc.Upper(text);
		if (pressed != null) button.Pressed += pressed;

		Sfx.Wire(button);
		return button;
	}

	/// <summary>Botão com texto que vem de fora (nome de conjunto, de item):
	/// corta com reticências na largura que tiver em vez de alargar a
	/// coluna, e cortado mostra o texto inteiro na dica. Só para botão que
	/// tem a largura dada por fora (<c>ExpandFill</c> ou tamanho mínimo):
	/// sem isso ele encolhe até sumir o texto.</summary>
	public static Button Fitted(Button button)
	{
		button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		button.ClipText = true;
		// A dica só aparece quando corta, e não passa por cima da que o botão já tiver.
		string ours = null;
		void Hint()
		{
			float room = button.Size.X - button.GetThemeStylebox("normal").GetMinimumSize().X;
			bool cut = TextWidth(button, button.Text) > room + 0.5f;
			if (cut && (button.TooltipText == "" || button.TooltipText == ours)) button.TooltipText = ours = button.Text;
			else if (!cut && ours != null && button.TooltipText == ours) { button.TooltipText = ""; ours = null; }
		}
		button.Resized += Hint;
		return button;
	}

	/// <summary>Um botão que se desenha sozinho (<c>_Draw</c>): o Godot não
	/// põe nem caixa nem letra. Continua botão — foco, teclado, sinal.</summary>
	public static void Undrawn(Button button)
	{
		var empty = new StyleBoxEmpty();
		foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
			button.AddThemeStyleboxOverride(state, empty);
		foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color", "font_disabled_color" })
			button.AddThemeColorOverride(color, Colors.Transparent);
	}

	/// <summary>Botão só com ícone, com dica ao passar o mouse.</summary>
	public static Button IconButton(IconKind icon, string tooltip, Action pressed = null, int size = 20)
	{
		Button button = Button("", ButtonKind.Icon, pressed);
		button.TooltipText = tooltip;
		button.CustomMinimumSize = new Vector2(size + UiTokens.S3, size + UiTokens.S3);

		var glyph = new Icon { Kind = icon, CustomMinimumSize = new Vector2(size, size) };
		glyph.SetAnchorsPreset(Control.LayoutPreset.Center);
		glyph.Position = -glyph.CustomMinimumSize / 2;
		glyph.MouseFilter = Control.MouseFilterEnum.Ignore;
		button.AddChild(glyph);

		// A cor do ícone acompanha o estado do botão.
		button.MouseEntered += () => glyph.Tint = UiTokens.TextPrimary;
		button.MouseExited += () => glyph.Tint = UiTokens.TextSecondary;
		glyph.Tint = UiTokens.TextSecondary;
		return button;
	}

	// ------------------------------------------------------------------ campos

	public static LineEdit Field(string text, string placeholder = "", int maxLength = 0)
	{
		var field = new LineEdit
		{
			Text = text ?? "",
			PlaceholderText = placeholder,
			MaxLength = maxLength,
			CustomMinimumSize = new Vector2(0, UiTokens.FieldHeight),
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			CaretBlink = true
		};
		return field;
	}

	public static OptionButton Picker(string[] labels, int selected, Action<int> chosen, bool[] disabled = null)
	{
		var picker = new OptionButton
		{
			CustomMinimumSize = new Vector2(0, UiTokens.FieldHeight),
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			FocusMode = Control.FocusModeEnum.All,
			FitToLongestItem = false
		};

		for (int i = 0; i < labels.Length; i++)
		{
			picker.AddItem(labels[i], i);
			if (disabled != null && i < disabled.Length && disabled[i])
				picker.SetItemDisabled(i, true);
		}

		if (labels.Length > 0)
			picker.Select(Mathf.Clamp(selected, 0, labels.Length - 1));

		if (chosen != null)
			picker.ItemSelected += index => chosen((int)index);

		Sfx.Wire(picker);
		return picker;
	}

	public static CheckBox Check(string text, bool on, Action<bool> toggled)
	{
		var check = new CheckBox
		{
			Text = text,
			ButtonPressed = on,
			FocusMode = Control.FocusModeEnum.All,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand
		};
		if (toggled != null) check.Toggled += value => toggled(value);
		Sfx.Wire(check);
		return check;
	}

	// ------------------------------------------------------------------ caixas

	public static PanelContainer Panel(string variation = "Surface1")
	{
		return new PanelContainer { ThemeTypeVariation = variation };
	}

	public static VBoxContainer Column(int separation = UiTokens.S2)
	{
		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", separation);
		return box;
	}

	public static HBoxContainer Row(int separation = UiTokens.S2)
	{
		var box = new HBoxContainer();
		box.AddThemeConstantOverride("separation", separation);
		return box;
	}

	public static MarginContainer Margin(int all) => Margin(all, all, all, all);

	public static MarginContainer Margin(int left, int top, int right, int bottom)
	{
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", left);
		margin.AddThemeConstantOverride("margin_top", top);
		margin.AddThemeConstantOverride("margin_right", right);
		margin.AddThemeConstantOverride("margin_bottom", bottom);
		return margin;
	}

	/// <summary>Espaço elástico: empurra o que vem depois para a ponta.</summary>
	public static Control Spacer() => new Control
	{
		SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		SizeFlagsVertical = Control.SizeFlags.ExpandFill,
		MouseFilter = Control.MouseFilterEnum.Ignore
	};

	/// <summary>Espaço fixo, em unidades da grade.</summary>
	public static Control Gap(int pixels) => new Control
	{
		CustomMinimumSize = new Vector2(pixels, pixels),
		MouseFilter = Control.MouseFilterEnum.Ignore
	};

	public static HSeparator Divider() => new HSeparator();

	/// <summary>Etiqueta pequena com fundo colorido: modo de jogo,
	/// estado, raridade.</summary>
	public static PanelContainer Chip(string text, Color color, bool solid = false)
	{
		var chip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		chip.AddThemeStyleboxOverride("panel", UiTheme.Box(
			solid ? color : new Color(color, 0.14f),
			new Color(color, solid ? 1f : 0.45f), 1, UiTokens.RadiusSmall, UiTokens.S2, 2));
		chip.AddChild(Text(Loc.Upper(text), "Caption", solid ? UiTokens.AccentText : color));
		chip.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		return chip;
	}

	/// <summary>Cartão: painel com margem e uma coluna dentro. Devolve o
	/// painel (para dimensionar) e a coluna (para encher).</summary>
	public static PanelContainer Card(out VBoxContainer column, int padding = UiTokens.S4,
		int separation = UiTokens.S3, string variation = "Surface1")
	{
		PanelContainer panel = Panel(variation);
		MarginContainer margin = Margin(padding);
		panel.AddChild(margin);
		column = Column(separation);
		margin.AddChild(column);
		return panel;
	}

	/// <summary>Grade que rola na vertical, dentro de <paramref name="parent"/>,
	/// ocupando o resto da altura — a vitrine da loja e do inventário.
	///
	/// Com <paramref name="minCell"/> (a largura mínima de um cartão), a grade
	/// **cabe na largura que tiver**: põe até <paramref name="columns"/>
	/// colunas, e menos quando não cabem. Sem isso a largura mínima dos
	/// cartões somada era maior que o espaço (com o painel social aberto) e
	/// empurrava a coluna do lado para fora da tela (Jhon, 11/12: "a loja
	/// também tem esse negócio de mover as colunas para o lado"). Os cartões
	/// devem esticar (<c>ExpandFill</c>) para encher a largura da coluna.</summary>
	public static GridContainer ScrollGrid(Control parent, int columns, float minCell = 0f)
	{
		var scroll = new ScrollContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			// Com largura mínima de cartão a rolagem deitada existe, escondida: é o
			// que solta a largura da grade da largura mínima do conteúdo dela.
			HorizontalScrollMode = minCell > 0f ? ScrollContainer.ScrollMode.ShowNever : ScrollContainer.ScrollMode.Disabled
		};
		parent.AddChild(scroll);

		var grid = new GridContainer { Columns = columns };
		grid.AddThemeConstantOverride("h_separation", UiTokens.S3);
		grid.AddThemeConstantOverride("v_separation", UiTokens.S3);
		MarginContainer pad = Margin(UiTokens.S2);
		pad.AddChild(grid);
		scroll.AddChild(pad);

		if (minCell > 0f)
		{
			void Fit()
			{
				// A largura útil: sem as margens e sem a barra de rolagem em pé.
				float room = scroll.Size.X - 2 * UiTokens.S2 - scroll.GetVScrollBar().GetCombinedMinimumSize().X;
				int fit = Mathf.Clamp(Mathf.FloorToInt((room + UiTokens.S3) / (minCell + UiTokens.S3)), 1, columns);
				if (grid.Columns != fit) grid.Columns = fit;
				// A grade tem a largura do espaço, nem mais (rolaria de lado) nem menos (sobraria um vão).
				pad.CustomMinimumSize = new Vector2(Mathf.Max(scroll.Size.X - scroll.GetVScrollBar().GetCombinedMinimumSize().X, 0f), 0f);
			}
			scroll.Resized += Fit;
			scroll.Ready += Fit;
		}
		return grid;
	}

	/// <summary>Linha "rótulo apagado à esquerda, número à direita" —
	/// estatística, preço, detalhe da sala.</summary>
	public static HBoxContainer Stat(string label, string value, Color? color = null)
	{
		HBoxContainer row = Row(UiTokens.S2);
		row.AddChild(Text(label, "Muted"));
		row.AddChild(Spacer());
		row.AddChild(Text(value, "Numeric", color));
		return row;
	}

	/// <summary>Imagem que cobre o espaço sem distorcer (miniatura de
	/// mapa). Arquivo que não existe deixa o espaço vazio.</summary>
	public static TextureRect Thumbnail(string path, Vector2 size) => new()
	{
		Texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null,
		ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
		StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
		CustomMinimumSize = size
	};

	/// <summary>Linha "rótulo à esquerda, valor à direita" — o formato
	/// de formulário do painel de regras da sala.</summary>
	public static HBoxContainer FormRow(string label, Control value, int labelWidth = 150)
	{
		HBoxContainer row = Row(UiTokens.S3);
		Label name = Caption(label);
		name.CustomMinimumSize = new Vector2(labelWidth, 0);
		name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		row.AddChild(name);
		value.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		row.AddChild(value);
		return row;
	}

	/// <summary>Remove e libera todos os filhos.</summary>
	public static void Clear(Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	/// <summary>Preenche o pai inteiro.</summary>
	public static T Fill<T>(T control) where T : Control
	{
		control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		return control;
	}
}
