using Godot;

/// <summary>
/// O veredito do fim da partida — VITÓRIA, DERROTA ou EMPATE — como uma
/// vinheta (Jhon, 11/12, com um gif de abertura de desenho como modelo: "os
/// textos de vitória, derrota e empate devem ser mais bem polidos, iguais a
/// este gif"): um clarão no centro, um **feixe de luz horizontal** que rasga a
/// tela, um **anel** que abre em volta com **raios** estalando dentro e
/// faíscas, e o texto que acende do meio para as pontas, em brasa, e assenta
/// na cor do veredito com um brilho em volta e um reflexo passando.
///
/// São duas peças desenhadas por shader:
///
/// - o **efeito** (feixe, anel, raios, faíscas), somado à tela inteira, atrás
///   do texto;
/// - o **texto**, desenhado em branco numa tela à parte (<see cref="SubViewport"/>)
///   e mostrado por um shader que faz o degradê, o relevo, o brilho em volta
///   (borrão de verdade, tirado de uma cópia pequena do texto, não contorno), a
///   abertura do meio para as pontas, a franja de cor do impacto e o reflexo.
///
/// O relógio é o de verdade: a partida atrás está em câmera lenta
/// (<see cref="ResultScreen.VerdictTimeScale"/>) e a vinheta não.
///
/// **Serve a outros textos grandes** (a raridade na abertura da caixa): o
/// texto e as cores são de quem chama (<see cref="Look"/>), e a peça não sabe
/// de partida. Tudo se mede pela altura do próprio retângulo, então cabe numa
/// tela inteira ou num pedaço dela. Para apagar ou acender, use
/// <see cref="Fade"/> (o shader não segue o <c>Modulate</c>); para tocar de
/// novo, <see cref="Play"/>.
/// Os tempos e os tamanhos estão em <c>docs/AJUSTES.md</c>, "Menus e HUD".
/// </summary>
public partial class VerdictBanner : Control
{
	public enum Kind { Victory, Defeat, Draw }

	/// <summary>A cara de uma vinheta: as cores, o tamanho da letra e o que
	/// aparece em volta do texto.</summary>
	public sealed class Look
	{
		/// <summary>A tinta do texto (o degradê clareia em cima).</summary>
		public Color Fill = Colors.White;
		/// <summary>A luz: o feixe, o anel e o brilho em volta do texto.</summary>
		public Color Tint = Colors.White;
		/// <summary>O branco quente do miolo do feixe, do clarão e do reflexo.</summary>
		public Color Hot = Colors.White;
		/// <summary>A cor dos raios dentro do anel.</summary>
		public Color Arc = Colors.White;
		/// <summary>O tamanho da letra, em px da tela de 1080.</summary>
		public int FontSize = 156;
		/// <summary>O espaço entre as letras, em px: quase juntas, o padrão de todo
		/// texto grande desta peça (Jhon, 11/12, na raridade da caixa e depois nos
		/// vereditos: "junte mais um pouco as letras, estão muito separadas"; eram 8 px).</summary>
		public int Tracking = VerdictBanner.Tracking;
		/// <summary>O centro (a linha do feixe), em fração da altura do retângulo
		/// da peça: um pouco acima do meio, porque o placar vem embaixo.</summary>
		public float CenterY = 0.46f;
		/// <summary>Sem o feixe, ou sem o anel (com os raios, a onda e as
		/// faíscas), sobra só o texto com o brilho e o clarão do começo.</summary>
		public bool Beam = true, Ring = true;
		/// <summary>Muda onde os raios e as faíscas caem.</summary>
		public float Seed = 3.1f;
		/// <summary>O som que toca junto, do começo (<c>assets/audio</c>, sem a
		/// extensão), e o volume dele. Sem nome, a vinheta é muda.</summary>
		public string Sound;
		public float SoundDb = -9f;
		/// <summary>Quanto a vinheta carrega antes do clarão (s): um ponto de
		/// luz crescendo no centro, para o som que cresce antes de bater.</summary>
		public float Lead;
		/// <summary>Quanto o feixe, o anel e os raios seguram no máximo depois
		/// do impacto, antes de baixar (s): o tempo do estrondo.</summary>
		public float Sustain;
		/// <summary>O tranco do texto no impacto, em px (some em um segundo e pouco).</summary>
		public float Shake;

