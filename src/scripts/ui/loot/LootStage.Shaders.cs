using Godot;

/// <summary>
/// Os shaders do palco da caixa (<see cref="LootStage"/>): a pintura da
/// caixa, o piso, a parede, o céu de estúdio que o metal reflete e os
/// efeitos de luz. Texto puro: cada palco compila os seus e eles morrem com
/// ele (nada de cache <c>static</c> de material).
/// </summary>
public partial class LootStage
{
	private static ShaderMaterial Shaded(string code) => new() { Shader = new Shader { Code = code } };

	/// <summary>
	/// O céu que ninguém vê e que o metal reflete: um estúdio de fotografia,
	/// com um painel de luz grande em cima, duas réguas frias dos lados e um
	/// clarão quente na frente. Sem ele o aço e o latão refletiam uma cor só
	/// e pareciam plástico pintado.
	/// </summary>
	private const string StudioSkyCode = @"
shader_type sky;
void sky() {
	vec3 d = normalize(EYEDIR);
	vec3 c = mix(vec3(0.012, 0.015, 0.024), vec3(0.03, 0.04, 0.065), smoothstep(-0.3, 0.9, d.y));
	if (d.y > 0.04) {
		vec2 p = d.xz / d.y;
		// O painel de cima, um pouco à frente da caixa.
		float box = smoothstep(1.15, 0.75, abs(p.x + 0.15)) * smoothstep(0.75, 0.4, abs(p.y - 0.45));
		c += vec3(1.0, 0.96, 0.9) * box * 2.6;
		// Duas réguas frias, compridas, uma de cada lado.
		float left = smoothstep(0.16, 0.06, abs(p.x + 2.3)) * smoothstep(3.2, 2.0, abs(p.y));
		float right = smoothstep(0.16, 0.06, abs(p.x - 2.1)) * smoothstep(3.2, 2.0, abs(p.y));
		c += vec3(0.55, 0.72, 1.0) * (left + right) * 4.0;
	}
	// Um rebatedor quente na frente, baixo, e um frio atrás: é o que desenha as quinas.
	float az = atan(d.x, d.z);
	float low = smoothstep(0.42, 0.12, abs(d.y - 0.18));
	c += vec3(1.0, 0.86, 0.68) * low * smoothstep(0.75, 0.25, abs(az + 0.5)) * 1.1;
	c += vec3(0.4, 0.58, 1.0) * low * smoothstep(0.6, 0.2, abs(abs(az) - 2.75)) * 1.4;
	COLOR = c;
}";

