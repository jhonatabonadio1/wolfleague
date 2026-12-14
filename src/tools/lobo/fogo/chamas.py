# As folhas de quadros do fogo (assets/efeitos/fogo_folha_*.png; FireFx.cs): fogo simulado de verdade, no
# lugar das chamas desenhadas com ruído no shader (Jhon, 12/12: "parecem umas formas mexendo"). O Blender
# simula o gás (Mantaflow), e aqui cada quadro da simulação é olhado de frente e vira um quadro da folha:
#
#   R  o calor: a luz da chama somada ao longo do olhar (o shader dá a cor por ele: fogo_rampa)
#   G  o quanto o fogo e a fumaça tapam o que está atrás
#   B  só a fumaça (a fuligem escura por cima do fogo)
#
# Duas folhas de 8 × 8 quadros:
#   chama    uma chama acesa sem parar, em laço (o fim se mistura com o começo)
#   estouro  uma bola de fogo que abre, rola para cima e vira fumaça (uma vez só)
#
# Como rodar (sem tela; uns minutos cada):
#   Blender -b --python src/tools/lobo/fogo/chamas.py -- chama   src/assets/efeitos/fogo_folha_chama.png
#   Blender -b --python src/tools/lobo/fogo/chamas.py -- estouro src/assets/efeitos/fogo_folha_estouro.png
# (um terceiro argumento é a pasta do cache da simulação; com ela já cheia, só refaz a folha)
import bpy, sys, os, zlib, struct, tempfile, time
import numpy as np
import openvdb as vdb

argv = sys.argv[sys.argv.index('--') + 1:]
QUAL, SAIDA = argv[0], argv[1]
CACHE = argv[2] if len(argv) > 2 else tempfile.mkdtemp(prefix='chamas_')

LADO = 8          # quadros por lado da folha
QUADRO = 192      # pixels de cada quadro

# Cada simulação: o domínio (m), a resolução, de onde o fogo sai e como a folha é tirada dela.
SIMS = {
	'chama': dict(
		dominio=(1.3, 1.3, 2.3), res=144, quadros_sim=150,
		# o que entra na folha: a partir do quadro em que a chama já está de pé, um a cada passo
		primeiro=54, passo=1, mistura=14,
		fonte=dict(raio=0.12, altura=0.06, z=0.12, combustivel=1.0, sobe=0.9, ate=None),
		gas=dict(burning_rate=0.68, flame_smoke=0.25, flame_vorticity=0.9, vorticity=0.25, time_scale=1.25,
			flame_ignition=1.4, flame_max_temp=3.2, beta=1.6),
		vento=dict(forca=0.65, tamanho=0.4, ruido=1.4),
		# a janela da simulação que vira o quadro (m): largura e altura ("base": a quanto do chão ela começa);
		# "pe": a fração de baixo do quadro em que o pé da chama some
		janela=(1.0, 2.0), pe=0.2, luz=7.5, tapa_fogo=5.0, tapa_fumaca=7.0, afia=1.35,
	),
	'estouro': dict(
		dominio=(4.0, 4.0, 4.0), res=128, quadros_sim=72,
		primeiro=6, passo=1, mistura=0,
		fonte=dict(raio=0.42, altura=None, z=1.5, combustivel=2.0, sobe=0.0, ate=5, normal=9.0),
		gas=dict(burning_rate=0.36, flame_smoke=1.6, flame_vorticity=1.2, vorticity=0.4, time_scale=1.1,
			flame_ignition=1.5, flame_max_temp=3.0, beta=1.0, use_dissolve_smoke=True, dissolve_speed=55),
		vento=dict(forca=2.6, tamanho=0.7, ruido=1.5),
		janela=(2.7, 2.7), base=0.45, luz=2.4, tapa_fogo=4.0, tapa_fumaca=13.0, afia=1.9,
	),
}
SIM = SIMS[QUAL]


