"""As fotos dos itens Segunda primária (espaco2_conj1 a 4) para a loja.

Não é arma (Jhon, 28/11: "algo mais profissional, não precisa colocar uma
arma necessariamente"): uma chave de expansão blindada, no acabamento da
caixa de recompensa (tools/caixa/caixa.py) — casco escuro, ferragem de aço
e latão, filete de luz. Na frente, o "2" do espaço que se libera, aceso na
cor da raridade do item; ao lado, de uma a quatro barras acesas dizem de que
conjunto é. Quanto mais caro o conjunto, mais nobre o casco (o 4 é preto com
ferragem de latão). Feita inteira por código; a fonte é a Barlow Condensed
do jogo (OFL).

    /Applications/Blender.app/Contents/MacOS/Blender -b -P src/tools/espacos/espacos.py
    ... -- --previa /pasta          (fotos de conferência em fundo escuro, sem gravar nada no jogo)
    ... -- --so 3                   (só o conjunto 3)

Grava src/assets/ui/armas/espaco2_conj<N>.png (768x384, fundo transparente):
a pasta das fotos dos itens, que a loja, o inventário e o painel leem.
"""
import math
import pathlib
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

RAIZ = pathlib.Path(__file__).resolve().parents[3]
FOTOS = RAIZ / "src/assets/ui/armas"
FONTE = RAIZ / "src/assets/fonts/BarlowCondensed-Bold.ttf"

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIA = pathlib.Path(ARGS[ARGS.index("--previa") + 1]) if "--previa" in ARGS else None
SO = int(ARGS[ARGS.index("--so") + 1]) if "--so" in ARGS else None

# As medidas, em metros (X largura, Y fundo com a frente em -Y, Z altura).
W, H, D = 1.00, 0.56, 0.13   # o casco
BASE = 0.06                   # o conector de latão embaixo

# Por conjunto: a cor da raridade (UiTokens.Rarity: incomum, raro, épico,
# lendário — a mesma do item no Catalog.cs), o casco e a ferragem.
CONJUNTOS = {
	1: {"luz": "4fbf6a", "casco": "3a4350", "painel": "1a1f27", "ferragem": "aco"},
	2: {"luz": "4c8dff", "casco": "1b2740", "painel": "101827", "ferragem": "aco"},
	3: {"luz": "a46bff", "casco": "221a33", "painel": "120d1c", "ferragem": "aco"},
	4: {"luz": "ffb02e", "casco": "141416", "painel": "0a0a0c", "ferragem": "latao"},
}


# ---------------------------------------------------------------- materiais

def cor(hexa):
	"""#rrggbb para linear (o Blender pinta em linear)."""
	c = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
	return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(nome, cor_, metal, aspereza, emissao=None, forca=0.0):
	m = bpy.data.materials.new(nome)
	m.use_nodes = True
	p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
	p.inputs["Base Color"].default_value = (*cor_, 1)
	p.inputs["Metallic"].default_value = metal
	p.inputs["Roughness"].default_value = aspereza
	if emissao:
		p.inputs["Emission Color"].default_value = (*emissao, 1)
		p.inputs["Emission Strength"].default_value = forca
	return m


def materiais(conj):
	c = CONJUNTOS[conj]
	m = {
		"casco": material("casco", cor(c["casco"]), 0.6, 0.38),
		"painel": material("painel", cor(c["painel"]), 0.3, 0.62),
		"aco": material("aco", cor("8a95a4"), 1.0, 0.3),
		"latao": material("latao", cor("d9a441"), 1.0, 0.24),
		"escuro": material("escuro", cor("07090d"), 0.3, 0.55),
		# Forte o bastante para acender, fraco o bastante para não estourar em branco.
		# A base escura deixa a cor vir da emissão: com a base clara, a luz do estúdio a desbotava.
		"luz": material("luz", tuple(x * 0.3 for x in cor(c["luz"])), 0.0, 0.4, cor(c["luz"]), 1.8),
		# A barra apagada é neutra: tingida, a do conjunto 1 parecia acesa.
		"apagada": material("apagada", cor("2a2f37"), 0.4, 0.5),
	}
	m["ferragem"] = m[c["ferragem"]]
	return m


# ---------------------------------------------------------------- peças

def nova(nome, bm, mat, chanfro=0.0, segmentos=2):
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


def bloco(nome, tamanho, centro, mat, chanfro=0.0, segmentos=2):
	bm = bmesh.new()
	bmesh.ops.create_cube(bm, size=1)
	bmesh.ops.scale(bm, vec=Vector(tamanho), verts=bm.verts)
	bmesh.ops.translate(bm, vec=Vector(centro), verts=bm.verts)
	return nova(nome, bm, mat, chanfro, segmentos)


