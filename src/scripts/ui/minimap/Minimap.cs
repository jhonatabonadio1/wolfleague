using Godot;
using System.Collections.Generic;

/// <summary>
/// Minimapa no canto superior esquerdo: a planta tática da Alcateia.
///
/// Desenhado em 2D a partir das posições do mundo, não por câmera
/// ortogonal numa viewport. A diferença não é só custo: uma câmera de
/// cima desenharia o chão, as sombras e a iluminação, e nada disso
/// ajuda a ler posição. Um minimapa é um diagrama, não uma foto.
///
/// **A cara dele (11/12; pedido do Jhon: "profissional e com
/// características únicas, um mapa que todo mundo sabe de qual jogo é",
/// com Valorant e League of Legends de referência).** Uma planta, não uma
/// foto: o mapa em tons neutros de ardósia sobre azul-noite com uma grade
/// fraca de 5 m; o que está bem acima de você mais claro e o que está
/// abaixo mais escuro (o sombreamento de altura que o Valorant adotou em
/// 2025); as duas áreas de nascimento tingidas na cor do time, com o nome
/// dele; a moldura facetada do HUD com os cantos de ouro da marca, que
/// fica laranja enquanto você é lobo. Os corpos seguem a gramática do
/// resto do jogo: aliado é um disco azul, inimigo é um losango vermelho
/// (forma diferente, não só cor: daltônico distingue), lobo leva o aro
/// laranja do lobo, e cada um tem um cone de visão — é como se vê quem
/// cobre o quê. O que só este jogo tem: o uivo aparece como onda laranja
/// no mapa de todo mundo que o ouviria (ele chega a 45 m, e entregar a
/// posição é o preço dele), e o anel pontilhado em volta de você é até onde
/// os seus passos são ouvidos — cresce correndo, cresce de lobo e some
/// agachado. Aliado morto deixa um X onde caiu por alguns segundos.
///
/// **Fixo e cheio (decisão do Jhon, 17/11):** o norte do mapa fica para
/// cima, quem gira é a seta do jogador, e o mapa ocupa o quadrado
/// inteiro. A janela tem o lado menor do mapa (32 m no Armazém), segue o
/// jogador e para na borda do mapa — perto de um canto a seta sai do
/// centro, mas o quadrado nunca fica vazio. Antes ele girava com o
/// jogador centrado, e no canto de nascer três quartos do quadrado eram
/// fundo. <see cref="Rotate"/> volta ao jeito antigo.
///
/// **Inimigo só aparece se um aliado o enxerga** (Jhon, 25/11): linha de
/// visão livre e dentro do campo de visão de quem olha, você inclusive.
/// Quando ninguém do time o vê mais, fica um losango vazio com "?" **no
/// último lugar em que foi visto** (não o segue: isso seria enxergar
/// através da parede) por <see cref="SpotLinger"/> segundos, esmaece e
/// some. Saber onde está todo mundo o tempo todo destruiria a razão de
/// existir do agachar, do andar devagar e da audição dos bots. Aliado
/// aparece sempre, dentro do alcance.
///
/// Partes: <c>Minimap.Scan</c> (a geometria do mapa), <c>Minimap.Spotting</c>
/// (quem vê quem, as mortes), <c>Minimap.Team</c> (o giro e as áreas dos
/// times), <c>Minimap.Frame</c> (fundo, grade, moldura, escala) e
/// <c>Minimap.Actors</c> (os corpos, os cones, as ondas).
/// </summary>
public partial class Minimap : Control
{
	/// <summary>Até onde se vê os outros, em metros a partir do
	/// jogador. No modo girando, também é meio lado do quadrado.</summary>
	[Export] public float Range = 30f;

	/// <summary>O jeito antigo: o mundo gira em volta do jogador, que fica
	/// no centro apontando para cima.</summary>
	[Export] public bool Rotate = false;

	/// <summary>Lado do quadrado, em pixels.</summary>
	[Export] public float Side = 168f;

	private Node3D _player;
	private Health _playerHealth;
	private FormController _playerForm;

	// A janela deste quadro: o ponto do mundo no centro do quadrado, meio
	// lado em metros e o giro.
	private Vector2 _viewCenter;
	private float _viewHalf = 30f;
	private float _viewYaw;
	private bool _scanned;

	/// <summary>Pixels por metro na janela de agora.</summary>
	private float Ppm => Side * 0.5f / _viewHalf;

	/// <summary>O minimapa de outro corpo (o HUD da câmera de abate e do
	/// espectador). Null: o de quem joga.</summary>
	public Node3D Subject { get; set; }

	/// <summary>
	/// Uma camada do desenho. São três, de baixo para cima: o fundo
	/// facetado, que recorta o que está dentro dele (<c>ClipChildren</c>:
	/// é o que deixa os cantos cortados de verdade, sem o mapa vazando por
	/// eles), a planta com os corpos, e a moldura por cima de tudo.
	/// </summary>
	private sealed partial class Layer : Control
	{
		public System.Action<Layer> Paint;
		public override void _Draw() => Paint?.Invoke(this);
	}

	private Layer _mask, _canvas, _frame;

