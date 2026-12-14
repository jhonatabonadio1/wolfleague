"""A caixa de recompensa: o modelo 3D e a foto dela para os cartões.

Feita inteira por código (nada de terceiros): um estojo blindado
azul-noite com ferragens de aço e latão, o lobo do logotipo aceso na frente
e na tampa, e um filete de luz na junta — que o jogo acende na cor da
raridade do prêmio (LootStage.cs). Desenho próprio, de propósito longe das
caixas de outros jogos: facetado, escuro, com o ouro do menu.

    /Applications/Blender.app/Contents/MacOS/Blender -b -P src/tools/caixa/caixa.py
    ... -- --previa /caminho/previa.png      (a foto num arquivo de fora, e ela sobre um fundo escuro em previa.png.previa.png; nada gravado no jogo)
    ... -- --brinde                          (só a foto da caixa de brinde: a mesma caixa, em vinho)
    ... -- --so-foto                         (só a foto da caixa: o modelo do jogo fica como está)

A foto é de vitrine (Jhon, 11/12: "a thumb está escura e sem impacto, sem
'nossa, eu quero'"): a tampa entreaberta com a luz dourada saindo, a tinta
mais viva que a do palco (num cartão pequeno e escuro o azul-noite sumia),
o ouro polido, e por cima da foto o brilho, os raios e as estrelinhas
(acabamento.acender). No jogo a caixa continua fechada e azul-noite.

Grava:
    src/assets/ui/caixa/caixa.glb     dois objetos: Corpo e Tampa (a origem da Tampa é a dobradiça)
    src/assets/ui/armas/caixa.png     a foto (768x384, fundo transparente) da loja, do inventário e do painel
    src/assets/ui/armas/caixa_brinde.png   a da caixa de brinde (com --brinde)

Materiais com nome, que o jogo procura: "luz" (os filetes e as garras) e
"nucleo" (o brilho de dentro, que só aparece com a tampa aberta).
"""
import math
import pathlib
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import acabamento  # noqa: E402  (a matéria e o estúdio das fotos de loja)

RAIZ = pathlib.Path(__file__).resolve().parents[3]
GLB = RAIZ / "src/assets/ui/caixa/caixa.glb"
FOTO = RAIZ / "src/assets/ui/armas/caixa.png"

# As medidas, em metros (X largura, Y fundo com a frente em -Y, Z altura).
L, F = 1.10, 0.84          # largura e fundo do corpo
PE = 0.045                 # altura dos pés
HC = 0.50                  # altura do corpo
HT = 0.23                  # altura da tampa
TOPO = PE + HC             # onde o corpo acaba e a tampa começa

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIA = ARGS[ARGS.index("--previa") + 1] if "--previa" in ARGS else None
BRINDE = "--brinde" in ARGS
SO_FOTO = "--so-foto" in ARGS
GRANDE = 2 if "--grande" in ARGS else 1   # com --previa: a foto no dobro do tamanho, para olhar a matéria de perto
FOTO_BRINDE = RAIZ / "src/assets/ui/armas/caixa_brinde.png"


# ---------------------------------------------------------------- materiais

