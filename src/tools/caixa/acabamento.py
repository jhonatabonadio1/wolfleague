"""O acabamento das fotos de loja feitas no Blender: a matéria dos materiais
e o estúdio de fotografia. Dividido pela caixa de recompensa (caixa.py) e
pelas chaves da Segunda primária (../espacos/espacos.py): as duas fotos saem
com a mesma tinta, o mesmo metal e a mesma luz — as do palco da abertura
(src/scripts/ui/loot/LootStage.World.cs).

Jhon, 11/12: "ajeite a thumb da caixa também e dos conjuntos, deixando com
textura melhor". O que muda numa peça que era só cor, metal e aspereza:

- **verniz** por cima da tinta (o brilho de carro): um segundo reflexo, liso;
- **relevo fino**: casca de laranja na tinta, escovado no aço e no latão;
- **aspereza que varia** (manchas de polimento): o reflexo deixa de ser um
  degradê perfeito;
- **o estúdio**: painel grande de cima, régua comprida que risca o topo da
  peça, dois recortes por trás (frio e quente) e contraste de revista.

Só roda dentro do Blender (importa bpy).
"""
import bpy
from mathutils import Vector


def acabar(m, verniz=0.0, escovado=False, relevo=0.08, manchas=0.14):
	"""Dá matéria a um material que já tem o Principled montado. Não desfaz o
	que estiver ligado: o relevo novo entra por cima do que já havia na
	normal, e a variação soma à aspereza que já havia."""
	nos, fios = m.node_tree.nodes, m.node_tree.links
	p = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
	lugar = nos.new("ShaderNodeTexCoord")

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
		return n.outputs["Fac"] if "Fac" in n.outputs else n.outputs[0]

	def conta(tipo, a, b):
		c = nos.new("ShaderNodeMath")
		c.operation = tipo
		for i, v in enumerate((a, b)):
			if isinstance(v, (int, float)):
				c.inputs[i].default_value = v
			else:
				fios.new(v, c.inputs[i])
		return c.outputs["Value"]

	# O relevo: escovado (riscos finos deitados) ou casca de laranja.
	grao = ruido(55.0, 2.0, (1.0, 1.0, 70.0)) if escovado else ruido(240.0, 2.0)
	bossa = nos.new("ShaderNodeBump")
	bossa.inputs["Strength"].default_value = relevo
	bossa.inputs["Distance"].default_value = 0.002
	fios.new(grao, bossa.inputs["Height"])
	normal = p.inputs["Normal"]
	if normal.is_linked:
		fios.new(normal.links[0].from_socket, bossa.inputs["Normal"])
	fios.new(bossa.outputs["Normal"], normal)

	# A aspereza varia em manchas largas e num grão fino.
	varia = conta("ADD", conta("MULTIPLY", conta("SUBTRACT", ruido(3.2, 5.0), 0.5), manchas * 2.0),
		conta("MULTIPLY", conta("SUBTRACT", grao, 0.5), manchas * 0.6))
	aspereza = p.inputs["Roughness"]
	antes = aspereza.links[0].from_socket if aspereza.is_linked else aspereza.default_value
	soma = nos.new("ShaderNodeMath")
	soma.operation = "ADD"
	soma.use_clamp = True
	if isinstance(antes, float):
		soma.inputs[0].default_value = antes
	else:
		fios.new(antes, soma.inputs[0])
	fios.new(varia, soma.inputs[1])
	fios.new(soma.outputs["Value"], aspereza)

	if verniz > 0 and "Coat Weight" in p.inputs:
		p.inputs["Coat Weight"].default_value = verniz
		p.inputs["Coat Roughness"].default_value = 0.06
	return m


def estudio(transparente, alvo=(0, 0, 0.35), fundo=(0.018, 0.024, 0.045), amostras=192, exposicao=-0.7):
	"""O estúdio das fotos de loja: o motor, a revelação e as luzes, viradas
	para `alvo` (a frente das peças é -Y). `exposicao` em pontos de
	fotografia: peça escura pede mais (as chaves), tinta funda pede menos."""
	cena = bpy.context.scene
	cena.render.engine = "CYCLES"
	cena.cycles.samples = amostras
	cena.cycles.use_denoising = True
	cena.render.film_transparent = transparente

	# A revelação: contraste de revista, sem lavar a cor. (Os nomes mudam de uma
	# versão do Blender para outra: pega o que houver.)
	vista = cena.view_settings
	transformadas = [i.identifier for i in type(vista).bl_rna.properties["view_transform"].enum_items]
	for nome in ("AgX", "Filmic"):
		if nome in transformadas:
			vista.view_transform = nome
			break
	# (A lista de looks só existe depois de escolhida a transformada: tenta-se um a um.)
	for pedido in ("AgX - Punchy", "Punchy", "AgX - High Contrast", "High Contrast", "Medium High Contrast"):
		try:
			vista.look = pedido
			break
		except TypeError:
			continue

	# Abaixo do cheio: com as luzes cheias a tinta funda clareava e a luz acesa
	# desbotava para o branco.
	vista.exposure = exposicao
	print("revelação:", vista.view_transform, "/", vista.look, "/", vista.exposure)

	mundo = bpy.data.worlds.new("estudio")
	mundo.use_nodes = True
	ceu = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
	ceu.inputs[0].default_value = (*fundo, 1)
	ceu.inputs[1].default_value = 1.0
	cena.world = mundo

	def luz(nome, pos, energia, cor_, tamanho, largura=None):
		dado = bpy.data.lights.new(nome, "AREA")
		dado.energy = energia
		dado.color = cor_
		dado.size = tamanho
		if largura:
			dado.shape = "RECTANGLE"
			dado.size_y = largura
		o = bpy.data.objects.new(nome, dado)
		cena.collection.objects.link(o)
		o.location = pos
		o.rotation_euler = (Vector(alvo) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
		return o

	# O painel principal (de cima, da frente e da esquerda), a régua que risca
	# o topo, os dois recortes por trás e um preenchimento baixo, fraco.
	luz("principal", (-1.8, -2.6, 2.6), 430, (1.0, 0.95, 0.88), 2.0)
	luz("regua", (0.3, -0.4, 3.0), 90, (0.9, 0.95, 1.0), 3.2, 0.3)
	luz("recorte_frio", (2.4, 1.8, 2.0), 640, (0.5, 0.68, 1.0), 1.2)
	luz("recorte_quente", (-2.6, 1.6, 1.4), 300, (1.0, 0.78, 0.5), 1.0)
	luz("preenchimento", (2.2, -2.2, 0.6), 70, (0.8, 0.85, 1.0), 2.5)
	return cena
