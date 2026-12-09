// Gelo sólido (IceFx.cs): o miolo da bola, as lascas que saltam do chão quando
// a área congela e os estilhaços do estouro. Cristal facetado, aceso por dentro.
shader_type spatial;
render_mode blend_mix, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform vec3 cor : source_color = vec3(0.55, 0.82, 1.0);
uniform vec3 brilho : source_color = vec3(0.2, 0.6, 1.0);
uniform float luz = 1.0;
uniform float opaco : hint_range(0.0, 1.0) = 0.9;
uniform float escala = 7.0;

varying vec3 no_modelo;

void vertex() {
	no_modelo = VERTEX;
}

void fragment() {
	vec3 f = gelo_facetas3(no_modelo * escala);
	float aresta = 1.0 - smoothstep(0.0, 0.08, f.y);
	float contorno = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
	ALBEDO = mix(cor * (0.55 + 0.45 * f.z), vec3(1.0), aresta * 0.7);
	ROUGHNESS = 0.08;
	SPECULAR = 0.9;
	EMISSION = brilho * luz * (0.35 + 1.3 * contorno + 0.7 * aresta);
	ALPHA = clamp(opaco + 0.3 * contorno, 0.0, 1.0);
}
