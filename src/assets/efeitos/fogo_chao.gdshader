// O chão de fogo (FireFx.cs: a ultimate do lobo de fogo; o uivo, pequeno, em volta dele): um disco no
// chão, de raio "raio". No aviso ("aviso" 0 a 1) acende o anel da borda e uma luz fecha de fora para
// dentro; aceso ("aceso" 0 a 1) o chão vira brasa — rachaduras de lava pulsando entre placas queimadas,
// com o calor mais forte no meio e na borda. "some" 0 a 1 apaga e esfria (as rachaduras ficam por último).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform float raio = 6.0;
uniform float aviso = 0.0;
uniform float aceso = 0.0;
// O mesmo que "aceso", no nome do disco do uivo (HowlFrostDisc, que serve aos dois poderes).
uniform float congelado = 0.0;
uniform float some = 0.0;
uniform float inimigo = 0.0;
uniform float brilho = 2.6;

// As rachaduras: a borda das células de Voronoi (0 na linha, 1 no meio da placa).
float rachas(vec2 p, out float placa) {
	vec2 i = floor(p), f = fract(p);
	float d1 = 8.0, d2 = 8.0;
	placa = 0.0;
	for (int y = -1; y <= 1; y++)
		for (int x = -1; x <= 1; x++) {
			vec2 g = vec2(float(x), float(y));
			vec2 o = vec2(fogo_hash(i + g), fogo_hash(i + g + 17.3));
			o = 0.5 + 0.4 * sin(o * 6.28 + TIME * 0.15);
			float d = length(g + o - f);
			if (d < d1) { d2 = d1; d1 = d; placa = fogo_hash(i + g + 3.1); }
			else if (d < d2) { d2 = d; }
		}
	return d2 - d1;
}

void fragment() {
	float aceso_ = max(aceso, congelado);
	vec2 p = (UV - 0.5) * 2.0 * raio;
	float r = length(p) / raio;
	if (r > 1.02) discard;
	float placa;
	float d = rachas(p * 0.9, placa);
	float fio = 1.0 - smoothstep(0.02, 0.16, d);
	float fino = 1.0 - smoothstep(0.0, 0.05, rachas(p * 2.3 + 11.0, placa));
	float pulso = 0.75 + 0.25 * sin(TIME * 4.0 + placa * 12.0 + r * 6.0);
	float n = fogo_fbm(p * 0.6 + vec2(TIME * 0.2, -TIME * 0.15));
	// O aviso: o anel aceso da borda e a frente de luz entrando.
	float anel = smoothstep(0.86, 0.97, r) * (1.0 - smoothstep(0.985, 1.02, r));
	float frente = smoothstep(1.0 - aviso, 1.0 - aviso + 0.06, r) * (1.0 - smoothstep(1.0 - aviso + 0.06, 1.0 - aviso + 0.25, r));
	// O chão aceso: a brasa nas rachaduras, as placas queimadas, o calor no meio e na borda.
	float calor = (fio * 0.9 + fino * 0.45) * pulso * (0.55 + 0.45 * n);
	calor *= 0.55 + 0.45 * max(1.0 - r * 1.2, smoothstep(0.75, 0.98, r));
	float acende = aceso_ * (1.0 - some * 0.85);
	float lava = calor * acende * (1.0 - smoothstep(1.0, 1.02, r));
	float queimado = aceso_ * (0.75 + 0.25 * n) * (1.0 - smoothstep(0.95, 1.02, r)) * (1.0 - some);
	float luz = max(lava, (anel * 0.9 + frente * 0.7) * aviso * (1.0 - some) + anel * 0.6 * acende);
	vec3 cor = fogo_rampa(clamp(0.35 + luz * 0.7, 0.0, 1.0), inimigo) * brilho;
	vec3 carvao = vec3(0.035, 0.025, 0.02) * (0.7 + 0.6 * placa);
	ALBEDO = mix(carvao, cor, clamp(luz * 1.4, 0.0, 1.0));
	ALPHA = clamp(max(queimado * 0.82, luz), 0.0, 1.0);
}
