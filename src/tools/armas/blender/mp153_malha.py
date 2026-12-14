"""
A malha da MP-153, refeita redonda (Jhon, 12/12: "to achando muito quadrada e low poly, meio roblox... deixe-a mais
profissional e realista, com madeira, ferro, arredondamento"; "a visão dela em primeira pessoa").

    blender -b --factory-startup -P src/tools/armas/blender/mp153_malha.py -- "<pasta>/Baikal MP153.fbx" src/assets/pacotes/reais/mp153.npz

O arquivo de origem (``Baikal MP153.fbx``) tem 2,1 mil triângulos: o cano e o tubo são prismas de seis lados, a caixa,
a coronha e a telha são de oito, os pinos são sextavados. A textura (``peles.mp153_fabrica``) já desenha a nogueira, o
zigrinado e a gravação, mas em cima de facetas. Este script lê aquele arquivo **como gabarito** — as medidas, os
planos das juntas, onde fica cada peça — e faz outra malha com o mesmo envelope, os mesmos materiais e os mesmos
ossos, no mesmo ``.npz`` que ``blender/reais.py`` gravaria (o resto das ferramentas não muda):

- **coronha e telha**: a peça velha é cortada em fatias ao comprido, o contorno de cada fatia é arredondado (as
  quinas do octógono viram curva; a face larga continua onde estava) e as fatias são ligadas — e alisadas ao comprido,
  para as facetas do perfil sumirem;
- **soleira**: o contorno da coronha, com a beira de trás boleada;
- **caixa**: uma casca de seção redonda em cima e de cantos boleados embaixo, oca, com a janela de ejeção, o rasgo da
  alavanca e a janela de carga recortados (cantos redondos) e as quinas chanfradas;
- **cano, tubo, tampa da telha, ferrolho, alavanca, pinos, trava e massa de mira**: torneados (redondos de verdade), o
  cano com a boca furada e a tampa com os frisos;
- **guarda-mato e gatilho**: no arquivo são chapas recortadas; o perfil de lado é arredondado e a chapa refeita, com
  as quinas chanfradas em arco;
- **transportador**: a peça velha com as quinas chanfradas; a **fita** fica como veio.

A tampa da telha, que no arquivo vinha no material da madeira, passa para o do aço (é uma porca de metal).

As medidas estão na unidade do arquivo (o comprimento todo, 9,61, são 1,28 m: 1 unidade = 13,3 cm), com x para a
boca, y para o lado e z para cima.
"""
import bpy, bmesh, sys, os, math
import numpy as np

U = 1.28 / 9.6109                                       # metros por unidade do arquivo
MATERIAIS = ['Material.004', 'Material.001', 'Material.005', 'Material.003', 'Material', 'Material.002', 'Material.006']
CROMO, MADEIRA, ALAVANCA, PINO, ACO, GATILHO, BORRACHA = range(7)

# ---- a caixa (medida no arquivo): a meia largura, o fundo, o perfil de cima, os cantos e as janelas
CAIXA_MEIA = 0.133; CAIXA_FUNDO = 0.177; CAIXA_FRENTE = -0.579
CAIXA_TOPO = ((-2.33, 0.560), (-2.307, 0.569), (-2.157, 0.627), (-1.981, 0.663), (-1.818, 0.686), (-0.5, 0.686))
CAIXA_CANTO_CIMA = (0.100, 0.105)                       # o canto de cima, uma elipse (para o lado, para baixo): quase meia-cana
CAIXA_CANTO_BAIXO = (0.045, 0.050)
CAIXA_PAREDE = 0.020                                    # a espessura da casca (2,7 mm)
JANELA_EJECAO = dict(x=(-1.400, -0.722), z=(0.447, 0.652), canto=0.035)
RASGO = dict(x=(-1.862, -1.380), z=(0.457, 0.527), canto=0.032)
JANELA_CARGA = dict(x=(-1.416, -0.695), y=(-0.104, 0.104), canto=0.030)
# ---- o cano, o tubo e a tampa: o eixo (z) e o perfil (x, raio)
CANO_Z = 0.5645; CANO_BOCA = 4.844; CANO_ALMA = 0.069   # a alma de 18,4 mm (calibre 12)
CANO = ((-0.684, 0.113), (-0.330, 0.113), (-0.250, 0.111), (-0.060, 0.094), (0.020, 0.0905), (CANO_BOCA - 0.012, 0.0905))
TUBO_Z = 0.3218
TUBO = ((-0.696, 0.0), (-0.696, 0.098), (-0.690, 0.104), (1.975, 0.104))
TAMPA = ((1.957, 0.104), (1.957, 0.1225), (1.962, 0.1275), (1.984, 0.1275), (1.990, 0.1215), (1.996, 0.1175),
         (2.022, 0.1175), (2.026, 0.1105), (2.036, 0.1105), (2.040, 0.1175),
         (2.062, 0.1175), (2.066, 0.1105), (2.076, 0.1105), (2.080, 0.1175),
         (2.102, 0.1175), (2.106, 0.1105), (2.116, 0.1105), (2.120, 0.1175),
         (2.150, 0.1175), (2.172, 0.113), (2.190, 0.101), (2.202, 0.083), (2.209, 0.058), (2.212, 0.030), (2.2125, 0.0))