	/// <summary>
	/// A pintura da caixa. O modelo vem sem textura desenhada, só com a quina
	/// e a sombra gravadas nos vértices; aqui a peça ganha matéria: tinta
	/// com verniz por cima (o brilho de carro), relevo fino lido pelos três
	/// lados (casca de laranja na tinta, escovado no aço e no latão), poeira
	/// nas frestas e no pé, e a tinta comida nas quinas mostrando o metal.
	/// </summary>
	private const string CrateCode = @"
shader_type spatial;
uniform vec3 base : source_color = vec3(0.1);
uniform vec3 bare : source_color = vec3(0.6);
uniform float metallic = 0.5;
uniform float roughness = 0.45;
uniform float lift = 0.0;
uniform float coat = 0.0;
uniform float brushed = 0.0;
uniform float bump = 0.3;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap;
varying vec3 at;
varying vec3 facing;
void vertex() {
	at = VERTEX;
	facing = NORMAL;
}
// O grão lido pelos três lados (o modelo não tem mapa de textura).
float tri(vec3 p, vec3 w, float scale) {
	return texture(grain, p.zy * scale).r * w.x + texture(grain, p.xz * scale).r * w.y + texture(grain, p.xy * scale).r * w.z;
}
// O relevo fino, lido pelos três lados e somado à normal da peça.
vec3 bumped(vec3 p, vec3 n, vec3 w, vec2 scale, float strength) {
	vec2 tx = (texture(relief, p.zy * scale).xy * 2.0 - 1.0) * strength;
	vec2 ty = (texture(relief, p.xz * scale).xy * 2.0 - 1.0) * strength;
	vec2 tz = (texture(relief, p.xy * scale).xy * 2.0 - 1.0) * strength;
	vec3 nx = vec3(tx + n.zy, n.x);
	vec3 ny = vec3(ty + n.xz, n.y);
	vec3 nz = vec3(tz + n.xy, n.z);
	return normalize(nx.zyx * w.x + ny.xzy * w.y + nz.xyz * w.z);
}
void fragment() {
	vec3 n = normalize(facing);
	vec3 w = pow(abs(n), vec3(4.0));
	w /= (w.x + w.y + w.z);
	float edge = COLOR.r;    // quina: onde a tinta gasta
	float shade = COLOR.g;   // sombra: fresta e canto fechado
	float blotch = tri(at, w, 0.7);
	float mid = tri(at, w, 2.6);
	float fine = tri(at, w, 8.0);
	float streak = texture(grain, vec2(at.x * 0.6 + at.z * 0.37, at.y * 9.0 + at.z * 4.0)).r;
	float height = clamp((at.y + lift) / 0.85, 0.0, 1.0);

	// A tinta: um pouco mais clara para cima, com manchas largas de tom.
	vec3 paint = base * (0.8 + 0.45 * (height * 0.5 + blotch * 0.35));
	// Poeira e fuligem: mora nas frestas e sobe pelo pé da caixa.
	float grime = clamp(shade * 0.85 + (1.0 - height) * 0.4 * mid, 0.0, 1.0) * smoothstep(0.3, 0.72, mid + shade * 0.45);
	paint = mix(paint, vec3(0.04, 0.036, 0.033), grime * 0.38);
	paint = mix(paint, base * 0.08, shade * 0.55);
	// Um fio de luz na quina viva: a tinta afina ali.
	paint = mix(paint, min(base * 1.8 + 0.012, vec3(1.0)), smoothstep(0.15, 0.7, edge) * 0.3);

	// O gasto: a tinta comida nas quinas (de borda irregular) e uns riscos finos.
	float chipped = smoothstep(0.5, 0.88, edge + (fine - 0.5) * 0.55) * smoothstep(0.36, 0.66, mid);
	float scratch = smoothstep(0.78, 0.81, streak) * smoothstep(0.55, 0.72, blotch) * 0.45;
	float worn = clamp(max(chipped, scratch), 0.0, 1.0);

	ALBEDO = mix(paint, bare, worn);
	METALLIC = mix(metallic, 1.0, worn);
	ROUGHNESS = clamp(roughness + (blotch - 0.5) * 0.2 + (fine - 0.5) * 0.08 + grime * 0.3 - worn * 0.12, 0.05, 1.0);
	CLEARCOAT = coat * (1.0 - worn) * (1.0 - grime * 0.85);
	CLEARCOAT_ROUGHNESS = 0.07 + 0.22 * blotch;
	AO = 1.0 - shade * 0.8;
	AO_LIGHT_AFFECT = 0.7;

	// Escovado: o relevo estica num sentido só.
	vec2 scale = mix(vec2(26.0), vec2(90.0, 2.5), brushed);
	vec3 rough_n = bumped(at, n, w, scale, bump * (1.0 + worn));
	NORMAL = normalize(mat3(VIEW_MATRIX) * (mat3(MODEL_MATRIX) * rough_n));
}";

