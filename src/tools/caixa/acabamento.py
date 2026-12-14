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


# ---------------------------------------------------------------- textura de fotografia

def texturizar(m, nome, escala=1.0, verniz=0.0, relevo=0.35, lascas=0.0, nu=(0.6, 0.63, 0.66), aspereza=1.0):
	"""Veste um material com um conjunto de fotografia (texturas.py): a cor da
	foto vira detalhe sobre a cor que o material já tem (dividida pela média
	dela), a aspereza varia como a da foto e o relevo vem do mapa de altura.
	Sem mapa de textura na peça: a foto é projetada pelos três lados (caixa),
	`escala` ladrilhos por metro.

	`lascas` (0 a 1) é para a tinta: onde a foto tem a tinta riscada ou
	lascada, aparece o metal `nu` por baixo, sem verniz. `verniz` é a camada
	lisa por cima da tinta inteira."""
	import texturas
	arquivos = texturas.garantir(nome)
	media_cor, media_aspereza = texturas.MEDIAS[nome]
	nos, fios = m.node_tree.nodes, m.node_tree.links
	p = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
	lugar = nos.new("ShaderNodeTexCoord")
	mapa = nos.new("ShaderNodeMapping")
	mapa.inputs["Scale"].default_value = (escala, escala, escala)
	fios.new(lugar.outputs["Object"], mapa.inputs["Vector"])

	def foto(qual, cor_=False):
		n = nos.new("ShaderNodeTexImage")
		n.image = bpy.data.images.load(str(arquivos[qual]), check_existing=True)
		if not cor_:
			n.image.colorspace_settings.name = "Non-Color"
		n.projection = "BOX"
		n.projection_blend = 0.25
		fios.new(mapa.outputs["Vector"], n.inputs["Vector"])
		return n.outputs["Color"]

	def conta(tipo, a, b, prende=False):
		c = nos.new("ShaderNodeMath")
		c.operation = tipo
		c.use_clamp = prende
		for i, v in enumerate((a, b)):
			if isinstance(v, (int, float)):
				c.inputs[i].default_value = v
			else:
				fios.new(v, c.inputs[i])
		return c.outputs["Value"]

	def mistura(tipo, fator, a, b):
		x = nos.new("ShaderNodeMix")
		x.data_type = "RGBA"
		x.blend_type = tipo
		if isinstance(fator, (int, float)):
			x.inputs["Factor"].default_value = fator
		else:
			fios.new(fator, x.inputs["Factor"])
		for nome_, v in (("A", a), ("B", b)):
			entrada = next(i for i in x.inputs if i.name == nome_ and i.type == "RGBA")
			if isinstance(v, tuple):
				entrada.default_value = (*v[:3], 1)
			else:
				fios.new(v, entrada)
		return next(o for o in x.outputs if o.type == "RGBA")

	def antes(entrada):
		return entrada.links[0].from_socket if entrada.is_linked else None

	cor_foto = foto("cor", cor_=True)
	base = p.inputs["Base Color"]
	cor_antes = antes(base) or tuple(base.default_value)

	if lascas > 0:
		# A tinta: a foto dá o tom (claro e escuro) e onde ela lascou. A cor é a do material.
		canais = nos.new("ShaderNodeSeparateColor")
		fios.new(cor_foto, canais.inputs["Color"])
		claro = nos.new("ShaderNodeRGBToBW")
		fios.new(cor_foto, claro.inputs["Color"])
		media = 0.2126 * media_cor[0] + 0.7152 * media_cor[1] + 0.0722 * media_cor[2]
		tom = nos.new("ShaderNodeMapRange")
		tom.inputs["From Min"].default_value = 0.0
		tom.inputs["From Max"].default_value = media * 2.0
		tom.inputs["To Min"].default_value = 0.72
		tom.inputs["To Max"].default_value = 1.28
		fios.new(claro.outputs["Val"], tom.inputs["Value"])
		tom_cor = nos.new("ShaderNodeCombineColor")
		for canal in ("Red", "Green", "Blue"):
			fios.new(tom.outputs["Result"], tom_cor.inputs[canal])
		pintada = mistura("MULTIPLY", 1.0, cor_antes, tom_cor.outputs["Color"])
		lasca = nos.new("ShaderNodeMapRange")
		lasca.inputs["From Min"].default_value = 0.16
		lasca.inputs["From Max"].default_value = 0.42
		lasca.inputs["To Max"].default_value = lascas
		fios.new(canais.outputs["Red"], lasca.inputs["Value"])
		lascado = lasca.outputs["Result"]
		fios.new(mistura("MIX", lascado, pintada, nu), base)
		metal = p.inputs["Metallic"]
		fios.new(conta("MAXIMUM", antes(metal) or metal.default_value, lascado), metal)
	else:
		# O metal: a foto dividida pela média dela, por cima da cor do material.
		detalhe = mistura("DIVIDE", 1.0, cor_foto, tuple(media_cor))
		fios.new(mistura("MULTIPLY", 1.0, cor_antes, detalhe), base)
		lascado = None

	# A aspereza varia como a da foto, em volta da que o material tinha.
	entrada = p.inputs["Roughness"]
	varia = conta("MULTIPLY", conta("SUBTRACT", foto("aspereza"), media_aspereza), aspereza)
	fios.new(conta("ADD", antes(entrada) or entrada.default_value, varia, prende=True), entrada)

	# O relevo, do mapa de altura da foto, por cima do que já houver na normal.
	bossa = nos.new("ShaderNodeBump")
	bossa.inputs["Strength"].default_value = relevo
	bossa.inputs["Distance"].default_value = 0.004
	fios.new(foto("relevo"), bossa.inputs["Height"])
	normal = p.inputs["Normal"]
	if normal.is_linked:
		fios.new(normal.links[0].from_socket, bossa.inputs["Normal"])
	fios.new(bossa.outputs["Normal"], normal)

	if verniz > 0 and "Coat Weight" in p.inputs:
		p.inputs["Coat Roughness"].default_value = 0.06
		if lascado is not None:
			fios.new(conta("MULTIPLY", conta("SUBTRACT", 1.0, lascado), verniz), p.inputs["Coat Weight"])
		else:
			p.inputs["Coat Weight"].default_value = verniz
	return m


