// O fogo na tela de quem queima (FireFx.Burning, no corpo do jogador local): as bordas da tela em calor —
// um brilho laranja que tremula e línguas que sobem de baixo. "forca" 0 a 1 para entrar e apagar.
shader_type canvas_item;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform float forca : hint_range(0.0, 1.0) = 1.0;
uniform float inimigo = 0.0;

void fragment() {
	vec2 uv = UV;
	vec2 lado = min(uv, 1.0 - uv);
	float borda = min(lado.x * 1.25, lado.y * 2.0);
	float n = fogo_fbm(vec2(uv.x * 7.0, uv.y * 3.0 - TIME * 1.8));
	float n2 = fogo_fbm(vec2(uv.x * 14.0 + 3.0, uv.y * 6.0 - TIME * 3.1));
	// As línguas de baixo: sobem até onde o ruído deixa.
	float sobe = (1.0 - uv.y);
	float chamas = smoothstep(0.32 + (n - 0.5) * 0.35, 0.0, sobe) * (0.55 + 0.45 * n2);
	float calor = (1.0 - smoothstep(0.0, 0.22 + n * 0.1, borda)) * (0.6 + 0.4 * n2);
	float a = clamp(calor * 0.55 + chamas * 0.75, 0.0, 0.85);
	vec3 c = fogo_rampa(clamp(0.3 + chamas * 0.6 + calor * 0.3, 0.0, 1.0), inimigo) * 1.4;
	COLOR = vec4(c, a * forca);
}
