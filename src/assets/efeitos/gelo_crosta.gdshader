// A crosta de gelo em quem foi pego (IceCrust.cs; Jhon, 07/12: "os inimigos
// congelados devem ter uma crosta de gelo formada ao seu redor até ficarem
// normais"). Vai por cima de cada malha do corpo (material_overlay): uma casca
// de cristal facetado, com as arestas e o contorno acesos.
//
// cobertura: 0 nada, 1 o corpo todo — a crosta cresce em manchas ao pegar e
// derrete em manchas ao passar. parado: 0 lento (o corpo azulado de gelo, ainda
// se lê por baixo), 1 parado de vez (casca grossa, quase opaca). Jhon, 08/12:
// "os inimigos precisam ficar com aparência de congelados, azulados" — o lento
// era uma geada fina demais para se notar.
shader_type spatial;
render_mode blend_mix, cull_back, depth_draw_never, diffuse_burley, specular_schlick_ggx;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform float cobertura : hint_range(0.0, 1.0) = 1.0;
uniform float parado : hint_range(0.0, 1.0) = 0.0;
uniform vec3 cor : source_color = vec3(0.62, 0.86, 1.0);
uniform vec3 brilho : source_color = vec3(0.2, 0.6, 1.0);
// A cor de quem está só lento (o corpo azulado).
uniform vec3 lento : source_color = vec3(0.30, 0.62, 1.0);
uniform float escala = 13.0;

varying vec3 no_corpo;

void vertex() {
	// A crosta mede em metros, e a malha nem sempre: os bonecos vêm com o
	// esqueleto em centímetros e o nó em escala 0,01 (ou perto disso). Sem
	// esta conta cada cristal ficava com milímetros — menor que um pixel — e a
	// crosta virava um chuvisco de pontos piscando, pior ao derreter, quando
	// cada um acende na vez dele (Jhon, 08/12: "vejo muitos pontos piscando na
	// saída, tipo um chuvisco").
	float metro = max(length(MODEL_MATRIX[0].xyz), 0.0001);
	no_corpo = VERTEX * metro;
	// A casca tem espessura: mais grossa em quem está parado de vez.
	VERTEX += NORMAL * (0.007 + 0.011 * parado) * cobertura / metro;
}

void fragment() {
	vec3 f = gelo_facetas3(no_corpo * escala);
	float aresta = 1.0 - smoothstep(0.0, 0.07, f.y);
	// Onde a crosta já chegou: ela cresce cristal por cristal (cada placa tem
	// a vez dela) e derrete do mesmo jeito.
	vec3 placa = gelo_facetas3(no_corpo * 5.5 + vec3(7.3));
	float vez = placa.z * 0.85 + 0.05;
	float dentro = smoothstep(vez - 0.02, vez + 0.06, cobertura) * smoothstep(0.0, 0.05, placa.y + cobertura - vez);
	float borda = dentro * (1.0 - smoothstep(vez + 0.06, vez + 0.22, cobertura));
	float contorno = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);

	// Lento: um azul mais fundo (o corpo azulado). Parado: o gelo claro, quase branco.
	vec3 base = mix(lento, cor, parado);
	ALBEDO = mix(base * (0.62 + 0.38 * f.z), vec3(1.0), aresta * 0.75);
	ROUGHNESS = 0.1;
	SPECULAR = 0.9;
	EMISSION = brilho * (0.22 + 1.2 * contorno + 0.6 * aresta + 1.6 * borda) * mix(0.9, 1.0, parado);
	float a = mix(0.46, 0.62, parado) + 0.5 * contorno + mix(0.34, 0.38, parado) * aresta + 0.12 * f.z;
	ALPHA = clamp(a, 0.0, 0.96) * dentro;
}