FERROLHO_Z = 0.5302
FERROLHO = ((-1.451, 0.0), (-1.451, 0.074), (-1.446, 0.086), (-1.434, 0.098), (-1.416, 0.104), (-0.712, 0.104), (-0.704, 0.1095),
            (-0.664, 0.1095), (-0.650, 0.104), (-0.640, 0.092), (-0.637, 0.080), (-0.637, 0.064), (-0.652, 0.058), (-0.652, 0.0))
# a alavanca do ferrolho: sai para o lado direito (-y), um pino que engrossa numa maçaneta
ALAVANCA_EM = (-0.943, 0.489)
ALAVANCA_PERFIL = ((-0.050, 0.0), (-0.050, 0.027), (-0.205, 0.027), (-0.232, 0.031), (-0.262, 0.041), (-0.292, 0.046), (-0.316, 0.044), (-0.330, 0.034),
                   (-0.336, 0.018), (-0.3365, 0.0))
MASSA = dict(em=(4.600, 0.735), raio=0.027, pe=0.011)


def mm(v): return v / (U * 1000)


# ---------------------------------------------------------------- a malha velha, peça por peça
def ler(caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try: bpy.ops.import_scene.fbx(filepath=caminho)
    except (AttributeError, RuntimeError): bpy.ops.wm.fbx_import(filepath=caminho)
    o = next(o for o in bpy.data.objects if o.type == 'MESH'); m = o.data; W = o.matrix_world
    bm = bmesh.new(); bm.from_mesh(m); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.verts.ensure_lookup_table()
    comp = {}; n = 0
    for v in bm.verts:
        if v.index in comp: continue
        pilha = [v]; comp[v.index] = n
        while pilha:
            a = pilha.pop()
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in comp: comp[b.index] = n; pilha.append(b)
        n += 1
    dl = bm.verts.layers.deform.active; grupos = {g.index: g.name.lower() for g in o.vertex_groups}
    nomes = [s.material.name for s in o.material_slots]
    P = np.array([[tuple(W @ v.co) for v in f.verts] for f in bm.faces], float)
    mat = np.array([MATERIAIS.index(nomes[f.material_index]) for f in bm.faces])
    c = np.array([comp[f.verts[0].index] for f in bm.faces])
    osso = np.array([grupos[max(f.verts[0][dl].items(), key=lambda kv: kv[1])[0]] for f in bm.faces])
    bm.free()
    # os ossos e as cabeças, e a cor de cada material, como ``blender/reais.py`` grava
    ossos, cabecas = [], []
    for a in bpy.data.objects:
        if a.type == 'ARMATURE':
            for b in a.data.bones: ossos.append(b.name.lower()); cabecas.append(tuple(a.matrix_world @ b.head_local))
    cores = []
    for nome in MATERIAIS:
        mt = bpy.data.materials.get(nome); bs = next((x for x in mt.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'), None) if mt and mt.node_tree else None
        cores.append(tuple(bs.inputs['Base Color'].default_value)[:3] + (bs.inputs['Metallic'].default_value, bs.inputs['Roughness'].default_value) if bs else (0.8, 0.8, 0.8, 0.0, 0.5))
    # cada pedaço solto ganha o nome pelo que ele é (o material, o osso e onde está), não pela ordem no arquivo
    pecas = {}
    for k in range(n):
        s = c == k; ms = set(mat[s].tolist()); g = osso[s][0]; V = P[s].reshape(-1, 3); lo, hi = V.min(0), V.max(0)
        if BORRACHA in ms:
            pecas['coronha'] = P[s & (mat == MADEIRA)]; pecas['caixa'] = P[s & (mat == ACO)]; pecas['soleira'] = P[s & (mat == BORRACHA)]
        elif GATILHO in ms: pecas['gatilho'] = P[s]
        elif ALAVANCA in ms: pecas['alavanca'] = P[s]
        elif g == 'carrier': pecas['transportador'] = P[s]
        elif g == 'bolt': pecas['ferrolho'] = P[s]
        elif g == 'safety': pecas['trava'] = P[s]
        elif ms == {PINO}: pecas.setdefault('pinos', []).append(P[s])
        elif ms == {CROMO}: pecas['massa'] = P[s]
        elif ms == {MADEIRA}: pecas['telha'] = P[s]
        elif MADEIRA in ms: pecas['tubo'] = P[s]
        elif hi[0] > 4.7: pecas['cano'] = P[s]
        elif lo[2] > 0.6: pecas['fita'] = P[s]
        else: pecas['guarda'] = P[s]
    falta = {'coronha', 'caixa', 'soleira', 'gatilho', 'alavanca', 'transportador', 'ferrolho', 'trava', 'pinos', 'massa', 'telha', 'tubo', 'cano', 'fita', 'guarda'} - set(pecas)
    if falta: raise SystemExit(f'MP153: não achei no arquivo: {sorted(falta)}')
    return pecas, dict(ossos=ossos, cabecas=cabecas, cores=cores)


# ---------------------------------------------------------------- fatias e contornos
def fatia(T, x0, k, z0):
    """Os segmentos (u = y, v = z) em que o plano x = x0 + k (z - z0) corta os triângulos ``T``."""
    s = T[:, :, 0] - x0 - k * (T[:, :, 2] - z0); segs = []
    for i in range(3):
        j = (i + 1) % 3; a, b = s[:, i], s[:, j]; cruza = (a < 0) != (b < 0)
        t = a[cruza] / (a[cruza] - b[cruza]); segs.append((np.flatnonzero(cruza), T[cruza, i] + t[:, None] * (T[cruza, j] - T[cruza, i])))
    pts = {}
    for idx, p in segs:
        for q, w in zip(idx.tolist(), p): pts.setdefault(q, []).append(w[1:])
    return np.array([v for v in pts.values() if len(v) == 2])


def contorno(segs, n=720):
    """O contorno de fora da fatia: de um ponto no meio dela, o cruzamento mais longe em cada direção (``n`` direções,
    a começar de cima e rodando para +y)."""
    lo = segs.reshape(-1, 2).min(0); hi = segs.reshape(-1, 2).max(0); c = (lo + hi) / 2
    ang = np.pi / 2 - np.arange(n) * 2 * np.pi / n; d = np.stack([np.cos(ang), np.sin(ang)], 1)
    a = segs[:, 0] - c; e = segs[:, 1] - segs[:, 0]
    den = d[:, None, 0] * e[None, :, 1] - d[:, None, 1] * e[None, :, 0]                       # d × e
    den = np.where(np.abs(den) < 1e-12, 1e-12, den)
    t = (a[None, :, 0] * e[None, :, 1] - a[None, :, 1] * e[None, :, 0]) / den                 # ao longo do raio
    w = (a[None, :, 0] * d[:, None, 1] - a[None, :, 1] * d[:, None, 0]) / den                 # ao longo do segmento
    ok = (t > 0) & (w >= -1e-9) & (w <= 1 + 1e-9); t = np.where(ok, t, -1.0); r = t.max(1)
    falta = r <= 0
    if falta.any(): r[falta] = np.interp(np.flatnonzero(falta), np.flatnonzero(~falta), r[~falta], period=n)
    return c + d * r[:, None]


def boleado(pts, janela):
    """O contorno fechado com as quinas arredondadas: cada ponto vira a média dos vizinhos a até ``janela`` / 2 dele
    ao longo do contorno (peso em triângulo). A face reta fica onde estava; a quina vira curva."""
    n = len(pts); passo = np.linalg.norm(np.roll(pts, -1, 0) - pts, axis=1).mean(); m = max(int(round(janela / 2 / passo)), 1)
    out = np.zeros_like(pts); soma = 0.0
    for k in range(-m, m + 1):
        p = 1 - abs(k) / (m + 1); out += p * np.roll(pts, k, 0); soma += p
    return out / soma


def por_comprimento(pts, k):
    """``k`` pontos a espaços iguais ao longo do contorno fechado, a partir do primeiro."""
    q = np.concatenate([pts, pts[:1]]); d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    s = np.arange(k) * d[-1] / k
    return np.stack([np.interp(s, d, q[:, 0]), np.interp(s, d, q[:, 1])], 1)


def do_topo(pts):
    """O contorno a começar do ponto mais alto no eixo (u = 0, em cima)."""
    cima = pts[:, 1] > (pts[:, 1].max() + pts[:, 1].min()) / 2; i = np.flatnonzero(cima)[np.abs(pts[cima, 0]).argmin()]
    return np.roll(pts, -i, 0)


def alisar(R, passes, presos=1):
    """As fatias alisadas ao comprido (as facetas do perfil somem); as ``presos`` primeiras e últimas não se mexem."""
    R = R.copy()
    for _ in range(passes):
        M = R.copy(); M[1:-1] = 0.25 * R[:-2] + 0.5 * R[1:-1] + 0.25 * R[2:]
        M[:presos] = R[:presos]; M[-presos:] = R[-presos:]; R = M
    return R


# ---------------------------------------------------------------- malhas
def casca(R, tampa_ini=True, tampa_fim=True):
    """Os triângulos das fatias ``R`` (N×K×3) ligadas, com as tampas."""
    N, K = R.shape[:2]; T = []
    k = np.arange(K); k1 = (k + 1) % K
    for i in range(N - 1):
        a, b, c, d = R[i, k], R[i, k1], R[i + 1, k1], R[i + 1, k]
        T.append(np.stack([a, b, c], 1)); T.append(np.stack([a, c, d], 1))
    for anel, liga in ((R[0], tampa_ini), (R[-1], tampa_fim)):
        if not liga: continue
        m = anel.mean(0); T.append(np.stack([np.tile(m, (K, 1)), anel[k], anel[k1]], 1))
    return para_fora(np.concatenate(T))


def para_fora(T):
    """Os triângulos de um sólido fechado virados para fora, e sem os de área nula."""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); T = T[np.linalg.norm(n, axis=1) > 1e-8]
    vol = (T[:, 0] * np.cross(T[:, 1], T[:, 2])).sum()
    return T if vol > 0 else T[:, ::-1].copy()


def torno(perfil, centro, eixo='x', lados=32):
    """Um sólido torneado: ``perfil`` = (ao longo do eixo, raio), do começo ao fim; ``centro`` = as outras duas
    coordenadas do eixo (eixo x: (y, z); eixo y: (x, z))."""
    perfil = np.array(perfil, float); a = np.arange(lados) * 2 * np.pi / lados; R = []
    for s, r in perfil:
        r = max(r, 1e-7)
        if eixo == 'x': R.append(np.stack([np.full(lados, s), centro[0] + r * np.cos(a), centro[1] + r * np.sin(a)], 1))
        else: R.append(np.stack([centro[0] + r * np.cos(a), np.full(lados, s), centro[1] + r * np.sin(a)], 1))
    return casca(np.array(R), False, False)


def objeto(nome, T):
    """Um objeto do Blender com os triângulos ``T`` soldados (para os modificadores)."""
    V, inv = np.unique(np.round(T.reshape(-1, 3), 6), axis=0, return_inverse=True); F = inv.reshape(-1, 3)
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    me = bpy.data.meshes.new(nome); me.from_pydata(V.tolist(), [], F.tolist()); me.update()
    o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o)
    return o


def tris_de(o):
    """Os triângulos do objeto com os modificadores aplicados."""
    dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg); me = e.to_mesh(); me.calc_loop_triangles()
    V = np.array([tuple(v.co) for v in me.vertices]); T = V[np.array([tuple(t.vertices) for t in me.loop_triangles])]
    e.to_mesh_clear()
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    return T[np.linalg.norm(n, axis=1) > 1e-12]