def parafuso(nome, centro, mat):
	"""Cabeça de parafuso na frente (olha para -Y), com a fenda."""
	bm = bmesh.new()
	bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.019, radius2=0.016, depth=0.012)
	bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"), verts=bm.verts)
	bmesh.ops.translate(bm, vec=Vector(centro), verts=bm.verts)
	p = [nova(nome, bm, mat, 0.003, 2)]
	p.append(bloco(nome + "_fenda", (0.026, 0.006, 0.005), Vector(centro) + Vector((0, -0.005, 0)), bpy.data.materials["escuro"]))
	return p


def texto(nome, conteudo, tamanho, centro, mat, relevo=0.014):
	"""Um texto em relevo na frente, na fonte do jogo, centrado em `centro`."""
	dado = bpy.data.curves.new(nome, "FONT")
	dado.body = conteudo
	dado.font = bpy.data.fonts.load(str(FONTE))
	dado.size = tamanho
	dado.extrude = relevo / 2
	dado.bevel_depth = 0.002
	dado.align_x = "CENTER"
	dado.align_y = "CENTER"
	o = bpy.data.objects.new(nome, dado)
	bpy.context.collection.objects.link(o)
	o.data.materials.append(mat)
	o.rotation_euler = (math.radians(90), 0, 0)   # deitado no XY: em pé, olhando para -Y
	o.location = centro
	return o


def chave(conj, m):
	"""A chave de expansão inteira, com a base no chão (z = 0)."""
	p = []
	z0 = BASE
	zc = z0 + H / 2
	frente = -D / 2

	# O casco e os trilhos dos lados.
	p.append(bloco("casco", (W, D, H), (0, 0, zc), m["casco"], 0.03, 3))
	for lado in (-1, 1):
		p.append(bloco(f"trilho{lado}", (0.035, D + 0.016, H - 0.08), (lado * (W / 2 + 0.004), 0, zc), m["ferragem"], 0.008, 2))

	# Respiros nos lados: o casco tem espessura, e o lado que a câmera vê não fica liso.
	for lado in (-1, 1):
		for i in range(5):
			z = zc - 0.12 + i * 0.06
			p.append(bloco(f"respiro{lado}{i}", (0.01, D * 0.6, 0.016), (lado * (W / 2 + 0.022), 0, z), m["escuro"], 0.003, 1))

	# O conector de latão embaixo: a lâmina e os contatos.
	p.append(bloco("lamina", (W - 0.22, D * 0.55, BASE), (0, 0, BASE / 2 + 0.004), m["escuro"], 0.006, 2))
	n = 11
	passo = (W - 0.28) / n
	for i in range(n):
		x = -(W - 0.28) / 2 + passo * (i + 0.5)
		p.append(bloco(f"contato{i}", (passo * 0.62, 0.008, BASE * 0.78), (x, -D * 0.275 - 0.002, BASE / 2), m["latao"], 0.002, 1))

	# A tampa de cima: a pega, com o rebaixo para o dedo.
	p.append(bloco("pega", (W * 0.56, D + 0.02, 0.045), (0, 0, z0 + H + 0.012), m["ferragem"], 0.012, 3))
	p.append(bloco("rebaixo", (W * 0.3, 0.012, 0.018), (0, frente - 0.006, z0 + H + 0.012), m["escuro"], 0.004, 2))

	# A placa da frente, rebaixada, com o filete de luz em volta.
	pw, ph = W - 0.15, H - 0.13
	py = frente - 0.003
	p.append(bloco("placa", (pw, 0.01, ph), (0, py, zc), m["painel"], 0.006, 2))
	f = 0.007
	for nome, tam, centro in (
		("filete_cima", (pw + f, 0.006, f), (0, py - 0.004, zc + ph / 2)),
		("filete_baixo", (pw + f, 0.006, f), (0, py - 0.004, zc - ph / 2)),
		("filete_esq", (f, 0.006, ph + f), (-pw / 2, py - 0.004, zc)),
		("filete_dir", (f, 0.006, ph + f), (pw / 2, py - 0.004, zc)),
	):
		p.append(bloco(nome, tam, centro, m["luz"]))

	# O "2" do espaço, aceso, à esquerda; uma divisória; as barras do conjunto à direita.
	xd = 0.16
	p.append(texto("dois", "2", 0.46, (-0.11, py - 0.012, zc - 0.012), m["luz"]))
	# A marca do jogo (as três garras da caixa), pequena, no canto da placa.
	for i, dx in enumerate((-0.022, 0, 0.022)):
		alto = 0.05 if i == 1 else 0.04
		g = bloco(f"garra{i}", (0.009, 0.008, alto), (0, 0, 0), m["ferragem"], 0.003, 1)
		g.location = (-pw / 2 + 0.07 + dx, py - 0.006, zc + ph / 2 - 0.06)
		g.rotation_euler = (0, math.radians(-16), 0)
		p.append(g)
	p.append(bloco("divisoria", (0.012, 0.012, ph - 0.12), (xd, py - 0.006, zc), m["ferragem"], 0.003, 1))
	bx = xd + (pw / 2 - xd) / 2
	bh, bgap = 0.036, 0.022
	total = 4 * bh + 3 * bgap
	for i in range(4):
		z = zc - total / 2 + bh / 2 + i * (bh + bgap)
		mat = m["luz"] if i < conj else m["apagada"]
		p.append(bloco(f"barra{i}", (0.15, 0.012, bh), (bx, py - 0.007, z), mat, 0.006, 2))

	# Parafusos nos cantos da placa.
	for sx in (-1, 1):
		for sz in (-1, 1):
			p += parafuso(f"parafuso{sx}{sz}", (sx * (W / 2 - 0.045), frente - 0.002, zc + sz * (H / 2 - 0.045)), m["ferragem"])

	return p