		/// <summary>As cores tiradas de uma só (a da raridade, a do time).</summary>
		public static Look Of(Color color) => new()
		{
			Fill = color.Lerp(Colors.White, 0.12f),
			Tint = Color.FromHsv(color.H, Mathf.Min(1f, color.S * 1.25f + 0.1f), 1f),
			Hot = color.Lerp(Colors.White, 0.8f),
			Arc = color.Lerp(Colors.White, 0.4f),
			Seed = 5f + color.H * 40f
		};

		/// <summary>As cores de cada veredito, no tempo do som do fim da partida.</summary>
		public static Look Of(Kind kind) => kind switch
		{
			// Ouro: a cor da marca.
			Kind.Victory => Verdict(new Color("f7c453"), new Color(1f, 0.62f, 0.1f), new Color(1f, 0.95f, 0.78f), new Color(1f, 0.82f, 0.4f), 3.1f),
			// Vermelho com os raios puxados para o rosa, como no modelo.
			Kind.Defeat => Verdict(new Color("ff5a5e"), new Color(1f, 0.1f, 0.16f), new Color(1f, 0.8f, 0.76f), new Color(1f, 0.2f, 0.5f), 11.7f),
			// Aço: nem de um lado nem de outro.
			_ => Verdict(new Color("e3e9f2"), new Color(0.42f, 0.6f, 0.9f), new Color(0.92f, 0.96f, 1f), new Color(0.62f, 0.8f, 1f), 23.4f),
		};

		/// <summary>
		/// O veredito toca o estrondo do fim da partida (<c>veredito.wav</c>) e
		/// anda no tempo dele, medido no arquivo: o chiado cresce do zero, estala
		/// em 0,21 s (o clarão), bate em 0,33 s (o texto acende) e de novo em
		/// 0,39 s (o texto grande, o anel passando do tamanho), enche em 0,6 s (o
		/// texto assenta), segura até 1,7 s e some até 3,8 s (tudo baixa junto).
		/// </summary>
		private static Look Verdict(Color fill, Color tint, Color hot, Color arc, float seed) => new()
		{
			Fill = fill, Tint = tint, Hot = hot, Arc = arc, Seed = seed,
			Sound = "veredito", Lead = 0.19f, Sustain = 1.2f, Shake = 5f
		};
	}

	// ------------------------------------------------------------ desenho
	/// <summary>O espaço entre as letras, em px (<see cref="Look.Tracking"/>).</summary>
	private const int Tracking = 1;

	/// <summary>A folga em volta do texto na tela dele: o brilho precisa de
	/// espaço para se espalhar sem cortar na borda.</summary>
	private const int Pad = 84;

	/// <summary>Quantas vezes menor é a cópia do texto de onde sai o brilho.</summary>
	private const float SoftShrink = 5f;

	/// <summary>O raio do anel, em alturas do retângulo da peça.</summary>
	private const float RingRadius = 0.30f;

	/// <summary>A distância do feixe ao topo do placar, em px.</summary>
	private const int BelowGap = 92;

	// ------------------------------------------------------------ tempos (s)
	// Contados do clarão (o começo, ou depois da carga: Look.Lead).
	/// <summary>O feixe vai do centro às bordas neste tempo.</summary>
	private const float BeamIn = 0.14f;

	/// <summary>Quando o texto começa a acender (depois do clarão) e quanto leva para abrir até as pontas.</summary>
	private const float TitleAt = 0.16f, TitleOpen = 0.30f;

	/// <summary>Quando o placar entra, e quando o reflexo passa pelo texto.</summary>
	private const float BelowAt = 0.62f, ShineAt = 0.95f, ShineTime = 0.6f;

	/// <summary>Até onde o relógio da vinheta conta. Quem a hospeda tira antes.</summary>
	private const float Life = 30f;