def chanfrar(o, largura, segmentos=2, angulo=30.0):
    m = o.modifiers.new('chanfro', 'BEVEL'); m.width = largura; m.segments = segmentos; m.limit_method = 'ANGLE'; m.angle_limit = math.radians(angulo)
    m.use_clamp_overlap = True; m.miter_outer = 'MITER_ARC'
    return o


def refinada(nome, T, largura, segmentos=3, angulo=24.0):
    """A peça velha com as faces planas juntadas e as quinas chanfradas em arco."""
    o = objeto(nome, T); bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1.5), verts=bm.verts, edges=bm.edges)
    bm.to_mesh(o.data); bm.free()
    return tris_de(chanfrar(o, largura, segmentos, angulo))


def chapa(nome, T, janela, chanfro, passo=0.012):
    """Uma peça que no arquivo é uma chapa recortada (o perfil de lado, levado de um lado ao outro: o guarda-mato, o
    gatilho), com o perfil arredondado: as beiras do perfil de lado — a de fora e as dos furos — viram curvas, a chapa
    é refeita com a mesma largura e as quinas são chanfradas em arco."""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-20
    meia = np.abs(T[:, :, 1]).max(); L = T[(n[:, 1] > 0.99)][:, :, [0, 2]]
    # as arestas da beira: as que só um triângulo do lado tem
    V, inv = np.unique(np.round(L.reshape(-1, 2), 4), axis=0, return_inverse=True); F = inv.reshape(-1, 3); conta = {}
    for a, b in np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]).tolist(): conta[(min(a, b), max(a, b))] = conta.get((min(a, b), max(a, b)), 0) + 1
    viz = {}
    for (a, b), c in conta.items():
        if c == 1: viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
    voltas = []; usados = set()
    for ini in viz:
        if ini in usados: continue
        volta = [ini]; usados.add(ini); ant = None; at = ini
        while True:
            prox = [v for v in viz[at] if v != ant and (v not in usados or (v == ini and len(volta) > 2))]
            if not prox or prox[0] == ini: break
            ant, at = at, prox[0]; volta.append(at); usados.add(at)
        voltas.append(V[volta])
    bm = bmesh.new(); arestas = []
    for volta in voltas:
        q = np.concatenate([volta, volta[:1]]); d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
        fino = np.stack([np.interp(np.arange(0, d[-1], 0.003), d, q[:, i]) for i in range(2)], 1)
        pts = por_comprimento(boleado(fino, janela), max(int(d[-1] / passo), 8))
        vs = [bm.verts.new((x, 0.0, z)) for x, z in pts]
        arestas += [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=arestas)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(nome); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new('largura', 'SOLIDIFY'); m.thickness = 2 * meia; m.offset = 0.0
    return para_fora(tris_de(chanfrar(o, chanfro, 3, 40.0)))