def material(nome, cor, metal, aspereza, emissao=None, forca=0.0, gasto=None):
	"""Um material. Com `gasto` (a cor do metal por baixo da tinta) ele ganha
	superfície: manchas de tom, aspereza que varia, riscos, sujeira nas frestas
	e a tinta comida nas quinas. Isso é só para a foto (Cycles): no jogo quem
	faz o mesmo é o shader do palco (LootStage.CrateCode), com as cores de
	vértice que `pintar_vertices` grava — o .glb leva o nome do material, e
	o palco o veste."""
	m = bpy.data.materials.new(nome)
	m.use_nodes = True
	nos, fios = m.node_tree.nodes, m.node_tree.links
	p = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
	p.inputs["Base Color"].default_value = (*cor, 1)
	p.inputs["Metallic"].default_value = metal
	p.inputs["Roughness"].default_value = aspereza
	if emissao:
		p.inputs["Emission Color"].default_value = (*emissao, 1)
		p.inputs["Emission Strength"].default_value = forca
	if gasto is None:
		return m

	lugar = nos.new("ShaderNodeTexCoord")
	# As mesmas cores de vértice que vão para o jogo: vermelho é quina, verde é fresta.
	vertice = nos.new("ShaderNodeVertexColor")
	vertice.layer_name = "Col"
	canais = nos.new("ShaderNodeSeparateColor")
	fios.new(vertice.outputs["Color"], canais.inputs["Color"])

	def ruido(escala, detalhe, estica=None):
		n = nos.new("ShaderNodeTexNoise")
		n.inputs["Scale"].default_value = escala
		n.inputs["Detail"].default_value = detalhe
		if estica:
			mapa = nos.new("ShaderNodeMapping")
			mapa.inputs["Scale"].default_value = estica
			fios.new(lugar.outputs["Object"], mapa.inputs["Vector"])
			fios.new(mapa.outputs["Vector"], n.inputs["Vector"])
		else:
			fios.new(lugar.outputs["Object"], n.inputs["Vector"])
		return n

	def rampa(entrada, de, ate):
		r = nos.new("ShaderNodeMapRange")
		r.inputs["From Min"].default_value = de
		r.inputs["From Max"].default_value = ate
		fios.new(entrada, r.inputs["Value"])
		return r.outputs["Result"]

	def conta(tipo, a, b):
		c = nos.new("ShaderNodeMath")
		c.operation = tipo
		for i, v in enumerate((a, b)):
			if isinstance(v, (int, float)):
				c.inputs[i].default_value = v
			else:
				fios.new(v, c.inputs[i])
		return c.outputs["Value"]

	def mistura(fator, a, b):
		x = nos.new("ShaderNodeMix")
		x.data_type = "RGBA"
		fios.new(fator, x.inputs["Factor"])
		for nome_, v in (("A", a), ("B", b)):
			entrada = next(i for i in x.inputs if i.name == nome_ and i.type == "RGBA")
			if isinstance(v, tuple):
				entrada.default_value = (*v, 1)
			else:
				fios.new(v, entrada)
		return next(o for o in x.outputs if o.type == "RGBA")

	manchas = ruido(1.6, 4.0).outputs["Fac"]
	graos = ruido(30.0, 3.0).outputs["Fac"]
	riscos = ruido(8.0, 2.0, (1.0, 30.0, 1.0)).outputs["Fac"]
	quina, fresta = canais.outputs["Red"], canais.outputs["Green"]

	# Pintura de jogo: cada peça clareia para cima (um degradê pela altura),
	# com uma variação leve de tom; a sombra mora nas frestas e a luz, nas quinas.
	separa = nos.new("ShaderNodeSeparateXYZ")
	fios.new(lugar.outputs["Object"], separa.inputs["Vector"])
	altura_ = rampa(separa.outputs["Z"], 0.0, 0.85)
	tom = conta("ADD", conta("MULTIPLY", altura_, 0.55), conta("MULTIPLY", manchas, 0.22))
	tinta = mistura(tom, tuple(c * 0.62 for c in cor), tuple(min(c * 1.45 + 0.003, 1.0) for c in cor))
	tinta = mistura(conta("MULTIPLY", fresta, 0.85), tinta, tuple(c * 0.12 for c in cor))
	realce = tuple(min(c * 2.6 + 0.02, 1.0) for c in cor)
	tinta = mistura(conta("MULTIPLY", rampa(quina, 0.1, 0.6), 0.55), tinta, realce)

	# O gasto: a tinta comida nas quinas mais vivas e uns poucos riscos finos.
	comido = conta("MULTIPLY", rampa(quina, 0.45, 0.9), rampa(graos, 0.35, 0.7))
	risco = conta("MULTIPLY", rampa(riscos, 0.77, 0.8), rampa(manchas, 0.55, 0.7))
	desgaste = conta("MAXIMUM", comido, conta("MULTIPLY", risco, 0.45))
	fios.new(mistura(desgaste, tinta, gasto), p.inputs["Base Color"])
	fios.new(conta("MAXIMUM", desgaste, metal), p.inputs["Metallic"])
	fios.new(conta("ADD", conta("MULTIPLY", manchas, 0.3), conta("ADD", conta("MULTIPLY", fresta, 0.3), aspereza - 0.15)), p.inputs["Roughness"])

	relevo = nos.new("ShaderNodeBump")
	relevo.inputs["Strength"].default_value = 0.12
	relevo.inputs["Distance"].default_value = 0.004
	fios.new(graos, relevo.inputs["Height"])
	fios.new(relevo.outputs["Normal"], p.inputs["Normal"])
	return m


