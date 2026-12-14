using Godot;
using System;

public enum CardMode { Inventory, Shop }

/// <summary>
/// O cartão de item, o mesmo na loja e no inventário — se os dois
/// parecem telas de jogos diferentes, o jogador sente.
///
/// Horizontal e grande: a arte ocupa a metade de cima, e o texto fica
/// pequeno embaixo (nome à esquerda; tipo, custo em WP e duração à
/// direita). O estado vem por rótulo e por moldura, em camadas que
/// convivem no mesmo cartão:
///
/// equipado ("EQUIPADO" sobre a arte), especial (moldura na cor da
/// raridade, com brilho), expirando (âmbar), expirado (vermelho, arte
/// apagada), bloqueado por patente (cadeado sobre fundo listrado), e na
/// loja o selo da moeda no canto — o jogador filtra pelo que pode pagar
/// antes de ler qualquer preço.
/// </summary>
public partial class ItemCard : PanelContainer
{
	public CatalogItem Item { get; private set; }

	/// <summary>O menor cartão: a grade (<see cref="UiKit.ScrollGrid"/>) põe
	/// quantas colunas couberem com esta largura, e os cartões esticam para
	/// encher a linha.</summary>
	public const float MinWidth = 248f;
	private const float Height = 196f;

	private Action<CatalogItem> _clicked;
	private bool _selected, _fresh;

	/// <param name="fresh">Chegou desde a última vez que o inventário foi aberto: leva a etiqueta "Novo".</param>
	public static ItemCard Make(CatalogItem item, CardMode mode, bool selected, Action<CatalogItem> clicked, bool fresh = false)
	{
		var card = new ItemCard { Item = item, _clicked = clicked, _selected = selected, _fresh = fresh };
		card.Build(mode);
		return card;
	}