	private const string FxCode = @"
shader_type canvas_item;
render_mode blend_add, unshaded;

// O efeito do veredito: feixe horizontal, anel, raios dentro do anel,
// faíscas e o clarão. Tudo em 'alturas de tela' a partir de 'center'.
uniform vec2 size = vec2(1920.0, 1080.0);
uniform vec2 center = vec2(0.5, 0.46);
uniform vec3 tint : source_color = vec3(1.0, 0.15, 0.2);
uniform vec3 hot : source_color = vec3(1.0, 0.8, 0.75);
uniform vec3 arc : source_color = vec3(1.0, 0.2, 0.55);
uniform float clock = 0.0;
uniform float seed = 0.0;
uniform float beam_reach = 0.0;
uniform float beam_power = 0.0;
uniform float ring_radius = 0.0;
uniform float ring_power = 0.0;
uniform float arc_power = 0.0;
uniform float shock_radius = 0.0;
uniform float shock_power = 0.0;
uniform float flash = 0.0;
uniform float burst = 0.0;
uniform float fade = 1.0;
" + ShaderBits.ValueNoise + @"
// Um raio do centro até o anel: uma reta entortada por ruído, que troca de
// lugar várias vezes por segundo e apaga dentro de cada estalo.
float bolt(vec2 p, float radius, float i) {
	float beat = clock * (9.0 + i * 1.7) + i * 3.3;
	float tick = floor(beat);
	if (hash(vec2(tick, i + seed)) < mix(0.72, 0.18, clamp(arc_power, 0.0, 1.0))) return 0.0;
	float a = hash(vec2(tick * 1.7, i * 5.1 + seed)) * 6.2831853;
	vec2 dir = vec2(cos(a), sin(a));
	float u = dot(p, dir), v = dot(p, vec2(-dir.y, dir.x));
	float s = u / radius;
	float bend = (vnoise(vec2(s * 4.0 + tick * 7.3, i * 3.1)) - 0.5) * 0.36
		+ (vnoise(vec2(s * 13.0 + tick * 3.7, i * 9.4)) - 0.5) * 0.11;
	float d = abs(v - bend * radius * smoothstep(0.0, 0.3, s));
	float core = 0.0026 / (d + 0.0026);
	float glow = core * core * 1.5 + 0.004 / (d + 0.012) * 0.4;
	float span = smoothstep(0.0, 0.08, s) * smoothstep(1.0, 0.94, length(p) / radius);
	return glow * span * (1.0 - 0.6 * fract(beat));
}

// As faíscas do estouro: riscos que saem do centro e freiam.
float sparks(vec2 p) {
	if (burst <= 0.0 || burst >= 1.0) return 0.0;
	float sum = 0.0;
	float out_ = 1.0 - pow(1.0 - burst, 3.0);
	for (int i = 0; i < 26; i++) {
		float fi = float(i);
		float a = hash(vec2(fi, seed + 1.0)) * 6.2831853;
		float speed = 0.3 + 0.7 * hash(vec2(fi, seed + 2.0));
		vec2 dir = vec2(cos(a), sin(a) * 0.75);
		vec2 q = p - dir * out_ * speed * 0.62 - vec2(0.0, burst * burst * 0.05);
		dir = normalize(dir);
		float along = dot(q, dir), across = dot(q, vec2(-dir.y, dir.x));
		float len = 0.018 * (1.0 - burst) + 0.002;
		sum += exp(-along * along / (len * len) - across * across / 0.0000022) * (1.0 - burst);
	}
	return sum;
}

void fragment() {
	vec2 p = (UV - center) * size / size.y;
	float r = length(p);
	float ax = abs(p.x), ay = abs(p.y);
	vec3 col = vec3(0.0);

	// o feixe: um fio branco, um miolo na cor e uma névoa larga
	float tip = 1.0 - smoothstep(beam_reach * 0.55, beam_reach, ax);
	float flick = 0.9 + 0.1 * vnoise(vec2(clock * 26.0, seed));
	float streak = 0.72 + 0.28 * vnoise(vec2(p.x * 7.0 - clock * 2.6 * sign(p.x), seed + 3.0));
	float wire = exp(-ay * ay / 0.0000042);
	float body = exp(-ay / 0.011) * streak;
	float haze = exp(-ay / 0.07) * 0.2;
	float far = mix(1.0, 0.5, smoothstep(0.0, 1.3, ax));
	col += (tint * (body * 0.8 + haze) + hot * wire * 1.1) * tip * flick * far * beam_power;

	// o anel: uma linha fina com névoa dos dois lados, e o brilho onde o feixe o cruza
	if (ring_radius > 0.004) {
		float d = abs(r - ring_radius);
		float line = smoothstep(0.0062, 0.0022, d);
		float mist = exp(-d / 0.02) * 0.5 + exp(-d / 0.075) * 0.12;
		vec2 around = p / max(r, 0.0001);
		float uneven = 0.78 + 0.22 * vnoise(around * 2.2 + vec2(clock * 0.5, seed));
		col += (tint * (line + mist) + hot * line * 0.45) * ring_power * uneven;
		float meet = exp(-pow(ax - ring_radius, 2.0) / 0.0007 - ay * ay / 0.00004);
		col += hot * meet * ring_power * min(beam_power, 1.0) * 0.9;

		// os raios, só dentro do anel
		if (arc_power > 0.001 && r < ring_radius) {
			float bolts = 0.0;
			for (int i = 0; i < 6; i++) bolts += bolt(p, ring_radius, float(i));
			col += (arc * bolts + hot * bolts * bolts * 0.25) * arc_power;
			col += arc * exp(-r * r / 0.0016) * arc_power * 0.5;
		}
	}

	// a onda do impacto: um segundo anel que abre e some
	if (shock_power > 0.001) {
		float d = abs(r - shock_radius);
		col += tint * (smoothstep(0.004, 0.0012, d) * 0.7 + exp(-d / 0.03) * 0.25) * shock_power;
	}

	col += (hot * 0.9 + tint * 0.4) * sparks(p);

	// o clarão do começo: uma bola no centro e um risco horizontal
	if (flash > 0.001) {
		float ball = exp(-r * r / (0.004 + flash * 0.05));
		float slash = exp(-ay * ay / 0.0004 - ax * ax / (0.02 + flash * 0.5));
		col += (hot * ball + tint * ball * 0.6 + hot * slash * 0.8) * flash * 1.6;
	}

	COLOR = vec4(col * fade, 1.0);
}
";

