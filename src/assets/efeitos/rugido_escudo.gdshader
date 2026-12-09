// A casca do escudo do lobo (RoarBurst.cs). Dois jeitos de aparecer:
//
// - **rugindo** (`calma` 0; 27/11): o escudo se forma e o jogador VÊ isso. A
//   casca se fecha de baixo para cima no ritmo do rugido — abaixo da linha
//   (`nivel`, de 0 nos pés a 1 na cabeça) ela já existe, na linha sobe o fio
//   quente e trêmulo, elétrico, e acima dela ainda não há nada. Rugiu até o
//   fim (`estalo`, de 1 a 0): a casca inteira acende e uma faixa de luz varre
//   dos pés à cabeça (`varre`, de 0 a 1). Soltou no meio: o RoarBurst baixa
//   `forca` e a casca se desfaz sem fechar.
// - **parado em volta** (`calma` 1; Jhon, 08/12: "quando o lobo amigo ou
//   inimigo está com escudo ativo, preciso ver um pouco mais esse escudo, mais
//   desenhos hexagonais, mais cara de escudo esférico"): enquanto o lobo tem
//   escudo, a esfera de favos fica em volta dele — as linhas dos hexágonos
//   nítidas, a borda acesa, a metade de trás vista fraca através do corpo (é o
//   que dá volume de esfera) e um brilho lento correndo pelas células. E ela
//   **respira** (Jhon, 08/12: "o escudo fica brilhando e apagando de leve,
//   simbolizando energia"): a cada 1,5 s acende e apaga um pouco, numa onda que
//   sobe dos pés à cabeça, e no pico a borda dos hexágonos brilha mais. Nada
//   treme nem corre rápido: o tremor elétrico é do rugido.
//
// As células vêm da malha (HexShell.cs): UV.x é 1 no meio do hexágono e 0 na
// borda dele, UV.y um número de cada célula. No lobo de quem joga (`proprio`)
// a frente da casca fica mais apagada, para não tapar a mira; a borda fica.
// Só soma luz; some atrás de parede como o resto do lobo.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 cor : source_color = vec3(0.35, 0.75, 1.0);
uniform float nivel = 0.0;
uniform float forca = 0.0;
uniform float estalo = 0.0;
uniform float varre = -1.0;
uniform float calma = 0.0;
uniform float proprio = 0.0;
// O tempo da pulsação deste lobo (0 a 2π): cada um respira na sua hora.
uniform float fase = 0.0;

varying float altura;
varying vec3 local;
// Para fora da esfera, no espaço da vista: diz se o ponto é da metade da
// frente ou da de trás sem depender do sentido dos triângulos.
varying vec3 fora;

float hx(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

float vn(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hx(i), hx(i + vec2(1.0, 0.0)), f.x), mix(hx(i + vec2(0.0, 1.0)), hx(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	altura = VERTEX.y * 0.5 + 0.5;
	local = VERTEX;
	vec3 centro = (MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	fora = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - centro;
}

void fragment() {
	float face = dot(normalize(fora), VIEW);
	// A metade de trás (vista por dentro, através do lobo) entra fraca.
	float frente = smoothstep(-0.05, 0.05, face);
	float lado = mix(0.32, 1.0, frente);
	float beira = pow(1.0 - abs(face), 2.4);
	float volta = atan(local.z, local.x);

	// A linha do hexágono: fina e nítida a qualquer distância (no mínimo um
	// pixel e meio), e um bisel de luz por dentro da borda.
	float e = UV.x;
	float px = max(fwidth(e), 1e-4);
	float fio = 1.0 - smoothstep(0.035, 0.035 + px * 1.5, e);
	float miolo = smoothstep(0.5, 0.0, e);
	float bisel = pow(1.0 - e, 5.0);

	// ---------------------------------------------------------------- rugindo

	// A linha sobe tremendo: a beira de cima da casca é elétrica, não reta.
	float linha = nivel + (vn(vec2(volta * 9.0, TIME * 11.0)) - 0.5) * 0.028 * step(0.01, nivel) * step(nivel, 0.99);
	float cheio = smoothstep(linha, linha - 0.02, altura);
	// O fio é fino e nítido, com um clarão curto logo abaixo dele.
	float topo = (smoothstep(0.012, 0.0, abs(altura - linha)) + 0.35 * smoothstep(0.07, 0.0, linha - altura) * step(altura, linha)) * step(0.005, nivel) * (1.0 - step(0.995, nivel));
	// A corrente sobe pela malha em ondas.
	float sobe = 0.5 + 0.5 * sin(altura * 16.0 - TIME * 9.0 + vn(vec2(volta * 3.0, altura * 4.0)) * 5.0);
	float tremor = 0.8 + 0.2 * sin(TIME * 41.0 + volta * 7.0);
	float eletrico = beira * 0.55 + fio * (0.1 + 0.25 * sobe) * (0.35 + beira) + bisel * 0.05 * sobe;
	eletrico *= tremor;

	// ---------------------------------------------------------------- parado

	// Um brilho largo dá a volta devagar, e cada célula acende de vez em quando, na sua hora.
	float passa = 0.5 + 0.5 * sin(volta * 2.0 + altura * 3.0 - TIME * 1.1);
	float acende = smoothstep(0.86, 1.0, 0.5 + 0.5 * sin(TIME * 0.9 + UV.y * 43.0));
	// O próprio lobo: a frente apagada no meio da casca (onde a mira olha), a borda inteira.
	float vista = mix(1.0, mix(0.4, 1.0, beira), proprio * frente);
	// A respiração da energia: acende e apaga de leve, subindo pela esfera.
	float pulso = 0.5 + 0.5 * sin(TIME * 4.2 + fase - altura * 2.4);
	pulso = pulso * pulso * (3.0 - 2.0 * pulso);
	float respira = mix(0.6, 1.15, pulso);
	float calmo = (beira * 0.6
		+ fio * (0.2 + 0.12 * passa + 0.3 * beira) * vista
		+ bisel * (0.05 + 0.1 * acende) * vista
		+ miolo * 0.04 * acende * vista) * respira
		+ bisel * 0.1 * pulso * vista;

	float casca = mix(eletrico, calmo, calma) * lado;
	casca = casca * cheio + topo * (0.5 + 0.8 * beira) * (1.0 - calma);
	casca *= forca;

	// Escudo cheio: tudo acende, e a faixa varre para cima.
	float faixa = varre >= 0.0 ? smoothstep(0.16, 0.0, abs(altura - varre)) : 0.0;
	float cheia = (estalo * (beira * 1.5 + fio * 0.4 + miolo * 0.04) + faixa * (0.45 + fio * 0.8 + beira * 1.2) * (0.35 + 0.65 * estalo)) * lado;

	float tudo = casca + cheia;
	vec3 quente = mix(cor, vec3(1.0, 0.97, 0.93), 0.75);
	// As linhas puxam um pouco para o branco: leem no claro e no escuro.
	vec3 linhas = mix(cor, quente, 0.12 * fio * calma);
	ALBEDO = mix(linhas, quente, clamp(topo * forca * (1.0 - calma) + faixa + estalo * 0.6, 0.0, 1.0)) * tudo;
	ALPHA = clamp(tudo, 0.0, 1.0);
}
