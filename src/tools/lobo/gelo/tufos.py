"""Pelo alto nas costas do lobo de gelo (Jhon, 07/12: "as costas do lobo está muito
lisa, falta pelos mais altos, assim como tem no peitoral").

O modelo do Meshy tem a juba (cabeça, nuca) e tufos no peito, ombros e pernas, mas das
omoplatas à cintura as costas são planos lisos. Este script planta tufos facetados no
mesmo estilo (lâminas de poucas faces, sombreadas por face) nessa região: maiores na
linha da coluna e no alto, menores para os lados e para a cintura, deitados para baixo
e abrindo para fora, como telhas. Cada tufo pega a cor, os ossos e o peso do ponto do
corpo onde nasce, e leva as máscaras do material do lobo na cor de vértice (R a ponta
que balança, G o brilho de contorno, B o tom: raiz escura, ponta clara).

Uso: python3 tufos.py entrada.glb saida.glb [semente]"""
import sys, numpy as np
sys.path.insert(0, __file__.rsplit('/', 1)[0])
from glb import Glb

ent, sai = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(int(sys.argv[3]) if len(sys.argv) > 3 else 812)
m = Glb(ent); pr = m.g['meshes'][0]['primitives'][0]; at = pr['attributes']
P = m.get(at['POSITION']); N = m.get(at['NORMAL']); UV = m.get(at['TEXCOORD_0']); J = m.get(at['JOINTS_0']); W = m.get(at['WEIGHTS_0']); C = m.get(at['COLOR_0'])
I = m.get(pr['indices']).reshape(-1, 3)
nomes = [n.get('name') for n in m.g['nodes']]; ossos = [nomes[j] for j in m.g['skins'][0]['joints']]
dom = np.array([ossos[k] for k in J[np.arange(len(J)), W.argmax(1)]])

# ---- os triângulos das costas: virados para trás (o lobo olha para +Z), do cinto às omoplatas, sem os braços
a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
fn = np.cross(b - a, c - a); area = np.linalg.norm(fn, axis=1) / 2; fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-9)
cen = (a + b + c) / 3
braco = np.array([('Arm' in dom[t[0]]) or ('Hand' in dom[t[0]]) for t in I])
Y0, Y1 = 1.03, 1.40
costas = (fn[:, 2] < -0.30) & (cen[:, 1] > Y0) & (cen[:, 1] < Y1) & (np.abs(cen[:, 0]) < 0.27) & (cen[:, 2] < 0.0) & ~braco
tri = np.where(costas)[0]
print('triângulos das costas', len(tri), 'área', area[tri].sum().round(3), 'm²')

# ---- candidatos espalhados pela área
k = rng.choice(tri, 9000, p=area[tri] / area[tri].sum())
u = rng.random((9000, 2)); fora = u.sum(1) > 1; u[fora] = 1 - u[fora]
pts = a[k] + (b[k] - a[k]) * u[:, :1] + (c[k] - a[k]) * u[:, 1:]
nor = fn[k]
bar = np.c_[1 - u.sum(1), u[:, 0], u[:, 1]]
perto = I[k, bar.argmax(1)]                      # o vértice do corpo mais próximo (ossos e pesos)
uv0 = UV[I[k, 0]] * bar[:, :1] + UV[I[k, 1]] * bar[:, 1:2] + UV[I[k, 2]] * bar[:, 2:]

def tamanho(p):
    coluna = np.exp(-(p[0] / 0.11) ** 2)
    alto = np.clip((p[1] - Y0) / (Y1 - Y0), 0, 1)
    return 0.125 * (1 + 0.45 * coluna) * (0.78 + 0.42 * alto)

# ---- escolhe as raízes de cima para baixo, sem amontoar (cada uma guarda um espaço do tamanho dela)
ordem = np.argsort(-pts[:, 1] + rng.normal(0, 0.01, len(pts)))
raizes = []
for i in ordem:
    L = tamanho(pts[i])
    if all(np.linalg.norm(pts[i] - pts[j]) > 0.50 * (L + Lj) / 2 or False for j, Lj in raizes): raizes.append((i, L))
print('tufos', len(raizes))

vp, vn, vuv, vj, vw, vc, idx = [], [], [], [], [], [], []
base = len(P)
for i, L in raizes:
    o, n = pts[i], nor[i]
    L *= rng.uniform(0.85, 1.15); larg = L * rng.uniform(0.58, 0.74)
    # o pelo deita para baixo e abre para fora da coluna
    quer = np.array([np.sign(o[0]) * 0.38 * min(abs(o[0]) / 0.12, 1.0) + rng.normal(0, 0.12), -1.0, 0.0])
    d = quer - n * quer.dot(n); d /= np.linalg.norm(d)
    s = np.cross(n, d); s /= np.linalg.norm(s)
    ang = np.radians(rng.uniform(15, 27)); f = d * np.cos(ang) + n * np.sin(ang)
    fundo = -n * 0.014
    bU = o - d * 0.30 * L + fundo
    bL = o - s * larg / 2 + d * 0.04 * L + fundo
    bR = o + s * larg / 2 + d * 0.04 * L + fundo
    M = o + d * 0.28 * L + n * 0.17 * L + s * larg * rng.uniform(-0.12, 0.12)
    T = o + f * L + s * larg * rng.uniform(-0.2, 0.2)
    #          posição, (R balança, B tom), (u ao longo, v de lado) do retalho de textura
    pontos = {'U': (bU, 0, 70, -0.3, 0.0), 'L': (bL, 0, 85, 0.0, -0.5), 'R': (bR, 0, 85, 0.0, 0.5), 'M': (M, 90, 135, 0.3, 0.0), 'T': (T, 255, 225, 1.0, 0.0)}
    # o retalho: poucos texels em volta do ponto onde o tufo nasce (não degenerado: as tangentes saem certas)
    du, dv = 0.0016, 0.0010
    for face, fora in (('ULM', n), ('UMR', n), ('LTM', n), ('MTR', n), ('LRT', -n)):
        q = [pontos[ch] for ch in face]
        fnorm = np.cross(q[1][0] - q[0][0], q[2][0] - q[0][0]); fnorm /= np.linalg.norm(fnorm)
        ordem_f = [0, 1, 2]
        if fnorm.dot(fora) < 0: fnorm = -fnorm; ordem_f = [0, 2, 1]
        k0 = base + len(vp)
        for (pos, r, tom, ku, kv) in q:
            vp.append(pos); vn.append(fnorm); vuv.append(uv0[i] + np.array([ku * du, kv * dv]))
            vj.append(J[perto[i]]); vw.append(W[perto[i]]); vc.append([r, 255, tom, 255])
        idx.append([k0 + ordem_f[0], k0 + ordem_f[1], k0 + ordem_f[2]])

m.put(at['POSITION'], np.r_[P, np.array(vp)]); m.put(at['NORMAL'], np.r_[N, np.array(vn)])
m.put(at['TEXCOORD_0'], np.r_[UV, np.clip(np.array(vuv), 0, 1)]); m.put(at['JOINTS_0'], np.r_[J, np.array(vj)])
m.put(at['WEIGHTS_0'], np.r_[W, np.array(vw)]); m.put(at['COLOR_0'], np.r_[C, np.array(vc)])
m.put(pr['indices'], np.r_[I, np.array(idx)].reshape(-1, 1))
m.save(sai)
print('vértices', len(P), '→', len(P) + len(vp), ' triângulos', len(I), '→', len(I) + len(idx))