def cor(hexa):
	"""#rrggbb para linear (o Blender pinta em linear)."""
	c = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
	return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


# A foto de vitrine: quanto a tampa abre (graus) e a cor da luz que sai.
ABERTURA = 24
OURO = "ffb02e"


def materiais():
	# A caixa de brinde é a mesma, em vinho: reconhece-se de longe que é outra.
	# A matéria é a do palco da abertura (LootStage.World.cs, PaintOf): tinta
	# metálica com verniz, aço e latão escovados. As cores são mais vivas que
	# as de lá: a foto vai pequena, sobre um cartão escuro.
	casco, painel, tampa_ = ("b01230", "7a1024", "d81e45") if BRINDE else ("2350c4", "1c3f9c", "2b62e0")
	aco_nu = cor("a4adb7")
	# A matéria é fotografia (texturas.py, ambientCG, CC0): tinta riscada, aço
	# escovado, ouro com marca de dedo, preto de pintura eletrostática.
	foto = acabamento.texturizar
	return {
		"casco": foto(material("casco", cor(casco), 0.6, 0.38, gasto=aco_nu), "tinta", 0.8, verniz=0.75, lascas=0.4, relevo=0.12, nu=aco_nu),     # o corpo
		"painel": foto(material("painel", cor(painel), 0.25, 0.6, gasto=aco_nu), "tinta", 1.1, verniz=0.1, lascas=0.3, relevo=0.12, nu=aco_nu),   # o rebaixo dos painéis
		"tampa": foto(material("tampa", cor(tampa_), 0.68, 0.34, gasto=aco_nu), "tinta", 0.8, verniz=0.85, lascas=0.4, relevo=0.12, nu=aco_nu),
		"aco": foto(material("aco", cor("a9b4c3"), 1.0, 0.3, gasto=cor("e2e7ec")), "aco", 1.1, relevo=0.1, aspereza=0.9),    # cintas, cantoneiras, pés
		"latao": foto(material("latao", cor("ffc04d"), 1.0, 0.2, gasto=cor("ffe6a3")), "ouro", 1.2, relevo=0.08, aspereza=2.0),  # o ouro do menu
		"escuro": foto(material("escuro", cor("111723"), 0.3, 0.56, gasto=cor("5a626d")), "preto", 2.2, relevo=0.3),  # as placas atrás do lobo
		# Fortes o bastante para acender, fracas o bastante para não estourar em branco: é ouro, não bege.
		"luz": material("luz", tuple(x * 0.3 for x in cor(OURO)), 0.0, 0.4, cor("ffa41c"), 3.0),
		# Ouro vivo, não branco: forte demais e a revelação o lava.
		"nucleo": material("nucleo", cor("ffb02e"), 0.0, 0.4, cor("ffa826"), 4.5),
	}


# ---------------------------------------------------------------- peças

def nova(nome, bm, mat, chanfro=0.0, segmentos=2):
	"""Uma peça: a malha do bmesh, o material e o chanfro que pega a luz."""
	malha = bpy.data.meshes.new(nome)
	bm.to_mesh(malha)
	bm.free()
	peca = bpy.data.objects.new(nome, malha)
	bpy.context.collection.objects.link(peca)
	malha.materials.append(mat)
	if chanfro > 0:
		b = peca.modifiers.new("chanfro", "BEVEL")
		b.width = chanfro
		b.segments = segmentos
		b.limit_method = "ANGLE"
		b.angle_limit = math.radians(40)
		b.harden_normals = True
	for face in malha.polygons:
		face.use_smooth = True
	return peca


def bloco(nome, tamanho, centro, mat, chanfro=0.0, segmentos=2, giro=None):
	bm = bmesh.new()
	bmesh.ops.create_cube(bm, size=1)
	bmesh.ops.scale(bm, vec=Vector(tamanho), verts=bm.verts)
	if giro:
		bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=giro, verts=bm.verts)
	bmesh.ops.translate(bm, vec=Vector(centro), verts=bm.verts)
	return nova(nome, bm, mat, chanfro, segmentos)


def cilindro(nome, raio, altura, centro, mat, lados=24, eixo="Z", chanfro=0.0, giro=None):
	bm = bmesh.new()
	bmesh.ops.create_cone(bm, cap_ends=True, segments=lados, radius1=raio, radius2=raio, depth=altura)
	if eixo == "X":
		bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"), verts=bm.verts)
	elif eixo == "Y":
		bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"), verts=bm.verts)
	if giro:
		bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=giro, verts=bm.verts)
	bmesh.ops.translate(bm, vec=Vector(centro), verts=bm.verts)
	return nova(nome, bm, mat, chanfro)


