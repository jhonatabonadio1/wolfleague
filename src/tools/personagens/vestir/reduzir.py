# reduzir.py -- <fbx> <triângulos> <saída.blend> <altura_m> : o modelo do Meshy reduzido, pés no chão, na altura do jogo (o primeiro passo do vestir.py)
import bpy, sys, mathutils
a = sys.argv[sys.argv.index('--') + 1:]
fbx, alvo, saida, altura = a[0], int(a[1]), a[2], float(a[3])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
o = next(x for x in bpy.data.objects if x.type == 'MESH')
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
m = o.modifiers.new('dec', 'DECIMATE'); m.ratio = alvo / tris; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='dec')
ws = [v.co for v in o.data.vertices]
zmin = min(v.z for v in ws); zmax = max(v.z for v in ws)
xm = (min(v.x for v in ws) + max(v.x for v in ws)) / 2; ym = (min(v.y for v in ws) + max(v.y for v in ws)) / 2
s = altura / (zmax - zmin)
for v in o.data.vertices: v.co = mathutils.Vector(((v.co.x - xm) * s, (v.co.y - ym) * s, (v.co.z - zmin) * s))
o.name = 'meshy'
bpy.ops.wm.save_as_mainfile(filepath=saida)
print('ok', 'tris', sum(len(p.vertices) - 2 for p in o.data.polygons), 'verts', len(o.data.vertices), 'escala', round(s, 4))