# ---------------------------------------------------------------- a luz por cima da foto

def _borrar(img, raio):
	"""Borrão macio (três passadas de caixa, quase um gaussiano) de uma imagem
	altura x largura x canais."""
	import numpy as np
	raio = max(1, int(raio))
	saida = img
	for _ in range(3):
		for eixo in (0, 1):
			n = saida.shape[eixo]
			borda = [(0, 0)] * saida.ndim
			borda[eixo] = (raio + 1, raio)
			soma = np.cumsum(np.pad(saida, borda, mode="edge"), axis=eixo)
			alto = np.take(soma, np.arange(2 * raio + 1, 2 * raio + 1 + n), axis=eixo)
			baixo = np.take(soma, np.arange(0, n), axis=eixo)
			saida = (alto - baixo) / (2 * raio + 1)
	return saida


def acender(origem, destino, centro, cor_, largura, altura, raios=1.0, estrelas=10, brilho=1.0, clarao=1.0, fundo=None, semente=7):
	"""A luz que a foto do Blender não tem, posta por cima dela: o brilho em
	volta do que está aceso (o que passa do claro espalha), um leque de raios
	saindo de `centro` (em fração da imagem, a partir de baixo e da esquerda)
	e estrelinhas de quatro pontas em volta; e o `clarao`: uma aura larga por
	trás da peça, um risco de luz deitado que atravessa a boca (o de lente de
	cinema) e uma estrela grande no meio dela — para os lados, que num cartão
	largo e baixo é espaço de graça. Tudo na cor `cor_` (0 a 1, de tela). A luz fora da peça vira transparência: a foto continua sem fundo.

	`origem` é a foto grande (o dobro de `largura` x `altura` fica nítido);
	`destino` sai no tamanho pedido. Com `fundo` (uma cor), grava também a foto
	sobre ela em `destino` + ".previa.png", para conferir como fica num cartão
	escuro."""
	import numpy as np

	imagem = bpy.data.images.load(str(origem))
	w, h = imagem.size
	px = np.empty(w * h * 4, dtype=np.float32)
	imagem.pixels.foreach_get(px)
	bpy.data.images.remove(imagem)
	px = px.reshape(h, w, 4)   # de baixo para cima
	rgb, a = px[..., :3], px[..., 3:4]
	pre = rgb * a
	tom = np.array(cor_, dtype=np.float32)
	peca = np.argwhere(a[..., 0] > 0.5)
	if len(peca):
		print(f"a peça: de {peca[:, 0].min() / h:.3f} a {peca[:, 0].max() / h:.3f} da altura, de {peca[:, 1].min() / w:.3f} a {peca[:, 1].max() / w:.3f} da largura")

	# O brilho: o que passa do claro espalha em dois raios, um curto e um largo.
	claro = pre.max(axis=2, keepdims=True)
	# (Mais o que é quente: é a luz da peça que brilha, não o reflexo branco do estúdio.)
	quente = np.clip((pre[..., 0:1] - pre[..., 2:3]) * 2.5, 0.2, 1.0)
	aceso = pre * np.clip((claro - 0.72) / 0.28, 0.0, 1.0) * quente
	luz = (_borrar(aceso, h * 0.012) * 0.9 + _borrar(aceso, h * 0.05) * 0.75 + _borrar(aceso, h * 0.14) * 0.6) * brilho

	y, x = np.mgrid[0:h, 0:w].astype(np.float32)
	dx, dy = (x - centro[0] * w) / h, (y - centro[1] * h) / h
	r = np.sqrt(dx * dx + dy * dy)
	angulo = np.arctan2(dy, dx)
	sorte = np.random.RandomState(semente)

	# Os raios: um leque para cima, cada um com a sua largura e o seu alcance.
	if raios > 0:
		leque = np.zeros((h, w), dtype=np.float32)
		for _ in range(14):
			meio = sorte.uniform(0.2, np.pi - 0.2)
			fino = sorte.uniform(0.025, 0.07)
			alcance = sorte.uniform(0.3, 0.5)
			forca = sorte.uniform(0.5, 1.0)
			leque += forca * np.exp(-((angulo - meio) / fino) ** 2) * np.clip(1.0 - r / alcance, 0.0, 1.0) ** 1.6
		# Um clarão macio no pé do leque.
		leque += 0.9 * np.exp(-(r / 0.16) ** 2)
		leque *= np.clip(dy / 0.03 + 0.4, 0.0, 1.0)
		luz = luz + leque[..., None] * (tom * 0.65 + 0.35) * 2.1 * raios

	# As estrelinhas: quatro pontas e um miolo, espalhadas por cima da abertura.
	for _ in range(estrelas):
		ex = centro[0] * w + sorte.uniform(-0.46, 0.46) * h
		ey = centro[1] * h + sorte.uniform(0.02, 0.36) * h
		tamanho = sorte.uniform(0.012, 0.034) * h
		ux, uy = (x - ex) / tamanho, (y - ey) / tamanho
		estrela = np.exp(-np.abs(ux) * 1.1) * np.exp(-(uy * 5.5) ** 2) + np.exp(-np.abs(uy) * 1.1) * np.exp(-(ux * 5.5) ** 2)
		estrela += 1.4 * np.exp(-(ux * ux + uy * uy) * 9.0)
		luz = luz + estrela[..., None] * (tom * 0.45 + 0.55) * sorte.uniform(0.55, 1.0)

	if clarao > 0:
		# A aura: só por trás (em cima da peça ela lavaria a tinta).
		aura = np.exp(-((dx / 0.8) ** 2 + ((dy - 0.04) / 0.22) ** 2))
		luz = luz + aura[..., None] * tom * 0.55 * clarao * (1.0 - a)
		# O risco deitado e a estrela grande, na boca da caixa.
		risco = np.exp(-(dy / 0.011) ** 2) * np.exp(-np.abs(dx) / 0.5) + 0.5 * np.exp(-(dy / 0.035) ** 2) * np.exp(-np.abs(dx) / 0.22)
		ux, uy = dx / 0.085, dy / 0.085
		grande = np.exp(-np.abs(uy) * 1.4) * np.exp(-(ux * 7.0) ** 2) + 1.0 * np.exp(-(ux * ux + uy * uy) * 5.0)
		luz = luz + (risco + grande)[..., None] * (tom * 0.5 + 0.5) * 0.9 * clarao

	# A luz morre antes da beira da foto: cortada reta, a beira aparecia no cartão.
	beira_x = np.clip(np.minimum(x, w - 1 - x) / (0.1 * w), 0.0, 1.0)
	beira_y = np.clip(np.minimum(y, h - 1 - y) / (0.05 * h), 0.0, 1.0)
	luz = luz * (beira_x * beira_x * (3 - 2 * beira_x) * beira_y * beira_y * (3 - 2 * beira_y))[..., None]

	# Soma por cima; fora da peça, a força da luz é a transparência dela.
	junto = pre + luz
	# (A raiz deixa a luz fraca mais cheia: com a força pura, o raio saía cor de lama sobre o escuro.)
	forca = np.clip(np.sqrt(luz.max(axis=2, keepdims=True)) * 1.1, 0.0, 1.0)
	alfa = a + forca * (1.0 - a)

	# Metade do tamanho, pela média (com a cor já multiplicada pela transparência).
	fx, fy = w // largura, h // altura
	junto = junto[:altura * fy, :largura * fx].reshape(altura, fy, largura, fx, 3).mean(axis=(1, 3))
	alfa = alfa[:altura * fy, :largura * fx].reshape(altura, fy, largura, fx, 1).mean(axis=(1, 3))
	# O que quase não se vê some: o jogo recorta a foto pelo que ela ocupa.
	alfa = np.where(alfa < 0.035, 0.0, alfa)
	cor_final = np.clip(junto / np.maximum(alfa, 1e-4), 0.0, 1.0) * (alfa > 0)

	def gravar(caminho, cores, alfas):
		nova = bpy.data.images.new("foto", largura, altura, alpha=True)
		nova.alpha_mode = "STRAIGHT"
		nova.pixels.foreach_set(np.concatenate([cores, alfas], axis=2).astype(np.float32).ravel())
		nova.filepath_raw = str(caminho)
		nova.file_format = "PNG"
		nova.save()
		bpy.data.images.remove(nova)

	gravar(destino, cor_final, alfa)
	# O que a foto ocupa: é por este retângulo que o jogo a recorta no cartão
	# (quanto mais luz em volta, menor a peça aparece).
	cheio = np.argwhere(alfa[..., 0] > 0)
	if len(cheio):
		(y0, x0), (y1, x1) = cheio.min(axis=0), cheio.max(axis=0)
		print(f"ocupa: {x1 - x0 + 1} x {y1 - y0 + 1} de {largura} x {altura}")
	if fundo is not None:
		chao = np.array(fundo, dtype=np.float32)
		gravar(str(destino) + ".previa.png", cor_final * alfa + chao * (1.0 - alfa), np.ones_like(alfa))