def refinar(objeto, maior=0.085):
	"""Corta as arestas compridas: a sombra e o desgaste moram nos vértices, e
	um painel de quatro cantos só saberia dizer a sombra dos cantos."""
	bm = bmesh.new()
	bm.from_mesh(objeto.data)
	for _ in range(3):
		longas = [e for e in bm.edges if e.calc_length() > maior]
		if not longas:
			break
		bmesh.ops.subdivide_edges(bm, edges=longas, cuts=1, use_grid_fill=True)
	bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
	bm.to_mesh(objeto.data)
	bm.free()


def assar_oclusao(objeto):
	"""A oclusão (o quanto cada ponto fica escondido da luz do céu pelas
	peças em volta), calculada pelo Cycles e guardada nos vértices."""
	cena = bpy.context.scene
	cena.render.engine = "CYCLES"
	cena.cycles.samples = 64
	camada = objeto.data.color_attributes.new("AO", "BYTE_COLOR", "CORNER")
	objeto.data.color_attributes.active_color = camada
	bpy.ops.object.select_all(action="DESELECT")
	objeto.select_set(True)
	bpy.context.view_layer.objects.active = objeto
	cena.render.bake.target = "VERTEX_COLORS"
	bpy.ops.object.bake(type="AO")


def pintar_vertices(objeto):
	"""Grava em cada vértice o que o shader do jogo precisa para pintar a peça
	sem textura desenhada: no vermelho, o quanto ali é quina (onde bate a luz
	e a tinta gasta); no verde, a sombra (a oclusão assada, mais o quanto é
	fresta). A quina sai da própria forma: os vizinhos ficam para trás da normal."""
	bm = bmesh.new()
	bm.from_mesh(objeto.data)
	bm.verts.ensure_lookup_table()
	assada = bm.loops.layers.color.get("AO")
	# Cor em número de ponto flutuante: vai para o .glb como está (a de 8 bits passaria pela curva de tela).
	camada = bm.loops.layers.float_color.new("Col")
	curvas = {}
	for v in bm.verts:
		soma, conta_ = 0.0, 0
		for e in v.link_edges:
			d = e.other_vert(v).co - v.co
			if d.length > 1e-6:
				soma += v.normal.dot(d.normalized())
				conta_ += 1
		curvas[v.index] = soma / conta_ if conta_ else 0.0
	for f in bm.faces:
		for laco in f.loops:
			curva = curvas[laco.vert.index]
			quina = max(0.0, min(1.0, -curva * 2.6))
			sombra = max(0.0, min(1.0, curva * 2.2))
			if assada is not None:
				sombra = max(sombra, min(1.0, (1.0 - laco[assada][0]) * 1.35))
			laco[camada] = (quina, sombra, 0.0, 1.0)
	if assada is not None:
		bm.loops.layers.color.remove(assada)
	bm.to_mesh(objeto.data)
	bm.free()
	objeto.data.color_attributes.active_color = objeto.data.color_attributes["Col"]
	objeto.data.color_attributes.render_color_index = objeto.data.color_attributes.find("Col")


def juntar(nome, pecas, origem):
	"""Aplica os chanfros e funde as peças num objeto só, com a origem onde o jogo precisa."""
	bpy.ops.object.select_all(action="DESELECT")
	for p in pecas:
		p.select_set(True)
	bpy.context.view_layer.objects.active = pecas[0]
	for p in pecas:
		bpy.context.view_layer.objects.active = p
		for mod in list(p.modifiers):
			bpy.ops.object.modifier_apply(modifier=mod.name)
	bpy.context.view_layer.objects.active = pecas[0]
	bpy.ops.object.join()
	objeto = bpy.context.view_layer.objects.active
	objeto.name = nome
	objeto.data.name = nome
	bpy.context.scene.cursor.location = Vector(origem)
	bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
	return objeto


