// O floco de neve do lobo de gelo (IceFx.cs; Jhon, 07/12: "essas partículas
// de gelo não ficaram boas, coloque flocos de neve"): um cristal de seis
// braços desenhado num quadrado sempre de frente para a câmera. É para
// partículas (CPUParticles3D com um QuadMesh): gira com o ângulo da partícula
// e some no começo e no fim da vida dela. De longe o desenho vira um ponto
// claro, que é como a neve se vê.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 cor : source_color = vec3(0.86, 0.95, 1.0);
// Acima de 1 o floco acende (o brilho dos mapas faz o halo).
uniform float forca = 1.8;
// 0 o cristal de seis braços, 1 só um grão redondo (a neve fina).
uniform float grao = 0.0;

varying float vida;
varying float qual;

void vertex() {
	float gira = INSTANCE_CUSTOM.x;
	vida = INSTANCE_CUSTOM.y;
	qual = fract(float(INSTANCE_ID) * 0.61803);
	vec3 escala = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), 1.0);
	float c = cos(gira), s = sin(gira);
	vec4 x = INV_VIEW_MATRIX[0] * c + INV_VIEW_MATRIX[1] * s;
	vec4 y = INV_VIEW_MATRIX[1] * c - INV_VIEW_MATRIX[0] * s;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(x * escala.x, y * escala.y, INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

float traco(vec2 p, vec2 a, vec2 b, float grossura, float borda) {
	vec2 ab = b - a;
	float t = clamp(dot(p - a, ab) / dot(ab, ab), 0.0, 1.0);
	return smoothstep(grossura + borda, grossura - borda, length(p - a - ab * t));
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float borda = max(fwidth(p.x), 0.012) * 1.2;
	// Dobra o plano num braço só (seis voltas, espelhado).
	float fatia = PI / 3.0;
	float a = abs(mod(atan(p.y, p.x) + fatia * 0.5, fatia) - fatia * 0.5);
	vec2 q = vec2(cos(a), sin(a)) * r;
	float cristal = traco(q, vec2(0.0), vec2(0.88, 0.0), 0.035, borda);
	// Dois pares de ramos; a posição muda um pouco de floco para floco.
	vec2 ramo = vec2(0.5, 0.866);
	float k1 = mix(0.34, 0.44, qual), k2 = mix(0.58, 0.68, fract(qual * 7.0));
	cristal += traco(q, vec2(k1, 0.0), vec2(k1, 0.0) + ramo * 0.26, 0.028, borda);
	cristal += traco(q, vec2(k2, 0.0), vec2(k2, 0.0) + ramo * 0.17, 0.026, borda);
	cristal += smoothstep(0.17 + borda, 0.17 - borda, q.x + q.y * 0.577) * 0.9;
	float ponto = exp(-r * r * 7.0);
	float forma = mix(clamp(cristal, 0.0, 1.0) + ponto * 0.35, smoothstep(0.75, 0.1, r), grao);
	float some = smoothstep(0.0, 0.12, vida) * (1.0 - smoothstep(0.7, 1.0, vida));
	ALBEDO = cor * forca * COLOR.rgb;
	ALPHA = clamp(forma, 0.0, 1.0) * some * COLOR.a;
}