	private const string TitleCode = @"
shader_type canvas_item;
render_mode blend_premul_alpha, unshaded;

// O texto do veredito: a tinta vem da textura (só o alfa importa); aqui entram
// o degradê, o brilho em volta, a abertura do meio para as pontas, a franja de
// cor do impacto e o reflexo.
uniform vec3 fill : source_color = vec3(1.0);
uniform vec3 tint : source_color = vec3(1.0, 0.15, 0.2);
uniform vec3 hot : source_color = vec3(1.0, 0.9, 0.85);
uniform sampler2D soft : filter_linear, repeat_disable;   // o mesmo texto, pequeno: borrado de graça
uniform vec2 texel = vec2(0.001);       // um px da tela de 1080, em UV
uniform vec2 band = vec2(0.3, 0.7);     // topo e base das maiúsculas, em UV
uniform float reveal = 1.0;
uniform float heat = 0.0;
uniform float split = 0.0;              // px
uniform float shine = -1.0;
uniform float glow = 1.0;
uniform float fade = 1.0;

void fragment() {
	float a = texture(TEXTURE, UV).a;
	float left = texture(TEXTURE, UV + vec2(split * texel.x, 0.0)).a;
	float right = texture(TEXTURE, UV - vec2(split * texel.x, 0.0)).a;

	// o brilho: a tinta borrada de perto (a cópia pequena já vem borrada) e
	// de longe (uma espiral de amostras dela: sem cópias fantasmas das letras)
	float near = texture(soft, UV).a;
	float far = 0.0;
	for (int i = 0; i < 32; i++) {
		float turn = float(i) * 2.39996;
		vec2 dir = vec2(cos(turn), sin(turn)) * sqrt((float(i) + 0.5) / 32.0);
		far += texture(soft, UV + dir * 34.0 * texel).a;
	}
	far /= 32.0;

	// o relevo: a luz vem de cima, a borda de cima clareia e a de baixo escurece
	vec2 down = vec2(1.5, 4.0) * texel;
	float bevel = texture(soft, UV + down).a - texture(soft, UV - down).a;

	// abre do meio para as pontas, com a frente em brasa
	float x = abs(UV.x - 0.5);
	float edge = reveal * 0.58;
	float open = 1.0 - smoothstep(edge - 0.05, edge, x);
	float front = smoothstep(edge - 0.16, edge - 0.03, x) * open * (1.0 - smoothstep(0.8, 1.0, reveal));

	float y = clamp((UV.y - band.x) / (band.y - band.x), 0.0, 1.0);
	vec3 paint = mix(mix(fill, hot, 0.55), fill, smoothstep(0.1, 0.7, y));
	paint *= mix(1.0, 0.8, smoothstep(0.6, 1.0, y));
	paint += hot * max(bevel, 0.0) * 0.7;
	paint *= 1.0 - max(-bevel, 0.0) * 0.45;
	float sweep = smoothstep(0.075, 0.0, abs(UV.x + (UV.y - 0.5) * 0.1 - shine));
	paint += hot * sweep * 0.85;
	paint = mix(paint, vec3(1.0), clamp(heat * 0.92 + front, 0.0, 1.0));

	vec3 inked = vec3(left, a, right) * open;
	float cover = max(max(left, right), a) * open;
	float halo = (near * 0.45 + far * 1.0) * open;
	vec3 lit = tint * halo * glow * (1.0 + heat * 1.6) + hot * near * open * (heat * 0.7 + sweep * 0.3);
	// uma sombra em volta, para o texto ler por cima do feixe e do mapa
	float shade = clamp(far * 1.6 + near * 0.8, 0.0, 1.0) * 0.55 * open;

	vec3 rgb = paint * inked + lit * (1.0 - cover);
	COLOR = vec4(rgb, max(cover, shade)) * fade;
}
";

