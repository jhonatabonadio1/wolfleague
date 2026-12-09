// O clarão da bola de gelo (IceFx.cs): um disco de luz sempre de frente para a
// câmera, com raios finos girando — é o que se vê de longe quando o lobo arma
// o golpe. Num quadrado (QuadMesh); o tamanho é a escala da malha.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 cor : source_color = vec3(0.3, 0.7, 1.0);
uniform float forca = 1.0;
uniform float raios = 0.6;

varying float longe;

void vertex() {
	// De frente para a câmera, mantendo o tamanho da malha. De perto (a câmera
	// de quem arma fica a 2 m da bola) o clarão é pequeno e fraco, para não
	// cobrir a tela; de longe cresce, que é para ser visto do outro lado do mapa.
	float distancia = length((VIEW_MATRIX * MODEL_MATRIX[3]).xyz);
	longe = smoothstep(3.0, 16.0, distancia);
	vec3 escala = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz)) * mix(0.42, 1.7, longe);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * escala.x, INV_VIEW_MATRIX[1] * escala.y, INV_VIEW_MATRIX[2] * escala.z, MODEL_MATRIX[3]);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float ang = atan(p.y, p.x);
	float miolo = exp(-r * r * 9.0);
	float halo = pow(max(1.0 - r, 0.0), 2.4);
	// Raios: finos, de tamanhos diferentes, girando devagar e piscando.
	float gira = ang + TIME * 0.6;
	float feixe = pow(abs(sin(gira * 4.0)), 28.0) + 0.6 * pow(abs(sin(gira * 7.0 + 1.3 + TIME * 0.9)), 40.0);
	float luz = miolo * 1.6 + halo * 0.55 + feixe * raios * pow(max(1.0 - r, 0.0), 1.5);
	ALBEDO = mix(cor, vec3(1.0), miolo * 0.8) * luz * forca * mix(0.45, 1.25, longe);
	ALPHA = clamp(luz, 0.0, 1.0);
}
