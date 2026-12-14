"""
Veste um esqueleto do jogo com um modelo do Meshy (sem esqueleto): o Barut Darkness (11/12) — o humano dele,
e o lobo de fogo.

(O lobo de fogo teve três versões. A primeira foi vestida aqui com as juntas medidas, de outro modelo, e saía
de braço fino. A segunda era o lobo da Eve Winter repintado com a textura do modelo de lava — o Jhon não
gostou: "não ficou bom, use o modelo que coloquei na raiz, adapte ele para os ossos". A de agora, 12/12, é
**a malha do próprio modelo de lava** no esqueleto dos lobos: `ajustar`, `rabo` e `atlas`, abaixo.)

    Blender -b --factory-startup --python vestir.py -- <ficha.json>

A ficha diz: o personagem de referência (`base`: o glb do jogo cujo esqueleto e repouso ficam — o
Barut, o lobo vermelho), o modelo do Meshy já reduzido (`modelo`: o .blend de `reduzir.py`), as juntas
medidas no modelo (`juntas`, em metros, na pose dele) e a saída.

O que acontece:
1. O esqueleto de referência é posto **na pose do modelo**: cada osso dos braços e das pernas gira (só
   o balanço, sem torção) até apontar de uma junta medida à seguinte.
2. A malha do modelo **anda até o esqueleto posado**: cada junta medida vai para onde a do esqueleto
   ficou (o comprimento dos ossos é o do jogo: braço mais longo encolhe ao longo dele), misturado pelos
   pesos de cada vértice.
3. Os **pesos** vêm das malhas da referência posadas (o vértice mais perto, alisado pelos vizinhos, até
   4 ossos).
4. A malha volta ao **repouso do jogo** pela conta inversa da pele (cada vértice pela mistura das
   matrizes dos ossos dele): o esqueleto, o repouso e os nomes ficam os da referência, e as animações,
   a arma na mão e a cabeça que leva tiro continuam servindo.
   Antes de gravar, `moldar` dá a cada parte pedida a **grossura do molde** — a referência, ou outro
   modelo com o mesmo esqueleto (`molde`: o lobo de fogo é moldado pelo lobo da Eve Winter). Ele saía de
   braço fino ao lado dos outros lobos (Jhon, 11/12: "precisa ser exatamente o mesmo tamanho"; "use o
   mesmo molde da Eve Winter").
5. `manter`: malhas da referência que ficam no lugar de partes do modelo (as mãos: os dedos do modelo
   do Meshy vêm curvados e grudados, e as luvas do Barut dobram certo em cada junta). A parte do modelo
   que elas cobrem (`cortar`: os ossos cujos vértices saem) é tirada.

**Modelo que já vem quase na pose da referência** (o lobo de lava é o mesmo desenho do lobo da Eve Winter,
com os braços uns 12° mais baixos): em vez de `juntas` e `cadeias`, `ajustar` — a pose é achada por busca
(`ajustar_pose`), a malha não é esticada, e `pesos_pela_normal` evita que o pelo do lado do tronco pegue o
peso do braço. Com `rabo`, o rabo da referência (o modelo do Meshy vem sem) entra na malha; com `atlas`, saem
as texturas do lobo como o jogo as espera, com a lava e as tatuagens separadas (`texturas_do_atlas`, e
`atlas.py` com as contas). A ficha do lobo de fogo é `barut_darkness/lobo.json`.

Medir as juntas: a junta é onde o membro dobra, e **o pulso é a parte mais fina entre o antebraço e a
mão** — no lobo de fogo ele foi marcado 11 cm abaixo, no meio da pata, e metade da pata virou antebraço
(a mão saía reta para o lado em vez de cair do pulso). Osso de cadeia sem filho (a mão do lobo, que não
tem dedos) entra nas `cadeias` com a junta da ponta medida no modelo (a ponta das garras) e em
`pontas_da_malha`, que tira a ponta dele na referência da malha dela. Confira o resultado sobre a
referência (silhuetas uma em cima da outra, de frente, de costas, de cima e de lado) antes de instalar.
"""
import json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import atlas

ficha = json.load(open(sys.argv[sys.argv.index('--') + 1]))
RAIZ = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--') + 1]))


def caminho(p):
    return p if os.path.isabs(p) else os.path.join(RAIZ, p)


# ------------------------------------------------------------------ abrir
bpy.ops.wm.open_mainfile(filepath=caminho(ficha['modelo']))
modelo = bpy.data.objects['meshy']
k = ficha.get('escala', 1.0)
if abs(k - 1.0) > 1e-6:
    for v in modelo.data.vertices:
        v.co *= k
antes = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=caminho(ficha['base']))
novos = [o for o in bpy.data.objects if o not in antes]
arm = next(o for o in novos if o.type == 'ARMATURE')
refs = [o for o in novos if o.type == 'MESH' and o.parent == arm]
for o in novos:
    if o.type == 'MESH' and o.parent != arm:
        bpy.data.objects.remove(o)
assert arm.matrix_world == Matrix.Identity(4) or True
MW = arm.matrix_world.copy()
P = ficha.get('prefixo', 'mixamorig:')


def nome(n):
    return n if n in arm.data.bones else P + n


ossos = [b.name for b in arm.data.bones]
idx = {n: i for i, n in enumerate(ossos)}


def em_repouso():
    """As malhas de referência como estão no arquivo: os vértices e as normais no mundo, e o peso de cada
    vértice em cada osso."""
    V, N, Wt = [], [], []
    for o in refs:
        if o.name in ficha.get('ignorar', []):
            continue
        g = {x.index: x.name for x in o.vertex_groups}
        R = o.matrix_world.to_3x3()
        for v in o.data.vertices:
            V.append(tuple(o.matrix_world @ v.co)); N.append(tuple((R @ v.normal).normalized()))
            w = np.zeros(len(ossos))
            for e in v.groups:
                if g.get(e.group) in idx:
                    w[idx[g[e.group]]] += e.weight
            Wt.append(w)
    Wt = np.array(Wt)
    return np.array(V), np.array(N), Wt / np.maximum(Wt.sum(1, keepdims=True), 1e-9)


