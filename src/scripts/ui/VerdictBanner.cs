using Godot;

/// <summary>
/// O veredito do fim da partida — VITÓRIA, DERROTA ou EMPATE — como uma
/// vinheta (Jhon, 11/12, com um gif de abertura de desenho como modelo: "os
/// textos de vitória, derrota e empate devem ser mais bem polidos, iguais a
/// este gif"). **Primeiro o efeito e o som, depois o texto** (Jhon, 11/12:
/// "primeiro o efeito, o som e depois 'victory', com a fala da narradora"):
/// um ponto de luz carrega, o clarão, um **feixe de luz horizontal** que rasga
/// a tela, um **anel** que abre com **raios** estalando dentro, fachos de luz
/// e fagulhas; um segundo depois o texto acende do meio para as pontas, em
/// brasa, com um segundo golpe, e assenta.
///
/// São três peças desenhadas por shader, de trás para a frente:
///
/// - a **lente**: a onda do impacto entorta o que está atrás (o jogo) e o
///   centro escurece um pouco, para o texto ler sem fundo escuro nem borrão
///   ("vai aparecer sem o fundo do blur, na tela mesmo");
/// - o **efeito** (feixe, anéis, raios, fachos, fagulhas), somado à tela;
/// - o **texto**, desenhado em branco numa tela à parte (<see cref="SubViewport"/>)
///   e pintado por um shader como título de jogo ("com borda, brilhos": a
///   face em metal com horizonte, relevo, um filete claro, a borda escura, o
///   volume para baixo, o brilho em volta, o reflexo que passa e as estrelas
///   que piscam nas quinas).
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
		/// <summary>A letra. Sem nada, a itálica pesada dos títulos
		/// (<see cref="UiFonts.Wide"/>: Jhon, 11/12, "melhore essas fontes, letras,
		/// design"; era a condensada do HUD, fina demais para borda e relevo).</summary>
		public Font Font;
		/// <summary>O tamanho da letra, em px da tela de 1080, e a altura das
		/// maiúsculas dela em fração desse tamanho (a da letra padrão).</summary>
		public int FontSize = 172;
		public float CapHeight = 0.644f;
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
		/// <summary>Quando o texto acende, em s depois do clarão. Passando de
		/// <see cref="LateText"/>, o efeito vem sozinho antes e o texto chega com
		/// um segundo golpe (clarão menor, onda, faíscas).</summary>
		public float TextAt = 0.16f;
		/// <summary>Quanto o som da peça abaixa quando o texto acende (dB): é a
		/// hora da fala.</summary>
		public float Duck;
		/// <summary>Fachos de luz saindo do centro, atrás do texto.</summary>
		public bool Rays;
		/// <summary>Fagulhas: 1 sobem, −1 caem (mais devagar com menos), 0 não há.</summary>
		public float Embers;
		/// <summary>Quanto o que está atrás escurece em volta do centro, de 0 a 1
		/// (sem borrar), e quanto a onda do impacto o entorta. Com os dois em zero
		/// a peça não lê a tela.</summary>
		public float Shade, Warp;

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
			// Ouro: a cor da marca. As fagulhas sobem.
			Kind.Victory => Verdict(new Color("f9c64f"), new Color(1f, 0.62f, 0.1f), new Color(1f, 0.96f, 0.8f), new Color(1f, 0.82f, 0.4f), 3.1f, 1f),
			// Vermelho com os raios puxados para o rosa, como no modelo. A cinza cai.
			Kind.Defeat => Verdict(new Color("ff575c"), new Color(1f, 0.1f, 0.16f), new Color(1f, 0.84f, 0.8f), new Color(1f, 0.2f, 0.5f), 11.7f, -0.6f),
			// Aço: nem de um lado nem de outro.
			_ => Verdict(new Color("dfe7f2"), new Color(0.42f, 0.6f, 0.9f), new Color(0.94f, 0.97f, 1f), new Color(0.62f, 0.8f, 1f), 23.4f, 0.7f),
		};

		/// <summary>
		/// O veredito toca o estrondo do fim da partida (<c>veredito.wav</c>) e
		/// anda no tempo dele, medido no arquivo: o chiado cresce do zero (a
		/// carga), estala em 0,21 s (o clarão e o feixe), bate em 0,33 e 0,39 s (o
		/// anel abrindo e passando do tamanho), enche em 0,6 s e segura até 1,7 s
		/// (feixe, anel e raios no máximo). O texto acende em 1,34 s, com a fala, e
		/// o estrondo abaixa para ela; a cauda vai até 3,8 s.
		/// </summary>
		private static Look Verdict(Color fill, Color tint, Color hot, Color arc, float seed, float embers) => new()
		{
			Fill = fill, Tint = tint, Hot = hot, Arc = arc, Seed = seed,
			Sound = "veredito", Lead = 0.19f, Sustain = 0.9f, Shake = 6f,
			TextAt = 1.15f, Duck = 7f, Rays = true, Embers = embers, Shade = 0.55f, Warp = 1f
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
	/// <summary>O feixe vai do centro às bordas neste tempo, contado do clarão
	/// (o começo, ou depois da carga: <see cref="Look.Lead"/>).</summary>
	private const float BeamIn = 0.14f;

	/// <summary>Texto que acende mais tarde que isto depois do clarão chega com
	/// o segundo golpe (<see cref="Look.TextAt"/>).</summary>
	public const float LateText = 0.6f;

	// Contados de quando o texto acende.
	/// <summary>Quanto o texto leva para abrir até as pontas, e quando o que
	/// vem embaixo (o placar) entra.</summary>
	private const float TitleOpen = 0.30f, BelowAfter = 0.46f;

	/// <summary>O reflexo que passa pelo texto: quando o primeiro, quanto dura
	/// e de quanto em quanto volta.</summary>
	private const float ShineAfter = 0.79f, ShineTime = 0.6f, ShineEvery = 2.4f;

	/// <summary>Até onde o relógio da vinheta conta. Quem a hospeda tira antes.</summary>
	private const float Life = 30f;

	private const string LensCode = @"
shader_type canvas_item;
render_mode unshaded;

// A lente: o que está atrás da vinheta (o jogo), entortado pela onda do
// impacto e um pouco mais escuro em volta do centro. Não borra.
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform vec2 size = vec2(1920.0, 1080.0);
uniform vec2 center = vec2(0.5, 0.46);
uniform vec2 screen_per_uv = vec2(1.0);     // o retângulo da peça, em UV da tela
uniform float shade = 0.0;
uniform float shock_radius = 0.0;
uniform float shock_power = 0.0;
uniform float fade = 1.0;

void fragment() {
	vec2 p = (UV - center) * size / size.y;
	float r = length(p);
	vec2 dir = p / max(r, 0.0001);
	float wave = exp(-pow((r - shock_radius) / 0.045, 2.0)) * shock_power;
	vec2 push = dir * wave * 0.028 * vec2(size.y / size.x, 1.0) * screen_per_uv;
	// as três cores entortam um pouco diferente: a franja da onda
	vec3 bg = vec3(
		texture(screen_tex, SCREEN_UV - push * 1.25).r,
		texture(screen_tex, SCREEN_UV - push).g,
		texture(screen_tex, SCREEN_UV - push * 0.75).b);
	float dark = shade * exp(-(p.x * p.x * 0.55 + p.y * p.y * 1.6) / 0.42);
	float grey = dot(bg, vec3(0.3, 0.59, 0.11));
	bg = mix(bg, vec3(grey), dark * 0.45) * (1.0 - dark * 0.62);
	COLOR = vec4(bg, clamp(dark * 4.0 + wave * 10.0, 0.0, 1.0) * fade);
}
";

	private const string FxCode = @"
shader_type canvas_item;
render_mode blend_add, unshaded;

// O efeito do veredito: feixe horizontal, anéis, raios dentro do anel,
// fachos de luz, fagulhas, faíscas e o clarão. Tudo em 'alturas de tela' a
// partir de 'center'.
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
uniform float burst_seed = 0.0;
uniform float rays_power = 0.0;
uniform float ember_power = 0.0;
uniform float ember_dir = 1.0;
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
	float sd = seed + burst_seed;
	for (int i = 0; i < 26; i++) {
		float fi = float(i);
		float a = hash(vec2(fi, sd + 1.0)) * 6.2831853;
		float speed = 0.3 + 0.7 * hash(vec2(fi, sd + 2.0));
		vec2 dir = vec2(cos(a), sin(a) * 0.75);
		vec2 q = p - dir * out_ * speed * 0.62 - vec2(0.0, burst * burst * 0.05);
		dir = normalize(dir);
		float along = dot(q, dir), across = dot(q, vec2(-dir.y, dir.x));
		float len = 0.018 * (1.0 - burst) + 0.002;
		sum += exp(-along * along / (len * len) - across * across / 0.0000022) * (1.0 - burst);
	}
	return sum;
}