def corpo(m):
	z = PE + HC / 2
	p = [bloco("casco", (L, F, HC), (0, 0, z), m["casco"], 0.035, 3)]

	# Os painéis rebaixados: uma placa escura por face, um nada para fora do
	# casco, emoldurada pelas cintas de aço de cima e de baixo.
	p.append(bloco("painel_frente", (L - 0.30, 0.012, HC - 0.20), (0, -F / 2 - 0.002, z), m["painel"], 0.006, 1))
	p.append(bloco("painel_tras", (L - 0.30, 0.012, HC - 0.20), (0, F / 2 + 0.002, z), m["painel"], 0.006, 1))
	for lado in (-1, 1):
		p.append(bloco(f"painel_lado{lado}", (0.012, F - 0.30, HC - 0.20), (lado * (L / 2 + 0.002), 0, z), m["painel"], 0.006, 1))

	# As cintas.
	p.append(bloco("cinta_baixo", (L + 0.035, F + 0.035, 0.075), (0, 0, PE + 0.0375), m["aco"], 0.014, 2))
	p.append(bloco("cinta_cima", (L + 0.035, F + 0.035, 0.06), (0, 0, TOPO - 0.03), m["aco"], 0.012, 2))

	# As cantoneiras, com o topo e a base em latão, e um rebite em cada face.
	for sx in (-1, 1):
		for sy in (-1, 1):
			x, y = sx * (L / 2 - 0.035), sy * (F / 2 - 0.035)
			p.append(bloco(f"cantoneira{sx}{sy}", (0.13, 0.13, HC - 0.02), (x, y, z), m["aco"], 0.022, 2))
			p.append(bloco(f"sapata{sx}{sy}", (0.15, 0.15, 0.05), (x, y, PE + 0.10), m["latao"], 0.012, 2))
			p.append(bloco(f"pe{sx}{sy}", (0.17, 0.17, PE), (sx * (L / 2 - 0.06), sy * (F / 2 - 0.06), PE / 2), m["escuro"], 0.012, 2))
			for altura in (PE + 0.20, TOPO - 0.11):
				p.append(cilindro(f"rebite_f{sx}{sy}{altura:.2f}", 0.014, 0.012, (x, sy * (F / 2 + 0.032), altura), m["latao"], 12, "Y"))
				p.append(cilindro(f"rebite_l{sx}{sy}{altura:.2f}", 0.014, 0.012, (sx * (L / 2 + 0.032), y, altura), m["latao"], 12, "X"))

	# A placa sextavada da frente, com as três garras acesas.
	yf = -F / 2 - 0.012
	p.append(cilindro("placa_frente", 0.185, 0.028, (0, yf, z - 0.005), m["aco"], 6, "Y", 0.008))
	p.append(cilindro("placa_frente_fundo", 0.155, 0.034, (0, yf, z - 0.005), m["escuro"], 6, "Y", 0.004))
	# No centro da placa vai o lobo do logotipo (Jhon, 28/11), aceso: no jogo é
	# o palco que o põe (LootStage.Logo); na foto, `lobos` abaixo.

	# De cada lado da placa das garras, uma grade de ventilação rebaixada: um
	# fundo escuro e quatro aletas de aço. (Sem inscrição nenhuma na caixa.)
	for lado in (-1, 1):
		x = lado * 0.3
		p.append(bloco(f"grade_fundo{lado}", (0.2, 0.014, 0.17), (x, -F / 2 - 0.004, z - 0.005), m["escuro"], 0.008, 2))
		for i in range(4):
			p.append(bloco(f"aleta{lado}{i}", (0.17, 0.02, 0.018), (x, -F / 2 - 0.012, z - 0.065 + i * 0.04), m["aco"], 0.006, 2,
				Matrix.Rotation(math.radians(-22), 3, "X")))

	# A moldura de cada painel: quatro réguas de aço em volta, para o painel ficar rebaixado de verdade.
	def moldura(nome, largura, altura, centro, eixo):
		for sinal in (-1, 1):
			if eixo == "Y":      # face que olha para -Y ou +Y
				p.append(bloco(f"{nome}h{sinal}", (largura + 0.03, 0.02, 0.024), (centro[0], centro[1], centro[2] + sinal * altura / 2), m["aco"], 0.007, 2))
				p.append(bloco(f"{nome}v{sinal}", (0.024, 0.02, altura), (centro[0] + sinal * largura / 2, centro[1], centro[2]), m["aco"], 0.007, 2))
			else:                # face que olha para -X ou +X
				p.append(bloco(f"{nome}h{sinal}", (0.02, largura + 0.03, 0.024), (centro[0], centro[1], centro[2] + sinal * altura / 2), m["aco"], 0.007, 2))
				p.append(bloco(f"{nome}v{sinal}", (0.02, 0.024, altura), (centro[0], centro[1] + sinal * largura / 2, centro[2]), m["aco"], 0.007, 2))

	moldura("mold_f", L - 0.30, HC - 0.20, (0, -F / 2 - 0.006, z), "Y")
	moldura("mold_t", L - 0.30, HC - 0.20, (0, F / 2 + 0.006, z), "Y")
	for lado in (-1, 1):
		moldura(f"mold_l{lado}", F - 0.30, HC - 0.20, (lado * (L / 2 + 0.006), 0, z), "X")

	# Rebites ao longo das cintas, na frente e atrás.
	for i in range(-2, 3):
		if i == 0:
			continue
		for sy in (-1, 1):
			p.append(cilindro(f"rebite_c{i}{sy}", 0.011, 0.012, (i * 0.19, sy * (F / 2 + 0.018), TOPO - 0.03), m["latao"], 10, "Y"))
			p.append(cilindro(f"rebite_b{i}{sy}", 0.011, 0.012, (i * 0.19, sy * (F / 2 + 0.018), PE + 0.0375), m["latao"], 10, "Y"))

	# As alças dos lados.
	for lado in (-1, 1):
		x = lado * (L / 2 + 0.012)
		p.append(bloco(f"alca_base{lado}", (0.02, 0.34, 0.11), (x, 0, z + 0.02), m["escuro"], 0.008, 1))
		p.append(bloco(f"alca{lado}", (0.03, 0.26, 0.035), (x + lado * 0.018, 0, z + 0.02), m["latao"], 0.012, 2))

	# O filete de luz da junta: um anel fino logo abaixo da tampa, um nada
	# para dentro — a luz escapa pela fresta.
	p.append(bloco("filete", (L + 0.012, F + 0.012, 0.016), (0, 0, TOPO + 0.006), m["luz"]))

	# O que se vê com a tampa aberta: a borda de dentro e o núcleo aceso.
	p.append(bloco("borda_dentro", (L - 0.07, F - 0.07, 0.03), (0, 0, TOPO - 0.012), m["escuro"], 0.006, 1))
	p.append(bloco("nucleo", (L - 0.16, F - 0.16, 0.02), (0, 0, TOPO + 0.004), m["nucleo"]))

	return juntar("Corpo", p, (0, 0, 0))