	private string _text;
	private Look _look;
	private Control _below;

	private ColorRect _fx;
	private ShaderMaterial _fxMaterial, _titleMaterial;
	private SubViewport _stage, _soft;
	private TextureRect _title;
	private Control _belowHost;
	private AudioStreamPlayer _sound;
	private Vector2 _titleRest;
	private Vector2 _stageSize;
	private float _capsCenter;
	private float _fade = 1f;
	private bool _belowIn;
	private float _belowRest;
	private Tween _clock;

	/// <summary>Quanto a vinheta aparece, de 0 (apagada) a 1. É por aqui que se
	/// apaga ou acende: os shaders dela não seguem o <c>Modulate</c>.</summary>
	public float Fade
	{
		get => _fade;
		set
		{
			_fade = Mathf.Clamp(value, 0f, 1f);
			_fxMaterial?.SetShaderParameter("fade", _fade);
			_titleMaterial?.SetShaderParameter("fade", _fade);
		}
	}

	/// <summary>O veredito da partida com o texto <paramref name="text"/> e,
	/// embaixo dele, <paramref name="below"/> (o placar final), que entra um
	/// instante depois.</summary>
	public static VerdictBanner Make(string text, Kind kind, Control below = null) => Make(text, Look.Of(kind), below);

	/// <summary>Um texto qualquer com a cara <paramref name="look"/>
	/// (<see cref="Look.Of(Color)"/> tira as cores de uma só). Ocupa o pai
	/// inteiro, não pega o mouse, e toca ao entrar na árvore.</summary>
	public static VerdictBanner Make(string text, Look look, Control below = null)
	{
		var banner = new VerdictBanner { _text = text, _look = look, _below = below, MouseFilter = MouseFilterEnum.Ignore };
		UiKit.Fill(banner);
		return banner;
	}

