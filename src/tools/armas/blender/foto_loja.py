"""
A foto da loja de cada arma no Blender, **sem janela**: o modelo do mundo (``assets/armas/armas.json``) com o material do
jogo (``WeaponModel.Material``: a cor, o ORM com a aspereza no G e o metal no B, o relevo e a emissão das skins que
brilham), na pose e na câmera do ``WeaponPhotos.cs`` — de perfil, o cano para a direita, câmera ortogonal de
(2,6; 0,42; 0,5), a faca deitada 35° e a granada girada 120° —, em fundo transparente, desenhado pelo Cycles.

    B=/Applications/Blender.app/Contents/MacOS/Blender
    $B -b -P src/tools/armas/blender/foto_loja.py -- . todas                       # todas as fotos, em src/assets/ui/armas/
    $B -b -P src/tools/armas/blender/foto_loja.py -- . m4a4,ak74_tigre             # só estas
    $B -b -P src/tools/armas/blender/foto_loja.py -- . ar15 /tmp/ar15.png          # uma, noutro arquivo
    $B -b -P src/tools/armas/blender/foto_loja.py -- . m4a4,ucp /tmp/rascunho/     # várias, noutra pasta

**A luz é de estúdio de produto** (7/12, Jhon: "as thumbs das armas não estão com a textura AAA+"): as fotos de antes
eram do palco de três sóis sem sombra, tiradas antes das texturas de 20/11 (``peles.py``), e a arma saía chapada. Aqui:
uma caixa de luz grande de cima e da frente (a principal), uma tira comprida por cima (o risco de brilho que corre pelo
metal), duas de recorte por trás (a silhueta se solta do painel escuro da loja) e um enchimento frio por baixo. As
luzes crescem com a arma (``RIG``): a pistola e a granada recebem a mesma luz do fuzil.

Por que não o ``fotos_armas.tscn``: ele pede vídeo (a janela do jogo toma o teclado e o mouse de quem está no
computador). E o ``tools/armas/foto.py``, que também roda sem janela, não é um renderizador: metal e tinta saem iguais.

Arma nova: entra sozinha em ``todas`` (tudo o que está no ``armas.json``). De 8 a 20 s por foto num Mac com GPU.
"""
import bpy, sys, os, json, math, warnings
from mathutils import Vector, Matrix

warnings.simplefilter('ignore', DeprecationWarning)
a = sys.argv[sys.argv.index('--') + 1:]
RAIZ = os.path.abspath(a[0])
FICHAS = json.load(open(os.path.join(RAIZ, 'src/assets/armas/armas.json'), encoding='utf-8'))['armas']
IDS = sorted(FICHAS) if a[1] == 'todas' else a[1].split(',')
SAIDA = a[2] if len(a) > 2 else os.path.join(RAIZ, 'src/assets/ui/armas')

W, H = 1536, 768            # desenhado no dobro e reduzido: a borda e o relevo saem limpos
AMOSTRAS = 192
CEU = 0.35                  # a força do céu como luz ambiente
CEU_REFLEXO = 1.0           # e no que o metal reflete fora das caixas de luz: com 0,35 o ouro polido refletia preto
EXPOSICAO = 0.0
# As luzes, para uma arma de 0,9 m (crescem com ela): nome, onde fica (Blender: x para a câmera, y para o cano, z para
# cima), tamanho (ao longo do cano, de través), watts e cor.
RIG = (
    ('principal', (1.5, 0.35, 1.5), (1.6, 1.2), 68, (1.0, 0.97, 0.93)),
    ('tira', (0.45, 0.0, 1.25), (2.6, 0.22), 48, (1.0, 1.0, 1.0)),
    ('recorte_cima', (-1.1, 0.25, 1.0), (2.2, 0.5), 120, (0.86, 0.93, 1.0)),
    ('recorte_baixo', (-0.9, -0.2, -1.0), (2.0, 0.5), 45, (1.0, 0.9, 0.8)),
    ('enchimento', (1.6, -0.4, -0.9), (1.6, 1.0), 12, (0.8, 0.88, 1.0)),
)