	public override void _Ready()
	{
		_player = Subject ?? Groups.LocalPlayer(GetTree()) as Node3D;
		_playerHealth = _player?.GetNodeOrNull<Health>("Health");
		_playerForm = _player?.GetNodeOrNull<FormController>("FormController");

		CustomMinimumSize = new Vector2(Side, Side);
		Size = CustomMinimumSize;
		ClipContents = true;
		MouseFilter = MouseFilterEnum.Ignore;

		_mask = AddLayer(this, PaintBackground);
		_mask.ClipChildren = ClipChildrenMode.AndDraw;
		_canvas = AddLayer(_mask, PaintMap);
		_frame = AddLayer(this, PaintFrame);

		NoiseBus.Subscribe(OnNoise);
	}

	public override void _ExitTree() => NoiseBus.Unsubscribe(OnNoise);

	private static Layer AddLayer(Control parent, System.Action<Layer> paint)
	{
		var layer = new Layer { Paint = paint, MouseFilter = MouseFilterEnum.Ignore };
		layer.SetAnchorsPreset(LayoutPreset.FullRect);
		parent.AddChild(layer);
		return layer;
	}

	public override void _Process(double delta)
	{
		// A varredura sai no primeiro quadro e não no _Ready: o mapa é
		// uma cena irmã, e não vale apostar na ordem em que as duas
		// ficam prontas.
		if (!_scanned)
		{
			Scan();
			_scanned = true;
		}

		_spotClock += delta;
		_spotTimer -= delta;
		if (_spotTimer <= 0 && _player != null)
		{
			_spotTimer = SpotEvery;
			UpdateSpotted();
		}

		if (_player == null) return;
		UpdateView();
		_canvas.QueueRedraw();
		_frame.QueueRedraw();
	}

	/// <summary>A janela deste quadro: onde o mapa está centrado, quanto
	/// ele mostra e para onde está virado.</summary>
	private void UpdateView()
	{
		var me = new Vector2(_player.GlobalPosition.X, _player.GlobalPosition.Z);
		if (Rotate || _bounds.Size.X < 1f || _bounds.Size.Y < 1f)
		{
			// O mundo é girado pelo inverso do olhar: o que está à frente
			// sobe na tela.
			_viewCenter = me;
			_viewHalf = Range;
			_viewYaw = _player.Rotation.Y;
			return;
		}

		// O lado menor do mapa enche o quadrado; a janela segue o
		// jogador e para na borda.
		_viewHalf = Mathf.Min(Mathf.Min(_bounds.Size.X, _bounds.Size.Y) * 0.5f, Range);
		_viewCenter = new Vector2(Follow(me.X, _bounds.Position.X, _bounds.End.X),
			Follow(me.Y, _bounds.Position.Y, _bounds.End.Y));
		_viewYaw = TeamYaw();
	}

	/// <summary>O centro da janela num eixo: o jogador, sem deixar a
	/// janela passar da borda do mapa.</summary>
	private float Follow(float at, float min, float max)
	{
		if (max - min <= _viewHalf * 2f) return (min + max) * 0.5f;
		return Mathf.Clamp(at, min + _viewHalf, max - _viewHalf);
	}

	/// <summary>A planta com tudo o que anda nela, de baixo para cima.</summary>
	private void PaintMap(Layer c)
	{
		if (_player == null) return;
		DrawGrid(c);
		DrawZones(c);
		DrawWalls(c);
		DrawWaves(c);
		DrawDeaths(c);
		DrawActors(c);
		DrawSelf(c);
	}

	// ------------------------------------------------------------------

	/// <summary>Converte uma posição do mundo em ponto do minimapa, ou
	/// devolve falso se estiver longe demais do jogador para ser visto.</summary>
	private bool ToMap(Vector3 world, out Vector2 point)
	{
		point = Vector2.Zero;

		Vector3 delta = world - _player.GlobalPosition;
		if (new Vector2(delta.X, delta.Z).Length() > Range) return false;

		point = ToMapUnclamped(world);
		return true;
	}

	/// <summary>Ponto do minimapa de uma posição do mundo, dentro ou fora
	/// do quadrado. Girar o mundo é o oposto de girar a câmera.</summary>
	private Vector2 ToMapUnclamped(Vector3 world)
	{
		var flat = new Vector2(world.X - _viewCenter.X, world.Z - _viewCenter.Y);
		if (_viewYaw != 0f) flat = flat.Rotated(_viewYaw);
		return new Vector2(Side * 0.5f, Side * 0.5f) + flat / _viewHalf * (Side * 0.5f);
	}

	/// <summary>Para onde um corpo olha, no quadrado: o -Z dele, achatado
	/// e girado como o resto do mapa. Zero se ele não aponta para lado
	/// nenhum (deitado).</summary>
	private Vector2 LookOnMap(Node3D body)
	{
		Vector3 look = -body.GlobalBasis.Z;
		var flat = new Vector2(look.X, look.Z);
		if (flat.LengthSquared() < 0.0001f) return Vector2.Zero;
		return flat.Normalized().Rotated(_viewYaw);
	}
}