	public override void _Ready()
	{
		_look ??= new Look();
		_fxMaterial = new ShaderMaterial { Shader = new Shader { Code = FxCode } };
		_fxMaterial.SetShaderParameter("tint", _look.Tint);
		_fxMaterial.SetShaderParameter("hot", _look.Hot);
		_fxMaterial.SetShaderParameter("arc", _look.Arc);
		_fxMaterial.SetShaderParameter("seed", _look.Seed);
		_fxMaterial.SetShaderParameter("center", new Vector2(0.5f, _look.CenterY));
		_fx = UiKit.Fill(new ColorRect { Material = _fxMaterial, MouseFilter = MouseFilterEnum.Ignore });
		AddChild(_fx);

		BuildTitle();

		if (_below != null)
		{
			_belowHost = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
			_belowHost.AddChild(_below);
			AddChild(_belowHost);
		}

		// O som é filho da peça: se ela sai da tela, ele para com ela.
		if (Sfx.Exact(_look.Sound) is AudioStream stream)
		{
			Sfx.EnsureBuses();
			_sound = new AudioStreamPlayer { Stream = stream, Bus = Sfx.BusSfx, VolumeDb = _look.SoundDb };
			AddChild(_sound);
		}

		Resized += Layout;
		Layout();
		Play();
	}

	/// <summary>Toca a vinheta do começo. Já toca sozinha ao entrar na árvore.</summary>
	public void Play()
	{
		if (_fxMaterial == null) return;
		_clock?.Kill();
		_belowIn = false;
		if (_belowHost != null) _belowHost.Modulate = new Color(1, 1, 1, 0);
		Apply(0f);

		// O som anda no relógio de verdade, como a imagem: se o jogo está com o
		// áudio mais lento (o fim da partida), ele compensa no tom e não atrasa.
		if (_sound != null)
		{
			_sound.PitchScale = 1f / Mathf.Max(0.05f, AudioServer.PlaybackSpeedScale);
			_sound.Play();
		}

		// No relógio de verdade: a partida atrás está em câmera lenta.
		_clock = CreateTween().SetIgnoreTimeScale(true);
		_clock.TweenMethod(Callable.From<float>(Apply), 0f, Life, Life);
	}

	/// <summary>O texto, branco, numa tela à parte do tamanho dele mais a folga
	/// do brilho; quem pinta é o shader do <see cref="_title"/>.</summary>
	private void BuildTitle()
	{
		// A letra dos títulos da partida (condensada, inclinada), com o espaço
		// entre as letras da peça: direto sobre o arquivo, não variação de variação.
		var font = new FontVariation
		{
			BaseFont = UiFonts.Display,
			VariationTransform = UiFonts.IsItalic(UiFonts.Display) ? Transform2D.Identity : new Transform2D(1f, 0.2f, 0f, 1f, 0f, 0f),
			SpacingGlyph = _look.Tracking
		};

		int size = _look.FontSize;
		_stage = Stage(font, out Label label);
		_soft = Stage(font, out _);

		Vector2 text = label.GetMinimumSize();
		_stageSize = (text + Vector2.One * Pad * 2).Ceil();
		// As maiúsculas vão da linha de base até uns 70% do corpo acima dela.
		float baseline = Pad + font.GetAscent(size);
		float capsTop = baseline - size * 0.7f;
		_capsCenter = (capsTop + baseline) / 2f;

		_titleMaterial = new ShaderMaterial { Shader = new Shader { Code = TitleCode } };
		_titleMaterial.SetShaderParameter("fill", _look.Fill);
		_titleMaterial.SetShaderParameter("tint", _look.Tint);
		_titleMaterial.SetShaderParameter("hot", _look.Hot);
		_titleMaterial.SetShaderParameter("soft", _soft.GetTexture());
		_titleMaterial.SetShaderParameter("texel", Vector2.One / _stageSize);
		_titleMaterial.SetShaderParameter("band", new Vector2(capsTop, baseline) / _stageSize.Y);

		_title = new TextureRect
		{
			Texture = _stage.GetTexture(),
			Material = _titleMaterial,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale,
			MouseFilter = MouseFilterEnum.Ignore
		};
		AddChild(_title);
	}

