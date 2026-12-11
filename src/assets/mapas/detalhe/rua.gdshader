// O asfalto da rua de um mapa de cidade (a Cidade, dez/2026): uma chapa só, grande, por baixo de tudo.
//
// O grão, o relevo e a aspereza vêm da camada de asfalto das texturas de fotografia (tools/mapas/foto_texturas.py),
// lida em duas escalas para a repetição não aparecer; por cima, o que uma rua tem e uma textura repetida não: manchas
// largas (o remendo mais claro, a mancha de óleo mais escura), poças rasas que refletem o céu, e a faixa tracejada
// no eixo da avenida, gasta. Tudo pelo lugar no mundo (x, z): não depende da UV da chapa.
//
// Para regular, no material da cena (`M_chao`): `cor` (o tom do asfalto), `pocas` (quanto do chão é poça; 0 tira),
// `manchas`, e a faixa (`faixa_de`, `faixa_ate`: as pontas dela no mundo; iguais = sem faixa).
shader_type spatial;

uniform sampler2DArray foto_c : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray foto_n : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray foto_a : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
/** A camada de asfalto nas texturas de fotografia e quantos metros ela cobre. */
uniform float camada = 0.0;
uniform float metros = 3.4;
uniform vec3 cor : source_color = vec3(0.33, 0.32, 0.34);
/** Quanto a variação de cor da fotografia aparece. */
uniform float foto_cor : hint_range(0.0, 1.5) = 0.5;
uniform float relevo : hint_range(0.0, 2.0) = 1.0;
uniform float manchas : hint_range(0.0, 2.0) = 1.0;
/** Quanto do chão é poça (0 = seco). */
uniform float pocas : hint_range(0.0, 1.0) = 0.22;
/** A faixa tracejada: de um ponto a outro (x, z), largura, e o tamanho do traço e do vão. */
uniform vec2 faixa_de = vec2(0.0);
uniform vec2 faixa_ate = vec2(0.0);
uniform float faixa_largura = 0.16;
uniform vec2 faixa_traco = vec2(3.0, 4.5);
uniform vec3 faixa_cor : source_color = vec3(0.78, 0.74, 0.62);

varying vec3 pos_mundo;

void vertex() {
	pos_mundo = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 chao = pos_mundo.xz;
	vec3 u1 = vec3(chao / metros, camada);
	vec3 u2 = vec3(chao.yx / (metros * 2.7) + 0.37, camada);
	vec3 variacao = pow(max((texture(foto_c, u1).rgb * 0.6 + texture(foto_c, u2).rgb * 0.4) * 2.0, vec3(0.0)), vec3(2.2));
	vec3 tn = texture(foto_n, u1).rgb;
	vec3 arm = texture(foto_a, u1).rgb;

	// as manchas largas: o remendo, o trecho mais gasto, o óleo
	float larga = texture(macro, chao / 41.0).r * 0.6 + texture(macro, chao / 13.0 + 0.21).g * 0.4;
	float media = texture(macro, chao / 6.3 + 0.53).r;
	vec3 base = cor * mix(vec3(1.0), variacao, foto_cor) * (1.0 + (larga - 0.5) * 0.5 * manchas);
	float oleo = smoothstep(0.66, 0.8, media) * smoothstep(0.45, 0.6, larga) * manchas;
	base *= 1.0 - 0.3 * oleo;
	float aspereza = clamp(arm.g * 1.05 - 0.25 * oleo, 0.1, 1.0);

	// a faixa tracejada no eixo da avenida, gasta pelas manchas
	vec2 eixo = faixa_ate - faixa_de;
	float comprimento = length(eixo);
	if (comprimento > 0.1) {
		vec2 dir = eixo / comprimento;
		vec2 rel = chao - faixa_de;
		float ao_longo = dot(rel, dir);
		float de_lado = abs(dot(rel, vec2(-dir.y, dir.x)));
		float traco = step(0.0, ao_longo) * step(ao_longo, comprimento) * step(mod(ao_longo, faixa_traco.x + faixa_traco.y), faixa_traco.x);
		float tinta = traco * smoothstep(faixa_largura * 0.5, faixa_largura * 0.5 - 0.015, de_lado);
		tinta *= smoothstep(0.30, 0.52, texture(macro, chao / 1.7).g + arm.g * 0.25);
		base = mix(base, faixa_cor * (0.8 + 0.2 * variacao.g), tinta * 0.85);
		aspereza = mix(aspereza, 0.6, tinta * 0.6);
	}

	// as poças: onde o ruído largo passa do limiar. A borda é só asfalto molhado (escuro, liso pela metade)
	float agua = texture(macro, chao / 17.0 + 0.71).g * 0.65 + texture(macro, chao / 4.1).r * 0.35;
	float limiar = 1.0 - pocas * 0.62;
	float molhado = smoothstep(limiar - 0.10, limiar, agua) * step(0.001, pocas);
	float poca = smoothstep(limiar, limiar + 0.035, agua) * step(0.001, pocas);
	base *= mix(1.0, 0.62, molhado);
	aspereza = mix(mix(aspereza, 0.4, molhado), 0.12, poca);

	ALBEDO = base * mix(1.0, 0.75, poca);
	ROUGHNESS = aspereza;
	SPECULAR = mix(0.5, 0.65, poca);
	AO = mix(arm.r, 1.0, poca);
	AO_LIGHT_AFFECT = 0.3;
	vec3 n = normalize(vec3((tn.r * 2.0 - 1.0) * relevo, 1.0, -(tn.g * 2.0 - 1.0) * relevo));
	n = normalize(mix(n, vec3(0.0, 1.0, 0.0), poca));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