	private void Build(CardMode mode)
	{
		CustomMinimumSize = new Vector2(MinWidth, Height);
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		MouseFilter = MouseFilterEnum.Stop;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		FocusMode = FocusModeEnum.All;

		bool locked = ItemInfo.Locked(Item) && !(mode == CardMode.Inventory && Profile.Owns(Item.Id));
		bool expired = Profile.IsExpired(Item.Id);
		Color rarity = ItemInfo.RarityColor(Item);

		Style(rarity);

		VBoxContainer column = UiKit.Column(0);
		column.MouseFilter = MouseFilterEnum.Ignore;
		AddChild(column);

		// ------------------------------------------------ arte
		var art = new Control { CustomMinimumSize = new Vector2(0, 116), MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
		column.AddChild(art);

		// A vitrine: fundo escuro com o clarão da raridade (ItemBackdrop).
		// Dois pixels para dentro, para não cobrir a moldura do cartão.
		ItemBackdrop backdrop = UiKit.Fill(ItemBackdrop.Make(rarity, Item.Rarity, expired, Item.Id));
		backdrop.OffsetLeft = 2;
		backdrop.OffsetTop = 2;
		backdrop.OffsetRight = -2;
		art.AddChild(backdrop);

		// Bloqueado por patente: a arma continua acesa na vitrine (é o que
		// faz querer chegar lá); quem diz que falta patente é o cadeado.

		if (Item.Character?.Thumbnail is Texture2D thumbnail)
		{
			// Personagem com imagem própria: ela enche a vitrine do cartão.
			// O corte parte do alto: num cartão largo, cortar pelo meio tirava a cabeça.
			CoverImage portrait = UiKit.Fill(new CoverImage
			{
				Texture = thumbnail,
				FocusY = 0f,
				Modulate = expired ? new Color(1, 1, 1, 0.35f) : Colors.White
			});
			portrait.OffsetLeft = 2;
			portrait.OffsetTop = 2;
			portrait.OffsetRight = -2;
			art.AddChild(portrait);
		}
		else
		{
			WeaponArt picture = UiKit.Fill(WeaponArt.Make(Item.Id, Vector2.Zero, dim: expired, showcase: true));
			picture.OffsetLeft = UiTokens.S2;
			picture.OffsetRight = -UiTokens.S2;
			// A arma deitada fica abaixo das etiquetas dos cantos. O que não é
			// arma (a caixa de recompensa, a chave de conjunto, a foto de perfil)
			// é alto para a largura que tem e usa a altura toda: fica no meio,
			// longe dos cantos, e sem isso aparecia miúdo (Jhon, 11/12: "sem impacto").
			bool tall = Item.Kind is ItemKind.Service or ItemKind.SetSlot or ItemKind.Photo;
			picture.OffsetTop = tall ? 5 : UiTokens.S3 + 6;
			picture.OffsetBottom = tall ? -5 : -UiTokens.S2;
			art.AddChild(picture);
		}

		// Cantos da arte numa camada própria: estado à esquerda, selo à
		// direita, e, embaixo, o cadeado com a patente quando bloqueado.
		MarginContainer corners = UiKit.Fill(UiKit.Margin(UiTokens.S2));
		corners.MouseFilter = MouseFilterEnum.Ignore;
		art.AddChild(corners);
		VBoxContainer layers = UiKit.Column(0);
		layers.MouseFilter = MouseFilterEnum.Ignore;
		corners.AddChild(layers);

		HBoxContainer top = UiKit.Row(UiTokens.S1);
		top.MouseFilter = MouseFilterEnum.Ignore;
		layers.AddChild(top);

		// O que chegou de novo (Jhon, 28/11): a etiqueta acesa, que pulsa de leve, antes da do estado.
		if (_fresh)
		{
			PanelContainer fresh = UiKit.Chip("Novo", UiTokens.Accent, solid: true);
			top.AddChild(fresh);
			Motion.Pulse(fresh, 0.55f, 1.4f);
		}
		Control topLeft = TopLeftTag(mode, expired);
		if (topLeft != null) top.AddChild(topLeft);
		top.AddChild(UiKit.Spacer());

		// Na loja, o selo da moeda; no inventário, a raridade.
		top.AddChild(mode == CardMode.Shop && Item.ForSale
			? UiKit.Chip("Cash", CurrencyLabel.ColorOf(Currency.Presas), solid: true)
			: UiKit.Chip(ItemInfo.RarityName(Item), rarity));

		layers.AddChild(UiKit.Spacer());

		if (locked)
		{
			var lockChip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
			lockChip.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(UiTokens.Bg, 0.92f), UiTokens.BorderStrong, 1, UiTokens.RadiusSmall, UiTokens.S2, 2));
			HBoxContainer lockRow = UiKit.Row(UiTokens.S1);
			lockRow.AddChild(Icon.Make(IconKind.Lock, 14, UiTokens.Warning));
			lockRow.AddChild(UiKit.Caption(Ranks.NameOf(Item.MinRank), UiTokens.TextPrimary));
			lockChip.AddChild(lockRow);
			layers.AddChild(lockChip);
		}

		// ------------------------------------------------ texto
		MarginContainer textMargin = UiKit.Margin(UiTokens.S3, UiTokens.S2, UiTokens.S3, UiTokens.S2);
		textMargin.MouseFilter = MouseFilterEnum.Ignore;
		textMargin.SizeFlagsVertical = SizeFlags.ExpandFill;
		column.AddChild(textMargin);

		HBoxContainer info = UiKit.Row(UiTokens.S2);
		info.MouseFilter = MouseFilterEnum.Ignore;
		textMargin.AddChild(info);

		VBoxContainer left = UiKit.Column(0);
		left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		left.MouseFilter = MouseFilterEnum.Ignore;
		Label name = UiKit.Truncated(Item.Name, null);
		name.AddThemeFontOverride("font", UiFonts.SemiBold);
		name.AddThemeFontSizeOverride("font_size", 17);
		left.AddChild(name);
		// O tipo corta como o nome: "Fuzil de precisão" numa língua mais
		// comprida alargava o cartão, e com ele a grade inteira.
		left.AddChild(UiKit.Truncated(Item.Type, "Caption"));
		info.AddChild(left);

