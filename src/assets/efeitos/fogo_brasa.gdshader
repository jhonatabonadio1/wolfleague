// Uma brasa (FireFx.cs): a fagulha que salta do fogo e sobe, piscando e apagando no fim da vida. O risco
// dela segue para onde ela vai (a partícula vem com o Y virado para a velocidade): depressa é um traço,
// devagar um ponto. "estica" é o comprimento do traço em vezes a largura.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform float forca = 4.0;
uniform float inimigo = 0.0;
uniform float estica = 1.0;

varying float vida;
varying float qual;

void vertex() {
	vida = INSTANCE_CUSTOM.y;
	qual = fract(float(INSTANCE_ID) * 0.61803);
	vec3 origem = MODEL_MATRIX[3].xyz;
	float tamanho = length(MODEL_MATRIX[0].xyz);
	vec3 para_camera = normalize(INV_VIEW_MATRIX[3].xyz - origem);
	vec3 rumo = MODEL_MATRIX[1].xyz / max(length(MODEL_MATRIX[1].xyz), 1e-5);
	vec3 lado = cross(rumo, para_camera);
	// (vindo de frente para a câmera não há traço: um ponto)
	float de_lado = length(lado);
	lado = de_lado > 1e-3 ? lado / de_lado : INV_VIEW_MATRIX[0].xyz;
	float traco = mix(1.0, estica, smoothstep(0.1, 0.6, de_lado));
	vec3 mundo = origem + (lado * VERTEX.x + rumo * VERTEX.y * traco) * tamanho;
	VERTEX = (VIEW_MATRIX * vec4(mundo, 1.0)).xyz;
	NORMAL = (VIEW_MATRIX * vec4(para_camera, 0.0)).xyz;
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	// O miolo fino e claro, e um halo curto em volta.
	float ponto = exp(-dot(p, p) * 9.0) + 0.6 * exp(-p.x * p.x * 60.0 - p.y * p.y * 5.0);
	float pisca = 0.65 + 0.35 * sin(TIME * (18.0 + qual * 20.0) + qual * 40.0);
	float calor = clamp(1.0 - vida * 1.1, 0.0, 1.0);
	float some = smoothstep(0.0, 0.05, vida) * (1.0 - smoothstep(0.6, 1.0, vida));
	ALBEDO = fogo_rampa(0.45 + 0.5 * calor, inimigo) * forca * pisca * COLOR.rgb;
	ALPHA = clamp(ponto * some * COLOR.a, 0.0, 1.0);
}