	/// <summary>Uma tela à parte com o texto em branco.</summary>
	private SubViewport Stage(Font font, out Label label)
	{
		var stage = new SubViewport
		{
			TransparentBg = true,
			Disable3D = true,
			GuiDisableInput = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always
		};
		AddChild(stage);

		label = new Label { Text = _text, Position = new Vector2(Pad, Pad) };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", _look.FontSize);
		label.AddThemeColorOverride("font_color", Colors.White);
		stage.AddChild(label);
		return stage;
	}

	/// <summary>Põe tudo em volta do centro da vinheta. A tela do texto é
	/// desenhada nos pontos do monitor, não nos 1080 do projeto: numa tela de
	/// mais pontos o texto sairia borrado.</summary>
	private void Layout()
	{
		Vector2 center = new(Size.X / 2f, Mathf.Round(Size.Y * _look.CenterY));
		_fxMaterial.SetShaderParameter("size", Size);

		float sharp = Mathf.Clamp(GetViewport().GetStretchTransform().Scale.Y, 1f, 3f);
		_stage.Size = (Vector2I)(_stageSize * sharp).Ceil();
		_stage.Size2DOverride = (Vector2I)_stageSize;
		_stage.Size2DOverrideStretch = true;
		// A cópia do brilho, cinco vezes menor: esticada de volta, sai borrada.
		_soft.Size = (Vector2I)(_stageSize / SoftShrink).Ceil();
		_soft.Size2DOverride = (Vector2I)_stageSize;
		_soft.Size2DOverrideStretch = true;

		_title.Size = _stageSize;
		_titleRest = new Vector2(center.X - _stageSize.X / 2f, center.Y - _capsCenter);
		_title.Position = _titleRest;
		_title.PivotOffset = new Vector2(_stageSize.X / 2f, _capsCenter);

		if (_belowHost == null) return;
		_belowRest = center.Y + BelowGap;
		_belowHost.Position = new Vector2(0, _belowRest);
		_belowHost.Size = new Vector2(Size.X, 0);
	}

	// ------------------------------------------------------------ o tempo

	private static float Ramp(float t, float from, float to) => Mathf.Clamp((t - from) / (to - from), 0f, 1f);
	private static float Out(float x) => 1f - Mathf.Pow(1f - x, 3f);

	/// <summary>Passa do alvo e volta: o anel abre um pouco além e assenta.</summary>
	private static float Back(float x)
	{
		const float s = 1.9f;
		x -= 1f;
		return x * x * ((s + 1f) * x + s) + 1f;
	}