def tampa(m):
	z = TOPO + 0.016 + HT / 2
	p = [bloco("tampa", (L + 0.03, F + 0.03, HT), (0, 0, z), m["tampa"], 0.06, 4)]

	# A cinta da borda e a espinha de latão que atravessa a tampa de frente a fundo.
	p.append(bloco("aro", (L + 0.055, F + 0.055, 0.055), (0, 0, TOPO + 0.016 + 0.0275), m["aco"], 0.012, 2))
	p.append(bloco("espinha", (0.30, F + 0.062, HT + 0.022), (0, 0, z + 0.004), m["latao"], 0.034, 3))
	p.append(bloco("espinha_centro", (0.20, F + 0.066, HT + 0.03), (0, 0, z + 0.004), m["escuro"], 0.03, 3))

	# O medalhão de cima, com as garras.
	topo = TOPO + 0.016 + HT + 0.019
	p.append(cilindro("medalhao", 0.15, 0.02, (0, 0, topo), m["aco"], 6, "Z", 0.006))
	p.append(cilindro("medalhao_fundo", 0.125, 0.026, (0, 0, topo), m["escuro"], 6, "Z", 0.003))
	for i in range(6):
		angulo = math.radians(60 * i)
		p.append(cilindro(f"rebite_m{i}", 0.01, 0.012, (0.137 * math.cos(angulo), 0.137 * math.sin(angulo), topo + 0.008), m["latao"], 10, "Z"))

	# As placas de blindagem de cima, uma de cada lado da espinha, com três
	# frestas de ventilação: sem elas a tampa era uma chapa lisa.
	for lado in (-1, 1):
		x = lado * (0.15 + (L / 2 - 0.15) / 2 - 0.012)
		p.append(bloco(f"placa_cima{lado}", (L / 2 - 0.30, F - 0.30, 0.014), (x, 0, TOPO + 0.016 + HT + 0.001), m["casco"], 0.006, 1))
		for i in (-1, 0, 1):
			p.append(bloco(f"fresta{lado}{i}", (L / 2 - 0.40, 0.03, 0.006), (x, i * 0.085, TOPO + 0.016 + HT + 0.008), m["escuro"], 0.002, 1))

	# Os reforços dos cantos da tampa.
	for sx in (-1, 1):
		for sy in (-1, 1):
			p.append(bloco(f"canto{sx}{sy}", (0.16, 0.16, HT * 0.62), (sx * (L / 2 - 0.05), sy * (F / 2 - 0.05), TOPO + 0.016 + HT * 0.31), m["aco"], 0.03, 2))

	# O trinco da frente: uma lingueta de aço que desce sobre a junta, com um losango aceso.
	yf = -F / 2 - 0.03
	p.append(bloco("trinco", (0.20, 0.035, 0.17), (0, yf, TOPO + 0.035), m["aco"], 0.014, 2))
	p.append(bloco("trinco_latao", (0.14, 0.04, 0.11), (0, yf - 0.004, TOPO + 0.035), m["latao"], 0.012, 2))
	p.append(bloco("trinco_luz", (0.05, 0.02, 0.05), (0, yf - 0.02, TOPO + 0.035), m["luz"], 0.004, 1, Matrix.Rotation(math.radians(45), 3, "Y")))

	# As dobradiças de trás.
	for lado in (-1, 1):
		p.append(cilindro(f"dobradica{lado}", 0.032, 0.18, (lado * 0.30, F / 2 + 0.03, TOPO + 0.014), m["aco"], 16, "X", 0.006))
		p.append(bloco(f"dobradica_asa{lado}", (0.14, 0.02, 0.11), (lado * 0.30, F / 2 + 0.024, TOPO + 0.075), m["aco"], 0.006, 1))

	return juntar("Tampa", p, (0, F / 2 + 0.03, TOPO + 0.014))