def dos_ossos(Wt, nomes):
    """O peso de cada vértice num conjunto de ossos, pelo fim do nome ('Arm' vale para os dois lados)."""
    fim = [n.split(':')[-1] for n in ossos]
    cols = [i for i, n in enumerate(fim) if any(n in (x, 'Left' + x, 'Right' + x) for x in nomes)]
    return Wt[:, cols].sum(1)


# ------------------------------------------------------------------ 1. o esqueleto na pose do modelo
J = {n: Vector(v) * k for n, v in ficha.get('juntas', {}).items()}
cadeias = ficha.get('cadeias', [])   # [[osso, junta_do_comeco, junta_do_fim], ...] na ordem de pai para filho
pb = arm.pose.bones
for b in pb:
    b.rotation_mode = 'QUATERNION'
bpy.context.view_layer.update()


def ajustar_pose():
    """`ajustar`: a pose do modelo **achada por busca**, sem medir junta — para o modelo que já vem quase na
    pose da referência e com o mesmo corpo (o lobo de lava do Barut Darkness é o desenho do lobo da Eve
    Winter, com os braços uns 12° mais baixos). O modelo é encostado na referência pelo que não muda de pose
    (o tronco e as pernas), e cada cadeia pedida (`ajustar`: os ossos que giram, de pai para filho) gira até a
    pele da referência cair em cima da do modelo: a distância entre as duas, nos dois sentidos. Primeiro de
    longe (cada osso, cada eixo, de 8 em 8 graus), depois o ajuste fino. O comprimento dos ossos não muda e a
    malha do modelo não é esticada."""
    from scipy.optimize import minimize
    X0, _, W = em_repouso()
    me_ = modelo.data
    L = np.array([tuple(modelo.matrix_world @ v.co) for v in me_.vertices])
    fixo = dos_ossos(W, ficha.get('encostar', ['Hips', 'Spine', 'Spine1', 'Spine2', 'UpLeg', 'Leg', 'Foot', 'ToeBase'])) > 0.6
    for _ in range(6):
        d, i = cKDTree(L).query(X0[fixo])
        perto = d < 0.08
        L -= (L[i[perto]] - X0[fixo][perto]).mean(0)
    print(f'ENCOSTADO: tronco e pernas a {np.median(cKDTree(L).query(X0[fixo])[0]) * 100:.2f} cm do modelo (mediana)')
    volta = modelo.matrix_world.inverted()
    for v, q in zip(me_.vertices, L):
        v.co = volta @ Vector(q)
    arvore_ = cKDTree(L)
    X0h = np.c_[X0, np.ones(len(X0))]
    REST = {n: arm.data.bones[n].matrix_local.inverted() for n in ossos}

    def posar(giros):
        # `giros`: {osso: vetor de rotação no mundo, em volta da cabeça do osso}, de pai para filho
        for b in pb:
            b.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()
        for n, r in giros.items():
            ang = float(np.linalg.norm(r))
            if ang < 1e-9:
                continue
            b = pb[n]
            cab = MW @ b.head
            R = Matrix.Rotation(ang, 4, Vector(r / ang))
            b.matrix = MW.inverted() @ Matrix.Translation(cab) @ R @ Matrix.Translation(-cab) @ MW @ b.matrix
            bpy.context.view_layer.update()

    def pele(quais):
        M = np.array([np.array(MW @ pb[n].matrix @ REST[n] @ MW.inverted()) for n in ossos])
        return np.einsum('vij,vj->vi', np.einsum('vb,bij->vij', W[quais], M), X0h[quais])[:, :3]

    def descendentes(n):
        out = [n]
        for c in arm.data.bones[n].children:
            out += descendentes(c.name)
        return out

    giros = {}
    for grupo in ficha['ajustar']:
        cadeia = [nome(n) for n in grupo]
        lado = 1.0 if 'Left' in cadeia[0] else -1.0 if 'Right' in cadeia[0] else 0.0
        quais = np.nonzero(W[:, [idx[n] for n in set(cadeia + descendentes(cadeia[-1]))]].sum(1) > 0.5)[0]
        # a parte do modelo onde este membro pode estar: em volta de onde ele está na referência
        perto = np.unique(np.concatenate([np.array(x, dtype=int) for x in arvore_.query_ball_point(X0[quais][::6], 0.3)]))
        alvo = L[perto]
        alvo = alvo[alvo[:, 0] * lado > 0.2] if lado else alvo
        arv_alvo = cKDTree(alvo)

        def custo(p, teto=0.1):
            posar({**giros, **{n: p[3 * k_:3 * k_ + 3] for k_, n in enumerate(cadeia)}})
            A = pele(quais)
            d1 = np.minimum(arv_alvo.query(A)[0], teto)
            d2 = np.minimum(cKDTree(A).query(alvo[::3])[0], teto)
            # (um nada por radiano: dois ossos vizinhos não giram um contra o outro à toa)
            return d1.mean() + d2.mean() + 0.002 * np.abs(p).sum()

        p = np.zeros(3 * len(cadeia))
        antes_ = custo(p)
        for _ in range(2):
            for k_ in range(len(p)):
                melhor, quanto = custo(p, 0.3), p[k_]
                for ang in np.radians(np.arange(-48, 49, 8)):
                    q = p.copy(); q[k_] = ang
                    c = custo(q, 0.3)
                    if c < melhor - 1e-5:
                        melhor, quanto = c, ang
                p[k_] = quanto
        r = minimize(custo, p, method='Powell', options={'xtol': 2e-3, 'ftol': 1e-5, 'maxfev': 2500})
        if r.fun < custo(p):
            p = r.x
        for k_, n in enumerate(cadeia):
            giros[n] = p[3 * k_:3 * k_ + 3]
        print(f'AJUSTE {grupo}: {antes_ * 50:.2f} -> {custo(p) * 50:.2f} cm (média das duas peles); graus '
              + ' '.join(f'{math.degrees(np.linalg.norm(giros[n])):.1f}' for n in cadeia))
    posar(giros)