	/// <summary>A vinheta inteira em função do tempo <paramref name="t"/> (s):
	/// cada número do shader sai daqui. Primeiro a carga (<see cref="Look.Lead"/>),
	/// depois o impacto; <c>u</c> é o tempo desde o clarão.</summary>
	private void Apply(float t)
	{
		ShaderMaterial fx = _fxMaterial;
		float lead = _look.Lead;
		float charge = lead > 0f ? Mathf.Clamp(t / lead, 0f, 1f) : 1f;
		float u = Mathf.Max(0f, t - lead);
		bool hit = t >= lead;
		fx.SetShaderParameter("clock", t);
		fx.SetShaderParameter("fade", _fade);
		// Carregando, um ponto de luz que cresce; no impacto, o clarão.
		fx.SetShaderParameter("flash", hit ? Mathf.Exp(-u * 6.5f) : 0.2f * charge * charge);

		// O feixe rasga a tela, segura o estrondo e baixa até um fio que fica atrás do texto.
		fx.SetShaderParameter("beam_reach", hit ? 0.14f + 2.5f * Out(Ramp(u, 0f, BeamIn)) : 0.02f + 0.12f * charge);
		float beam = hit ? Mathf.Lerp(1.7f, 0.4f, Settle(u, BeamIn, 1.3f)) : 0.8f * charge;
		fx.SetShaderParameter("beam_power", _look.Beam ? beam : 0f);

		// O anel abre logo atrás, passa um pouco do tamanho e assenta.
		float ring = Ramp(u, 0.05f, 0.55f);
		fx.SetShaderParameter("ring_radius", _look.Ring && hit ? RingRadius * Back(ring) : 0f);
		fx.SetShaderParameter("ring_power", Ramp(u, 0.05f, 0.12f) * Mathf.Lerp(1.6f, 0.8f, Settle(u, 0.4f, 1.6f)));
		fx.SetShaderParameter("arc_power", Ramp(u, 0.1f, 0.2f) * Mathf.Lerp(1.35f, 0.6f, Settle(u, 0.6f, 2.2f)));

		float shock = Ramp(u, 0.1f, 0.95f);
		fx.SetShaderParameter("shock_radius", RingRadius * (0.6f + 1.9f * Out(shock)));
		fx.SetShaderParameter("shock_power", u < 0.1f || !_look.Ring ? 0f : (1f - shock) * (1f - shock));
		fx.SetShaderParameter("burst", _look.Ring ? Ramp(u, 0.12f, 1.2f) : 0f);

		// O texto: acende do meio para as pontas, grande e em brasa, e assenta.
		ShaderMaterial title = _titleMaterial;
		float since = Mathf.Max(0f, u - TitleAt);
		title.SetShaderParameter("fade", _fade);
		title.SetShaderParameter("reveal", Out(Ramp(u, TitleAt, TitleAt + TitleOpen)));
		title.SetShaderParameter("heat", Mathf.Exp(-since * 3.4f));
		title.SetShaderParameter("split", 7f * Mathf.Exp(-since * 7f));
		title.SetShaderParameter("shine", Mathf.Lerp(-0.25f, 1.25f, Mathf.SmoothStep(0f, 1f, Ramp(u, ShineAt, ShineAt + ShineTime))));
		title.SetShaderParameter("glow", 1f + 0.1f * Mathf.Sin(t * 2.4f) + 0.3f * (1f - Settle(u, 0.4f, 1.6f)) * Ramp(u, TitleAt, TitleAt + 0.2f));

		// Bate grande e encolhe; depois cresce devagar, para nunca ficar parado.
		float slam = 0.26f * (1f - Out(Ramp(u, TitleAt, TitleAt + 0.36f)));
		_title.Scale = Vector2.One * (1f + slam + 0.035f * Ramp(u, 0.5f, 6f));

		// O tranco do impacto: o texto treme e para.
		float shake = _look.Shake * Mathf.Exp(-since * 1.7f) * Ramp(u, TitleAt, TitleAt + 0.05f);
		_title.Position = _titleRest + new Vector2(Mathf.Sin(t * 91f), Mathf.Sin(t * 77f + 1.3f)) * shake;

		if (!_belowIn && u >= BelowAt && _belowHost != null)
		{
			_belowIn = true;
			_belowHost.Position = new Vector2(0, _belowRest + 18);
			Tween rise = _belowHost.CreateTween().SetIgnoreTimeScale(true).SetParallel();
			rise.TweenProperty(_belowHost, "position:y", _belowRest, 0.4f).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
			rise.TweenProperty(_belowHost, "modulate:a", 1f, 0.3f);
		}
	}

	/// <summary>Quanto uma luz já baixou do máximo ao descanso, de 0 a 1, entre
	/// <paramref name="from"/> e <paramref name="to"/> s depois do impacto — mais
	/// o tempo que o estrondo segura (<see cref="Look.Sustain"/>).</summary>
	private float Settle(float u, float from, float to) => Out(Ramp(u - _look.Sustain, from, to));

	/// <summary>Apaga a vinheta em <paramref name="time"/> s (de verdade, não do
	/// jogo). Quem a hospeda é que a tira da tela depois.</summary>
	public void Leave(float time)
	{
		Tween tween = CreateTween().SetIgnoreTimeScale(true).SetParallel();
		tween.TweenMethod(Callable.From<float>(f => Fade = f), _fade, 0f, time);
		if (_belowHost != null) tween.TweenProperty(_belowHost, "modulate:a", 0f, time);
	}
}