def recorte(nome, contorno2, plano, de, ate):
    """Um prisma para recortar: o ``contorno2`` (K×2) no plano 'xz' (a profundidade é y) ou 'xy' (é z), de ``de`` a ``ate``."""
    R = []
    for d in (de, ate):
        if plano == 'xz': R.append(np.stack([contorno2[:, 0], np.full(len(contorno2), d), contorno2[:, 1]], 1))
        else: R.append(np.stack([contorno2[:, 0], contorno2[:, 1], np.full(len(contorno2), d)], 1))
    return objeto(nome, casca(np.array(R)))


def retangulo(a0, a1, b0, b1, ra, rb=None, por_canto=7):
    """O retângulo de cantos em elipse (``ra`` ao longo de a, ``rb`` de b), a começar do meio do lado de cima (b1) e
    rodando para +a: pontos nas retas e ``por_canto`` em cada canto."""
    rb = ra if rb is None else rb; pts = [((a0 + a1) / 2, b1)]
    cantos = (((a1 - ra, b1 - rb), 90), ((a1 - ra, b0 + rb), 0), ((a0 + ra, b0 + rb), -90), ((a0 + ra, b1 - rb), 180))
    for (ca, cb), g in cantos:
        for i in range(por_canto + 1):
            t = math.radians(g - 90 * i / por_canto); pts.append((ca + ra * math.cos(t), cb + rb * math.sin(t)))
    return np.array(pts)