if ficha.get('ajustar'):
    ajustar_pose()
def pontas_da_malha():
    """`pontas_da_malha`: ossos de cadeia sem filho (a mão do lobo, que não tem dedos) cujo fim é a ponta da
    malha de referência presa a eles — a média do décimo mais longe da cabeça do osso (as garras). Guardada
    no espaço do osso, para andar com ele quando ele gira. Sem isto a mão do modelo era só arrastada com o
    pulso: a do lobo de base cai do pulso e a do modelo vinha reta, os pesos da mão iam para o antebraço e,
    no repouso, a pata ficava espetada para o lado."""
    out = {}
    for n_ in ficha.get('pontas_da_malha', []):
        b = arm.data.bones[nome(n_)]
        cab = MW @ b.head_local
        pts = []
        for o in refs:
            gi = o.vertex_groups.get(b.name)
            if gi is None:
                continue
            for v in o.data.vertices:
                if any(e.group == gi.index and e.weight > 0.5 for e in v.groups):
                    pts.append(o.matrix_world @ v.co)
        pts.sort(key=lambda q: (q - cab).length)
        longe = pts[int(len(pts) * 0.9):]
        tip = sum(longe, Vector()) / len(longe)
        out[b.name] = (MW @ b.matrix_local).inverted() @ tip
        print(f'PONTA {n_}: {tuple(round(x, 3) for x in tip)} a {(tip - cab).length * 100:.1f} cm da cabeça do osso')
    return out


PONTAS = pontas_da_malha()


def ponta(b):
    """O fim de um osso: o começo do filho (o da cadeia, ou o único), não a cauda — o importador do glTF
    estica a cauda dos ossos do lobo para longe (dezenas de metros), e ela não aponta para a junta seguinte."""
    if b.name in PONTAS:
        return MW @ b.matrix @ PONTAS[b.name]
    filhos = list(b.children)
    na_cadeia = [c for c in filhos if any(nome(x[0]) == c.name for x in cadeias)]
    presos_ = [c for c in filhos if any(nome(x[0]) == c.name for x in ficha.get('presos', []))]
    escolha = (na_cadeia or presos_ or filhos)
    return MW @ escolha[0].head if escolha else MW @ b.tail


for osso, ja, jb in cadeias:
    b = pb[nome(osso)]
    bpy.context.view_layer.update()
    cab = MW @ b.head
    agora = (ponta(b) - cab).normalized()
    quer = (J[jb] - J[ja]).normalized()
    giro = agora.rotation_difference(quer).to_matrix().to_4x4()
    # o giro no mundo em volta da cabeça do osso, levado ao espaço local
    m = MW.inverted() @ Matrix.Translation(cab) @ giro @ Matrix.Translation(-cab) @ MW @ b.matrix
    b.matrix = m
    bpy.context.view_layer.update()

def juntas_posadas():
    """Onde cada junta medida ficou no esqueleto posado: o começo de cada osso das cadeias, e o fim — a cabeça
    do osso seguinte da cadeia, se houver, ou a cauda do osso."""
    out = {}
    for osso, ja, jb in cadeias:
        out[ja] = MW @ pb[nome(osso)].head
    for osso, ja, jb in cadeias:
        if jb not in out:
            out[jb] = ponta(pb[nome(osso)])
    return out

PJ = juntas_posadas()
# as juntas medidas que não são de cadeia (a ponta da clavícula, o pescoço) ficam onde estão
for j in J:
    PJ.setdefault(j, J[j])


def abaixo(n):
    """O osso e todos os de baixo dele (a mão e os dedos)."""
    out = [n]
    for c in arm.data.bones[n].children:
        out += abaixo(c.name)
    return out

for j in J:
    if j in PJ:
        print(f'JUNTA {j}: modelo {tuple(round(x, 3) for x in J[j])} esqueleto {tuple(round(x, 3) for x in PJ[j])} ({(PJ[j] - J[j]).length * 100:.1f} cm)')

# ------------------------------------------------------------------ malhas de referência posadas
dg = bpy.context.evaluated_depsgraph_get()
RV, RW, RV0, RN = [], [], [], []
for o in refs:
    if o.name in ficha.get('ignorar', []):
        continue
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    g = {x.index: x.name for x in o.vertex_groups}
    for v, vo in zip(me.vertices, o.data.vertices):
        RV.append(tuple(o.matrix_world @ v.co))
        RN.append(tuple((o.matrix_world.to_3x3() @ v.normal).normalized()))
        RV0.append(tuple(o.matrix_world @ vo.co))
        w = np.zeros(len(ossos))
        for e in vo.groups:
            if g.get(e.group) in idx:
                w[idx[g[e.group]]] += e.weight
        RW.append(w)
    ev.to_mesh_clear()
RV = np.array(RV); RW = np.array(RW); RV0 = np.array(RV0); RN = np.array(RN)
RW0 = RW.copy()   # (os pesos da referência como ela é, com o rabo: o molde mede a malha dela)
# Ossos que a malha nova não usa (o rabo: o lobo de fogo não tem): saem da cópia dos pesos.
for n_ in ficha.get('sem_ossos', []):
    RW[:, idx[nome(n_)]] = 0.0
RW /= np.maximum(RW.sum(1, keepdims=True), 1e-9)
arvore = cKDTree(RV)

me = modelo.data
X = np.array([tuple(modelo.matrix_world @ v.co) for v in me.vertices])
NX = np.array([tuple((modelo.matrix_world.to_3x3() @ v.normal).normalized()) for v in me.vertices])
arestas = np.array([tuple(e.vertices) for e in me.edges])


