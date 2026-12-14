// Uma chama solta (FireFx.cs: as de quem queima, do rastro da bola, do uivo, do golpe e do chão da
// ultimate): uma partícula de frente para a câmera tocando o fogo simulado (fogo_folha_chama.png), cada uma
// a partir de um quadro seu. Nasce quente, avermelha e se desfaz com a vida da partícula. Alfa
// pré-multiplicado: o corpo da chama cobre parte do que está atrás (num chão claro, sob o sol, continua
// laranja em vez de estourar em branco) e o miolo quente soma brilho. "forca" é o brilho do miolo; "cobre",
// o quanto o corpo esconde o fundo. A chama da folha tem o dobro da altura na largura: o tamanho da
// partícula é a altura.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform sampler2D folha : filter_linear_mipmap, repeat_disable;
uniform sampler2D fundo : hint_depth_texture, filter_nearest, repeat_disable;
uniform float forca = 2.2;
uniform float inimigo = 0.0;
// 0 a chama inteira; 1 só a bola de luz do miolo (as chamas pequenas, de longe, viram brilho).
uniform float miolo = 0.0;
uniform float cobre = 0.55;
uniform float passo = 30.0;
uniform float macio = 0.25;

varying float vida;
varying float qual;

void vertex() {
	vida = INSTANCE_CUSTOM.y;
	qual = fract(float(INSTANCE_ID) * 0.61803);
	float gira = INSTANCE_CUSTOM.x;
	vec3 escala = vec3(length(MODEL_MATRIX[0].xyz) * 0.5, length(MODEL_MATRIX[1].xyz), 1.0);
	float c_ = cos(gira), s_ = sin(gira);
	vec4 x_ = INV_VIEW_MATRIX[0] * c_ + INV_VIEW_MATRIX[1] * s_;
	vec4 y_ = INV_VIEW_MATRIX[1] * c_ - INV_VIEW_MATRIX[0] * s_;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(x_ * escala.x, y_ * escala.y, INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
	vec2 uv = vec2(fract(qual * 13.7) > 0.5 ? 1.0 - UV.x : UV.x, UV.y);
	vec3 amostra = fogo_folha(folha, uv, TIME * passo + qual * 977.0, true);
	// Esfria com a vida: some das beiras para o miolo.
	float esfria = smoothstep(0.35, 1.0, vida) * 0.9 + (1.0 - smoothstep(0.0, 0.12, vida)) * 0.5;
	vec4 fogo = fogo_pintar(amostra, esfria, forca, cobre, 0.5, inimigo);
	vec2 p = (UV - vec2(0.5, 0.7)) * vec2(2.0, 3.2);
	float bola = exp(-dot(p, p) * 5.0) * (1.0 - smoothstep(0.5, 1.0, vida));
	vec4 brilho = vec4(fogo_rampa(0.7, inimigo) * forca * bola, 0.0);
	fogo = mix(fogo, brilho, miolo);
	fogo *= COLOR.a * FOGO_MACIO(fundo, macio);
	ALBEDO = fogo.rgb * COLOR.rgb;
	ALPHA = fogo.a;
}