# ---------------------------------------------------------------- as peças
def plano_da_junta(Ta, Tb):
    """O plano onde duas peças do mesmo pedaço se encontram: (um ponto dele, a inclinação k — x = x0 + k (z - z0))."""
    a = {tuple(v) for v in np.round(Ta.reshape(-1, 3), 4)}; b = {tuple(v) for v in np.round(Tb.reshape(-1, 3), 4)}
    Q = np.array(sorted(a & b)); c = Q.mean(0); n = np.linalg.svd(Q - c)[2][2]
    return c, -n[2] / n[0]


def coronha(pecas, estacoes=58, K=36, janela=0.20):
    """A coronha em fatias, do plano da soleira ao plano da caixa (as duas juntas são inclinadas: as fatias giram de
    um plano ao outro). Devolve as fatias (N×K×3)."""
    T = pecas['coronha']; (ca, ka) = plano_da_junta(T, pecas['soleira']); (cb, kb) = plano_da_junta(T, pecas['caixa'])
    R = []
    for t in np.linspace(0.004, 0.996, estacoes):
        c = ca + t * (cb - ca); k = ka + t * (kb - ka)
        p = por_comprimento(do_topo(boleado(contorno(fatia(T, c[0], k, c[2])), janela)), K)
        R.append(np.stack([c[0] + k * (p[:, 1] - c[2]), p[:, 0], p[:, 1]], 1))
    R = alisar(np.array(R), 7, presos=2)
    # as pontas, exatas nos planos das juntas
    for anel, (c, k) in ((R[0], (ca, ka)), (R[-1], (cb, kb))): anel[:, 0] = c[0] + k * (anel[:, 2] - c[2])
    return R, (ca, ka), (cb, kb)