def lobos():
	"""O lobo do logotipo (assets/ui/icones/wolf.png, a silhueta) aceso no centro
	da placa da frente e no medalhão da tampa — só para a foto. No jogo quem o
	desenha é o palco, nos mesmos lugares, na cor da luz da caixa."""
	imagem = bpy.data.images.load(str(RAIZ / "src/assets/ui/icones/wolf.png"))
	m = bpy.data.materials.new("lobo")
	m.use_nodes = True
	nos, fios = m.node_tree.nodes, m.node_tree.links
	p = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
	figura = nos.new("ShaderNodeTexImage")
	figura.image = imagem
	p.inputs["Base Color"].default_value = (0, 0, 0, 1)
	p.inputs["Emission Color"].default_value = (*cor("ffa41c"), 1)
	p.inputs["Emission Strength"].default_value = 6.5
	fios.new(figura.outputs["Alpha"], p.inputs["Alpha"])

	def plano(nome, lado, centro, giro):
		bpy.ops.mesh.primitive_plane_add(size=lado, location=centro, rotation=giro)
		o = bpy.context.active_object
		o.name = nome
		o.data.materials.append(m)
		return o

	z = PE + HC / 2 - 0.005
	topo = TOPO + 0.016 + HT + 0.019 + 0.0145
	return [plano("lobo_frente", 0.25, (0, -F / 2 - 0.0305, z), (math.radians(90), 0, 0)),
		plano("lobo_cima", 0.2, (0, 0, topo), (0, 0, 0))]


# ---------------------------------------------------------------- foto

