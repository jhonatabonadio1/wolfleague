// A bola de fogo (FireFx.cs): uma esfera de fogo vivo — o miolo quase branco quando visto de frente, a
// casca laranja e vermelha na borda, a superfície fervendo (o ruído corre e empurra os vértices) e a borda
// desfiada, sem contorno de esfera. Alfa pré-multiplicado: a bola cobre o que está atrás dela (num chão
// claro continua fogo, não um disco branco) e o miolo soma brilho. "forca" abaixo de 1 apaga a bola
// abrindo buracos no fogo (o fim do estouro), em vez de escurecê-la.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_back, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform float forca = 2.6;
uniform float inimigo = 0.0;
uniform float ferve = 0.08;
uniform float cobre = 0.85;

varying vec3 local;

void vertex() {
	local = VERTEX;
	float n = fogo_fbm(VERTEX.xy * 3.0 + VERTEX.zx * 2.0 + vec2(TIME * 2.3, -TIME * 1.7));
	VERTEX += NORMAL * (n - 0.45) * ferve * length(VERTEX);
}

void fragment() {
	float frente = abs(dot(NORMAL, VIEW));
	float n = fogo_fbm(local.xy * 5.0 + local.yz * 4.0 + vec2(TIME * 3.0, TIME * 2.2));
	float n2 = fogo_fbm(local.zx * 9.0 + local.xy * 6.0 - vec2(TIME * 4.1, TIME * 3.3));
	float calor = clamp(pow(frente, 1.5) * 0.8 + n * 0.4 - 0.08, 0.0, 1.0);
	// A borda desfia em línguas, e apagando (forca < 1) o fogo se abre em buracos do frio para o quente.
	float borda = smoothstep(0.05, 0.4, frente + (n2 - 0.5) * 0.45);
	float apaga = 1.0 - clamp(forca, 0.0, 1.0);
	float vivo = smoothstep(apaga * 1.1 - 0.1, apaga * 1.1 + 0.1, calor * 0.6 + n2 * 0.5);
	float a = clamp(borda * vivo, 0.0, 1.0);
	vec3 cor = fogo_rampa(calor, inimigo) * mix(1.2, max(forca, 1.2), calor * calor);
	ALBEDO = cor * a;
	ALPHA = a * cobre;
}