def pesos(Xq, alisar=ficha.get('alisar', 3)):
    # `pesos_pela_normal`: entre os vizinhos da referência, vale mais o que olha para o mesmo lado — o pelo do
    # lado do tronco não pega o peso do braço, que está perto mas de costas para ele (a axila do lobo).
    pela_normal = ficha.get('pesos_pela_normal', False)
    d, i = arvore.query(Xq, k=8 if pela_normal else 4)
    w = 1.0 / np.maximum(d, 1e-4) ** 2
    if pela_normal:
        w = w * np.clip((RN[i] * NX[:, None, :]).sum(2), 0.05, 1.0)
    W = (RW[i] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
    for _ in range(alisar):
        S = np.zeros_like(W); c = np.zeros(len(W))
        np.add.at(S, arestas[:, 0], W[arestas[:, 1]]); np.add.at(S, arestas[:, 1], W[arestas[:, 0]])
        np.add.at(c, arestas[:, 0], 1); np.add.at(c, arestas[:, 1], 1)
        W = 0.5 * W + 0.5 * S / np.maximum(c, 1)[:, None]
    # até 4 ossos
    o = np.argsort(-W, 1)[:, 4:]
    np.put_along_axis(W, o, 0.0, 1)
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


# ------------------------------------------------------------------ 2. a malha até o esqueleto
def deslocar(Xq, W):
    D = np.zeros_like(Xq)
    for osso, ja, jb in cadeias + ficha.get('rigidos', []):
        i = idx[nome(osso)]
        w = W[:, i]
        if not w.any():
            continue
        a, b = np.array(J[ja]), np.array(J[jb])
        da, db = np.array(PJ[ja] - J[ja]), np.array(PJ[jb] - J[jb])
        ab = b - a
        t = np.clip(((Xq - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)[:, None]
        D += w[:, None] * (da + (db - da) * t)
    # o osso que move junta e não tem cadeia (a mão, os dedos): vai com o fim do pai
    for osso, junta in ficha.get('presos', []):
        for sub in abaixo(nome(osso)):
            D += W[:, idx[sub]][:, None] * np.array(PJ[junta] - J[junta])
    return D

W0 = pesos(X)
X1 = X + deslocar(X, W0)
W1 = pesos(X1)
X1 = X + deslocar(X, W1)
W1 = pesos(X1)

# ------------------------------------------------------------------ 5. cortar o que as malhas mantidas cobrem
cortar = [idx[s] for n in ficha.get('cortar', []) for s in abaixo(nome(n))]
fora = W1[:, cortar].sum(1) > ficha.get('cortar_acima', 0.5) if cortar else np.zeros(len(X1), bool)
print(f'CORTE: {fora.sum()} vértices saem')

# ------------------------------------------------------------------ 4. de volta ao repouso
bpy.context.view_layer.update()
Mpose = []
for n in ossos:
    b = pb[n]
    Mpose.append(np.array(MW @ b.matrix @ arm.data.bones[n].matrix_local.inverted() @ MW.inverted()))
Mpose = np.array(Mpose)
B = np.einsum('vb,bij->vij', W1, Mpose)
Xh = np.c_[X1, np.ones(len(X1))]
X2 = np.einsum('vij,vj->vi', np.linalg.inv(B), Xh)[:, :3]

# ------------------------------------------------------------------ 4b. o molde: a grossura da referência
def molde():
    """A malha que serve de molde, em repouso, com os pesos dela: a da referência, ou a de outro modelo com o
    mesmo esqueleto (`molde`: o lobo de fogo é vestido no esqueleto do lobo de base e moldado pelo lobo de
    gelo — Jhon, 11/12: "me parece que o modelo 3d é diferente em tamanhos, use o mesmo molde da Eve Winter")."""
    if not ficha.get('molde'):
        return RV0, RW0
    antes_ = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=caminho(ficha['molde']))
    novos_ = [o for o in bpy.data.objects if o not in antes_]
    V, Wt = [], []
    for o in novos_:
        if o.type != 'MESH' or not o.vertex_groups:
            continue
        g = {x.index: x.name for x in o.vertex_groups}
        for v in o.data.vertices:
            V.append(tuple(o.matrix_world @ v.co))
            w = np.zeros(len(ossos))
            for e_ in v.groups:
                n = g.get(e_.group)
                n = n if n in idx else P + n.split(':')[-1]
                if n in idx:
                    w[idx[n]] += e_.weight
            Wt.append(w)
    for o in novos_:
        bpy.data.objects.remove(o)
    Wt = np.array(Wt)
    return np.array(V), Wt / np.maximum(Wt.sum(1, keepdims=True), 1e-9)


def moldar(X, W):
    """`moldar`: os ossos cujo membro fica com a **grossura da referência** (Jhon, 11/12, vendo o lobo de fogo
    ao lado dos outros: "veja a grande diferença na saliência dos braços, precisa ser exatamente o mesmo
    tamanho"). Em volta do eixo de cada osso (da cabeça dele à do filho, no repouso), mede-se até onde a
    malha vai — o raio em cada fatia do comprimento e em cada direção em volta — na referência e no modelo, e
    cada vértice do modelo anda para fora ou para dentro na razão das duas. A razão é alisada (uma lasca de
    pelo não puxa o braço inteiro) e limitada, e cada osso move os vértices pelo peso dele: na junta os dois
    lados se misturam e o tronco não vai junto."""
    lista = ficha.get('moldar', [])
    if not lista:
        return X
    NT, NA = 10, 12
    lim = ficha.get('moldar_limite', [0.75, 1.9])
    MV, MWt = molde()
    D = np.zeros_like(X)
    for item in lista:
        item = {'osso': item} if isinstance(item, str) else item
        n_ = item['osso']
        forca = item.get('forca', 1.0)
        b = arm.data.bones[nome(n_)]
        a = np.array(MW @ b.head_local)
        if 'ate' in item:
            c = np.array(MW @ arm.data.bones[nome(item['ate'])].head_local)
        elif b.name in PONTAS:
            c = np.array(MW @ b.matrix_local @ PONTAS[b.name])
        else:
            filho = next((x for x in b.children if any(nome(q[0]) == x.name for q in cadeias)), None) or b.children[0]
            c = np.array(MW @ filho.head_local)
        e = c - a; L = np.linalg.norm(e); e /= L
        u = np.cross(e, [0.0, 0.0, 1.0])
        if np.linalg.norm(u) < 0.2:
            u = np.cross(e, [0.0, 1.0, 0.0])
        u /= np.linalg.norm(u); v_ = np.cross(e, u)
        # o membro (o que se mede em volta do eixo): o osso, o pai dele (a capa do ombro vem da clavícula) e os
        # de baixo — ou os ossos ditos em `membro` (o tronco: só a coluna, sem os braços, a cabeça e o rabo).
        # Quem anda são os vértices do osso (`move`: os ossos cujo peso leva o vértice).
        if 'membro' in item:
            membro = [idx[nome(x)] for x in item['membro']]
        else:
            membro = [idx[x] for x in abaixo(b.name)] + ([idx[b.parent.name]] if b.parent else [])
        move = [idx[nome(x)] for x in item.get('move', [n_])]
        t0, t1 = item.get('de', -0.35), item.get('ate_t', 1.15)

        def coords(V):
            Pq = V - a
            t = (Pq @ e) / L
            Rq = Pq - np.outer(Pq @ e, e)
            return t, np.linalg.norm(Rq, axis=1), np.arctan2(Rq @ v_, Rq @ u), Rq

        def casca(V, Wq):
            t, r, ang, _ = coords(V)
            m = (Wq[:, membro].sum(1) > 0.5) & (t >= t0) & (t < t1) & (r < 0.45)
            it = np.clip(((t - t0) / (t1 - t0) * NT).astype(int), 0, NT - 1)
            ia = np.clip(((ang + np.pi) / (2 * np.pi) * NA).astype(int), 0, NA - 1)
            E = np.full((NT, NA), np.nan)
            for i in range(NT):
                for j in range(NA):
                    q = r[m & (it == i) & (ia == j)]
                    if len(q) >= 4:
                        E[i, j] = np.percentile(q, 85)
            return E

        Er, Ef = casca(MV, MWt), casca(X, W)
        razao = Er / Ef
        # buracos: a média da fatia; depois a das fatias vizinhas; depois 1
        for i in range(NT):
            linha = razao[i]
            if np.isnan(linha).all():
                continue
            linha[np.isnan(linha)] = np.nanmean(linha)
        for _ in range(NT):
            for i in range(NT):
                if np.isnan(razao[i]).all():
                    viz = [razao[k] for k in (i - 1, i + 1) if 0 <= k < NT and not np.isnan(razao[k]).all()]
                    if viz:
                        razao[i] = np.mean(viz, axis=0)
        razao[np.isnan(razao)] = 1.0
        li = item.get('limite', lim)
        razao = np.clip(razao, li[0], li[1])
        for _ in range(2):
            razao = 0.25 * np.roll(razao, 1, 1) + 0.5 * razao + 0.25 * np.roll(razao, -1, 1)
            cima = np.vstack([razao[:1], razao[:-1]]); baixo = np.vstack([razao[1:], razao[-1:]])
            razao = 0.25 * cima + 0.5 * razao + 0.25 * baixo
        razao = 1.0 + (razao - 1.0) * forca
        print(f'MOLDE {n_}: razão por fatia (de {t0} a {t1} do osso) ' + ' '.join(f'{x:.2f}' for x in razao.mean(1)))

        t, r, ang, Rq = coords(X)
        ft = np.clip((t - t0) / (t1 - t0) * NT - 0.5, 0, NT - 1); fa = (ang + np.pi) / (2 * np.pi) * NA - 0.5
        i0 = np.floor(ft).astype(int); i1 = np.minimum(i0 + 1, NT - 1); wt = ft - i0
        j0 = np.floor(fa).astype(int); wa = fa - j0; j1 = (j0 + 1) % NA; j0 = j0 % NA
        k = (razao[i0, j0] * (1 - wa) + razao[i0, j1] * wa) * (1 - wt) + (razao[i1, j0] * (1 - wa) + razao[i1, j1] * wa) * wt
        # (só dentro da faixa medida, sumindo em 15% do osso para fora dela: o osso do tronco pesa em vértices
        # longe do eixo, que não têm nada com este membro)
        janela = np.clip((t - t0) / 0.15 + 1.0, 0, 1) * np.clip((t1 - t) / 0.15 + 1.0, 0, 1)
        D += (W[:, move].sum(1) * janela)[:, None] * Rq * (k - 1.0)[:, None]
    return X + D


X2 = moldar(X2, W1)

for i, v in enumerate(me.vertices):
    v.co = modelo.matrix_world.inverted() @ Vector(X2[i])
# os grupos e o modificador
modelo.vertex_groups.clear()
for n in ossos:
    modelo.vertex_groups.new(name=n)
for vi in range(len(me.vertices)):
    for bi in np.nonzero(W1[vi] > 1e-4)[0]:
        modelo.vertex_groups[ossos[bi]].add([vi], float(W1[vi, bi]), 'REPLACE')
if fora.any():
    bm_del = [v for v in me.vertices if fora[v.index]]
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(fora)[0]], context='VERTS')
    bm.to_mesh(me); bm.free()