		VBoxContainer right = UiKit.Column(0);
		right.MouseFilter = MouseFilterEnum.Ignore;
		right.SizeFlagsVertical = SizeFlags.ShrinkEnd;

		string wp = ItemInfo.WpCost(Item);
		if (wp != "")
		{
			Label wpLabel = UiKit.Text(wp, "Numeric", UiTokens.Accent);
			wpLabel.HorizontalAlignment = HorizontalAlignment.Right;
			right.AddChild(wpLabel);
		}

		if (mode == CardMode.Shop)
			right.AddChild(PriceLine());
		else
		{
			Label duration = UiKit.Text(ItemInfo.Duration(Item, out Color color), "Caption", color);
			duration.HorizontalAlignment = HorizontalAlignment.Right;
			right.AddChild(duration);
		}

		info.AddChild(right);
	}

	private void Style(Color rarity)
	{
		bool special = ItemInfo.IsSpecial(Item);
		StyleBoxFlat box = UiTheme.Box(UiTokens.Surface2,
			_selected ? UiTokens.Accent : special ? new Color(rarity, 0.8f) : UiTokens.Border,
			_selected || special ? 2 : 1, UiTokens.RadiusPanel, 0, 0);

		if (special)
		{
			// Brilho da moldura especial.
			box.ShadowColor = new Color(rarity, 0.28f);
			box.ShadowSize = 10;
		}

		AddThemeStyleboxOverride("panel", box);
	}

	private Control TopLeftTag(CardMode mode, bool expired)
	{
		if (mode == CardMode.Inventory)
		{
			if (expired) return UiKit.Chip("Expirado", UiTokens.Danger, solid: true);
			if (Profile.IsEquipped(Item.Id)) return UiKit.Chip("Equipado", UiTokens.TextPrimary, solid: false);
			return null;
		}

		if (Profile.Owns(Item.Id) && !Item.Consumable)
		{
			ItemInfo.Duration(Item, out _);
			return UiKit.Chip(Profile.Find(Item.Id)?.IsPermanent == true || Item.Starter ? "Possui" : "Possui · renovar",
				UiTokens.Success);
		}

		int discount = ServerData.Discount(Item.Id);
		if (Catalog.IsDaily(Item)) return UiKit.Chip(Loc.F("−{0}% hoje", discount), UiTokens.Warning, solid: true);
		if (discount > 0) return UiKit.Chip(Loc.F("−{0}%", discount), UiTokens.Warning, solid: true);
		if (Item.Hot) return UiKit.Chip("Destaque", UiTokens.Accent);
		return null;
	}

	/// <summary>Preço no formato "duração : valor moeda".</summary>
	private Control PriceLine()
	{
		HBoxContainer row = UiKit.Row(UiTokens.S1);
		row.MouseFilter = MouseFilterEnum.Ignore;
		row.Alignment = BoxContainer.AlignmentMode.End;

		if (!Item.ForSale)
		{
			row.AddChild(UiKit.Text(Item.Starter ? "Incluído" : "—", "Caption"));
			return row;
		}

		Duration first = Duration.Day1;
		foreach (Duration d in Enum.GetValues<Duration>())
			if (Catalog.Price(Item, d) >= 0) { first = d; break; }

		row.AddChild(UiKit.Text($"{Catalog.DurationShort[(int)first]} :", "Caption"));
		Label price = UiKit.Text(UiTokens.Thousands(Catalog.Price(Item, first)), "Numeric");
		row.AddChild(price);
		row.AddChild(Icon.Make(IconKind.Presa, 12, CurrencyLabel.ColorOf(Currency.Presas)));
		return row;
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
			|| @event.IsActionPressed("ui_accept"))
		{
			AcceptEvent();
			Sfx.Ui("ui_clique");
			_clicked?.Invoke(Item);
		}
	}

	public override void _Notification(int what)
	{
		if (what == NotificationMouseEnter && !_selected) Modulate = new Color(1.08f, 1.08f, 1.08f);
		if (what == NotificationMouseExit) Modulate = Colors.White;
	}
}