def simular():
	bpy.ops.wm.read_factory_settings(use_empty=True)
	cena = bpy.context.scene
	cena.render.fps = 30
	cena.frame_start, cena.frame_end = 1, SIM['quadros_sim']
	dx, dy, dz = SIM['dominio']
	bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, dz / 2))
	dom = bpy.context.object
	dom.scale = (dx, dy, dz)
	bpy.ops.object.transform_apply(scale=True)
	mod = dom.modifiers.new('gas', 'FLUID')
	mod.fluid_type = 'DOMAIN'
	d = mod.domain_settings
	d.domain_type = 'GAS'
	d.resolution_max = SIM['res']
	d.use_adaptive_domain = False
	d.cache_type = 'ALL'
	d.cache_data_format = 'OPENVDB'
	d.openvdb_data_depth = '32'
	d.cache_directory = CACHE
	d.cache_frame_start, d.cache_frame_end = 1, SIM['quadros_sim']
	for nome, valor in SIM['gas'].items():
		setattr(d, nome, valor)

	f = SIM['fonte']
	if f['altura']:
		bpy.ops.mesh.primitive_cylinder_add(radius=f['raio'], depth=f['altura'], location=(0, 0, f['z']))
	else:
		bpy.ops.mesh.primitive_ico_sphere_add(radius=f['raio'], subdivisions=3, location=(0, 0, f['z']))
	fonte = bpy.context.object
	m2 = fonte.modifiers.new('fogo', 'FLUID')
	m2.fluid_type = 'FLOW'
	s = m2.flow_settings
	s.flow_type = 'FIRE'
	s.flow_behavior = 'INFLOW'
	s.fuel_amount = f['combustivel']
	s.use_initial_velocity = True
	s.velocity_coord = (0, 0, f['sobe'])
	s.velocity_normal = f.get('normal', 0.0)
	s.surface_distance = 1.0
	if f['ate']:
		# o estouro: o combustível entra só nos primeiros quadros
		s.use_inflow = True
		s.keyframe_insert('use_inflow', frame=1)
		s.use_inflow = False
		s.keyframe_insert('use_inflow', frame=f['ate'])
	else:
		# a chama respira: o combustível sobe e desce um pouco, para ela não ser um jato parado
		for q in range(1, SIM['quadros_sim'] + 1, 3):
			s.fuel_amount = f['combustivel'] * (0.8 + 0.4 * np.random.default_rng(q).random())
			s.keyframe_insert('fuel_amount', frame=q)

	v = SIM['vento']
	bpy.ops.object.effector_add(type='TURBULENCE', location=(0, 0, dz * 0.45))
	campo = bpy.context.object.field
	campo.strength, campo.size, campo.noise = v['forca'], v['tamanho'], v['ruido']
	campo.flow = 0.0

	bpy.context.view_layer.objects.active = dom
	t = time.time()
	bpy.ops.fluid.bake_all()
	print(f'SIMULADO em {time.time() - t:.0f} s, em {CACHE}')


def grade(grids, nome, forma):
	"""A grade pedida como um bloco [x, y, z] do tamanho do domínio."""
	bloco = np.zeros(forma, dtype=np.float32)
	for g in grids:
		if g.name == nome:
			(x0, y0, z0), (x1, y1, z1) = g.evalActiveVoxelBoundingBox()
			if x1 < x0:
				break
			x0, y0, z0 = max(x0, 0), max(y0, 0), max(z0, 0)
			parte = np.zeros((min(x1, forma[0] - 1) - x0 + 1, min(y1, forma[1] - 1) - y0 + 1, min(z1, forma[2] - 1) - z0 + 1), dtype=np.float32)
			g.copyToArray(parte, ijk=(x0, y0, z0))
			bloco[x0:x0 + parte.shape[0], y0:y0 + parte.shape[1], z0:z0 + parte.shape[2]] = parte
			break
	return bloco


def olhar(arquivo, forma, celula):
	"""Um quadro da simulação visto de frente (ao longo do Y): o calor, o que tapa e a fumaça, [z, x]."""
	lido = vdb.readAll(arquivo)
	grids = lido[0] if isinstance(lido, (list, tuple)) and lido and isinstance(lido[0], (list, tuple)) else lido
	chama = np.clip(grade(grids, 'flame', forma), 0.0, 1.0)
	fumaca = np.clip(grade(grids, 'density', forma), 0.0, None)
	# A luz de cada célula (afiada: o miolo da chama pesa mais que a névoa em volta) atravessa o que está
	# entre ela e quem olha.
	luz = chama ** SIM['afia']
	tapa = (chama * SIM['tapa_fogo'] + fumaca * SIM['tapa_fumaca']) * celula
	# (de quem olha, y = 0, para o fundo)
	passa = np.exp(-np.cumsum(tapa, axis=1))
	antes = np.concatenate([np.ones_like(passa[:, :1]), passa[:, :-1]], axis=1)
	calor = (luz * antes).sum(axis=1) * celula * SIM['luz']
	cobre = 1.0 - passa[:, -1]
	so_fumaca = 1.0 - np.exp(-(fumaca * SIM['tapa_fumaca']).sum(axis=1) * celula)
	return [a.T[::-1] for a in (1.0 - np.exp(-calor), cobre, so_fumaca)]


