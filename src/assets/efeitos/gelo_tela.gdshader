// A geada na tela de quem foi pego (IceCrust.cs): cresce das bordas para o
// meio, em cristais. alcance: até onde ela chega (0,09 lento, 0,2 parado de
// vez). forca: 0 a 1, para entrar e derreter.
shader_type canvas_item;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform float alcance : hint_range(0.0, 1.0) = 0.25;
uniform float forca : hint_range(0.0, 1.0) = 1.0;
uniform vec3 cor : source_color = vec3(0.78, 0.92, 1.0);

void fragment() {
	vec2 uv = UV;
	vec2 lado = min(uv, 1.0 - uv);
	float borda = min(lado.x, lado.y * 1.6);                  // a tela é mais larga que alta
	vec2 p = uv * vec2(16.0, 9.0);
	vec3 f = gelo_facetas(p * 1.6);
	float trinca = 1.0 - smoothstep(0.0, 0.05, f.y);
	float grao = gelo_ruido(p * 2.0) * 0.6 + gelo_ruido(p * 9.0) * 0.2;
	// Cada cristal chega até onde o número dele deixa: a borda da geada é em lascas.
	float d = borda + (f.z - 0.5) * 0.07 + (grao - 0.4) * 0.04;
	float geada = 1.0 - smoothstep(alcance * 0.2, alcance, d);
	float a = geada * (0.26 + 0.2 * f.z + 0.36 * trinca) + 0.035 * step(0.001, alcance);
	COLOR = vec4(mix(cor * (0.8 + 0.2 * f.z), vec3(1.0), trinca * 0.6), clamp(a, 0.0, 0.92) * forca);
}