def soleira(anel, k, x_tras):
    """A soleira de borracha: o contorno da coronha para trás, com a beira boleada, até ``x_tras`` (a ponta de trás da
    arma no arquivo: o comprimento todo não muda, e com ele a escala)."""
    m = anel.mean(0); n = np.array([1.0, 0.0, -k]); n /= np.linalg.norm(n)                        # a normal do plano (para a boca)
    def aneis(espessura):
        return np.array([m + (anel - m) * escala - n * espessura * recuo
                         for recuo, escala in ((0.0, 1.0), (0.004, 1.004), (0.72, 1.004), (0.86, 0.992), (0.95, 0.962), (1.0, 0.90))])
    esp = 0.09
    for _ in range(3): esp += aneis(esp)[:, :, 0].min() - x_tras
    return casca(aneis(esp)[::-1])


def telha(pecas, estacoes=36, K=40, janela=0.115):
    T = pecas['telha']; x0, x1 = T[:, :, 0].min(), T[:, :, 0].max(); R = []
    for x in np.linspace(x0 + 0.003, x1 - 0.003, estacoes):
        p = por_comprimento(do_topo(boleado(contorno(fatia(T, x, 0.0, 0.0)), janela)), K)
        R.append(np.stack([np.full(K, x), p[:, 0], p[:, 1]], 1))
    R = alisar(np.array(R), 3, presos=1); R[0, :, 0] = x0; R[-1, :, 0] = x1
    # a ponta da frente boleada (a de trás encosta na caixa)
    m = R[-1].mean(0); ponta = [m + (R[-1] - m) * e + np.array([d, 0, 0]) for d, e in ((0.006, 0.985), (0.011, 0.955), (0.014, 0.90))]
    return casca(np.concatenate([R, np.array(ponta)]))


def secao_caixa(topo, encolhe=0.0, K=52):
    """A seção da caixa (u, v) com o alto em ``topo``: redonda em cima, cantos boleados embaixo."""
    a = CAIXA_MEIA - encolhe; (ch, cv), (bh, bv) = CAIXA_CANTO_CIMA, CAIXA_CANTO_BAIXO
    v1, v0 = topo - encolhe, CAIXA_FUNDO + encolhe; pts = [(0.0, v1)]
    def arco(cu, cvv, ru, rv, g0):
        for i in range(13):
            t = math.radians(g0 - 90 * i / 12); pts.append((cu + ru * math.cos(t), cvv + rv * math.sin(t)))
    arco(a - (ch - encolhe), v1 - (cv - encolhe), ch - encolhe, cv - encolhe, 90); arco(a - (bh - encolhe), v0 + (bv - encolhe), bh - encolhe, bv - encolhe, 0)
    arco(-a + (bh - encolhe), v0 + (bv - encolhe), bh - encolhe, bv - encolhe, -90); arco(-a + (ch - encolhe), v1 - (cv - encolhe), ch - encolhe, cv - encolhe, 180)
    return por_comprimento(np.array(pts), K)


