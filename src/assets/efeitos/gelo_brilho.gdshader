// O que brilha no gelo sem ser sólido (IceFx.cs): a parede de frio na borda da
// área, o halo e o rastro da bola, a casca do estouro. Soma luz por cima da
// cena. modo 0: contorno (acende nas bordas da forma, some no meio); modo 1:
// faixa em pé que some para cima, com riscos subindo (a altura da malha vai em
// "altura"); modo 2: rastro, aceso no topo da malha e apagando para baixo;
// modo 3: miolo (aceso no meio da forma, some nas bordas).
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform vec3 cor : source_color = vec3(0.3, 0.7, 1.0);
uniform float forca = 1.0;
uniform int modo = 0;
uniform float potencia = 2.0;
uniform float altura = 1.0;

varying float y01;

void vertex() {
	// 0 na base da malha, 1 no topo (as primitivas nascem centradas).
	y01 = clamp(VERTEX.y / altura + 0.5, 0.0, 1.0);
}

void fragment() {
	float a = 1.0;
	if (modo == 0) {
		a = pow(1.0 - abs(dot(NORMAL, VIEW)), potencia);
	} else if (modo == 1) {
		float riscos = 0.5 + 0.5 * gelo_ruido(vec2(UV.x * 90.0, y01 * 5.0 - TIME * 1.6));
		a = pow(1.0 - y01, potencia) * riscos;
	} else if (modo == 2) {
		a = pow(y01, potencia) * (0.6 + 0.4 * gelo_ruido(vec2(UV.x * 14.0, y01 * 6.0 + TIME * 5.0)));
	} else {
		a = pow(abs(dot(NORMAL, VIEW)), potencia);
	}
	ALBEDO = cor * forca * a;
	ALPHA = clamp(a, 0.0, 1.0);
}
