// As contas do fogo (FireFx.cs): ruído suave e fBm para as chamas, e a rampa de cor do fogo — do branco
// amarelado do miolo ao laranja, ao vermelho e ao escuro da ponta. "inimigo" 1 puxa tudo para o carmim
// (o fogo de quem é do outro time, como o gelo do inimigo sai avermelhado).

float fogo_hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float fogo_ruido(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = fogo_hash(i), b = fogo_hash(i + vec2(1.0, 0.0));
	float c = fogo_hash(i + vec2(0.0, 1.0)), d = fogo_hash(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fogo_fbm(vec2 p) {
	float soma = 0.0, amp = 0.55;
	for (int k = 0; k < 5; k++) {
		soma += amp * fogo_ruido(p);
		p = p * 2.03 + vec2(1.7, 9.2);
		amp *= 0.5;
	}
	return soma;
}

// A cor do fogo pelo calor (0 frio, 1 o miolo branco).
vec3 fogo_rampa(float calor, float inimigo) {
	vec3 escuro = mix(vec3(0.35, 0.04, 0.01), vec3(0.32, 0.0, 0.06), inimigo);
	vec3 vermelho = mix(vec3(0.95, 0.18, 0.02), vec3(0.92, 0.04, 0.10), inimigo);
	vec3 laranja = mix(vec3(1.0, 0.50, 0.06), vec3(1.0, 0.22, 0.12), inimigo);
	vec3 amarelo = mix(vec3(1.0, 0.86, 0.38), vec3(1.0, 0.62, 0.50), inimigo);
	vec3 branco = vec3(1.0, 0.97, 0.88);
	vec3 c = mix(escuro, vermelho, smoothstep(0.0, 0.3, calor));
	c = mix(c, laranja, smoothstep(0.25, 0.55, calor));
	c = mix(c, amarelo, smoothstep(0.5, 0.8, calor));
	return mix(c, branco, smoothstep(0.82, 1.0, calor));
}

// O quadrado da partícula sempre de frente para a câmera, girando com o ângulo dela.
#define FOGO_DE_FRENTE \
	float gira = INSTANCE_CUSTOM.x; \
	vec3 escala = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), 1.0); \
	float c_ = cos(gira), s_ = sin(gira); \
	vec4 x_ = INV_VIEW_MATRIX[0] * c_ + INV_VIEW_MATRIX[1] * s_; \
	vec4 y_ = INV_VIEW_MATRIX[1] * c_ - INV_VIEW_MATRIX[0] * s_; \
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(x_ * escala.x, y_ * escala.y, INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);

// ------------------------------------------------------------ o fogo simulado
// As folhas de quadros (fogo_folha_chama.png, fogo_folha_estouro.png; tools/lobo/fogo/chamas.py): fogo
// simulado no Blender, 8 × 8 quadros. Jhon, 12/12: as chamas desenhadas com ruído "parecem umas formas
// mexendo". Em cada quadro, R é o calor (a cor sai dele, pela rampa), G o quanto o fogo e a fumaça tapam o
// que está atrás e B só a fumaça.
const float FOGO_QUADROS = 64.0;

vec3 fogo_quadro(sampler2D folha, vec2 uv, float quadro) {
	float k = mod(quadro, FOGO_QUADROS);
	vec2 celula = vec2(mod(k, 8.0), floor(k / 8.0));
	// (um fio para dentro da célula: o quadro vizinho não vaza)
	return texture(folha, (celula + clamp(uv, 0.006, 0.994)) * 0.125).rgb;
}

// O quadro no instante pedido, misturado com o seguinte (o fogo anda liso mesmo com poucos quadros). Em
// laço o último quadro emenda no primeiro; sem laço, para no último.
vec3 fogo_folha(sampler2D folha, vec2 uv, float quadro, bool laco) {
	float a = floor(quadro);
	float b = laco ? a + 1.0 : min(a + 1.0, FOGO_QUADROS - 1.0);
	a = laco ? a : min(a, FOGO_QUADROS - 1.0);
	return mix(fogo_quadro(folha, uv, a), fogo_quadro(folha, uv, b), quadro - floor(quadro));
}

// A cor de um ponto do fogo simulado, já vezes o alfa (pré-multiplicado), e o quanto ele tapa (em .a).
// "esfria" (0 a 1) tira calor: a chama avermelha e se desfaz das beiras para o miolo, como quem apaga.
// "forca" é o brilho do miolo; "cobre", o quanto o corpo do fogo esconde o fundo; "fumaca", o quanto a
// fuligem que sobra da chama aparece (escura, por cima da cena).
vec4 fogo_pintar(vec3 amostra, float esfria, float forca, float cobre, float fumaca, float inimigo) {
	float calor = clamp(amostra.r * 1.45 - esfria, 0.0, 1.0);
	float aceso = smoothstep(0.0, 0.1, calor);
	// O corpo da chama fica no vermelho e no laranja, e só o miolo grosso sobe ao amarelo e ao branco (a
	// rampa é em luz linear: com o calor direto nela, a chama inteira saía amarelo claro, cor de pêssego
	// num chão claro).
	float quente = calor * calor;
	vec3 cor = fogo_rampa(0.07 + 0.93 * quente, inimigo) * mix(1.0, forca, quente * quente);
	float fuligem = amostra.b * (1.0 - aceso) * (1.0 - clamp(esfria, 0.0, 1.0));
	// (onde há fogo ele tapa o fundo, até na beira fina: com a beira transparente, o vermelho dela somava
	// no chão claro e a chama ganhava um halo cor-de-rosa)
	float tapa = clamp(max(smoothstep(0.0, 0.45, amostra.g), 0.85) * aceso * cobre + fuligem * fumaca, 0.0, 1.0);
	return vec4(cor * aceso + vec3(0.05, 0.043, 0.038) * fuligem * fumaca, tapa);
}

// O cartão de uma chama: de pé no eixo Y do nó (a escala dele é a altura; a do X, a largura), virado em
// volta desse eixo para encarar a câmera. "puxa" (m, no mundo) leva a ponta para trás: o rastro.
#define FOGO_CARTAO(puxa_) \
	vec3 origem = MODEL_MATRIX[3].xyz; \
	vec3 eixo = MODEL_MATRIX[1].xyz; \
	float altura = max(length(eixo), 1e-5); \
	eixo /= altura; \
	float largura = length(MODEL_MATRIX[0].xyz); \
	vec3 para_camera = INV_VIEW_MATRIX[3].xyz - origem; \
	vec3 lado = cross(eixo, para_camera); \
	lado = length(lado) > 1e-4 ? normalize(lado) : normalize(cross(eixo, vec3(0.3, 0.1, 0.9))); \
	float h_ = VERTEX.y; \
	vec3 mundo = origem + lado * VERTEX.x * largura + eixo * h_ * altura + (puxa_) * h_ * h_; \
	VERTEX = (VIEW_MATRIX * vec4(mundo, 1.0)).xyz; \
	NORMAL = normalize((VIEW_MATRIX * vec4(cross(lado, eixo), 0.0)).xyz);

// O quanto falta para o fogo encostar no que está atrás dele (0 encostado, 1 a "macio_" metros ou mais): a
// chama some macia no chão e na parede, sem a linha reta de onde o cartão entra neles. No fragment, com a
// textura de profundidade em "fundo_".
#define FOGO_MACIO(fundo_, macio_) \
	clamp((VERTEX.z - (INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(fundo_, SCREEN_UV).r, 1.0)).z \
		/ (INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(fundo_, SCREEN_UV).r, 1.0)).w) / max(macio_, 1e-4), 0.0, 1.0)