def encaixar(imagem, celula):
	"""Recorta a janela da simulação (no meio, da base para cima) e leva ao tamanho do quadro."""
	largura, altura = SIM['janela']
	h, w = imagem.shape
	lw, lh = min(int(round(largura / celula)), w), min(int(round(altura / celula)), h)
	x0 = (w - lw) // 2
	y1 = h - min(int(round(SIM.get('base', 0.0) / celula)), h - lh)
	corte = imagem[y1 - lh:y1, x0:x0 + lw]
	# (reamostra bilinear para QUADRO × QUADRO)
	ys = np.linspace(0, corte.shape[0] - 1, QUADRO)
	xs = np.linspace(0, corte.shape[1] - 1, QUADRO)
	y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
	y1, x1 = np.minimum(y0 + 1, corte.shape[0] - 1), np.minimum(x0 + 1, corte.shape[1] - 1)
	fy, fx = (ys - y0)[:, None], (xs - x0)[None, :]
	return (corte[y0][:, x0] * (1 - fy) * (1 - fx) + corte[y0][:, x1] * (1 - fy) * fx
		+ corte[y1][:, x0] * fy * (1 - fx) + corte[y1][:, x1] * fy * fx)


def png(arquivo, rgb):
	h, w, _ = rgb.shape
	linhas = b''.join(b'\x00' + rgb[y].tobytes() for y in range(h))

	def pedaco(tipo, dados):
		return struct.pack('>I', len(dados)) + tipo + dados + struct.pack('>I', zlib.crc32(tipo + dados) & 0xffffffff)
	with open(arquivo, 'wb') as f:
		f.write(b'\x89PNG\r\n\x1a\n' + pedaco(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
			+ pedaco(b'IDAT', zlib.compress(linhas, 9)) + pedaco(b'IEND', b''))


def folha():
	dados = os.path.join(CACHE, 'data')
	exemplo = vdb.readAll(os.path.join(dados, f'fluid_data_{SIM["primeiro"]:04d}.vdb'))
	grids = exemplo[0] if isinstance(exemplo, (list, tuple)) and exemplo and isinstance(exemplo[0], (list, tuple)) else exemplo
	celula = grids[0].transform.voxelSize()[0]
	forma = tuple(int(round(lado / celula)) for lado in SIM['dominio'])
	n, mistura = LADO * LADO, SIM['mistura']
	quadros = []
	for k in range(n + mistura):
		q = SIM['primeiro'] + k * SIM['passo']
		quadros.append([encaixar(c, celula) for c in olhar(os.path.join(dados, f'fluid_data_{q:04d}.vdb'), forma, celula)])
	quadros = np.array(quadros, dtype=np.float32)      # [quadro, canal, y, x]
	# O laço: os últimos quadros entram por baixo dos primeiros, sumindo.
	for k in range(mistura):
		peso = (k + 0.5) / mistura
		quadros[k] = quadros[k] * peso + quadros[n + k] * (1 - peso)
	quadros = quadros[:n]
	# Nada encosta na beira do quadro: o vizinho na folha não pode vazar.
	borda = np.ones((QUADRO, QUADRO), dtype=np.float32)
	rampa = np.clip(np.arange(QUADRO) / 8.0, 0, 1)
	borda *= np.minimum(rampa, rampa[::-1])[None, :]
	if QUAL == 'estouro':
		borda *= np.minimum(rampa, rampa[::-1])[:, None]
	else:
		# a chama: o alto some como os lados; o pé (a boca de onde o gás sai) some devagar, sem linha reta
		pe = np.clip(np.arange(QUADRO) / (QUADRO * SIM['pe']), 0, 1)[::-1]
		borda *= np.minimum(rampa, pe * pe * (3 - 2 * pe))[:, None]
	quadros *= borda[None, None]
	# O calor mais alto da folha vai a 0,72 (o shader conta com isso: fogo_pintar), seja qual for a luz pedida.
	quadros[:, 0] = np.clip(quadros[:, 0] * (0.72 / max(np.percentile(quadros[:, 0], 99.95), 1e-3)), 0.0, 1.0)
	print('MAXIMOS calor %.2f cobre %.2f fumaca %.2f' % tuple(quadros[:, c].max() for c in range(3)))
	inteira = np.zeros((LADO * QUADRO, LADO * QUADRO, 3), dtype=np.uint8)
	for k in range(n):
		y, x = (k // LADO) * QUADRO, (k % LADO) * QUADRO
		inteira[y:y + QUADRO, x:x + QUADRO] = np.clip(np.moveaxis(quadros[k], 0, -1) * 255.0 + 0.5, 0, 255).astype(np.uint8)
	png(SAIDA, inteira)
	print('FOLHA', SAIDA, inteira.shape)


if not os.path.isdir(os.path.join(CACHE, 'data')) or len(os.listdir(os.path.join(CACHE, 'data'))) < SIM['quadros_sim']:
	simular()
folha()