def res(p): return os.path.join(RAIZ, p.replace('res://', ''))
def gb(v): return Vector((v[0], -v[2], v[1]))          # Godot (x, y, z) -> Blender (x, -z, y)
def no(nt, tipo): return next(n for n in nt.nodes if n.type == tipo)
def srgb2lin(v): return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
def cor(t): return tuple(srgb2lin(x) for x in t) + (1,)


def imagem(nt, caminho, dados=False, pixel=False):
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(caminho, check_existing=True)
    if dados: t.image.colorspace_settings.name = 'Non-Color'
    if pixel: t.interpolation = 'Closest'
    return t


MATS = {}
def material(d):
    """O mesmo do ``WeaponModel.Material`` para um modelo de textura."""
    if d in MATS: return MATS[d]
    m = bpy.data.materials.new(os.path.basename(d)); m.use_nodes = True; nt = m.node_tree; b = no(nt, 'BSDF_PRINCIPLED')
    oito = '8Bit' in d; paleta = '/reais/' in d or not d.endswith('_D.png')
    tD = imagem(nt, d, pixel=oito or paleta); nt.links.new(tD.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 0.6; b.inputs['Metallic'].default_value = 0.0
    orm, nrm, emi = (d.replace('_D.png', s) for s in ('_ORM.png', '_N.png', '_E.png'))
    if d.endswith('_D.png') and os.path.exists(emi):
        # a skin que brilha: a emissão multiplica a cor (EmissionOperator.Multiply), energia 1,6
        tE = imagem(nt, emi); mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
        mx.inputs['Factor'].default_value = 1.0
        nt.links.new(tD.outputs['Color'], mx.inputs['A']); nt.links.new(tE.outputs['Color'], mx.inputs['B'])
        nt.links.new(mx.outputs['Result'], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.6
        b.inputs['Roughness'].default_value = 0.38; b.inputs['Metallic'].default_value = 0.35
    if d.endswith('_D.png') and os.path.exists(orm) and not oito:
        tO = imagem(nt, orm, dados=True); sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tO.outputs['Color'], sep.inputs['Color'])
        nt.links.new(sep.outputs['Green'], b.inputs['Roughness']); nt.links.new(sep.outputs['Blue'], b.inputs['Metallic'])
    if d.endswith('_D.png') and os.path.exists(nrm):
        tN = imagem(nt, nrm, dados=True, pixel=oito); nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(tN.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if oito:                                            # o 8 bit é fosco: brilho de metal desmancha o pixel
        b.inputs['Roughness'].default_value = 0.9; b.inputs['Metallic'].default_value = 0.0
        b.inputs['Specular IOR Level'].default_value = 0.2
    MATS[d] = m; return m


def pose(id_):
    """A do ``WeaponPhotos.Pose``: a faca com a face da lâmina para a câmera e a ponta subindo; a granada com a argola na frente."""
    if id_.startswith(('faca', 'machado')): return Matrix.Rotation(math.radians(-35), 4, 'X')      # (o machado fica de pé como a faca)
    if id_.startswith('choque'): return Matrix.Rotation(math.radians(120), 4, 'Z')
    return Matrix.Identity(4)


def limites(objs):
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    return (lo + hi) / 2, hi - lo


def palco():
    sc = bpy.context.scene
    # o céu do palco (o ProceduralSkyMaterial do WeaponPhotos): o chão embaixo, o horizonte, o alto
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; nt = w.node_tree
    tc = nt.nodes.new('ShaderNodeTexCoord'); sx = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Generated'], sx.inputs['Vector'])
    mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value = -1; mr.inputs['From Max'].default_value = 1; nt.links.new(sx.outputs['Z'], mr.inputs['Value'])
    cr = nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(mr.outputs['Result'], cr.inputs['Fac']); el = cr.color_ramp.elements
    el[0].position = 0.0; el[0].color = cor((0.32, 0.34, 0.38)); el[1].position = 1.0; el[1].color = cor((0.82, 0.86, 0.92))
    e = el.new(0.495); e.color = cor((0.7, 0.72, 0.76)); e = el.new(0.5); e.color = cor((0.95, 0.95, 0.96)); e = el.new(0.65); e.color = cor((0.88, 0.9, 0.94))
    fundo = no(nt, 'BACKGROUND'); nt.links.new(cr.outputs['Color'], fundo.inputs['Color'])
    # o céu é mais forte no reflexo do que na luz que dá: o metal polido tem o que refletir sem a tinta estourar
    raio = nt.nodes.new('ShaderNodeLightPath'); forca = nt.nodes.new('ShaderNodeMapRange')
    forca.inputs['To Min'].default_value = CEU; forca.inputs['To Max'].default_value = CEU_REFLEXO
    nt.links.new(raio.outputs['Is Glossy Ray'], forca.inputs['Value']); nt.links.new(forca.outputs['Result'], fundo.inputs['Strength'])
    cam = bpy.data.cameras.new('cam'); co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
    cam.type = 'ORTHO'; cam.clip_start = 0.05; cam.clip_end = 20
    co.location = gb(Vector((2.6, 0.42, 0.5))); co.rotation_euler = (-co.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.engine = 'CYCLES'; sc.cycles.samples = AMOSTRAS; sc.cycles.use_denoising = True
    try:
        pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
        for dv in pr.devices: dv.use = True
        sc.cycles.device = 'GPU'
    except Exception as ex: print('sem GPU', ex)
    sc.render.film_transparent = True
    vistas = [i.identifier for i in bpy.types.ColorManagedViewSettings.bl_rna.properties['view_transform'].enum_items]
    sc.view_settings.view_transform = 'Filmic' if 'Filmic' in vistas else 'AgX'
    for nome in ('Medium High Contrast', 'AgX - Medium High Contrast'):
        try: sc.view_settings.look = nome; break
        except TypeError: pass
    sc.view_settings.exposure = EXPOSICAO
    return sc, cam


def luzes(sc, k):
    """As caixas de luz, do tamanho da arma: k é o tamanho dela sobre 0,9 m (os watts vão com k², a mesma luz na peça)."""
    feitas = []
    for nome, onde, (ao_longo, traves), watts, c in RIG:
        l = bpy.data.lights.new(nome, 'AREA'); l.shape = 'RECTANGLE'; l.size = traves * k; l.size_y = ao_longo * k
        l.energy = watts * k * k; l.color = c
        ob = bpy.data.objects.new(nome, l); ob.location = Vector(onde) * k
        # a caixa olha para a arma, com o lado comprido ao longo do cano (y)
        z = ob.location.normalized(); y = (Vector((0, 1, 0)) - z * z.y).normalized(); x = y.cross(z)
        ob.rotation_euler = Matrix((x, y, z)).transposed().to_euler()
        sc.collection.objects.link(ob); feitas.append(ob)
    return feitas


def foto(sc, cam, id_, saida):
    objs = []
    for parte in FICHAS[id_]['partes']:
        antes = set(bpy.data.objects); bpy.ops.wm.obj_import(filepath=res(parte['malha']), forward_axis='NEGATIVE_Z', up_axis='Y')
        for o in set(bpy.data.objects) - antes:
            o.data.materials.clear(); o.data.materials.append(material(res(parte['material']))); objs.append(o)
            for p in o.data.polygons: p.use_smooth = True
    c, tam = limites(objs)
    eixo = bpy.data.objects.new('eixo', None); sc.collection.objects.link(eixo)
    for o in objs: o.location -= c; o.parent = eixo
    eixo.matrix_world = pose(id_)
    c, tam = limites(objs); eixo.location -= c
    altura, comprimento = tam.z, tam.y
    cam.ortho_scale = max(altura * 1.3, comprimento * 1.12 / (W / H)) * W / H
    feitas = luzes(sc, max(comprimento, altura * 1.6) / 0.9)
    grande = saida + '.grande.png'; sc.render.filepath = grande; bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(grande); img.scale(W // 2, H // 2); img.filepath_raw = saida; img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img); os.remove(grande)
    for o in objs + feitas + [eixo]: bpy.data.objects.remove(o, do_unlink=True)
    print('FOTO', saida)


bpy.ops.wm.read_factory_settings(use_empty=True)
cena, camera = palco()
um_arquivo = SAIDA.endswith('.png')
if not um_arquivo: os.makedirs(SAIDA, exist_ok=True)
for id_ in IDS:
    if id_ not in FICHAS: print('SEM FICHA', id_); continue
    foto(cena, camera, id_, SAIDA if um_arquivo else os.path.join(SAIDA, id_ + '.png'))
