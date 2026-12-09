// O chão da área de gelo e a marca da bola (IceFx.cs; Jhon, 07/12: "deve exibir
// uma área circular onde está congelado, igual a Mei"). Num plano deitado do
// tamanho do círculo.
//
// aviso: 0 a 1 nos 2 s antes de congelar — a borda gira, e a geada vem de fora
// para dentro, fechando em quem ficou. congelado: 0 a 1, o chão virou gelo
// (facetas, trincas, brilho). some: 0 a 1, tudo derrete.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform float aviso : hint_range(0.0, 1.0) = 0.0;
uniform float congelado : hint_range(0.0, 1.0) = 0.0;
uniform float some : hint_range(0.0, 1.0) = 0.0;
uniform float raio = 6.0;
uniform vec3 cor : source_color = vec3(0.55, 0.85, 1.0);
uniform vec3 fundo : source_color = vec3(0.12, 0.45, 0.95);

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float ang = atan(p.y, p.x);
	float px = 1.0 / raio;                       // 1 m em unidades do círculo

	// A borda: um fio aceso, com um halo para dentro.
	float fio = 1.0 - smoothstep(0.0, 0.035 * px * 6.0, abs(r - (1.0 - 0.05 * px * 6.0)));
	float halo = smoothstep(0.72, 1.0, r) * (1.0 - smoothstep(0.985, 1.0, r));
	// No aviso, traços giram junto da borda: é um alerta, não um enfeite.
	float tracos = step(0.0, sin(ang * 18.0 + TIME * 2.4)) * (1.0 - smoothstep(0.0, 0.02, abs(r - 0.9)));

	// A geada do aviso fecha de fora para dentro.
	float frente = 1.0 - aviso;
	float geada = smoothstep(frente - 0.06, frente + 0.02, r + 0.05 * (gelo_ruido(p * 9.0) - 0.5));
	float crista = (1.0 - smoothstep(0.0, 0.05, abs(r - frente))) * step(0.001, aviso) * (1.0 - congelado);

	vec3 f = gelo_facetas(p * raio * 1.15);
	float trinca = 1.0 - smoothstep(0.0, 0.05, f.y);
	vec3 fino = gelo_facetas(p * raio * 3.4 + 11.0);
	float trinca_fina = (1.0 - smoothstep(0.0, 0.04, fino.y)) * 0.45;
	float faisca = step(0.985, gelo_hash2(floor(p * raio * 9.0) + floor(TIME * 7.0)).x);

	float gelo = mix(geada * 0.6, 1.0, congelado);
	vec3 chao = mix(fundo, cor, 0.35 + 0.65 * f.z) * (0.55 + 0.45 * gelo);
	chao = mix(chao, vec3(1.0), clamp(trinca * (0.35 + 0.65 * congelado) + trinca_fina * congelado, 0.0, 1.0));
	chao += vec3(1.6) * faisca * congelado;

	float a = gelo * mix(0.3, 0.62, congelado) * (0.75 + 0.25 * f.z);
	a += trinca * gelo * 0.25;
	vec3 luz = cor * 2.2;                         // passa de 1: o glow do mapa faz o halo
	vec3 saida = chao;
	float linhas = clamp(fio + 0.55 * halo * (0.5 + 0.5 * congelado) + crista + tracos * (1.0 - congelado) * 0.8, 0.0, 1.0);
	saida = mix(saida, luz, linhas);
	a = max(a, linhas * 0.95);

	a *= 1.0 - smoothstep(0.992, 1.0, r);
	ALBEDO = saida;
	ALPHA = a * (1.0 - some);
}
