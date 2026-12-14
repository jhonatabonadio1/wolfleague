// Uma labareda (FireArms.cs: os braços do lobo de fogo; FireFx.cs: as chamas da bola e do círculo da
// ultimate). Jhon, 11/12: "ao invés de partículas, exibir chamas mesmo, igual o 'on fire', labaredas"; e
// 12/12, das chamas desenhadas com ruído: "parecem umas formas mexendo". Agora a chama é fogo simulado
// (fogo_folha_chama.png: uma chama acesa em laço, 64 quadros), tocado num cartão.
//
// O cartão fica de pé no eixo Y do nó (para cima do mundo nos braços; para trás, na bola que voa) e gira em
// volta dele para encarar a câmera. O tamanho é a escala do nó: X a largura, Y a altura (a chama da folha
// tem o dobro da altura na largura: largura = altura / 2 não a estica). "puxa" (por instância, em metros,
// no mundo) leva a ponta para trás quando o braço anda: a chama fica em rastro, o pé não sai do lugar.
// Alfa pré-multiplicado: o corpo da chama tapa o que está atrás (num chão claro continua laranja em vez de
// estourar em branco) e o miolo soma brilho. Num MultiMesh (o círculo da ultimate), cada cartão toca a
// folha no seu passo (o número da instância entra na fase).
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;

#include "res://src/assets/efeitos/fogo.gdshaderinc"

uniform sampler2D folha : filter_linear_mipmap, repeat_disable;
uniform sampler2D fundo : hint_depth_texture, filter_nearest, repeat_disable;
uniform float forca = 2.2;
uniform float inimigo = 0.0;
uniform float cobre = 0.9;
// Quadros da folha por segundo (a simulação é de 30).
uniform float passo = 30.0;
// A que distância do que está atrás a chama já aparece inteira (m).
uniform float macio = 0.04;
// Apagando (0 acesa, 1 apagada), para o material inteiro (o círculo da ultimate).
uniform float apaga = 0.0;

instance uniform float fase = 0.0;
instance uniform float nivel = 1.0;
instance uniform vec3 puxa = vec3(0.0);

varying float quadro;
varying float espelha;

void vertex() {
	float qual = fract(fase + float(INSTANCE_ID) * 0.61803);
	quadro = TIME * passo * (0.85 + 0.3 * fract(qual * 7.31)) + qual * FOGO_QUADROS;
	espelha = fract(qual * 13.7) > 0.5 ? 1.0 : 0.0;
	FOGO_CARTAO(puxa)
}

void fragment() {
	vec2 uv = vec2(mix(UV.x, 1.0 - UV.x, espelha), UV.y);
	vec3 amostra = fogo_folha(folha, uv, quadro, true);
	float falta = 1.0 - clamp(nivel, 0.0, 1.0) * (1.0 - apaga);
	vec4 fogo = fogo_pintar(amostra, falta * 0.75, forca, cobre, 0.5, inimigo);
	fogo *= smoothstep(0.0, 0.25, 1.0 - falta) * FOGO_MACIO(fundo, macio);
	ALBEDO = fogo.rgb;
	ALPHA = fogo.a;
}
