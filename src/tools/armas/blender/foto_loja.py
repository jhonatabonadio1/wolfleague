"""
A foto da loja de uma arma no Blender, **sem janela** (28/11): o mesmo palco do WeaponPhotos.cs / tools/fotos_armas.gd
— de perfil, o cano para a direita, câmera ortogonal de (2,6; 0,42; 0,5), as três luzes de estúdio, o céu claro, Filmic,
fundo transparente, 1536×768 reduzido a 768×384 — e o mesmo material do WeaponModel (a cor, o ORM com a aspereza no
G e o metal no B, o relevo; sem a oclusão), desenhado pelo Cycles.

    /Applications/Blender.app/Contents/MacOS/Blender -b -P src/tools/armas/blender/foto_loja.py -- . ar15 src/assets/ui/armas/ar15.png

Por que existe: o fotos_armas.gd pede vídeo (a janela do jogo toma o teclado e o mouse de quem está no computador), e
o tools/armas/foto.py, que roda sem janela, não é um renderizador de verdade — metal e tinta saem quase iguais, sem o
reflexo do céu. Foi assim que o AR-15 apareceu chapado na loja ao lado da M4A4 (fotografada pelo Godot). Este desenha o
metal como o jogo (PBR); quando der, a foto do Godot fica no lugar.
"""
import bpy, sys, os, json, math
from mathutils import Vector, Euler, Matrix
a = sys.argv[sys.argv.index('--') + 1:]; raiz, id_, saida = a[0], a[1], a[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
ficha = json.load(open(os.path.join(raiz, 'src/assets/armas/armas.json')))['armas'][id_]
def res(p): return os.path.join(raiz, p.replace('res://', ''))
def gb(v): return Vector((v[0], -v[2], v[1]))          # Godot (x, y, z) -> Blender (x, -z, y)
mats = {}
def material(d):
    if d in mats: return mats[d]
    m = bpy.data.materials.new(os.path.basename(d)); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    tD = nt.nodes.new('ShaderNodeTexImage'); tD.image = bpy.data.images.load(d); nt.links.new(tD.outputs['Color'], b.inputs['Base Color'])
    orm = d.replace('_D.png', '_ORM.png'); nrm = d.replace('_D.png', '_N.png')
    if os.path.exists(orm):
        tO = nt.nodes.new('ShaderNodeTexImage'); tO.image = bpy.data.images.load(orm); tO.image.colorspace_settings.name = 'Non-Color'
        sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tO.outputs['Color'], sep.inputs['Color'])
        nt.links.new(sep.outputs['Green'], b.inputs['Roughness']); nt.links.new(sep.outputs['Blue'], b.inputs['Metallic'])
    if os.path.exists(nrm):
        tN = nt.nodes.new('ShaderNodeTexImage'); tN.image = bpy.data.images.load(nrm); tN.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tN.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    mats[d] = m; return m
objs = []
for parte in ficha['partes']:
    antes = set(bpy.data.objects); bpy.ops.wm.obj_import(filepath=res(parte['malha']), forward_axis='NEGATIVE_Z', up_axis='Y')
    for o in set(bpy.data.objects) - antes:
        o.data.materials.clear(); o.data.materials.append(material(res(parte['material']))); objs.append(o)
        for p in o.data.polygons: p.use_smooth = True
pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)]); c = (lo + hi) / 2; tam = hi - lo
for o in objs: o.location -= c
sc = bpy.context.scene
# o céu do palco (ProceduralSkyMaterial): o chão embaixo, o horizonte, o alto
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; nt = w.node_tree
tc = nt.nodes.new('ShaderNodeTexCoord'); sx = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Generated'], sx.inputs['Vector'])
mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value = -1; mr.inputs['From Max'].default_value = 1; nt.links.new(sx.outputs['Z'], mr.inputs['Value'])
cr = nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(mr.outputs['Result'], cr.inputs['Fac']); el = cr.color_ramp.elements
def srgb2lin(v): return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
def cor(t): return tuple(srgb2lin(x) for x in t) + (1,)
el[0].position = 0.0; el[0].color = cor((0.32, 0.34, 0.38)); el[1].position = 1.0; el[1].color = cor((0.82, 0.86, 0.92))
e = el.new(0.495); e.color = cor((0.7, 0.72, 0.76)); e = el.new(0.5); e.color = cor((0.95, 0.95, 0.96)); e = el.new(0.65); e.color = cor((0.88, 0.9, 0.94))
nt.links.new(cr.outputs['Color'], nt.nodes['Background'].inputs['Color']); nt.nodes['Background'].inputs['Strength'].default_value = 1.1
# as três luzes (rotation_degrees do Godot, ordem YXZ: a luz aponta para −Z da base)
for (gx, gy), energia, cl in (((-48, -28), 2.4, (1.0, 0.97, 0.92)), ((20, -150), 0.7, (0.8, 0.88, 1.0)), ((-30, 165), 1.5, (1.0, 1.0, 1.0))):
    R = Matrix.Rotation(math.radians(gy), 3, 'Y') @ Matrix.Rotation(math.radians(gx), 3, 'X'); d = gb(R @ Vector((0, 0, -1)))
    l = bpy.data.lights.new('sol', 'SUN'); l.energy = energia * math.pi; l.color = cl; l.angle = 0.0
    ob = bpy.data.objects.new('sol', l); ob.rotation_euler = d.to_track_quat('-Z', 'Z').to_euler(); sc.collection.objects.link(ob)
cam = bpy.data.cameras.new('cam'); co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
W, H = 1536, 768; tam_g = Vector((tam.x, tam.z, tam.y))                 # o tamanho em eixos do Godot
lado = max(tam_g.y * 1.3, tam_g.z * 1.12 / (W / H))
cam.type = 'ORTHO'; cam.ortho_scale = lado * W / H; cam.clip_start = 0.05; cam.clip_end = 10
co.location = gb(Vector((2.6, 0.42, 0.5))); co.rotation_euler = (-co.location).to_track_quat('-Z', 'Y').to_euler()
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.engine = 'CYCLES'; sc.cycles.samples = 128; sc.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
    for dv in pr.devices: dv.use = True
    sc.cycles.device = 'GPU'
except Exception as ex: print('sem GPU', ex)
sc.render.film_transparent = True
try: sc.view_settings.view_transform = 'Filmic'
except TypeError: sc.view_settings.view_transform = 'AgX'
grande = saida + '.grande.png'; sc.render.filepath = grande; bpy.ops.render.render(write_still=True)
img = bpy.data.images.load(grande); img.scale(W // 2, H // 2); img.filepath_raw = saida; img.file_format = 'PNG'; img.save(); os.remove(grande)
print('FOTO', saida)