// As fagulhas: um ponto de luz por casa de uma grade que anda (sobe ou cai),
// balançando de lado e piscando. Custa o mesmo com dez ou com mil.
float embers(vec2 p, float scale, float speed, float sd) {
	vec2 g = vec2(p.x * scale, p.y * scale + clock * speed * ember_dir);
	vec2 cell = floor(g);
	float pick = hash(cell + sd);
	if (pick < 0.84) return 0.0;
	vec2 off = vec2(hash(cell + sd + 3.7), hash(cell + sd + 9.1)) - 0.5;
	off.x += 0.2 * sin(clock * (1.5 + pick * 3.0) + pick * 40.0);
	vec2 q = (fract(g) - 0.5 - off * 0.55) / scale;
	float blink = 0.5 + 0.5 * sin(clock * 8.0 + pick * 80.0);
	return exp(-dot(q, q) / 0.0000042) * blink;
}

void fragment() {
	vec2 p = (UV - center) * size / size.y;
	float r = length(p);
	float ax = abs(p.x), ay = abs(p.y);
	vec2 around = p / max(r, 0.0001);
	vec3 col = vec3(0.0);

	// os fachos: luz saindo do centro em raias que giram devagar
	if (rays_power > 0.001) {
		float n1 = vnoise(around * 3.1 + vec2(clock * 0.09, seed));
		float n2 = vnoise(around * 8.3 - vec2(clock * 0.06, seed * 1.7));
		float ray = smoothstep(0.45, 0.95, n1 * 0.75 + n2 * 0.5);
		col += tint * ray * exp(-r / 0.24) * smoothstep(0.02, 0.18, r) * rays_power * 0.8;
		col += tint * exp(-r * r / 0.09) * rays_power * 0.1;
	}

	// o feixe: um fio branco, um miolo na cor, uma névoa larga e pulsos que correm para fora
	float tip = 1.0 - smoothstep(beam_reach * 0.55, beam_reach, ax);
	float flick = 0.9 + 0.1 * vnoise(vec2(clock * 26.0, seed));
	float streak = 0.72 + 0.28 * vnoise(vec2(p.x * 7.0 - clock * 2.6 * sign(p.x), seed + 3.0));
	float pulse = pow(vnoise(vec2(ax * 2.6 - clock * 2.2, seed + 9.0)), 5.0) * 2.5;
	float wire = exp(-ay * ay / 0.0000042) * (1.0 + pulse);
	float body = exp(-ay / 0.011) * streak * (1.0 + pulse * 0.6);
	float haze = exp(-ay / 0.07) * 0.2;
	float thin = mix(1.0, 0.5, smoothstep(0.0, 1.3, ax));
	col += (tint * (body * 0.8 + haze) + hot * wire * 1.1) * tip * flick * thin * beam_power;

	// o anel: uma linha fina com névoa dos dois lados, e o brilho onde o feixe o cruza
	if (ring_radius > 0.004) {
		float d = abs(r - ring_radius);
		float line = smoothstep(0.0062, 0.0022, d);
		float mist = exp(-d / 0.02) * 0.5 + exp(-d / 0.075) * 0.12;
		float uneven = 0.78 + 0.22 * vnoise(around * 2.2 + vec2(clock * 0.5, seed));
		col += (tint * (line + mist) + hot * line * 0.45) * ring_power * uneven;
		float meet = exp(-pow(ax - ring_radius, 2.0) / 0.0007 - ay * ay / 0.00004);
		col += hot * meet * ring_power * min(beam_power, 1.0) * 0.9;

		// dois anéis finos em volta: o de fora tracejado, o de dentro em três arcos, girando ao contrário
		float ang = atan(p.y, p.x);
		float dash = smoothstep(0.2, 0.26, abs(fract(ang * 9.5493 + clock * 0.3) - 0.5));
		col += tint * smoothstep(0.003, 0.001, abs(r - ring_radius * 1.12)) * dash * ring_power * 0.6;
		float third = smoothstep(0.1, 0.14, abs(fract(ang * 0.4775 - clock * 0.1) - 0.5));
		col += tint * smoothstep(0.0026, 0.0009, abs(r - ring_radius * 0.9)) * third * ring_power * 0.5;

		if (r < ring_radius) {
			// a névoa de dentro
			float fog = vnoise(p * 7.0 + vec2(clock * 0.21, seed)) * vnoise(p * 15.0 - vec2(seed, clock * 0.17));
			col += mix(tint, arc, 0.5) * fog * smoothstep(ring_radius, ring_radius * 0.5, r) * ring_power * 0.3;

			// os raios, só dentro do anel
			if (arc_power > 0.001) {
				float bolts = 0.0;
				for (int i = 0; i < 6; i++) bolts += bolt(p, ring_radius, float(i));
				col += (arc * bolts + hot * bolts * bolts * 0.25) * arc_power;
				col += arc * exp(-r * r / 0.0016) * arc_power * 0.5;
			}
		}
	}

	// a onda do impacto: um segundo anel que abre e some
	if (shock_power > 0.001) {
		float d = abs(r - shock_radius);
		col += tint * (smoothstep(0.004, 0.0012, d) * 0.7 + exp(-d / 0.03) * 0.25) * shock_power;
	}

	col += (hot * 0.9 + tint * 0.4) * sparks(p);

	// as fagulhas, em volta do centro
	if (ember_power > 0.001) {
		float where = exp(-p.x * p.x / 0.7) * smoothstep(0.62, 0.12, ay);
		float e = embers(p, 9.0, 0.9, seed) + embers(p, 15.0, 1.5, seed + 31.0) * 0.7;
		col += (hot * 0.7 + tint * 0.9) * e * where * ember_power;
	}

	// o clarão: uma bola no centro e um risco horizontal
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

// O texto do veredito, pintado como título de jogo. A tinta vem da textura (só
// o alfa importa: o texto em branco) e de uma cópia pequena dela, que esticada
// de volta sai borrada. De trás para a frente: a sombra, o brilho, o volume
// para baixo, a borda escura, o filete claro e a face em metal.
uniform vec3 fill : source_color = vec3(1.0);
uniform vec3 tint : source_color = vec3(1.0, 0.15, 0.2);
uniform vec3 hot : source_color = vec3(1.0, 0.9, 0.85);
uniform vec3 deep : source_color = vec3(0.05, 0.02, 0.02);
uniform sampler2D soft : filter_linear, repeat_disable;
uniform vec2 texel = vec2(0.001);       // um px da tela de 1080, em UV
uniform vec2 band = vec2(0.3, 0.7);     // topo e base das maiúsculas, em UV
uniform vec2 span = vec2(0.1, 0.9);     // onde o texto começa e acaba, em UV
uniform float unit = 1.0;               // o tamanho da letra em relação a 156 px
uniform float clock = 0.0;
uniform float seed = 0.0;
uniform float reveal = 1.0;
uniform float heat = 0.0;
uniform float split = 0.0;              // px
uniform float shine = -1.0;
uniform float glow = 1.0;
uniform float glint = 0.0;
uniform float fade = 1.0;
" + ShaderBits.ValueNoise + @"
void fragment() {
	float a = texture(TEXTURE, UV).a;
	float left = texture(TEXTURE, UV + vec2(split * texel.x, 0.0)).a;
	float right = texture(TEXTURE, UV - vec2(split * texel.x, 0.0)).a;

	// o filete e a borda: a tinta engordada (o maior valor numa roda de amostras)
	float rim = a, stroke = a;
	for (int i = 0; i < 16; i++) {
		float turn = float(i) * 0.3926991;
		vec2 dir = vec2(cos(turn), sin(turn)) * texel * unit;
		stroke = max(stroke, texture(TEXTURE, UV + dir * 5.6).a);
		if (i % 2 == 0) {
			stroke = max(stroke, texture(TEXTURE, UV + dir * 3.0).a);
			rim = max(rim, texture(TEXTURE, UV + dir * 2.2).a);
		}
	}

	// o volume: a silhueta escorrida para baixo e um pouco para a direita
	float body = 0.0;
	for (int i = 1; i <= 7; i++)
		body = max(body, smoothstep(0.07, 0.2, texture(soft, UV - vec2(0.3, 1.0) * float(i) * 2.4 * unit * texel).a));

	// o brilho em volta: a cópia borrada, de perto e de longe (espiral de amostras)
	float near = texture(soft, UV).a;
	float far = 0.0;
	for (int i = 0; i < 16; i++) {
		float turn = float(i) * 2.39996;
		vec2 dir = vec2(cos(turn), sin(turn)) * sqrt((float(i) + 0.5) / 16.0);
		far += texture(soft, UV + dir * 36.0 * unit * texel).a;
	}
	far /= 16.0;

	// o relevo: a luz vem de cima, a quina de cima clareia e a de baixo escurece
	vec2 down = vec2(1.5, 4.0) * unit * texel;
	float bevel = texture(soft, UV + down).a - texture(soft, UV - down).a;

	// abre do meio para as pontas, com a frente em brasa
	float x = abs(UV.x - 0.5);
	float edge = reveal * 0.58;
	float open = 1.0 - smoothstep(edge - 0.05, edge, x);
	float front = smoothstep(edge - 0.16, edge - 0.03, x) * open * (1.0 - smoothstep(0.8, 1.0, reveal));
	float white = clamp(heat * 0.92 + front, 0.0, 1.0);

	// a face: metal polido, claro em cima, um horizonte, escuro logo abaixo e a luz que volta do chão
	float y = clamp((UV.y - band.x) / (band.y - band.x), 0.0, 1.0);
	float hy = y + 0.022 * sin(UV.x / texel.x * 0.011 + seed);
	vec3 sky = mix(mix(fill, hot, 0.85), mix(fill, hot, 0.08), smoothstep(0.0, 0.5, hy));
	vec3 ground = mix(mix(fill, tint, 0.55) * 0.62, mix(fill, hot, 0.15), smoothstep(0.54, 1.02, hy));
	vec3 paint = mix(sky, ground, smoothstep(0.5, 0.535, hy));
	paint += hot * exp(-pow((hy - 0.525) / 0.02, 2.0)) * 0.4;
	// o escovado do metal: riscos finos ao comprido
	vec2 px = UV / texel;
	paint *= 0.97 + 0.06 * vnoise(vec2((px.x + px.y * 0.4) * 0.05, px.y * 1.3));
	paint += hot * max(bevel, 0.0) * 0.9;
	paint *= 1.0 - max(-bevel, 0.0) * 0.5;
	float sweep = smoothstep(0.075, 0.0, abs(UV.x + (UV.y - 0.5) * 0.1 - shine));
	paint += hot * sweep * 0.9;
	paint = mix(paint, vec3(1.0), white);

	vec3 edging = mix(hot, mix(fill, hot, 0.35), y) + hot * sweep * 0.6;
	edging = mix(edging, vec3(1.0), white);
	vec3 border = mix(deep, tint, heat * 0.7);
	vec3 side = mix(mix(tint, fill, 0.25) * 0.72, mix(tint, deep, 0.7), smoothstep(band.y - 30.0 * unit * texel.y, band.y + 24.0 * unit * texel.y, UV.y));

	// a sombra em volta, para ler por cima do feixe e do jogo
	float shadow = clamp(far * 1.8 + near * 0.9, 0.0, 1.0) * 0.6 * open;
	vec3 rgb = vec3(0.0);
	rgb = mix(rgb, side, body * open);
	rgb = mix(rgb, border, stroke * open);
	rgb = mix(rgb, edging, rim * open);
	rgb = vec3(mix(rgb.r, paint.r, left * open), mix(rgb.g, paint.g, a * open), mix(rgb.b, paint.b, right * open));
	float solid = max(max(body, stroke), max(left, right)) * open;

	float halo = (near * 0.45 + far * 1.0) * open;
	rgb += (tint * halo * glow * (1.0 + heat * 1.6) + hot * near * open * (heat * 0.7 + sweep * 0.3)) * (1.0 - solid);

	// as estrelas: seis pontos na linha de cima ou de baixo das letras, onde houver tinta, piscando cada um no seu tempo
	if (glint > 0.001) {
		for (int i = 0; i < 6; i++) {
			float fi = float(i);
			vec2 c = vec2(mix(span.x, span.y, hash(vec2(fi, seed + 4.0))), hash(vec2(fi, seed + 5.0)) < 0.62 ? band.x : band.y);
			float ink = smoothstep(0.2, 0.45, texture(soft, c).a);
			float beat = clock * (0.34 + 0.12 * hash(vec2(fi, seed + 6.0))) + hash(vec2(fi, seed + 7.0));
			float blink = pow(max(0.0, sin(fract(beat) * 3.14159)), 6.0) * step(0.45, hash(vec2(floor(beat), fi + seed)));
			vec2 d = (UV - c) / (texel * unit);
			float star = exp(-abs(d.x) * abs(d.y) * 0.09) * exp(-dot(d, d) / 1500.0) + exp(-dot(d, d) / 14.0);
			rgb += hot * star * blink * ink * glint;
		}
	}

	COLOR = vec4(rgb, max(solid, shadow)) * fade;
}
";

	private string _text;
	private Look _look;
	private Control _below;

	private ColorRect _lens, _fx;
	private ShaderMaterial _lensMaterial, _fxMaterial, _titleMaterial;
	private SubViewport _stage, _soft;
	private TextureRect _title;
	private Control _belowHost;
	private AudioStreamPlayer _sound;
	private Vector2 _titleRest;
	private Vector2 _stageSize;
	private float _capsCenter;
	private float _fade = 1f;
	private bool _belowIn, _textIn;
	private float _belowRest;
	private Tween _clock, _duck;

	/// <summary>O texto acendeu (uma vez por toque): a hora da fala.</summary>
	public event System.Action TextIn;

	/// <summary>Quanto a vinheta aparece, de 0 (apagada) a 1. É por aqui que se
	/// apaga ou acende: os shaders dela não seguem o <c>Modulate</c>.</summary>
	public float Fade
	{
		get => _fade;
		set
		{
			_fade = Mathf.Clamp(value, 0f, 1f);
			_lensMaterial?.SetShaderParameter("fade", _fade);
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

		// A lente lê a tela: só existe para quem pede (o veredito, por cima do jogo).
		if (_look.Shade > 0f || _look.Warp > 0f)
		{
			_lensMaterial = new ShaderMaterial { Shader = new Shader { Code = LensCode } };
			_lensMaterial.SetShaderParameter("center", new Vector2(0.5f, _look.CenterY));
			// A cópia da tela é tirada aqui, com o que já foi desenhado até este ponto:
			// sem ela a lente podia ler o quadro anterior, com a própria vinheta dentro.
			AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
			_lens = UiKit.Fill(new ColorRect { Material = _lensMaterial, MouseFilter = MouseFilterEnum.Ignore });
			AddChild(_lens);
		}

		_fxMaterial = new ShaderMaterial { Shader = new Shader { Code = FxCode } };
		_fxMaterial.SetShaderParameter("tint", _look.Tint);
		_fxMaterial.SetShaderParameter("hot", _look.Hot);
		_fxMaterial.SetShaderParameter("arc", _look.Arc);
		_fxMaterial.SetShaderParameter("seed", _look.Seed);
		_fxMaterial.SetShaderParameter("center", new Vector2(0.5f, _look.CenterY));
		_fxMaterial.SetShaderParameter("ember_dir", Mathf.Sign(_look.Embers) * Mathf.Max(0.2f, Mathf.Abs(_look.Embers)));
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
		_duck?.Kill();
		_belowIn = _textIn = false;
		if (_belowHost != null) _belowHost.Modulate = new Color(1, 1, 1, 0);
		Apply(0f);

		// O som anda no relógio de verdade, como a imagem: se o jogo está com o
		// áudio mais lento (o fim da partida), ele compensa no tom e não atrasa.
		if (_sound != null)
		{
			_sound.PitchScale = 1f / Mathf.Max(0.05f, AudioServer.PlaybackSpeedScale);
			_sound.VolumeDb = _look.SoundDb;
			_sound.Play();
		}

		// No relógio de verdade: a partida atrás está em câmera lenta.
		_clock = CreateTween().SetIgnoreTimeScale(true);
		_clock.TweenMethod(Callable.From<float>(Apply), 0f, Life, Life);
	}

	/// <summary>Para o relógio (e o som) e põe a vinheta parada no instante
	/// <paramref name="t"/>, em s desde o começo: para fotografar um tempo dela.</summary>
	public void Seek(float t)
	{
		if (_fxMaterial == null) return;
		_clock?.Kill();
		_duck?.Kill();
		_sound?.Stop();
		// Parada, nada entra animado nem fala.
		_belowIn = _textIn = true;
		Apply(t);
		if (_belowHost == null) return;
		bool shown = t - _look.Lead - _look.TextAt >= BelowAfter;
		_belowHost.Position = new Vector2(0, _belowRest);
		_belowHost.Modulate = new Color(1, 1, 1, shown ? 1f : 0f);
	}

	/// <summary>O texto, branco, numa tela à parte do tamanho dele mais a folga
	/// do brilho; quem pinta é o shader do <see cref="_title"/>.</summary>
	private void BuildTitle()
	{
		// A letra, com o espaço entre as letras da peça: direto sobre o arquivo,
		// não variação de variação. A que não é itálica de desenho leva a inclinação do HUD.
		Font face = _look.Font ?? UiFonts.Wide;
		var font = new FontVariation
		{
			BaseFont = face,
			VariationTransform = UiFonts.IsItalic(face) ? Transform2D.Identity : new Transform2D(1f, 0.2f, 0f, 1f, 0f, 0f),
			SpacingGlyph = _look.Tracking
		};

		int size = _look.FontSize;
		_stage = Stage(font, out Label label);
		_soft = Stage(font, out _);

		Vector2 text = label.GetMinimumSize();
		_stageSize = (text + Vector2.One * Pad * 2).Ceil();
		float baseline = Pad + font.GetAscent(size);
		float capsTop = baseline - size * _look.CapHeight;
		_capsCenter = (capsTop + baseline) / 2f;

		_titleMaterial = new ShaderMaterial { Shader = new Shader { Code = TitleCode } };
		_titleMaterial.SetShaderParameter("fill", _look.Fill);
		_titleMaterial.SetShaderParameter("tint", _look.Tint);
		_titleMaterial.SetShaderParameter("hot", _look.Hot);
		// A borda: a cor da luz quase preta, para a letra não perder o tom.
		_titleMaterial.SetShaderParameter("deep", _look.Tint.Lerp(Colors.Black, 0.9f));
		_titleMaterial.SetShaderParameter("span", new Vector2(Pad, _stageSize.X - Pad) / _stageSize.X);
		_titleMaterial.SetShaderParameter("unit", size / 156f);
		_titleMaterial.SetShaderParameter("seed", _look.Seed);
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
		if (_lensMaterial != null)
		{
			_lensMaterial.SetShaderParameter("size", Size);
			_lensMaterial.SetShaderParameter("screen_per_uv", Size / GetViewportRect().Size);
		}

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
	/// cada número dos shaders sai daqui. Primeiro a carga (<see cref="Look.Lead"/>),
	/// depois o impacto (<c>u</c> é o tempo desde o clarão) e por fim o texto
	/// (<c>v</c>, desde que ele acende: <see cref="Look.TextAt"/>).</summary>
	private void Apply(float t)
	{
		ShaderMaterial fx = _fxMaterial;
		float lead = _look.Lead;
		float charge = lead > 0f ? Mathf.Clamp(t / lead, 0f, 1f) : 1f;
		float u = Mathf.Max(0f, t - lead);
		bool hit = t >= lead;
		float v = hit ? u - _look.TextAt : -1f;
		float since = Mathf.Max(0f, v);
		// O segundo golpe, quando o texto chega depois do efeito.
		bool second = v >= 0f && _look.TextAt > LateText;
		float kick = second ? Mathf.Exp(-v * 5f) : 0f;

		fx.SetShaderParameter("clock", t);
		fx.SetShaderParameter("fade", _fade);
		// Carregando, um ponto de luz que cresce; no impacto, o clarão; com o texto, outro menor.
		fx.SetShaderParameter("flash", hit ? Mathf.Max(Mathf.Exp(-u * 6.5f), second ? 0.55f * Mathf.Exp(-v * 8f) : 0f) : 0.2f * charge * charge);

		// O feixe rasga a tela, segura o estrondo e baixa até um fio que fica atrás do texto.
		fx.SetShaderParameter("beam_reach", hit ? 0.14f + 2.5f * Out(Ramp(u, 0f, BeamIn)) : 0.02f + 0.12f * charge);
		float beam = hit ? Mathf.Lerp(1.7f, 0.4f, Settle(u, BeamIn, 1.3f)) + 0.7f * kick : 0.8f * charge;
		fx.SetShaderParameter("beam_power", _look.Beam ? beam : 0f);

		// O anel abre logo atrás, passa um pouco do tamanho e assenta; o texto dá um soco nele.
		float ring = Ramp(u, 0.05f, 0.55f);
		fx.SetShaderParameter("ring_radius", _look.Ring && hit ? RingRadius * Back(ring) * (1f + 0.05f * kick) : 0f);
		fx.SetShaderParameter("ring_power", Ramp(u, 0.05f, 0.12f) * Mathf.Lerp(1.6f, 0.8f, Settle(u, 0.4f, 1.6f)) + 0.7f * kick);
		fx.SetShaderParameter("arc_power", Ramp(u, 0.1f, 0.2f) * Mathf.Lerp(1.35f, 0.6f, Settle(u, 0.6f, 2.2f)) + 0.6f * kick);

		// A onda e as faíscas: uma vez no clarão e outra com o texto.
		float shock = second ? Ramp(v, 0f, 0.8f) : Ramp(u, 0.1f, 0.95f);
		float shockRadius = RingRadius * (second ? 0.9f + 1.7f * Out(shock) : 0.6f + 1.9f * Out(shock));
		float shockPower = !_look.Ring || (!second && u < 0.1f) ? 0f : (1f - shock) * (1f - shock);
		fx.SetShaderParameter("shock_radius", shockRadius);
		fx.SetShaderParameter("shock_power", shockPower);
		fx.SetShaderParameter("burst", !_look.Ring ? 0f : second ? Ramp(v, 0f, 1.1f) : Ramp(u, 0.12f, 1.2f));
		fx.SetShaderParameter("burst_seed", second ? 7f : 0f);

		fx.SetShaderParameter("rays_power", _look.Rays && hit ? Ramp(u, 0.08f, 0.6f) * Mathf.Lerp(1f, 0.6f, Settle(u, 0.6f, 2.4f)) + 0.5f * kick : 0f);
		fx.SetShaderParameter("ember_power", _look.Embers != 0f ? Ramp(u, 0.2f, 1.1f) : 0f);

		if (_lensMaterial != null)
		{
			_lensMaterial.SetShaderParameter("fade", _fade);
			_lensMaterial.SetShaderParameter("shade", hit ? _look.Shade * Ramp(u, 0f, 0.45f) : 0f);
			_lensMaterial.SetShaderParameter("shock_radius", shockRadius);
			_lensMaterial.SetShaderParameter("shock_power", shockPower * _look.Warp);
		}

		// O texto: acende do meio para as pontas, grande e em brasa, e assenta.
		ShaderMaterial title = _titleMaterial;
		title.SetShaderParameter("clock", t);
		title.SetShaderParameter("fade", _fade);
		title.SetShaderParameter("reveal", Out(Ramp(v, 0f, TitleOpen)));
		title.SetShaderParameter("heat", Mathf.Exp(-since * 3.4f));
		title.SetShaderParameter("split", 7f * Mathf.Exp(-since * 7f));
		// O reflexo passa uma vez e volta de tempos em tempos.
		float pass = v < ShineAfter ? 0f : Ramp((v - ShineAfter) % ShineEvery, 0f, ShineTime);
		title.SetShaderParameter("shine", Mathf.Lerp(-0.25f, 1.25f, Mathf.SmoothStep(0f, 1f, pass)));
		title.SetShaderParameter("glow", 1f + 0.1f * Mathf.Sin(t * 2.4f) + 0.3f * (1f - Settle(u, 0.4f, 1.6f)) * Ramp(v, 0f, 0.2f) + 0.5f * kick);
		title.SetShaderParameter("glint", Ramp(v, 0.5f, 0.9f));

		// Bate grande e encolhe; depois cresce devagar, para nunca ficar parado.
		float slam = 0.26f * (1f - Out(Ramp(v, 0f, 0.36f)));
		_title.Scale = Vector2.One * (1f + slam + 0.035f * Ramp(v, 0.3f, 6f));

		// O tranco do impacto: o texto treme e para.
		float shake = _look.Shake * Mathf.Exp(-since * 1.7f) * Ramp(v, 0f, 0.05f);
		_title.Position = _titleRest + new Vector2(Mathf.Sin(t * 91f), Mathf.Sin(t * 77f + 1.3f)) * shake;

		if (!_textIn && v >= 0f)
		{
			_textIn = true;
			// O som da peça abre espaço para a fala.
			if (_sound != null && _look.Duck > 0f)
			{
				_duck = _sound.CreateTween().SetIgnoreTimeScale(true);
				_duck.TweenProperty(_sound, "volume_db", _look.SoundDb - _look.Duck, 0.35f);
			}
			TextIn?.Invoke();
		}

		if (!_belowIn && v >= BelowAfter && _belowHost != null)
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