def caixa(junta):
    """A caixa: a casca de fora menos o oco, menos as janelas, com as quinas chanfradas."""
    (cb, kb) = junta; tx, tz = np.array(CAIXA_TOPO).T
    def aneis(encolhe, x_ini, x_fim, K):
        R = []
        # as fatias: juntas atrás, onde o alto da caixa sobe em curva; espaçadas na frente, onde a seção não muda
        meio = max(x_ini, -1.78)
        for x in np.concatenate([np.linspace(x_ini, meio, 15)[:-1], np.linspace(meio, x_fim, 8)]):
            # a inclinação da junta some em 35 cm de caixa: as fatias de trás são inclinadas, as da frente em pé
            k = kb * max(0.0, 1 - (x - x0) / 0.35) ** 2
            topo = float(np.interp(x + k * (0.62 - cb[2]), tx, tz))
            p = secao_caixa(topo, encolhe, K)
            R.append(np.stack([x + k * (p[:, 1] - cb[2]), p[:, 0], p[:, 1]], 1))
        return alisar(np.array(R), 2, presos=1)
    x0 = cb[0]
    fora = objeto('caixa', casca(aneis(0.0, x0, CAIXA_FRENTE, 52)))
    oco = objeto('caixa_oco', casca(aneis(CAIXA_PAREDE, x0 + 0.05, CAIXA_FRENTE - 0.03, 28)))
    j = JANELA_EJECAO; r = RASGO; c = JANELA_CARGA
    cortes = [oco,
              recorte('janela', retangulo(j['x'][0], j['x'][1], j['z'][0], j['z'][1], j['canto']), 'xz', -0.40, -0.035),
              recorte('rasgo', retangulo(r['x'][0], r['x'][1], r['z'][0], r['z'][1], r['canto']), 'xz', -0.40, -0.060),
              recorte('carga', retangulo(c['x'][0], c['x'][1], c['y'][0], c['y'][1], c['canto']), 'xy', 0.05, 0.26)]
    for corte in cortes:
        m = fora.modifiers.new(corte.name, 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.object = corte; m.solver = 'EXACT'
        corte.hide_render = True
    return tris_de(chanfrar(fora, 0.0065, 2, 32.0))


def cano():
    perfil = [(CANO[0][0], 0.0)] + list(CANO)
    b = CANO_BOCA; r = CANO[-1][1]
    # a boca: a quina de fora boleada, a face, a quina de dentro e a alma (um furo de 9 cm, fechado no fundo)
    perfil += [(b - 0.004, r - 0.0015), (b - 0.001, r - 0.005), (b, r - 0.009), (b, CANO_ALMA + 0.006), (b - 0.004, CANO_ALMA), (b - 0.7, CANO_ALMA), (b - 0.7, 0.0)]
    return torno(perfil, (0.0, CANO_Z), 'x', 40)


def pino(T, folga=0.003):
    """Um pino sextavado do arquivo, redondo: o eixo é y; as cabeças abauladas."""
    V = T.reshape(-1, 3); cx = (V[:, 0].max() + V[:, 0].min()) / 2; cz = (V[:, 2].max() + V[:, 2].min()) / 2
    r = (V[:, 2].max() - V[:, 2].min()) / 2 * 0.96; y0, y1 = V[:, 1].min() - folga, V[:, 1].max() + folga; q = min(0.012, r * 0.6)
    perfil = [(y0, 0.0), (y0, r * 0.55), (y0 + q * 0.35, r * 0.86), (y0 + q, r), (y1 - q, r), (y1 - q * 0.35, r * 0.86), (y1, r * 0.55), (y1, 0.0)]
    return torno(perfil, (cx, cz), 'y', 20)


def massa():
    """A massa de mira: uma bolinha num pé, em cima da ponta da fita."""
    (x, z), r, pe = MASSA['em'], MASSA['raio'], MASSA['pe']; perfil = [(z - 0.030, 0.0), (z - 0.030, pe), (z - r * 0.8, pe)]
    for i in range(1, 10):
        t = math.radians(-55 + 145 * i / 9); perfil.append((z + r * math.sin(t), r * math.cos(t)))
    perfil.append((z + r, 0.0))
    # torneada em volta de z: o torno é feito em x e virado (x → z, y → x, z → y)
    T = torno(perfil, (0.0, 0.0), 'x', 18)
    return para_fora(np.stack([x + T[:, :, 1], T[:, :, 2], T[:, :, 0]], 2))


# ---------------------------------------------------------------- as normais e o arquivo
def normais(T, angulo):
    """A normal de cada canto: a média (pela área e pelo ângulo do canto) das faces em volta do vértice que dobram menos
    que ``angulo`` em relação à face do canto."""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); dobro = np.linalg.norm(n, axis=1); fn = n / (dobro[:, None] + 1e-20)
    k3 = np.arange(3); u1 = T[:, (k3 + 1) % 3] - T[:, k3]; u2 = T[:, (k3 + 2) % 3] - T[:, k3]
    cosang = (u1 * u2).sum(2) / (np.linalg.norm(u1, axis=2) * np.linalg.norm(u2, axis=2) + 1e-20)
    peso = np.arccos(np.clip(cosang, -1, 1)) * dobro[:, None]
    _, vid = np.unique(np.round(T.reshape(-1, 3), 5), axis=0, return_inverse=True)
    ordem = np.argsort(vid, kind='stable'); corte = np.flatnonzero(np.diff(vid[ordem])) + 1; lim = np.cos(np.radians(angulo))
    out = np.zeros((len(T) * 3, 3))
    for grupo in np.split(ordem, corte):
        f = grupo // 3; N = fn[f]; W = peso.reshape(-1)[grupo]
        junto = (N @ N.T) > lim
        out[grupo] = (junto * W[None, :]) @ N
    out /= np.linalg.norm(out, axis=1, keepdims=True) + 1e-20
    return out.reshape(-1, 3, 3)