# o esqueleto de volta ao repouso
for b in pb:
    b.matrix_basis = Matrix.Identity(4)
bpy.context.view_layer.update()
modelo.parent = arm
modelo.matrix_parent_inverse = arm.matrix_world.inverted()
mod = modelo.modifiers.new('Armature', 'ARMATURE'); mod.object = arm
modelo.name = modelo.data.name = ficha.get('nome_malha', 'Corpo')


# ------------------------------------------------------------------ 6. o rabo da referência
def px_de(im):
    w, h = im.size
    px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px)
    return px.reshape(h, w, 4)[:, :, :3]


def enxertar_rabo():
    """`rabo`: o modelo do Meshy vem sem rabo, e o lobo do jogo tem um, com ossos e física (`WolfVisual.Tail`).
    O da referência — nos lobos ele já é uma peça solta do corpo — entra na malha nova como está: os mesmos
    vértices, no mesmo lugar, com os mesmos pesos. O mapa de textura dele é espalhado pelo atlas da referência
    em centenas de ilhas, então ganha um mapa novo, numa faixa à direita do atlas (`faixa`: a fração da largura;
    o mapa do modelo encolhe para a esquerda), e `texturas_do_atlas` pinta essa faixa a partir da textura da
    referência. Devolve o que a pintura precisa: os triângulos do rabo no mapa novo e no antigo, e a cor e o ORM
    da referência."""
    conf = ficha.get('rabo')
    if not conf:
        return None
    ref = max(refs, key=lambda o: len(o.data.vertices))
    rm = ref.data
    g = {x.index: x.name for x in ref.vertex_groups}
    do_rabo = {nome(n) for n in conf['ossos']}
    wr = np.array([sum(e.weight for e in v.groups if g.get(e.group) in do_rabo) for v in rm.vertices])
    faces = [f_ for f_ in rm.polygons if all(wr[i] > conf.get('acima', 0.35) for i in f_.vertices)]
    assert faces and all(f_.loop_total == 3 for f_ in faces), 'o rabo da referência, em triângulos'
    usados = sorted({i for f_ in faces for i in f_.vertices})
    novo = {v: k_ for k_, v in enumerate(usados)}
    malha = bpy.data.meshes.new('rabo')
    malha.from_pydata([tuple(ref.matrix_world @ rm.vertices[i].co) for i in usados], [], [[novo[i] for i in f_.vertices] for f_ in faces])
    malha.update()
    for f_ in malha.polygons:
        f_.use_smooth = True
    uv_ref = rm.uv_layers.active.data
    uv_antigo = np.array([[uv_ref[li].uv[:] for li in f_.loop_indices] for f_ in faces])
    obj = bpy.data.objects.new('rabo', malha)
    bpy.context.scene.collection.objects.link(obj)
    for n in ossos:
        obj.vertex_groups.new(name=n)
    for i in usados:
        for e in rm.vertices[i].groups:
            if g.get(e.group) in idx:
                obj.vertex_groups[g[e.group]].add([novo[i]], e.weight, 'REPLACE')
    # o mapa novo do rabo, na faixa da direita
    malha.uv_layers.new(name=modelo.data.uv_layers.active.name)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(island_margin=0.03)
    bpy.ops.object.mode_set(mode='OBJECT')
    f, borda = conf.get('faixa', 0.15), 0.012
    uvn = malha.uv_layers.active.data
    for l in uvn:
        l.uv = ((1 - f) + borda + l.uv[0] * (f - 2 * borda), borda + l.uv[1] * (1 - 2 * borda))
    uv_novo = np.array([[uvn[li].uv[:] for li in f_.loop_indices] for f_ in malha.polygons])
    # o mapa do modelo encolhe para a esquerda
    um = modelo.data.uv_layers.active.data
    buf = np.empty(len(um) * 2, np.float32); um.foreach_get('uv', buf)
    buf[0::2] *= (1 - f); um.foreach_set('uv', buf)
    mat_ref = ref.material_slots[0].material
    bsdf = next(x for x in mat_ref.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')

    def do_no(entrada):
        no = bsdf.inputs[entrada].links[0].from_node
        while no.type != 'TEX_IMAGE':
            no = next(l.from_node for i in no.inputs for l in i.links)
        return px_de(no.image)

    cor_ref, orm_ref = do_no('Base Color'), do_no('Roughness')
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True); modelo.select_set(True); bpy.context.view_layer.objects.active = modelo
    bpy.ops.object.join()
    print(f'RABO: {len(faces)} triângulos da referência, de {len(usados)} vértices')
    return uv_novo, uv_antigo, cor_ref, orm_ref