# ---------------------------------------------------------------- foto

def estudio(transparente):
	cena = bpy.context.scene
	cena.render.engine = "CYCLES"
	cena.cycles.samples = 128
	cena.cycles.use_denoising = True
	cena.render.film_transparent = transparente
	transformadas = [i.identifier for i in type(cena.view_settings).bl_rna.properties["view_transform"].enum_items]
	if "Filmic" in transformadas:
		cena.view_settings.view_transform = "Filmic"
	mundo = bpy.data.worlds.new("estudio")
	mundo.use_nodes = True
	fundo = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
	fundo.inputs[0].default_value = (0.02, 0.03, 0.06, 1)
	fundo.inputs[1].default_value = 1.0
	cena.world = mundo

	def luz(nome, pos, energia, cor_, tamanho):
		dado = bpy.data.lights.new(nome, "AREA")
		dado.energy = energia
		dado.color = cor_
		dado.size = tamanho
		o = bpy.data.objects.new(nome, dado)
		cena.collection.objects.link(o)
		o.location = pos
		o.rotation_euler = (Vector((0, 0, 0.32)) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()

	# As luzes da caixa: as fotos da loja ficam com a mesma luz.
	luz("principal", (-1.8, -2.6, 2.6), 420, (1.0, 0.95, 0.88), 2.0)
	luz("recorte", (2.4, 1.8, 2.0), 520, (0.55, 0.7, 1.0), 1.2)
	luz("preenchimento", (2.2, -2.2, 0.6), 90, (0.8, 0.85, 1.0), 2.5)


def fotografar(caminho, pos, alvo, lente):
	cena = bpy.context.scene
	dado = bpy.data.cameras.new("camera")
	dado.lens = lente
	cam = bpy.data.objects.new("camera", dado)
	cena.collection.objects.link(cam)
	cam.location = pos
	cam.rotation_euler = (Vector(alvo) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
	cena.camera = cam
	cena.render.resolution_x = 768
	cena.render.resolution_y = 384
	cena.render.resolution_percentage = 100
	cena.render.image_settings.file_format = "PNG"
	cena.render.image_settings.color_mode = "RGBA"
	cena.render.filepath = str(caminho)
	bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- tudo

def uma(conj):
	bpy.ops.wm.read_factory_settings(use_empty=True)
	m = materiais(conj)
	pecas = chave(conj, m)
	# Virada para a câmera vir da frente e da direita, como a caixa.
	raiz = bpy.data.objects.new("chave", None)
	bpy.context.collection.objects.link(raiz)
	for peca in pecas:
		peca.parent = raiz
	raiz.rotation_euler = (0, 0, math.radians(-30))

	estudio(transparente=PREVIA is None)
	destino = (PREVIA if PREVIA else FOTOS) / f"espaco2_conj{conj}.png"
	destino.parent.mkdir(parents=True, exist_ok=True)
	fotografar(destino, (1.3, -2.75, 1.3), (0.04, 0, BASE + H / 2 - 0.03), 56)
	print("foto:", destino)


for conj in ([SO] if SO else (1, 2, 3, 4)):
	uma(conj)
