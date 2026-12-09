// O gelo do lobo da Eve Winter (07/12): as contas que os shaders gelo_*.gdshader
// dividem. Facetas de cristal por Voronoi (2D e 3D) e um ruído barato.

vec2 gelo_hash2(vec2 p) {
	p = vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)));
	return fract(sin(p) * 43758.5453);
}

vec3 gelo_hash3(vec3 p) {
	p = vec3(dot(p, vec3(127.1, 311.7, 74.7)), dot(p, vec3(269.5, 183.3, 246.1)), dot(p, vec3(113.5, 271.9, 124.6)));
	return fract(sin(p) * 43758.5453);
}

// x: distância à célula mais próxima; y: distância à aresta (0 na trinca);
// z: um número da célula (o tom da faceta).
vec3 gelo_facetas(vec2 x) {
	vec2 n = floor(x), f = fract(x);
	float d1 = 8.0, d2 = 8.0, id = 0.0;
	for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec2 g = vec2(float(i), float(j));
		vec2 o = gelo_hash2(n + g);
		float d = length(g + o - f);
		if (d < d1) { d2 = d1; d1 = d; id = o.x; } else if (d < d2) { d2 = d; }
	}
	return vec3(d1, d2 - d1, id);
}

vec3 gelo_facetas3(vec3 x) {
	vec3 n = floor(x), f = fract(x);
	float d1 = 8.0, d2 = 8.0, id = 0.0;
	for (int k = -1; k <= 1; k++) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec3 g = vec3(float(i), float(j), float(k));
		vec3 o = gelo_hash3(n + g);
		float d = length(g + o - f);
		if (d < d1) { d2 = d1; d1 = d; id = o.x; } else if (d < d2) { d2 = d; }
	}
	return vec3(d1, d2 - d1, id);
}

float gelo_ruido(vec2 x) {
	vec2 i = floor(x), f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	float a = gelo_hash2(i).x, b = gelo_hash2(i + vec2(1.0, 0.0)).x, c = gelo_hash2(i + vec2(0.0, 1.0)).x, d = gelo_hash2(i + vec2(1.0, 1.0)).x;
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}
