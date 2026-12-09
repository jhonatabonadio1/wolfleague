// A barreira da área de gelo (IceFx.cs; Jhon, 08/12: "capriche nessa barreira,
// quero algo AAA+, mais detalhes, mais fechada"). Cada cristal é um prisma de
// seis lados com ponta (a malha vai de y 0, na base, a y 1, na ponta), e este
// material lê essa altura: o pé é gelo fundo, azul e aceso por dentro; o corpo
// tem veios de luz e facetas largas; a ponta é geada, quase branca. Opaco: uma
// parede, não vidro — o que dá a profundidade é a luz de dentro e o contorno.
//
// `nasce` (0 a 1) é o clarão de quando ela salta do chão; `some` (0 a 1) é ela
// rachando e se desfazendo no fim.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://src/assets/efeitos/gelo.gdshaderinc"

uniform vec3 fundo : source_color = vec3(0.05, 0.30, 0.78);
uniform vec3 corpo : source_color = vec3(0.36, 0.70, 1.0);
uniform vec3 geada : source_color = vec3(0.90, 0.97, 1.0);
uniform vec3 brilho : source_color = vec3(0.15, 0.62, 1.0);
uniform float luz = 1.0;
uniform float nasce : hint_range(0.0, 1.0) = 0.0;
uniform float some : hint_range(0.0, 1.0) = 0.0;

varying float altura;
varying vec3 no_mundo;
varying vec3 no_modelo;

void vertex() {
	altura = VERTEX.y;
	no_modelo = VERTEX;
	no_mundo = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Facetas largas no tamanho do mundo (iguais em cristal grande e pequeno) e uma malha fina por cima.
	vec3 f = gelo_facetas3(no_mundo * 2.6);
	vec3 fino = gelo_facetas3(no_mundo * 9.0 + vec3(3.1));
	float aresta = 1.0 - smoothstep(0.0, 0.035, f.y);
	float risco = (1.0 - smoothstep(0.0, 0.05, fino.y)) * 0.35;
	float contorno = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.4);

	// Do pé à ponta: gelo fundo, corpo, geada.
	float sobe = smoothstep(0.0, 0.55, altura);
	float ponta = smoothstep(0.55, 1.0, altura);
	vec3 base = mix(fundo, corpo, sobe) * (0.72 + 0.28 * f.z);
	base = mix(base, geada, ponta * 0.75 + 0.18 * aresta + risco * 0.5);

	// Os veios de luz: sobem pelo cristal, mais fortes embaixo.
	float veio = smoothstep(0.42, 0.5, f.z) * (1.0 - smoothstep(0.0, 0.1, f.y)) ;
	float pulso = 0.75 + 0.25 * sin(TIME * 3.0 + no_mundo.y * 4.0 + f.z * 6.28);
	float dentro = (1.0 - sobe) * 1.0 + veio * 0.8 * (1.0 - ponta);

	// No fim ela racha: as arestas acendem e o gelo escurece e some.
	float racha = some * (1.0 - smoothstep(0.0, 0.09, f.y + (1.0 - some) * 0.06));

	ALBEDO = base * (1.0 - 0.5 * some);
	ROUGHNESS = mix(0.07, 0.32, ponta);
	SPECULAR = 0.95;
	METALLIC = 0.1;
	EMISSION = brilho * luz * (0.03 + dentro * pulso * 0.6 + 0.5 * contorno * (1.0 - 0.6 * ponta) + 0.16 * aresta + 2.6 * racha)
		+ geada * nasce * (0.5 + 1.4 * contorno + 0.9 * (1.0 - altura));
	RIM = 0.25;
	RIM_TINT = 0.4;
}