def estudio(transparente):
	"""O estúdio comum das fotos de loja (acabamento.py), mais as luzes da
	vitrine da caixa: a de dentro, dourada, que banha a tampa por baixo e a
	borda da frente, e dois recortes fortes que desenham o contorno contra o
	cartão escuro."""
	cena = acabamento.estudio(transparente, alvo=(0, 0, 0.35), fundo=(0.03, 0.04, 0.07), exposicao=-0.5)

	def luz(nome, tipo, pos, energia, cor_, tamanho, alvo=None):
		dado = bpy.data.lights.new(nome, tipo)
		dado.energy = energia
		dado.color = cor_
		if tipo == "AREA":
			dado.size = tamanho
		else:
			dado.shadow_soft_size = tamanho
		o = bpy.data.objects.new(nome, dado)
		cena.collection.objects.link(o)
		o.location = pos
		if alvo:
			o.rotation_euler = (Vector(alvo) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()

	ouro = cor(OURO)
	luz("dentro", "POINT", (0, -0.12, TOPO + 0.12), 70, ouro, 0.2)
	luz("contorno_esquerdo", "AREA", (-2.6, 0.6, 1.9), 420, (0.6, 0.78, 1.0), 1.0, (0, 0, 0.5))
	luz("contorno_de_cima", "AREA", (0.6, 1.6, 2.9), 160, (0.75, 0.85, 1.0), 1.4, (0, 0, 0.6))


def camera(pos, alvo, lente, orto=None):
	dado = bpy.data.cameras.new("camera")
	dado.lens = lente
	if orto:
		dado.type = "ORTHO"
		dado.ortho_scale = orto
	o = bpy.data.objects.new("camera", dado)
	bpy.context.scene.collection.objects.link(o)
	o.location = pos
	o.rotation_euler = (Vector(alvo) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
	bpy.context.scene.camera = o
	return o


def fotografar(caminho, largura, altura, pos, alvo, lente):
	cena = bpy.context.scene
	camera(pos, alvo, lente)
	cena.render.resolution_x = largura
	cena.render.resolution_y = altura
	cena.render.resolution_percentage = 100
	cena.render.image_settings.file_format = "PNG"
	cena.render.image_settings.color_mode = "RGBA"
	cena.render.filepath = str(caminho)
	bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- tudo

def main():
	bpy.ops.wm.read_factory_settings(use_empty=True)
	m = materiais()
	c = corpo(m)
	t = tampa(m)
	# A pintura: mais vértices nos painéis, a oclusão assada com as duas peças
	# no lugar (uma faz sombra na outra) e, por fim, as cores de quina e sombra.
	for peca in (c, t):
		refinar(peca)
	for peca in (c, t):
		assar_oclusao(peca)
	for peca in (c, t):
		pintar_vertices(peca)

	if not PREVIA and not BRINDE and not SO_FOTO:
		GLB.parent.mkdir(parents=True, exist_ok=True)
		bpy.ops.object.select_all(action="DESELECT")
		c.select_set(True)
		t.select_set(True)
		opcoes = dict(filepath=str(GLB), export_format="GLB", use_selection=True, export_apply=True, export_yup=True)
		# As cores de vértice (quina e fresta) vão junto: o nome da opção mudou entre as versões do Blender.
		nomes = {p.identifier for p in bpy.ops.export_scene.gltf.get_rna_type().properties}
		if "export_vertex_color" in nomes:
			opcoes.update(export_vertex_color="ACTIVE", export_all_vertex_colors=False)
		elif "export_colors" in nomes:
			opcoes.update(export_colors=True)
		bpy.ops.export_scene.gltf(**opcoes)
		print("caixa:", GLB, sum(len(o.data.polygons) for o in (c, t)), "faces")

	# A vitrine: a tampa entreaberta (o lobo do medalhão vai com ela) e a luz saindo.
	_, lobo_cima = lobos()
	bpy.context.view_layer.update()
	lobo_cima.parent = t
	lobo_cima.matrix_parent_inverse = t.matrix_world.inverted()
	t.rotation_euler = (math.radians(-ABERTURA), 0, 0)

	estudio(transparente=True)
	destino = pathlib.Path(PREVIA) if PREVIA else (FOTO_BRINDE if BRINDE else FOTO)
	destino.parent.mkdir(parents=True, exist_ok=True)
	bruta = pathlib.Path(bpy.app.tempdir) / "caixa_bruta.png"
	fotografar(bruta, 2 * 768, 2 * 384, (1.75, -3.0, 1.22), (0, 0, 0.57), 38.5)

	# Por cima da foto: o brilho, os raios e as estrelinhas, a partir da boca da caixa.
	from bpy_extras.object_utils import world_to_camera_view
	boca = world_to_camera_view(bpy.context.scene, bpy.context.scene.camera, Vector((0, -F / 4, TOPO + 0.1)))
	acabamento.acender(bruta, destino, (boca.x, boca.y), tuple(int(OURO[i:i + 2], 16) / 255 for i in (0, 2, 4)),
		768 * GRANDE, 384 * GRANDE, brilho=1.3, estrelas=14, fundo=(0.045, 0.05, 0.08) if PREVIA else None)
	print("foto:", destino)


main()