	/// <summary>
	/// O piso: lajes escuras e polidas (é nelas que a caixa e a luz se
	/// espelham), com junta chanfrada, manchas de polimento e, em volta da
	/// caixa, o **pedestal** — anéis e marcas gravados que acendem na cor da
	/// luz da caixa, enchem durante a carga e disparam uma onda na abertura.
	/// </summary>
	private const string FloorCode = @"
shader_type spatial;
// Sem a luz do céu de estúdio: o piso é escuro, e o que aparece nele são as
// luzes do palco e o reflexo da caixa.
render_mode ambient_light_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform sampler2D relief : repeat_enable, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float glow = 0.3;
uniform float charge = 0.0;
uniform float wave = 10.0;
uniform float spin = 0.0;
varying vec3 world;
void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}
void fragment() {
	// Lajes de 2,2 m, com a caixa no meio de uma.
	vec2 uv = world.xz / 2.2 + 0.5;
	vec2 cell = floor(uv);
	vec2 f = fract(uv);
	vec2 side = min(f, 1.0 - f);
	float d = min(side.x, side.y);
	float seam = smoothstep(0.0, 0.008, d);
	float bevel = smoothstep(0.022, 0.0, d);
	float wide = texture(grain, world.xz * 0.19).r;
	float mid = texture(grain, world.xz * 1.1 + 7.0).r;
	float fine = texture(grain, world.xz * 5.0).r;

	float r = length(world.xz);
	float a = atan(world.z, world.x);
	float turn = a / 6.2832;
	// O pedestal: dois anéis finos, uma coroa de marcas entre eles e três arcos largos por fora.
	float ring1 = smoothstep(0.011, 0.004, abs(r - 1.3));
	float ring2 = smoothstep(0.007, 0.002, abs(r - 1.66));
	float marks = smoothstep(0.075, 0.055, abs(r - 1.48)) * step(fract(turn * 60.0 + spin * 0.6), 0.34);
	float arcs = smoothstep(0.02, 0.008, abs(r - 1.9)) * step(fract(turn * 3.0 - spin * 0.25), 0.7);
	// A carga enche a coroa em volta, a partir de trás.
	float lit = step(fract(turn + 0.25), charge);
	float carved = clamp(ring1 + ring2 + marks + arcs, 0.0, 1.0);

	vec3 slab = vec3(0.03, 0.034, 0.045) * (0.8 + 0.4 * hash(cell)) * (0.7 + 0.6 * wide);
	ALBEDO = mix(vec3(0.003), slab, seam) * (1.0 - carved * 0.85);
	METALLIC = 0.0;
	SPECULAR = 0.6;
	float polish = 0.09 + 0.26 * smoothstep(0.38, 0.72, mid) + 0.08 * fine + 0.12 * hash(cell + 3.0);
	ROUGHNESS = clamp(mix(0.9, polish, seam), 0.04, 1.0);

	// O relevo: o grão do polimento e o chanfro da junta.
	vec2 micro = (texture(relief, world.xz * 9.0).xy * 2.0 - 1.0) * 0.012;
	vec2 out_ = side.x < side.y ? vec2(f.x < 0.5 ? 1.0 : -1.0, 0.0) : vec2(0.0, f.y < 0.5 ? 1.0 : -1.0);
	vec3 up = normalize(vec3(micro.x + out_.x * bevel * 0.22, 1.0, micro.y + out_.y * bevel * 0.22));
	NORMAL = normalize(mat3(VIEW_MATRIX) * up);

	// A onda da abertura: um anel de luz que corre pelo piso e some.
	float front = wave * 7.0;
	float ripple = smoothstep(0.5, 0.0, abs(r - front)) * exp(-wave * 2.2) * step(0.9, r);
	float engraved = ring1 * 1.2 + ring2 * 0.7 + marks * (0.3 + 1.6 * lit) + arcs * 0.45;
	EMISSION = tint.rgb * (engraved * glow + carved * ripple * 6.0 + ripple * 0.5);
}";

	/// <summary>A parede do fundo: placas de aço escuro com nervuras e filetes
	/// de luz, que tomam a cor do prêmio na abertura. Fica fora de foco.</summary>
	private const string WallCode = @"
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(0.3, 0.55, 1.0, 1.0);
uniform float glow = 1.0;
float hash(float n) {
	return fract(sin(n * 91.7) * 43758.5453);
}
void fragment() {
	vec2 p = vec2(UV.x * 34.0, (1.0 - UV.y) * 12.0);   // em metros
	float id = floor(p.x / 2.3);
	float slab = fract(p.x / 2.3);
	float seam = smoothstep(0.0, 0.02, min(slab, 1.0 - slab)) * smoothstep(0.0, 0.04, abs(fract(p.y / 3.1) - 0.5) * 2.0);
	// Nervuras verticais finas dentro de cada placa.
	float rib = 0.82 + 0.18 * smoothstep(0.35, 0.5, abs(fract(slab * 6.0) - 0.5));
	float g = texture(grain, p * 0.11).r;
	vec3 steel = vec3(0.038, 0.046, 0.066) * (0.6 + 0.8 * g) * (0.7 + 0.6 * hash(id)) * rib;
	ALBEDO = mix(vec3(0.002), steel, seam);
	METALLIC = 0.7;
	ROUGHNESS = 0.38 + 0.4 * g;
	// Um filete de luz no meio de algumas placas.
	float strip = smoothstep(0.03, 0.0, abs(slab - 0.5)) * step(0.5, hash(id + 7.0)) * smoothstep(0.8, 1.8, p.y) * smoothstep(7.5, 4.5, p.y);
	EMISSION = tint.rgb * strip * glow;
}";

	/// <summary>O lobo do logotipo: aceso, com o miolo mais forte que a beira
	/// (lê-se a silhueta em vez de um borrão branco) e uma faixa de luz que
	/// passa por ele de tempos em tempos.</summary>
	private const string LogoCode = @"