def montar(caminho):
    pecas, extra = ler(caminho); partes = []                # (nome, triângulos, material, osso, o ângulo das normais lisas)
    R, (ca, ka), junta = coronha(pecas)
    partes.append(('coronha', casca(R), MADEIRA, 'body', 50))
    partes.append(('soleira', soleira(R[0], ka, pecas['soleira'][:, :, 0].min()), BORRACHA, 'body', 40))
    partes.append(('telha', telha(pecas), MADEIRA, 'body', 50))
    partes.append(('caixa', caixa(junta), ACO, 'body', 35))
    partes.append(('cano', cano(), ACO, 'body', 40))
    partes.append(('tubo', torno(TUBO, (0.0, TUBO_Z), 'x', 28), ACO, 'body', 40))
    partes.append(('tampa', torno(TAMPA, (0.0, TUBO_Z), 'x', 30), ACO, 'body', 40))
    # (a fita fica como veio: é uma régua fina com os pés, e chanfrada ela se desfaz)
    partes.append(('fita', pecas['fita'], ACO, 'body', 30))
    partes.append(('guarda', chapa('guarda', pecas['guarda'], 0.05, 0.014, 0.022), ACO, 'body', 35))
    partes.append(('gatilho', chapa('gatilho', pecas['gatilho'], 0.035, 0.012, 0.016), GATILHO, 'body', 35))
    partes.append(('massa', massa(), CROMO, 'body', 50))
    for i, T in enumerate(pecas['pinos']): partes.append((f'pino{i}', pino(T), PINO, 'body', 40))
    partes.append(('trava', pino(pecas['trava'], 0.0), PINO, 'safety', 40))
    partes.append(('ferrolho', torno(FERROLHO, (0.0, FERROLHO_Z), 'x', 32), CROMO, 'bolt', 40))
    partes.append(('alavanca', torno(ALAVANCA_PERFIL, ALAVANCA_EM, 'y', 20), ALAVANCA, 'bolt', 40))
    partes.append(('transportador', refinada('transportador', pecas['transportador'], 0.006, 2), CROMO, 'carrier', 30))
    return partes, extra


def gravar(partes, extra, destino):
    ossos = extra['ossos']
    pos = np.concatenate([T for _, T, *_ in partes]); nor = np.concatenate([normais(T, a) for _, T, _, _, a in partes])
    mat = np.concatenate([np.full(len(T), m) for _, T, m, *_ in partes]); osso = np.concatenate([np.full(len(T), ossos.index(o)) for _, T, _, o, _ in partes])
    np.savez_compressed(destino, pos=pos.astype(np.float32), normal=nor.astype(np.float32), mat=mat.astype(np.int16), osso=osso.astype(np.int16),
                        materiais=np.array(MATERIAIS), cores=np.array(extra['cores'], np.float32), ossos=np.array(ossos),
                        cabecas=np.array(extra['cabecas'], np.float32), uv=np.zeros((len(pos), 3, 2), np.float32))
    for nome, T, *_ in partes: print(f'  {nome}: {len(T)} triângulos, de {T.reshape(-1, 3).min(0).round(3)} a {T.reshape(-1, 3).max(0).round(3)}')
    V = pos.reshape(-1, 3); print(f'MP153 -> {destino}: {len(pos)} triângulos; de {V.min(0).round(3)} a {V.max(0).round(3)}')


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:]
    partes, extra = montar(args[0]); gravar(partes, extra, args[1])