RABO = enxertar_rabo()
for o in refs:
    if o.name not in ficha.get('manter', []):
        bpy.data.objects.remove(o)

# As malhas mantidas: sem o que fura a roupa nova (`aparar`: os vértices cujo osso mais forte é um destes —
# a braçadeira da luva do Barut, presa ao antebraço, aparecia pela manga) e na cor dela (`tinta`: a cor da
# textura multiplicada, que o glTF leva como baseColorFactor).
import bmesh
for o in [x for x in arm.children if x.type == 'MESH' and x.name in ficha.get('manter', [])]:
    tira = set(ficha.get('aparar', {}).get(o.name, []))
    if tira:
        g = {x.index: x.name for x in o.vertex_groups}
        # `aparar_alem`: só o que passa desta distância (m) da mão mais perto — o punho da luva fica e fecha o
        # vão até a manga; o resto da braçadeira, que furaria a manga, sai.
        alem = ficha.get('aparar_alem', {}).get(o.name, 0.0)
        maos = [arm.matrix_world @ x.head_local for x in arm.data.bones if x.name.endswith('Hand')]
        def longe(v):
            w = o.matrix_world @ v.co
            return min((w - m).length for m in maos) > alem if maos else True
        apagar = [v.index for v in o.data.vertices if v.groups and g[max(v.groups, key=lambda e: e.weight).group].replace(P, '') in tira and longe(v)]
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in apagar], context='VERTS')
        bm.to_mesh(o.data); bm.free()
        print(f'APARADO {o.name}: {len(apagar)} vértices')
    cor = ficha.get('tinta', {}).get(o.name)
    if cor:
        for slot in o.material_slots:
            m = slot.material.copy(); slot.material = m
            nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
            ent = bsdf.inputs['Base Color']
            if ent.is_linked:
                src = ent.links[0].from_socket
                mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
                mix.inputs['Factor'].default_value = 1.0
                nt.links.new(src, mix.inputs['A']); mix.inputs['B'].default_value = (*cor, 1.0)
                nt.links.new(mix.outputs['Result'], ent)
            else:
                ent.default_value = (*cor, 1.0)

