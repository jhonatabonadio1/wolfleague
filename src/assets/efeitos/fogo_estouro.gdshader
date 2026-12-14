// O estouro de fogo (FireFx.cs: a bola que estoura, o golpe da ultimate): um cartão de frente para a câmera
// tocando, uma vez, a bola de fogo simulada (fogo_folha_estouro.png: o fogo abre, rola para cima e vira
// fumaça, em 64 quadros). "tempo" vai de 0 a 1 do primeiro ao último quadro; quem estoura o anima. Alfa
// pré-multiplicado: o fogo soma luz e a fumaça que sobra dele escurece o que está atrás.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform sampler2D folha : filter_linear_mipmap, repeat_disable;
uniform sampler2D fundo : hint_depth_texture, filter_nearest, repeat_disable;
uniform float tempo = 0.0;
uniform float forca = 3.2;
uniform float inimigo = 0.0;
uniform float cobre = 0.9;
uniform float fumaca = 1.0;
// O cartão girado no plano da tela (rad) e espelhado: dois estouros seguidos não são o mesmo desenho.
uniform float gira = 0.0;
uniform float espelha = 0.0;
uniform float macio = 0.6;
// Até que quadro da folha ainda há fogo, e a parte do tempo que ele leva.
uniform float quadros_fogo = 17.0;
uniform float parte_fogo = 0.45;

void vertex() {
	vec3 escala = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), 1.0);
	float c_ = cos(gira), s_ = sin(gira);
	vec4 x_ = INV_VIEW_MATRIX[0] * c_ + INV_VIEW_MATRIX[1] * s_;
	vec4 y_ = INV_VIEW_MATRIX[1] * c_ - INV_VIEW_MATRIX[0] * s_;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(x_ * escala.x, y_ * escala.y, INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
	vec2 uv = vec2(mix(UV.x, 1.0 - UV.x, step(0.5, espelha)), UV.y);
	// O fogo é o começo da folha e passa devagar; a fumaça, o resto, mais depressa.
	float t = clamp(tempo, 0.0, 1.0);
	float quadro = t < parte_fogo ? t / parte_fogo * quadros_fogo
		: quadros_fogo + (t - parte_fogo) / (1.0 - parte_fogo) * (FOGO_QUADROS - 1.0 - quadros_fogo);
	vec3 amostra = fogo_folha(folha, uv, quadro, false);
	// (a fumaça chega à beira do quadro: some antes dela, ou o cartão aparece como um quadrado de névoa)
	amostra *= 1.0 - smoothstep(0.34, 0.5, length(UV - 0.5));
	// No fim a fumaça se desfaz.
	float some = 1.0 - smoothstep(0.7, 1.0, tempo);
	vec4 fogo = fogo_pintar(amostra, 0.0, forca, cobre, fumaca * some, inimigo);
	fogo *= FOGO_MACIO(fundo, macio);
	ALBEDO = fogo.rgb;
	ALPHA = fogo.a;
}