shader_type spatial;
render_mode unshaded, shadows_disabled;
uniform sampler2D mask : filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float energy = 2.0;
void fragment() {
	float shape = texture(mask, UV).a;
	float sweep = smoothstep(0.18, 0.0, abs(fract(TIME * 0.22) * 2.4 - 0.7 - (UV.x * 0.7 + (1.0 - UV.y) * 0.5)));
	float body = 0.55 + 0.45 * smoothstep(0.75, 0.2, length(UV - vec2(0.5, 0.45)));
	ALBEDO = mix(tint.rgb, vec3(1.0), 0.18 + 0.5 * sweep) * energy * (body + 0.9 * sweep);
	ALPHA = shape;
}";

	/// <summary>O miolo da caixa (o que se vê com a tampa aberta): luz viva,
	/// não uma chapa branca — o grão corre em duas camadas e faz veios mais
	/// quentes e mais frios, e a luz cai para as beiras.</summary>
	private const string CoreCode = @"
shader_type spatial;
render_mode unshaded, shadows_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float energy = 1.0;
varying vec3 at;
void vertex() {
	at = VERTEX;
}
void fragment() {
	float one = texture(grain, at.xz * 0.8 + vec2(TIME * 0.05, TIME * 0.03)).r;
	float two = texture(grain, at.xz * 1.9 - vec2(TIME * 0.07, -TIME * 0.04)).r;
	float veins = smoothstep(0.2, 0.85, one * 0.6 + two * 0.6);
	float middle = 1.0 - smoothstep(0.1, 0.62, length(at.xz / vec2(0.55, 0.42)));
	vec3 hot = mix(tint.rgb, vec3(1.0), 0.55 * veins * middle);
	ALBEDO = hot * energy * (0.3 + 1.5 * veins * veins) * (0.45 + 0.9 * middle);
}";

	/// <summary>O feixe: colunas de luz que sobem, desenhadas com o grão
	/// correndo para cima (duas camadas em velocidades diferentes), macio nas
	/// beiras e mais forte no pé.</summary>
	private const string BeamCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 1.0;
uniform float height = 7.0;
uniform float speed = 1.0;
varying float up;
varying float around;
void vertex() {
	up = VERTEX.y / height + 0.5;
	around = atan(VERTEX.x, VERTEX.z) / 6.2832;
}
void fragment() {
	// Riscos compridos que sobem e giram devagar, e um grão mais fino por cima.
	float long_ = texture(grain, vec2(around * 3.0 + TIME * 0.03 * speed, up * 0.55 - TIME * 0.38 * speed)).r;
	float thin = texture(grain, vec2(around * 8.0 - TIME * 0.05 * speed, up * 1.7 - TIME * 0.9 * speed)).r;
	float streaks = smoothstep(0.3, 0.78, long_ * 0.62 + thin * 0.5);
	float fade = pow(clamp(1.0 - up, 0.0, 1.0), 1.7) * smoothstep(0.0, 0.03, up);
	float soft = pow(abs(dot(normalize(NORMAL), normalize(VIEW))), 1.6);
	ALBEDO = tint.rgb * power * (0.35 + 1.1 * streaks);
	ALPHA = clamp(fade * soft, 0.0, 1.0);
}";

	/// <summary>Os raios atrás da caixa: dois leques girando em sentidos
	/// opostos, quebrados pelo grão (cada raio com o seu comprimento).</summary>
	private const string RaysCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