# ------------------------------------------------------------------ 7. as texturas num atlas só
def texturas_do_atlas(tex):
    """`atlas`: as texturas do lobo como o jogo as espera — `<nome>_base`, `_normal`, `_orm` (oclusão,
    aspereza, metal), `_emissao` e, ao lado, `_tatuagem` —, gravadas em JPEG na pasta da saída:

    - as do modelo, do tamanho pedido, na parte do mapa que é dele; a faixa do rabo pintada a partir da textura
      da referência (o pelo dela do escuro ao claro, na cor de carvão do pelo do modelo: `rabo.escuro`,
      `rabo.claro`), sem relevo e sem metal;
    - **o que acende** sai da cor, separado pelo lugar no corpo: a **lava** dos braços (`_emissao`: o neon do
      lobo, que apaga sem a bola de fogo) e as **tatuagens** do peito, em vermelho (`_tatuagem`: brilham
      sempre; Jhon, 11/12: "as tatuagens do lobo devem brilhar em vermelho"). A ponta vermelha do pelo é
      escura e mais vermelha que a lava: não acende.
    - `oclusao` (opcional): a sombra assada no modelo já pronto (`src/tools/lobo/assar_ao.py` no glb de uma
      primeira volta), no mapa final."""
    conf = ficha['atlas']
    T = conf.get('tamanho', 2048)
    Tw = int(round(T * (1 - ficha['rabo'].get('faixa', 0.15)))) if RABO else T

    def arquivo(chave):
        return px_de(bpy.data.images.load(caminho(tex[chave])))

    cor = np.zeros((T, T, 3), np.float32); cor[:, :Tw] = atlas.caber(arquivo('cor'), Tw, T)
    normal = np.zeros((T, T, 3), np.float32); normal[:] = (0.5, 0.5, 1.0)
    if 'normal' in tex:
        normal[:, :Tw] = atlas.caber(arquivo('normal'), Tw, T)
    orm = np.zeros((T, T, 3), np.float32); orm[:, :, 0] = 1.0; orm[:, :, 1] = 0.85
    orm[:, :Tw, 1] = atlas.caber(arquivo('aspereza'), Tw, T)[:, :, 0]
    if 'metal' in tex:
        orm[:, :Tw, 2] = atlas.caber(arquivo('metal'), Tw, T)[:, :, 0] * conf.get('metal', 1.0)

    if RABO:
        uv_novo, uv_antigo, cor_ref, orm_ref = RABO
        ti, tt, tb = atlas.pontos_do_uv(uv_novo, T)
        onde = atlas.misturar(uv_antigo, tt, tb)
        claro = atlas.ler(cor_ref, onde).max(1)
        claro = np.clip(claro / max(np.percentile(claro, 95), 1e-5), 0, 1)
        rc = ficha['rabo']
        escuro, ponta_ = np.array(rc.get('escuro', [0.05, 0.05, 0.055])), np.array(rc.get('claro', [0.36, 0.35, 0.36]))
        pelo = escuro[None, :] + (ponta_ - escuro)[None, :] * claro[:, None] ** rc.get('contraste', 1.4)
        if 'ponta' in rc:
            # (a ponta do pelo do modelo é de outra cor — vermelha no lobo de lava: só o mais claro do rabo)
            m_ = atlas.degrau(*rc.get('ponta_de', [0.7, 1.0]), claro)[:, None]
            pelo = pelo * (1 - m_) + np.array(rc['ponta'])[None, :] * m_
        o_ = atlas.ler(orm_ref, onde)
        o_[:, 2] = 0.0
        tem = np.zeros(T * T, bool); tem[ti] = True
        for alvo, dados in ((cor, pelo), (orm, o_)):
            cheio = np.zeros((T * T, 3), np.float32); cheio[ti] = dados
            alvo[:, Tw:] = atlas.sangrar(cheio.reshape(T, T, 3), tem.reshape(T, T))[:, Tw:]

    # o lugar no corpo de cada ponto do mapa: os braços (a lava) e o peito de frente (as tatuagens)
    me_ = modelo.data
    me_.calc_loop_triangles()
    nv = len(me_.vertices)
    Wf = np.zeros((nv, len(ossos)))
    g = {x.index: x.name for x in modelo.vertex_groups}
    for v in me_.vertices:
        for e in v.groups:
            if g.get(e.group) in idx:
                Wf[v.index, idx[g[e.group]]] += e.weight
    Wf /= np.maximum(Wf.sum(1, keepdims=True), 1e-9)
    Pv = np.array([tuple(modelo.matrix_world @ v.co) for v in me_.vertices])
    Nv = np.array([tuple((modelo.matrix_world.to_3x3() @ v.normal).normalized()) for v in me_.vertices])
    ac = ficha.get('aceso', {})
    zona_lava = atlas.degrau(0.35, 0.65, dos_ossos(Wf, ac.get('ossos_lava', ['Arm', 'ForeArm', 'Hand'])))
    zt = ac.get('zona_tatuagem', {'ossos': ['Spine', 'Spine1', 'Spine2', 'Shoulder'], 'z': [0.95, 1.45], 'frente': 0.15})
    zona_tatu = atlas.degrau(0.35, 0.65, dos_ossos(Wf, zt['ossos'])) * (1 - zona_lava)
    zona_tatu *= atlas.degrau(zt['z'][0] - 0.03, zt['z'][0], Pv[:, 2]) * (1 - atlas.degrau(zt['z'][1], zt['z'][1] + 0.03, Pv[:, 2]))
    zona_tatu *= atlas.degrau(zt['frente'] - 0.15, zt['frente'], -Nv[:, 1])    # (a frente do lobo é -Y)
    tri_v = np.array([t.vertices[:] for t in me_.loop_triangles])
    tri_l = np.array([t.loops[:] for t in me_.loop_triangles])
    uva = np.empty(len(me_.uv_layers.active.data) * 2, np.float32)
    me_.uv_layers.active.data.foreach_get('uv', uva)
    ti, tt, tb = atlas.pontos_do_uv(uva.reshape(-1, 2)[tri_l], T)
    zonas = np.zeros((T * T, 3), np.float32)
    zonas[ti, :2] = atlas.misturar(np.stack([zona_lava, zona_tatu], 1)[tri_v], tt, tb)
    tem = np.zeros(T * T, bool); tem[ti] = True
    zonas = atlas.sangrar(zonas.reshape(T, T, 3), tem.reshape(T, T), 6)
    print(f'ATLAS: {len(ti)} pontos de {T * T} com dono ({100 * len(ti) / T / T:.0f}%)')

    mxc = cor.max(2); mnc = cor.min(2)
    sat = (mxc - mnc) / np.maximum(mxc, 1e-5)
    quente = (cor[:, :, 0] >= cor[:, :, 1]) & (cor[:, :, 1] >= cor[:, :, 2] - 0.02)
    verde = cor[:, :, 1] / np.maximum(cor[:, :, 0], 1e-5)
    lim_l = ac.get('lava', {'claro': [0.5, 0.75], 'verde': [0.22, 0.4]})
    lim_t = ac.get('tatuagem', {'claro': [0.5, 0.75], 'verde': [0.22, 0.4]})
    m_lava = atlas.degrau(*lim_l['claro'], mxc) * atlas.degrau(*lim_l['verde'], verde) * atlas.degrau(0.45, 0.7, sat) * quente * zonas[:, :, 0]
    m_tatu = atlas.degrau(*lim_t['claro'], mxc) * atlas.degrau(*lim_t['verde'], verde) * atlas.degrau(0.45, 0.7, sat) * quente * zonas[:, :, 1]
    emissao = cor * m_lava[:, :, None]
    tatuagem = np.array(ac.get('vermelho', [1.0, 0.05, 0.02]))[None, None, :] * m_tatu[:, :, None]
    ref_ = np.median(mxc[m_tatu > 0.5]) if (m_tatu > 0.5).any() else 1.0
    tinta = np.array(ac.get('tinta', [0.78, 0.05, 0.03]))
    cor = cor * (1 - m_tatu[:, :, None]) + np.clip(tinta[None, None, :] * (mxc / ref_)[:, :, None], 0, 1) * m_tatu[:, :, None]
    print(f'ACESO: lava {100 * (m_lava > 0.5).mean():.1f}% do mapa, tatuagem {100 * (m_tatu > 0.5).mean():.2f}%')
    if 'oclusao' in tex:
        orm[:, :, 0] = atlas.caber(arquivo('oclusao'), T, T)[:, :, 0]

    pasta = os.path.dirname(caminho(ficha['saida']))
    os.makedirs(pasta, exist_ok=True)

    def gravar(sufixo, dados, de_cor=True):
        n_ = f"{conf.get('nome', 'lobo')}_{sufixo}"
        im = bpy.data.images.new(n_ + '_feita', T, T, alpha=False)
        im.pixels.foreach_set(np.concatenate([np.clip(dados, 0, 1), np.ones((T, T, 1))], 2).astype(np.float32).ravel())
        im.filepath_raw = os.path.join(pasta, n_ + '.jpg'); im.file_format = 'JPEG'
        im.save(quality=conf.get('qualidade', 92))
        bpy.data.images.remove(im)
        atlas.jpeg_limpo(os.path.join(pasta, n_ + '.jpg'))
        # (do arquivo: o exportador do glTF leva o JPEG como está, com o nome dele)
        im = bpy.data.images.load(os.path.join(pasta, n_ + '.jpg')); im.name = n_
        if not de_cor:
            im.colorspace_settings.name = 'Non-Color'
        return im

    gravar('tatuagem', tatuagem)
    return {'cor': gravar('base', cor), 'normal': gravar('normal', normal, False), 'orm': gravar('orm', orm, False),
            'emissao': gravar('emissao', emissao)}


