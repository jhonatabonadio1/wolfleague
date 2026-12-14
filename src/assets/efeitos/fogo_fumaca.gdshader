// A fumaça do fogo (FireFx.cs): um tufo escuro e macio que sobe, cresce e se desfaz. Mistura por cima da
// cena (não soma luz): é o que dá peso ao fogo contra o céu claro.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform vec3 cor : source_color = vec3(0.17, 0.15, 0.14);
uniform float densidade = 0.55;

varying float vida;
varying float qual;

void vertex() {
	vida = INSTANCE_CUSTOM.y;
	qual = fract(float(INSTANCE_ID) * 0.61803);
	FOGO_DE_FRENTE
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float n = fogo_fbm(UV * 3.2 + vec2(qual * 7.0, -TIME * 0.35));
	float tufo = smoothstep(1.0, 0.25, length(p) + (n - 0.5) * 0.7);
	float some = smoothstep(0.0, 0.25, vida) * (1.0 - smoothstep(0.45, 1.0, vida));
	// Logo acima do fogo a fumaça ainda tem o reflexo dele.
	vec3 c = mix(cor + vec3(0.25, 0.08, 0.02) * (1.0 - smoothstep(0.0, 0.35, vida)), cor, smoothstep(0.1, 0.5, vida));
	ALBEDO = c * COLOR.rgb;
	ALPHA = clamp(tufo * some * densidade * COLOR.a, 0.0, 1.0);
}