uniform float turn = 0.0;
void fragment() {
	vec2 p = UV - vec2(0.5);
	float r = length(p) * 2.0;
	float a = atan(p.y, p.x) / 6.2832;
	float one = texture(grain, vec2(a * 4.0 + turn * 0.04, 0.37)).r;
	float two = texture(grain, vec2(a * 9.0 - turn * 0.07, 0.71)).r;
	float rays = smoothstep(0.42, 0.8, one) * 0.9 + smoothstep(0.5, 0.85, two) * 0.5;
	// Cada raio alcança uma distância diferente.
	float reach = 0.55 + 0.45 * one;
	float fall = smoothstep(reach, 0.0, r);
	float core = exp(-r * r * 16.0);
	// Some antes de chegar ao chão: sem isto o leque acabava numa linha reta no horizonte.
	float above = smoothstep(0.62, 0.48, UV.y);
	ALBEDO = tint.rgb * power;
	ALPHA = clamp((rays * fall * fall * 0.7 + core * 0.3) * above, 0.0, 1.0);
}";

	private const string RingCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
uniform float radius = 0.0;
void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	float ring = smoothstep(0.05, 0.0, abs(r - radius)) + smoothstep(0.3, 0.0, radius - r) * step(r, radius) * 0.3;
	ALBEDO = tint.rgb * power;
	ALPHA = clamp(ring * (1.0 - radius), 0.0, 1.0);
}";

	/// <summary>A luz da caixa no piso: uma poça redonda e, vindo para a
	/// câmera, o reflexo comprido do feixe (piso polido reflete a coluna de luz).</summary>
	private const string PoolCode = @"
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float power = 0.0;
uniform float streak = 0.0;
void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	float pool = exp(-r * r * 5.0);
	float mirror = exp(-p.x * p.x * 90.0) * smoothstep(0.0, 0.25, p.y) * smoothstep(1.0, 0.3, p.y);
	ALBEDO = tint.rgb * power;
	ALPHA = clamp(pool + mirror * streak - 0.007, 0.0, 1.0);
}";

	/// <summary>A onda de choque no ar: um anel que entorta o que está atrás
	/// dele (lê a tela e desloca), com um fio de luz na frente da onda.</summary>
	private const string ShockCode = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, depth_test_disabled;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
uniform vec4 tint : source_color = vec4(1.0);
uniform float radius = 0.0;
uniform float power = 0.0;
void fragment() {
	vec2 p = (UV - vec2(0.5)) * 2.0;
	float r = length(p);
	float band = smoothstep(0.16, 0.0, abs(r - radius));
	vec2 push = normalize(p + vec2(0.0001)) * band * power * 0.035;
	vec3 behind = texture(screen, SCREEN_UV - push).rgb;
	float rim = smoothstep(0.03, 0.0, abs(r - radius)) * power;
	ALBEDO = behind + tint.rgb * rim * 1.6;
	ALPHA = clamp(band * step(0.001, power), 0.0, 1.0);
}";

	/// <summary>Por cima do palco: as beiras da tela escurecem (o olho vai
	/// para a caixa) e um grão fino de filme mexe a imagem.</summary>
	private const string VignetteCode = @"
shader_type canvas_item;
uniform float strength = 0.55;
float hash(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}
void fragment() {
	vec2 p = UV - vec2(0.5);
	float edge = smoothstep(0.35, 0.95, length(p * vec2(1.15, 1.35)));
	float grain = hash(UV * 913.0 + fract(TIME) * 17.0);
	COLOR = vec4(vec3(0.0), clamp(edge * strength + (grain - 0.5) * 0.03, 0.0, 1.0));
}";
}