# ------------------------------------------------------------------ material: as texturas do Meshy
tex = ficha.get('texturas')
if tex:
    # (o material da referência pode ter o mesmo nome, e o novo sairia "lobo.001")
    for velho in [m for m in bpy.data.materials if m.name == ficha.get('material', 'corpo')]:
        velho.name = velho.name + '_da_referencia'
    mat = bpy.data.materials.new(ficha.get('material', 'corpo')); mat.use_nodes = True
    mat.use_backface_culling = ficha.get('uma_face', False)
    nt = mat.node_tree; bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    feitas = texturas_do_atlas(tex) if ficha.get('atlas') else {}
    def img(chave, cor=True):
        im = feitas.get(chave) or bpy.data.images.load(caminho(tex[chave]))
        if not cor: im.colorspace_settings.name = 'Non-Color'
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; return n
    nt.links.new(img('cor').outputs['Color'], bsdf.inputs['Base Color'])
    if 'normal' in tex:
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(img('normal', False).outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    if 'emissao' in tex or 'emissao' in feitas:
        nt.links.new(img('emissao').outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = ficha.get('brilho', 1.0)
    if 'orm' in feitas:
        # o ORM do glTF: a oclusão no vermelho (pelo nó que o exportador procura), a aspereza no verde, o metal no azul
        partes = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(img('orm', False).outputs['Color'], partes.inputs['Color'])
        nt.links.new(partes.outputs['Green'], bsdf.inputs['Roughness'])
        nt.links.new(partes.outputs['Blue'], bsdf.inputs['Metallic'])
        grupo = bpy.data.node_groups.new('glTF Material Output', 'ShaderNodeTree')
        grupo.interface.new_socket('Occlusion', in_out='INPUT', socket_type='NodeSocketFloat')
        no_ao = nt.nodes.new('ShaderNodeGroup'); no_ao.node_tree = grupo
        nt.links.new(partes.outputs['Red'], no_ao.inputs['Occlusion'])
    elif 'aspereza' in tex:
        # (o metal do Meshy acende em lascas: fica de fora; a aspereza vai inteira)
        nt.links.new(img('aspereza', False).outputs['Color'], bsdf.inputs['Roughness'])
        bsdf.inputs['Metallic'].default_value = 0.0
    me = modelo.data
    me.materials.clear(); me.materials.append(mat)

bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
for o in arm.children:
    o.select_set(True)
bpy.context.view_layer.objects.active = arm
saida = caminho(ficha['saida'])
os.makedirs(os.path.dirname(saida), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=saida, export_format='GLB', use_selection=True, export_animations=False,
                          export_skins=True, export_image_format='AUTO')
if ficha.get('blend'):
    bpy.ops.wm.save_as_mainfile(filepath=caminho(ficha['blend']))
print('GRAVADO', saida, 'vértices', len(modelo.data.vertices))
