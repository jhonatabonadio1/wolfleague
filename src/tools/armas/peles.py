"""
As versões épicas e lendárias das armas novas (Jhon, 19/11: "crie as armas lendárias e épicas (com variação de
texturas)"; uma épica e uma lendária de cada: M4A4, AK-74, SCAR-H, SVD, Desert Eagle e faca).

    python3 tools/armas/peles.py                 # todas
    python3 tools/armas/peles.py m4a4_neon       # só esta
    python3 tools/armas/peles.py --tamanho 512   # teste rápido (o padrão de cada pele está em PELES)

Precisa de numpy e Pillow. Não usa o Blender.

Por que não dá para só trocar a textura: as armas novas são pintadas por **paleta** (``reais.py``): cada face aponta para
um quadrado de uma cor, e desenho nenhum aparece nela. Aqui cada arma ganha um **UV de verdade** (um atlas):

1. as faces viram cartas: faces vizinhas da mesma peça viradas para o mesmo lado (±x, ±y, ±z) ficam juntas e são
   projetadas no plano delas (em metros, sem distorção);
2. as cartas são empacotadas num quadrado (``TAMANHO`` px, com margem), na maior escala que cabe;
3. cada texel sabe de que triângulo e de que ponto dele veio: a posição 3D na arma, a normal, a cor que a paleta dava
   (o que era preto, metal ou claro) e a distância até a quina viva mais perto;
4. o desenho é **calculado em 3D** (no espaço da arma), então passa de uma carta para outra sem emenda.

Grava, por pele (``<id>`` = ``<arma>_<tema>``):

- ``assets/armas/<id>/T_<Id>_D.png`` (cor), ``_E.png`` (o que acende), ``_ORM.png`` (oclusão, rugosidade, metal);
- ``assets/armas/<id>/<peça>_<id>.obj``: a mesma malha da arma de origem, com o UV novo (a arma no mundo:
  ``WeaponModel``, pela entrada ``<id>`` de ``armas.json``, também gravada aqui);
- ``assets/armas/fp/<id>.glb``: o conjunto da primeira pessoa da arma de origem (esqueleto, mãos, animações) com o UV e
  o material novos; a entrada ``<id>`` de ``fp/bracos.json`` é a da arma de origem com outro arquivo.

O conjunto de origem tem de estar feito (``conjuntos.py``). Os desenhos estão em ``ESTILOS``; cada um recebe os texels
(``Texels``) e devolve cor, emissão, rugosidade e metal.
"""
import json
import os
import struct
import sys
import zlib

import numpy as np

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
import reais  # noqa: E402
import formas_mao  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(AQUI))
ARMAS = os.path.join(RAIZ, 'assets', 'armas')
FP = os.path.join(ARMAS, 'fp')

# As peles: a arma de origem, o desenho, o nome e o tamanho do atlas (px).
PELES = dict(
    # as armas sem pele: o acabamento de fábrica (a base é ela mesma: grava por cima do conjunto e da ficha dela)
    ar15=dict(base='ar15', estilo='ar15_fabrica', nome='AR-15', tamanho=2048, textura='T_AR15', metal=0.7),   # mais metal que as outras: "mais aparência de metal" (Jhon, 28/11)
    m4a4=dict(base='m4a4', estilo='fabrica', nome='M4A4', tamanho=2048),
    ak74=dict(base='ak74', estilo='fabrica', nome='AK-74', tamanho=2048),
    scar=dict(base='scar', estilo='fabrica', nome='SCAR-H', tamanho=2048),
    svd=dict(base='svd', estilo='fabrica', nome='SVD', tamanho=2048),
    deagle=dict(base='deagle', estilo='fabrica', nome='Desert Eagle', tamanho=1024),
    # as de 27/11 (``source.zip`` e o segundo ``Archive 2.zip``), com o mesmo acabamento de fábrica
    ucp=dict(base='ucp', estilo='ucp_fabrica', nome='UCP', tamanho=2048),       # 2048: na mão ela enche a tela (o pontilhado de 1 mm)
    sks=dict(base='sks', estilo='sks_fabrica', nome='SKS', tamanho=2048, metal=0.7),
    timberwolf=dict(base='timberwolf', estilo='timberwolf_fabrica', nome='Timberwolf', tamanho=2048, metal=0.7),
    mp153=dict(base='mp153', estilo='mp153_fabrica', nome='MP-153', tamanho=2048, metal=0.7),
    agua=dict(base='agua', estilo='agua_fabrica', nome="Pistola d'Água", tamanho=2048, metal=0.3),      # (11/12) plástico de brinquedo: quase nada de metal
    # as peles do AR-15 (eram do Blender, tools/armas/blender/ar15_ultimate.py; aqui o atlas é mais denso e o relevo entra)
    ar15_ultimate=dict(base='ar15', estilo='chamas', nome='AR-15 Ultimate', tamanho=2048, textura='T_AR15_Ultimate'),
    ar15_ouro=dict(base='ar15', estilo='ouro', nome='AR-15 Ouro', tamanho=2048, textura='T_AR15_Ouro', metal=0.8),
    ar15_diamante=dict(base='ar15', estilo='diamante', nome='AR-15 Diamante', tamanho=2048, textura='T_AR15_Diamante', metal=1.0),
    ar15_8bit=dict(base='ar15', estilo='pixel', nome='AR-15 8 Bit', tamanho=2048, textura='T_AR15_8Bit', plano=True, amostras=1),
    ar15_lava=dict(base='ar15', estilo='lava', nome='AR-15 Lava', tamanho=2048, textura='T_AR15_Lava'),
    m4a4_neon=dict(base='m4a4', estilo='circuito', nome='M4A4 Neon', tamanho=2048),
    m4a4_dragao=dict(base='m4a4', estilo='dragao', nome='M4A4 Dragão', tamanho=2048),
    ak74_tigre=dict(base='ak74', estilo='tigre', nome='AK-74 Tigre', tamanho=2048),
    ak74_imperial=dict(base='ak74', estilo='imperial', nome='AK-74 Imperial', tamanho=2048),
    scar_artico=dict(base='scar', estilo='artico', nome='SCAR-H Ártico', tamanho=2048),
    scar_galaxia=dict(base='scar', estilo='galaxia', nome='SCAR-H Galáxia', tamanho=2048),
    svd_carbono=dict(base='svd', estilo='carbono', nome='SVD Carbono', tamanho=2048),
    svd_tempestade=dict(base='svd', estilo='tempestade', nome='SVD Tempestade', tamanho=2048),
    deagle_cobra=dict(base='deagle', estilo='cobra', nome='Desert Eagle Cobra', tamanho=1024),
    deagle_fenix=dict(base='deagle', estilo='fenix', nome='Desert Eagle Fênix', tamanho=1024),
    # a faca e a granada, com a forma nova (formas_mao.py, 20/11): a de todo mundo e as peles
    faca=dict(base='faca', estilo='aco', nome='Faca', tamanho=1024, metal=0.9),
    faca_damasco=dict(base='faca', estilo='damasco', nome='Faca Damasco', tamanho=1024, metal=0.9),
    faca_obsidiana=dict(base='faca', estilo='obsidiana', nome='Faca Obsidiana', tamanho=1024, metal=0.9),
    choque=dict(base='choque', estilo='granada', nome='Granada', tamanho=1024, metal=0.7),
    choque_carbono=dict(base='choque', estilo='granada_carbono', nome='Granada Carbono', tamanho=1024, metal=0.7),
    choque_neon=dict(base='choque', estilo='granada_neon', nome='Granada Neon', tamanho=1024, metal=0.7),
    choque_magma=dict(base='choque', estilo='granada_magma', nome='Granada Magma', tamanho=1024),
    choque_ouro=dict(base='choque', estilo='granada_ouro', nome='Granada Ouro', tamanho=1024, metal=0.85),
)
MARGEM = 2            # px em volta de cada carta (o filtro da textura não puxa a vizinha)
METAL = 0.5           # quanto do "metal" do desenho vai para a textura (metal puro, sem céu para refletir, fica preto)
AMOSTRAS = 2          # o desenho é feito num atlas 2× maior e reduzido: a linha fina sai sem serrilhado
LOTE = 1_200_000      # texels por vez (o que cabe folgado na memória)
QUINA = np.cos(np.radians(47))      # faces vizinhas com mais que isso de dobra fazem uma quina viva; com menos, a normal é lisa (o cano de oito lados fica redondo)
RAIO_QUINA, RAIO_CANTO = 0.0030, 0.0045   # até que distância (m) se mede a quina saliente e o canto fundo
BISEL, FILETE = 0.0012, 0.0010            # quanto da face (m) o relevo arredonda junto à quina e ao canto


# ---------------------------------------------------------------- cores
def lin(hexa):
    """'#rrggbb' (sRGB) -> RGB linear."""
    c = np.array([int(hexa[i:i + 2], 16) for i in (1, 3, 5)], float) / 255
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def mix(a, b, t):
    t = np.asarray(t, float)[..., None] if np.ndim(t) else t
    return a * (1 - t) + b * t


def suave(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- ruído (numpy, por lote)
def _h(*ints, s=0):
    """Hash de inteiros -> [0, 1)."""
    h = np.uint64((0x9E3779B97F4A7C15 + s * 0x632BE59BD9B4E019) & 0xFFFFFFFFFFFFFFFF)
    with np.errstate(over='ignore'):
        for k, v in enumerate(ints):
            h = h ^ (np.asarray(v).astype(np.int64).astype(np.uint64) * np.uint64((0x85EBCA77C2B2AE63 + k * 0x27D4EB2F165667C5) & 0xFFFFFFFFFFFFFFFF))
            h = (h ^ (h >> np.uint64(29))) * np.uint64(0xBF58476D1CE4E5B9)
        h = h ^ (h >> np.uint64(32))
    return (h & np.uint64(0xFFFFFF)).astype(np.float64) / 16777216.0


def valor(p, s=0):
    """Ruído de valor 3D (p: n×3), em [0, 1]."""
    i = np.floor(p).astype(np.int64); f = p - i; u = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                out = out + w * _h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, s=s)
    return out


def fbm(p, oitavas=4, s=0):
    """Soma de oitavas de ``valor``, em [0, 1]."""
    tot, amp, norma = 0, 0.5, 0
    for o in range(oitavas):
        tot = tot + amp * valor(p * (2.0 ** o), s=s + o); norma += amp; amp *= 0.5
    return tot / norma


def worley(p, s=0, lote=300_000):
    """Células de Voronoi 3D: (F1, F2, id da célula mais perto, ponto dela). p em unidades de célula."""
    n = len(p); F1 = np.empty(n); F2 = np.empty(n); ID = np.empty(n); C = np.empty((n, 3))
    for a in range(0, n, lote):
        q = p[a:a + lote]; i = np.floor(q).astype(np.int64)
        f1 = np.full(len(q), 9.0); f2 = np.full(len(q), 9.0); idd = np.zeros(len(q)); cc = np.zeros((len(q), 3))
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    c = i + np.array([dx, dy, dz])
                    pt = c + np.stack([_h(c[:, 0], c[:, 1], c[:, 2], s=s + k) for k in (1, 2, 3)], 1)
                    d = np.linalg.norm(pt - q, axis=1)
                    menor = d < f1
                    f2 = np.where(menor, f1, np.minimum(f2, d))
                    idd = np.where(menor, _h(c[:, 0], c[:, 1], c[:, 2], s=s + 7), idd)
                    cc = np.where(menor[:, None], pt, cc); f1 = np.where(menor, d, f1)
        F1[a:a + lote], F2[a:a + lote], ID[a:a + lote], C[a:a + lote] = f1, f2, idd, cc
    return F1, F2, ID, C


def worley2(p, s=0, lote=400_000):
    """Voronoi 2D (p: n×2, em unidades de célula): (F1, F2, id, ponto)."""
    n = len(p); F1 = np.empty(n); F2 = np.empty(n); ID = np.empty(n); C = np.empty((n, 2))
    for a in range(0, n, lote):
        q = p[a:a + lote]; i = np.floor(q).astype(np.int64)
        f1 = np.full(len(q), 9.0); f2 = np.full(len(q), 9.0); idd = np.zeros(len(q)); cc = np.zeros((len(q), 2))
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                c = i + np.array([dx, dy])
                pt = c + 0.15 + 0.7 * np.stack([_h(c[:, 0], c[:, 1], s=s + k) for k in (1, 2)], 1)
                d = np.linalg.norm(pt - q, axis=1); menor = d < f1
                f2 = np.where(menor, f1, np.minimum(f2, d)); idd = np.where(menor, _h(c[:, 0], c[:, 1], s=s + 7), idd)
                cc = np.where(menor[:, None], pt, cc); f1 = np.where(menor, d, f1)
        F1[a:a + lote], F2[a:a + lote], ID[a:a + lote], C[a:a + lote] = f1, f2, idd, cc
    return F1, F2, ID, C


# ---------------------------------------------------------------- o atlas
class Atlas:
    """O UV novo de uma arma. ``pecas``: [(arquivo, nó, malha)] com ``pos`` (T×3×3, m, espaço da arma).

    ``amostras`` (1 ou 2): o desenho é calculado num atlas ``amostras`` vezes maior e reduzido no fim — a linha fina
    (a quina, a estrela, a filigrana) sai lisa, sem serrilhado. O UV é o mesmo nos dois tamanhos."""

    def __init__(self, pecas, tamanho, amostras=1):
        self.saida = tamanho; self.amostras = amostras; self.tamanho = L = tamanho * amostras; self.margem = MARGEM * amostras
        P = np.concatenate([m['pos'] for _, _, m in pecas]).astype(float); T = len(P)
        self.P = P; self.uv0 = np.concatenate([m['uv'] for _, _, m in pecas]).astype(float)
        self.peca = np.concatenate([np.full(len(m['pos']), k) for k, (_, _, m) in enumerate(pecas)])
        fn = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); dobro = np.linalg.norm(fn, axis=1); self.fn = fn / (dobro[:, None] + 1e-20)
        self.area = dobro / 2
        eixo = np.abs(self.fn).argmax(1); lado = np.take_along_axis(self.fn, eixo[:, None], 1)[:, 0] > 0
        direcao = eixo * 2 + lado; self.eixo = eixo
        # vizinhos pelas arestas (vértices iguais a 0,05 mm); a aresta local k vai do vértice k ao k + 1
        _, vid = np.unique(np.round(P.reshape(-1, 3) * 2e4).astype(np.int64), axis=0, return_inverse=True); vid = vid.reshape(T, 3)
        A = np.stack([vid[:, [0, 1]], vid[:, [1, 2]], vid[:, [2, 0]]], 1); A.sort(axis=2)
        chave = (A[..., 0] * (vid.max() + 1) + A[..., 1]).ravel(); dono = np.repeat(np.arange(T), 3); local = np.tile(np.arange(3), T)
        o = np.argsort(chave, kind='stable'); ch, do, lo = chave[o], dono[o], local[o]
        par = np.nonzero(ch[1:] == ch[:-1])[0]; a, b = do[par], do[par + 1]; la, lb = lo[par], lo[par + 1]
        mesma = self.peca[a] == self.peca[b]
        # a quina viva: dobra grande com a vizinha, ou aresta sem vizinha (a borda de uma peça)
        self.viva = np.ones((T, 3), bool)
        liso = ((self.fn[a] * self.fn[b]).sum(1) > QUINA) & mesma
        self.viva[a[liso], la[liso]] = False; self.viva[b[liso], lb[liso]] = False
        # para onde a superfície continua do outro lado de cada aresta: a normal da face vizinha; na borda sem vizinha,
        # para fora da face, no plano dela. E se a quina é saliente (convexa) ou reentrante (o canto fundo).
        k3 = np.arange(3)
        e = P[:, (k3 + 1) % 3] - P[:, k3]; fora = np.cross(e, self.fn[:, None, :]); fora /= np.linalg.norm(fora, axis=2, keepdims=True) + 1e-20
        vira = (fora * (P[:, (k3 + 2) % 3] - P[:, k3])).sum(2) > 0; fora[vira] *= -1
        self.viz = fora; self.convexa = np.ones((T, 3), bool)
        s = (self.fn[a] * (P[b, (lb + 2) % 3] - P[a, la])).sum(1)
        self.viz[a, la] = self.fn[b]; self.viz[b, lb] = self.fn[a]
        self.convexa[a, la] = s < 0; self.convexa[b, lb] = s < 0
        # as ilhas: os triângulos ligados por qualquer aresta, na mesma peça — cada pedaço de malha solto (o ferrolho, um
        # pino, a alça, o guarda-mato) é uma; o acabamento detalhado (``detalhado``) dá a cada uma o tom dela
        dono_ilha = np.arange(T)
        def raiz_ilha(x):
            while dono_ilha[x] != x:
                dono_ilha[x] = dono_ilha[dono_ilha[x]]; x = dono_ilha[x]
            return x
        for x, y in zip(a[mesma].tolist(), b[mesma].tolist()):
            rx, ry = raiz_ilha(x), raiz_ilha(y)
            if rx != ry: dono_ilha[ry] = rx
        _, self.ilha = np.unique([raiz_ilha(x) for x in range(T)], return_inverse=True)
        self.area_ilha = np.bincount(self.ilha, weights=self.area)                 # m² de cada ilha
        # as normais lisas: em cada vértice, as faces ligadas por aresta lisa dividem a mesma normal (a média pela área
        # e pelo ângulo do canto) — o cano de oito lados vira redondo, a quina de verdade continua quina
        pai = np.arange(3 * T)
        def raiz(x):
            while pai[x] != x:
                pai[x] = pai[pai[x]]; x = pai[x]
            return x
        for ta, ka, tb, kb in zip(a[liso].tolist(), la[liso].tolist(), b[liso].tolist(), lb[liso].tolist()):
            for ia in (ka, (ka + 1) % 3):
                for ib in (kb, (kb + 1) % 3):
                    if vid[ta, ia] == vid[tb, ib]:
                        ra, rb = raiz(ta * 3 + ia), raiz(tb * 3 + ib)
                        if ra != rb: pai[rb] = ra
        leque = np.array([raiz(x) for x in range(3 * T)]); _, leque = np.unique(leque, return_inverse=True)
        u1 = P[:, (k3 + 1) % 3] - P[:, k3]; u2 = P[:, (k3 + 2) % 3] - P[:, k3]
        cosang = (u1 * u2).sum(2) / (np.linalg.norm(u1, axis=2) * np.linalg.norm(u2, axis=2) + 1e-20)
        peso = (np.arccos(np.clip(cosang, -1, 1)) * self.area[:, None]).ravel()
        soma = np.zeros((leque.max() + 1, 3)); np.add.at(soma, leque, np.repeat(self.fn, 3, axis=0) * peso[:, None])
        vn = soma[leque]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-20
        self.vn = vn.reshape(T, 3, 3); self.leque = leque.reshape(T, 3); self.peso_canto = peso.reshape(T, 3)
        # as cartas: vizinhas da mesma peça viradas para o mesmo lado
        pai = np.arange(T)
        junta = (direcao[a] == direcao[b]) & mesma
        for x, y in zip(a[junta].tolist(), b[junta].tolist()):
            rx, ry = raiz(x), raiz(y)
            if rx != ry: pai[ry] = rx
        carta = np.array([raiz(x) for x in range(T)]); _, carta = np.unique(carta, return_inverse=True); self.carta = carta
        # cada triângulo no plano da carta (m): x -> (z, y), y -> (z, x), z -> (x, y)
        eixos2 = np.array([[2, 1], [2, 0], [0, 1]])[eixo]
        Q = np.empty((T, 3, 2))
        for i in range(2): Q[:, :, i] = np.take_along_axis(P.transpose(0, 2, 1), eixos2[:, i][:, None, None].repeat(3, 2), 1)[:, 0, :]
        k = carta.max() + 1; lo2 = np.full((k, 2), np.inf); hi2 = np.full((k, 2), -np.inf)
        np.minimum.at(lo2, carta, Q.min(1)); np.maximum.at(hi2, carta, Q.max(1))
        caixa = hi2 - lo2; M2 = self.margem
        # a maior escala (px/m) em que as cartas cabem no quadrado (a conta é feita no tamanho de saída: o atlas maior é
        # o mesmo, ampliado)
        Ls = tamanho
        def cabe(s):
            wh = np.ceil(caixa * s).astype(int) + 2 * MARGEM
            if (wh[:, 0] > Ls).any(): return None
            off = np.zeros((k, 2), int); x = y = alt = 0
            for c in np.argsort(-wh[:, 1], kind='stable'):
                w, h = wh[c]
                if x + w > Ls: x = 0; y += alt; alt = 0
                off[c] = (x, y); x += w; alt = max(alt, h)
            return off if y + alt <= Ls else None
        a_, b_ = 50.0, 50000.0
        for _ in range(28):
            m = (a_ * b_) ** 0.5
            if cabe(m) is None: b_ = m
            else: a_ = m
        off = cabe(a_); self.escala = a_ * amostras                                             # px/m no atlas de trabalho
        self.px = ((Q - lo2[carta][:, None, :]) * a_ + off[carta][:, None, :] + MARGEM) * amostras   # T×3×2, em px (x, y de cima)
        self.uv = np.stack([self.px[..., 0] / L, 1 - self.px[..., 1] / L], -1)                   # como os .obj (v de baixo para cima)
        # a base de cada face no desenho: para onde o u cresce e para onde é "para cima" na imagem (m, espaço da arma)
        ex = np.eye(3)
        def no_plano(ax):
            dom = np.take_along_axis(self.fn, eixo[:, None], 1)[:, 0]; dom = np.where(np.abs(dom) < 1e-9, 1.0, dom)
            v = ex[ax] - ((self.fn * ex[ax]).sum(1) / dom)[:, None] * ex[eixo]
            return v / (np.linalg.norm(v, axis=1, keepdims=True) + 1e-20)
        self.Tu = no_plano(eixos2[:, 0]); self.Tv = -no_plano(eixos2[:, 1])
        self._rasterizar()
        self._campos()

    def _rasterizar(self):
        L = self.tamanho; T = len(self.P); tri = np.full(L * L, -1, np.int32)
        for t in range(T):
            (ax, ay), (bx, by), (cx, cy) = self.px[t]
            x0, x1 = int(np.floor(min(ax, bx, cx))), int(np.ceil(max(ax, bx, cx))); y0, y1 = int(np.floor(min(ay, by, cy))), int(np.ceil(max(ay, by, cy)))
            x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, L), min(y1, L)
            if x1 <= x0 or y1 <= y0: continue
            den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-12: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
            l0 = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / den; l1 = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / den
            dentro = (l0 >= -1e-4) & (l1 >= -1e-4) & (1 - l0 - l1 >= -1e-4)
            tri[(Y[dentro].astype(int)) * L + X[dentro].astype(int)] = t
        # a margem: cada texel vazio ao lado de um cheio fica com o triângulo do vizinho (o desenho continua por ele)
        img = tri.reshape(L, L)
        for _ in range(self.margem + 2):
            vazio = img < 0
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                viz = np.roll(img, (dy, dx), (0, 1)); usar = vazio & (viz >= 0) & (img < 0)
                img[usar] = viz[usar]
        self.tri = img.ravel()
        cheio = np.nonzero(self.tri >= 0)[0]; t = self.tri[cheio]
        X = cheio % L + 0.5; Y = cheio // L + 0.5; A, B, C = (self.px[t, i] for i in range(3))
        den = (B[:, 1] - C[:, 1]) * (A[:, 0] - C[:, 0]) + (C[:, 0] - B[:, 0]) * (A[:, 1] - C[:, 1])
        den = np.where(np.abs(den) < 1e-12, 1e-12, den)
        l0 = ((B[:, 1] - C[:, 1]) * (X - C[:, 0]) + (C[:, 0] - B[:, 0]) * (Y - C[:, 1])) / den
        l1 = ((C[:, 1] - A[:, 1]) * (X - C[:, 0]) + (A[:, 0] - C[:, 0]) * (Y - C[:, 1])) / den
        self.cheio = cheio; self.bary = np.stack([l0, l1, 1 - l0 - l1], 1).astype(np.float32)
        print(f"    atlas {self.saida}px{'' if self.amostras == 1 else f' (desenhado em {L})'}: {self.carta.max() + 1} cartas, "
              f"{self.escala / self.amostras / 1000:.2f} px/mm, {len(cheio) / L / L:.0%} do quadrado usado")

    def _campo(self, quais, raio):
        """A distância (px) de cada texel à aresta mais perto entre ``quais`` (T×3) — só às da carta dele — e qual é:
        (dist, triângulo, aresta local), no atlas inteiro. Fora do ``raio``, infinito e −1."""
        L = self.tamanho; ts, ks = np.nonzero(quais)
        dist = np.full(L * L, np.inf, np.float32); eid = np.full(L * L, -1, np.int32)
        if not len(ts): return dist, eid, ts, ks
        A = self.px[ts, ks]; B = self.px[ts, (ks + 1) % 3]; AB = B - A; comp2 = (AB * AB).sum(1) + 1e-12
        carta_e = self.carta[ts]; carta_tex = self._carta_tex

        def relaxar(alvo, ed):
            ok = carta_tex[alvo] == carta_e[ed]; alvo, ed = alvo[ok], ed[ok]
            x = alvo % L + 0.5; y = alvo // L + 0.5
            t = np.clip(((x - A[ed, 0]) * AB[ed, 0] + (y - A[ed, 1]) * AB[ed, 1]) / comp2[ed], 0, 1)
            d = np.hypot(x - A[ed, 0] - t * AB[ed, 0], y - A[ed, 1] - t * AB[ed, 1]).astype(np.float32)
            m = (d < dist[alvo] - 1e-3) & (d <= raio); alvo, ed, d = alvo[m], ed[m], d[m]
            o = np.argsort(d, kind='stable'); alvo, ed, d = alvo[o], ed[o], d[o]
            alvo, primeiro = np.unique(alvo, return_index=True)                 # de cada texel, a candidata mais perto
            dist[alvo] = d[primeiro]; eid[alvo] = ed[primeiro]
            return alvo

        def vizinhos(flat, dy, dx):
            x = flat % L + dx; y = flat // L + dy; ok = (x >= 0) & (x < L) & (y >= 0) & (y < L)
            return (y * L + x)[ok], ok

        # as sementes: pontos de meio em meio texel ao longo de cada aresta, nos nove texels em volta
        n = np.maximum(2, np.ceil(np.sqrt(comp2) / 0.5).astype(int) + 1)
        e = np.repeat(np.arange(len(ts)), n); u = (np.arange(n.sum()) - np.repeat(np.cumsum(n) - n, n)) / np.repeat(n - 1, n)
        pt = A[e] + AB[e] * u[:, None]; base = np.floor(pt[:, 1]).astype(np.int64) * L + np.floor(pt[:, 0]).astype(np.int64)
        dentro = (pt[:, 0] >= 0) & (pt[:, 0] < L) & (pt[:, 1] >= 0) & (pt[:, 1] < L); base, e = base[dentro], e[dentro]
        frentes = []
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                alvo, ok = vizinhos(base, dy, dx); frentes.append(relaxar(alvo, e[ok]))
        frente = np.unique(np.concatenate(frentes))
        while len(frente):
            frentes = []
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
                alvo, ok = vizinhos(frente, dy, dx); frentes.append(relaxar(alvo, eid[frente[ok]]))
            frente = np.unique(np.concatenate(frentes))
        return dist, eid, ts, ks

    def _campos(self):
        """Por texel cheio: a distância (m) à quina saliente e ao canto fundo mais perto, e para onde a superfície
        continua do outro lado (para arredondar a quina no relevo)."""
        self._carta_tex = np.where(self.tri >= 0, self.carta[np.maximum(self.tri, 0)], -1)
        c = self.cheio
        for nome, quais, raio in (('quina', self.viva & self.convexa, RAIO_QUINA), ('canto', self.viva & ~self.convexa, RAIO_CANTO)):
            dist, eid, ts, ks = self._campo(quais, raio * self.escala)
            d = dist[c] / self.escala; e = eid[c]; tem = e >= 0
            viz = np.zeros((len(c), 3), np.float32)
            if len(ts): viz[tem] = self.viz[ts[e[tem]], ks[e[tem]]]
            setattr(self, 'd_' + nome, np.where(tem, d, 9.0).astype(np.float32)); setattr(self, 'viz_' + nome, viz)
        del self._carta_tex


class Texels:
    """O que o desenho recebe, um valor por texel usado do atlas (ou de um pedaço dele: ``parte`` é uma fatia)."""

    def __init__(self, at, cor_base, parte=slice(None)):
        t = at.tri[at.cheio[parte]]; b = at.bary[parte].astype(float); P = at.P[t]
        self.P = (b[:, :, None] * P).sum(1)                       # posição 3D (m, espaço da arma)
        self.N = at.fn[t]; self.eixo = at.eixo[t]; self.peca = at.peca[t]; self.ilha = at.ilha[t]; self.area_ilha = at.area_ilha[self.ilha]
        Ns = (b[:, :, None] * at.vn[t]).sum(1); self.Ns = Ns / (np.linalg.norm(Ns, axis=1, keepdims=True) + 1e-20)   # a normal lisa
        uv = (b[:, :, None] * at.uv0[t]).sum(1); self.base, self.mat = cor_base(uv, t)       # a cor de antes (linear) e o material dela
        self.lum = self.base @ np.array([0.2126, 0.7152, 0.0722])
        mx, mn = self.base.max(1), self.base.min(1); self.sat = (mx - mn) / (mx + 1e-6)
        self.quina = at.d_quina[parte].astype(float)              # distância (m) até a quina saliente mais perto
        self.canto = at.d_canto[parte].astype(float)              # e até o canto fundo
        tudo = at.P.reshape(-1, 3); lo, hi = tudo.min(0), tudo.max(0); self.lo, self.hi = lo, hi
        self.u = (self.P[:, 2] - lo[2]) / (hi[2] - lo[2])          # 0 na boca do cano, 1 na coronha
        self.alt = (self.P[:, 1] - lo[1]) / (hi[1] - lo[1])
        ix = np.array([[2, 1], [2, 0], [0, 1]])[self.eixo]           # o plano da face: lado (z, y), cima (z, x), frente (x, y)
        self.plano = np.stack([np.take_along_axis(self.P, ix[:, [0]], 1)[:, 0], np.take_along_axis(self.P, ix[:, [1]], 1)[:, 0]], 1)
        self.lado = self.eixo == 0
        self.n = len(self.P)
        self._tri = t


# ---------------------------------------------------------------- os desenhos
def classes(X):
    """O que cada texel era: preto (polímero), claro, e metal (o resto)."""
    escuro = X.lum < 0.035; claro = X.lum > 0.22
    return escuro, claro, ~escuro & ~claro


def quinas(X, larg=0.0010):
    """1 na quina viva, 0 a meia ``larg`` dela (o desgaste e o brilho das arestas)."""
    return 1 - suave(0.0, larg * 0.5, X.quina)


def circuito(X):
    """M4A4 Neon (épica): grafite anodizado com trilhas de circuito ciano acesas nas laterais e no topo."""
    escuro, claro, metal = classes(X)
    cor = np.where(escuro[:, None], lin('#15181e'), np.where(claro[:, None], lin('#4a5466'), lin('#2a303a')))
    cor = cor * (0.85 + 0.3 * fbm(X.P * 60, 3, s=3))[:, None]
    c = 0.011; q = X.plano / c; i = np.floor(q).astype(int); f = q - i - 0.5
    w = 0.0006 / c
    seg_h = np.floor(i[:, 0] / 3 + _h(i[:, 1], s=1) * 3); ativo_h = _h(i[:, 1], seg_h, X.eixo, s=2) < 0.42
    seg_v = np.floor(i[:, 1] / 2 + _h(i[:, 0], s=4) * 2); ativo_v = _h(i[:, 0], seg_v, X.eixo, s=5) < 0.28
    dh = np.where(ativo_h, np.abs(f[:, 1]), 9); dv = np.where(ativo_v, np.abs(f[:, 0]), 9)
    pad = (_h(i[:, 0], i[:, 1], X.eixo, s=6) < 0.16) & (ativo_h | ativo_v)
    dp = np.where(pad, np.abs(np.linalg.norm(f, axis=1) - 0.17), 9)
    d = np.minimum(np.minimum(dh, dv), dp)
    visivel = X.eixo != 2
    linha = (1 - suave(w * 0.6, w, d)) * visivel; borda = (1 - suave(w, w * 2.4, d)) * visivel * (1 - linha)
    ciano = lin('#22e4ff')
    cor = mix(cor, lin('#05080c'), borda * 0.8); cor = mix(cor, mix(lin('#8ff4ff'), ciano, 0.5), linha)
    q_ = quinas(X, 0.0006)
    emis = ciano[None, :] * (linha * 1.0)[:, None] + ciano[None, :] * (q_ * 0.12 * (X.eixo != 2))[:, None]
    cor = mix(cor, lin('#6fd6ff'), q_ * 0.2)
    return cor, emis, np.where(linha > 0.5, 0.25, 0.42), np.full(X.n, 0.35)


def dragao(X):
    """M4A4 Dragão (lendária): escamas vermelhas de borda dourada, brasa entre elas; o metal vira ouro gravado."""
    escuro, claro, metal = classes(X)
    q = X.plano / np.array([0.021, 0.015]); q[:, 0] += 0.5 * (np.floor(q[:, 1]) % 2)
    F1, F2, ID, _ = worley2(q, s=11)
    borda = 1 - suave(0.05, 0.13, F2 - F1)
    dentro = suave(0.0, 0.75, F1)
    vermelho = mix(lin('#d8301c'), lin('#6e0a10'), dentro * 0.8)[:, :] * (0.75 + 0.5 * ID)[:, None]
    ouro = lin('#e8b54a') * (0.8 + 0.4 * fbm(X.P * 120, 3, s=12))[:, None]
    cor = mix(vermelho, ouro, borda)
    gravado = fbm(X.P * 90, 4, s=13)
    ouro_m = mix(lin('#b8862a'), lin('#ffd77a'), suave(0.35, 0.7, gravado))
    cor = np.where(metal[:, None] & (X.peca == 1)[:, None], ouro_m, cor)            # o ferrolho: ouro
    cor = np.where(claro[:, None], ouro_m, cor)
    q_ = quinas(X, 0.0009); cor = mix(cor, lin('#ffe6a0'), q_ * 0.8)
    brasa = (1 - suave(0.0, 0.06, F2 - F1)) * (X.eixo != 2) * (~claro) * suave(0.35, 0.65, fbm(X.P * 30, 3, s=14))
    emis = lin('#ff5a14')[None, :] * (brasa * 0.9)[:, None]
    metalico = np.where((borda > 0.5) | claro | (X.peca == 1), 1.0, 0.55)
    return cor, emis, np.where(metalico > 0.9, 0.24, 0.32), metalico


def tigre(X):
    """AK-74 Tigre (épica): laranja com listras pretas de tigre, a barriga mais clara."""
    escuro, claro, metal = classes(X)
    laranja = mix(lin('#f6c562'), lin('#e8670f'), suave(0.15, 0.85, X.alt))
    s = np.sin(X.P[:, 2] * 2 * np.pi / 0.062 + 3.6 * fbm(X.P * 16, 4, s=21) + 0.8 * np.sin(X.P[:, 1] * 45))
    larg = 0.45 + 0.3 * fbm(X.P * 40, 3, s=22)
    listra = suave(larg, larg + 0.08, s)
    cor = mix(laranja, lin('#120b06'), listra)
    cor = np.where((metal & (X.lum < 0.1))[:, None], mix(lin('#2a2725'), lin('#0d0b0a'), listra), cor)
    cor = cor * (0.9 + 0.2 * fbm(X.P * 140, 2, s=23))[:, None]
    q_ = quinas(X, 0.0009); cor = mix(cor, lin('#ffdcab'), q_ * 0.45)
    return cor, np.zeros((X.n, 3)), np.full(X.n, 0.55), np.full(X.n, 0.05)


def imperial(X):
    """AK-74 Imperial (lendária): laca preta com filigrana de ouro (arabescos em cada célula, ramos entre elas)."""
    escuro, claro, metal = classes(X)
    c = 0.03; q = X.plano / c
    F1, F2, ID, C = worley2(q, s=31)
    v = q - C; r = np.linalg.norm(v, axis=1); th = np.arctan2(v[:, 1], v[:, 0]) * np.where(ID > 0.5, 1, -1)
    espiral = np.abs(np.sin(r * 2 * np.pi * 2.2 - th)) < 0.3
    espiral = espiral & (r < 0.46)
    ramo = (F2 - F1) < 0.02
    folha = (np.abs(np.sin(th * 3 + ID * 6)) < 0.25) & (np.abs(r - 0.47) < 0.035)
    fil = (espiral | ramo | folha).astype(float)
    fil = fil * (X.eixo != 2) + (X.eixo == 2) * ramo
    laca = lin('#0b0b0e') * (0.8 + 0.4 * fbm(X.P * 50, 3, s=32))[:, None]
    ouro = mix(lin('#a8781f'), lin('#f2cd6b'), fbm(X.P * 160, 3, s=33))
    cor = mix(laca, ouro, fil)
    cor = np.where((metal & (X.peca != 2))[:, None], mix(ouro, lin('#3a2a0c'), fil * 0.8), cor)
    q_ = quinas(X, 0.0008); cor = mix(cor, lin('#ffe08a'), q_ * 0.85)
    eh_ouro = (fil > 0.5) | (metal & (X.peca != 2)) | (q_ > 0.5)
    emis = lin('#ffc04a')[None, :] * (fil * 0.22 * (X.eixo != 2))[:, None]
    return cor, emis, np.where(eh_ouro, 0.26, 0.14), np.where(eh_ouro, 1.0, 0.15)


def artico(X):
    """SCAR-H Ártico (épica): camuflagem digital de neve (branco, gelo e azul-acinzentado)."""
    escuro, claro, metal = classes(X)
    pix = 0.0048; qa = np.floor(X.plano / pix) * pix; qb = np.floor(X.plano / (pix * 2.2)) * pix * 2.2
    z = X.eixo[:, None] * 0.37
    v = 0.6 * fbm(np.c_[qa * 34, z], 3, s=41) + 0.4 * fbm(np.c_[qb * 18, z + 5], 3, s=42)
    cores = [lin('#f4f8fb'), lin('#cfdbe6'), lin('#93abc2'), lin('#53687d')]
    cor = np.where((v < 0.42)[:, None], cores[0], np.where((v < 0.52)[:, None], cores[1], np.where((v < 0.6)[:, None], cores[2], cores[3])))
    cor = np.where((metal & (X.peca == 1))[:, None], lin('#b7c2cc'), cor)
    q_ = quinas(X, 0.0008); cor = mix(cor, lin('#ffffff'), q_ * 0.5)
    return cor, np.zeros((X.n, 3)), np.full(X.n, 0.62), np.where(X.peca == 1, 0.7, 0.0)


def galaxia(X):
    """SCAR-H Galáxia (lendária): nebulosa roxa, rosa e ciano com estrelas acesas; quinas violeta."""
    escuro, claro, metal = classes(X)
    n1 = fbm(X.P * 22, 5, s=51); n2 = fbm(X.P * 9 + 3.1, 4, s=52); n3 = fbm(X.P * 40 + 7.7, 3, s=53)
    cor = mix(lin('#05061a'), lin('#2a0f5c'), suave(0.35, 0.7, n1))
    cor = mix(cor, lin('#d42d8c'), suave(0.55, 0.8, n2) * 0.8)
    cor = mix(cor, lin('#22b8ff'), suave(0.6, 0.85, n1 * 0.6 + n3 * 0.4) * 0.7)
    # estrelas: um ponto por célula de 3 mm, só em algumas
    F1, _, ID, _ = worley(X.P / 0.0032, s=54)
    estrela = (ID > 0.82) * (1 - suave(0.04, 0.16 * (0.6 + ID), F1))
    grande = (ID > 0.985) * (1 - suave(0.05, 0.42, F1)) * 0.7
    brilho = np.clip(estrela + grande, 0, 1)
    cor = mix(cor, lin('#ffffff'), brilho)
    cor = np.where((metal & (X.peca == 1))[:, None], lin('#16141f'), cor)
    q_ = quinas(X, 0.0006)
    neb = cor * suave(0.55, 0.85, n2)[:, None] * 0.25
    emis = lin('#ffffff')[None, :] * brilho[:, None] + neb + lin('#9b5cff')[None, :] * (q_ * 0.7 * (X.eixo != 2))[:, None]
    cor = mix(cor, lin('#b48cff'), q_ * 0.5)
    return cor, emis, np.full(X.n, 0.22), np.where(X.peca == 1, 0.85, 0.25)


def carbono(X):
    """SVD Carbono (épica): fibra de carbono em sarja no que era madeira e polímero; aço escuro e detalhes vermelhos."""
    escuro, claro, metal = classes(X)
    w = 0.0024; q = X.plano / w; i = np.floor(q).astype(int); f = q - i
    horiz = ((i[:, 0] + (i[:, 1] % 4)) % 4) < 2
    ondula = np.where(horiz, np.sin(f[:, 1] * np.pi), np.sin(f[:, 0] * np.pi))
    brilho = np.where(horiz, 0.55 + 0.45 * np.cos((f[:, 0] - 0.5) * np.pi), 0.35 + 0.35 * np.cos((f[:, 1] - 0.5) * np.pi))
    fibra = mix(lin('#0f1012'), lin('#4a4e56'), (ondula * brilho * 0.8))
    madeira = (X.sat > 0.18) & (X.lum > 0.02)
    cor = np.where((escuro | madeira)[:, None], fibra, lin('#33363d'))
    vermelho = lin('#c81d28')
    risca = X.lado & (np.abs(X.alt - 0.58) < 0.006)
    fundo_mag = (X.peca == 2) & (X.P[:, 1] < np.percentile(X.P[X.peca == 2, 1], 8)) if (X.peca == 2).any() else np.zeros(X.n, bool)
    cor = np.where((claro | fundo_mag)[:, None], vermelho, cor)
    cor = np.where(risca[:, None], vermelho, cor)
    q_ = quinas(X, 0.0008); cor = mix(cor, lin('#8a8f99'), q_ * 0.45)
    eh_fibra = escuro | madeira
    return cor, np.zeros((X.n, 3)), np.where(eh_fibra, 0.22, 0.4), np.where(eh_fibra, 0.0, 0.85)


def tempestade(X):
    """SVD Tempestade (lendária): nuvens de tempestade azul-escuras cortadas por raios violeta e ciano acesos."""
    escuro, claro, metal = classes(X)
    nuvem = fbm(X.P * 14, 5, s=61)
    cor = mix(lin('#03050c'), lin('#1d2747'), suave(0.3, 0.75, nuvem))
    cor = cor * (0.8 + 0.4 * fbm(X.P * 70, 3, s=62))[:, None]
    def raio(esc, s):
        r = np.abs(fbm(X.P * esc, 4, s=s) - 0.5) * 2
        return 1 - suave(0.0, 0.06, r), 1 - suave(0.0, 0.2, r)
    a, ga = raio(7.0, 63); b, gb = raio(11.0, 64)
    mascara = suave(0.4, 0.6, fbm(X.P * 5, 2, s=65))
    nucleo = np.clip(a * mascara + b * (1 - mascara) * 0.8, 0, 1); halo = np.clip(ga * mascara + gb * (1 - mascara), 0, 1) * 0.35
    violeta, ciano = lin('#a77bff'), lin('#9df3ff')
    cor_raio = mix(violeta, ciano, mascara)
    cor = mix(cor, mix(cor_raio, lin('#ffffff'), 0.5), nucleo); cor = cor + cor_raio * halo[:, None] * 0.3
    cor = np.where((metal & (X.peca == 1))[:, None], lin('#1b2033'), cor)
    q_ = quinas(X, 0.0006)
    emis = cor_raio * (nucleo * 1.0 + halo * 0.5)[:, None] + ciano[None, :] * (q_ * 0.45 * (X.eixo != 2))[:, None]
    cor = mix(cor, lin('#8fb6ff'), q_ * 0.4)
    return cor, emis, np.full(X.n, 0.3), np.where(X.peca == 1, 0.8, 0.35)


def cobra(X):
    """Desert Eagle Cobra (épica): escamas de cobra verde-esmeralda, a barriga clara, o metal dourado."""
    escuro, claro, metal = classes(X)
    s = 0.0042; q = X.plano / s
    # grade hexagonal: duas grades deslocadas, a célula é o centro mais perto
    a = np.round(q / np.array([1.0, 0.866])) * np.array([1.0, 0.866])
    b = (np.floor(q / np.array([1.0, 0.866])) + 0.5) * np.array([1.0, 0.866])
    da, db = np.linalg.norm(q - a, axis=1), np.linalg.norm(q - b, axis=1)
    c = np.where((da < db)[:, None], a, b); d = np.minimum(da, db)
    idc = _h(np.round(c[:, 0] * 2), np.round(c[:, 1] * 2), X.eixo, s=71)
    rim = suave(0.38, 0.5, d)
    barriga = X.N[:, 1] < -0.4
    verde = mix(lin('#2fc46c'), lin('#0c5a2e'), suave(0.0, 0.45, d)) * (0.75 + 0.45 * idc)[:, None]
    amarelo = mix(lin('#efe08a'), lin('#9d8a2f'), suave(0.0, 0.45, d))
    escama = np.where(barriga[:, None], amarelo, verde)
    cor = mix(escama, lin('#04180c'), rim * 0.85)
    ouro = mix(lin('#a8801c'), lin('#f0cb5a'), fbm(X.P * 150, 3, s=72))
    cor = np.where((claro | (metal & (X.lum > 0.12)))[:, None], ouro, cor)
    q_ = quinas(X, 0.0006); cor = mix(cor, lin('#c9ffd9'), q_ * 0.3)
    eh_ouro = claro | (metal & (X.lum > 0.12))
    return cor, np.zeros((X.n, 3)), np.where(eh_ouro, 0.28, 0.38), np.where(eh_ouro, 1.0, 0.35)


def fenix(X):
    """Desert Eagle Fênix (lendária): cromo preto com chamas que nascem atrás e lambem o cano, acesas."""
    escuro, claro, metal = classes(X)
    cor = mix(lin('#0a0a0c'), lin('#2a2a30'), fbm(X.P * 80, 3, s=81))
    t = X.u + 0.32 * (fbm(X.P * 26 + np.array([0, 0, 0.0]), 4, s=82) - 0.5) + 0.12 * np.sin(X.P[:, 1] * 160 + X.P[:, 2] * 40)
    altura = np.abs(X.alt - 0.62)
    chama = t - altura * 0.55
    fora, meio, dentro = suave(0.5, 0.54, chama), suave(0.64, 0.68, chama), suave(0.78, 0.82, chama)
    cor = mix(cor, lin('#b5120a'), fora); cor = mix(cor, lin('#ff6a00'), meio); cor = mix(cor, lin('#ffd23a'), dentro)
    contorno = (suave(0.44, 0.5, chama) - fora) * 0.8
    cor = mix(cor, lin('#000000'), np.clip(contorno, 0, 1))
    ouro = mix(lin('#b8862a'), lin('#ffd77a'), fbm(X.P * 140, 3, s=83))
    cor = np.where(claro[:, None], ouro, cor)
    emis = lin('#ff3a0a')[None, :] * (fora * 0.5)[:, None] + lin('#ff8a1a')[None, :] * (meio * 0.5)[:, None] + lin('#ffe07a')[None, :] * (dentro * 0.6)[:, None]
    emis = emis * (X.eixo != 2)[:, None]
    q_ = quinas(X, 0.0006); cor = mix(cor, lin('#ffb36a'), q_ * 0.35)
    return cor, emis, np.where(fora > 0.5, 0.3, 0.18), np.where(fora > 0.5, 0.3, 0.9)


# ---------------------------------------------------------------- a faca (a forma nova: formas_mao.faca)
def _faca(X):
    """As partes da faca e onde cada texel está na lâmina: (máscaras, s de 0 na guarda a 1 na ponta, e de 0 no fio a 1 na
    linha do desbaste, v de 0 na linha do desbaste a 1 no dorso)."""
    m = X.mat; F = dict(face=m == 0, desbaste=m == 1, dorso=m == 2, guarda=m == 3, cabo=m == 4, pomo=m == 5, lamina=m <= 2)
    s = np.clip((X.P[:, 2] - (formas_mao.Z_GUARDA - 0.002)) / (formas_mao.Z_PONTA - formas_mao.Z_GUARDA + 0.002), 0, 1)
    _, dorso, fio, linha, _, _ = formas_mao.lamina_em(s)
    e = np.clip((X.P[:, 1] - fio) / np.maximum(linha - fio, 1e-5), 0, 1); v = np.clip((X.P[:, 1] - linha) / np.maximum(dorso - linha, 1e-5), 0, 1)
    return F, s, e, v


def _lamina(X, F, s, e, v, face, polido, brilho, fio_cor, sulco=True):
    """O que toda lâmina tem (Jhon, 20/11: "mais afiada", "mais brilho na lâmina"): a face com a cor dada e o sulco ao
    comprido; o desbaste polido como espelho, riscado de pedra na direção do fio e mais claro quanto mais perto dele; o
    fio, uma linha de luz que não apaga na sombra. Devolve (cor, emissão, rugosidade, altura) só da lâmina."""
    n = X.n; pedra = fbm(X.P * np.array([1500.0, 60.0, 1700.0]), 2, s=771)          # os riscos da pedra, atravessados ao fio
    canal = suave(0.17, 0.10, np.abs(v - 0.56)) * suave(0.07, 0.11, s) * suave(0.60, 0.54, s) * F['face'] if sulco else np.zeros(n)
    cor = face * (1 - 0.28 * canal)[:, None]
    esp = mix(polido, lin('#ffffff'), (1 - e) ** 1.5 * 0.75) * (0.90 + 0.14 * pedra)[:, None]
    cor = np.where(F['desbaste'][:, None], esp, cor)
    cor = np.where(F['dorso'][:, None], mix(face, polido, 0.35), cor)
    micro = suave(0.10, 0.04, e) * F['desbaste']                                    # o microchanfro: os últimos décimos antes do fio
    gume = np.maximum(quinas(X, 0.0007) * F['lamina'], micro)
    cor = mix(cor, fio_cor, gume * 0.9)
    rug = np.where(F['desbaste'], 0.05 + 0.07 * pedra, 0.26 + 0.12 * fbm(X.P * np.array([1500.0, 1500.0, 30.0]), 2, s=772)) * (1 - 0.5 * gume)
    emis = fio_cor[None, :] * (brilho * (0.55 * gume + 0.07 * F['desbaste'] * (1 - e)))[:, None]
    alt = -0.00045 * canal
    return cor, emis, rug, alt


def _cabo(X, F):
    """Onde o texel está no cabo: (u de 0 na guarda a 1 no pomo, o ângulo em volta dele)."""
    u = np.clip((X.P[:, 2] + 0.0476) / (0.0522 + 0.0476), 0, 1); a = np.arctan2(X.P[:, 1] + 0.0035, X.P[:, 0])
    return u, a


def aco(X):
    """Faca (a de todo mundo): aço acetinado escuro na face, desbaste polido, guarda e pomo de aço escovado, cabo de
    borracha preta recartilhada com dois anéis de aço."""
    F, s, e, v = _faca(X); n = X.n; largo = fbm(X.P * 25, 3, s=702); escova = fbm(X.P * np.array([1500.0, 1500.0, 30.0]), 3, s=701)
    face = mix(lin('#333840'), lin('#5d646f'), 0.25 + 0.45 * escova + 0.3 * largo)
    cor, emis, rug, alt = _lamina(X, F, s, e, v, face, lin('#c3cbd6'), 1.0, lin('#f4f9ff'))
    met = np.ones(n)
    aco_ = mix(lin('#6f7681'), lin('#aab1bb'), 0.3 + 0.5 * fbm(X.P * np.array([1800.0, 60.0, 1800.0]), 2, s=703) + 0.2 * largo)
    ferragem = F['guarda'] | F['pomo']; cor = np.where(ferragem[:, None], aco_, cor); rug = np.where(ferragem, 0.24 + 0.1 * largo, rug)
    u, a = _cabo(X, F); losango = np.abs(np.sin(u * 46.0 + a * 4.0)) * np.abs(np.sin(u * 46.0 - a * 4.0)); grao = suave(0.10, 0.30, losango)
    miolo = suave(0.08, 0.12, u) * suave(0.92, 0.88, u)                              # o recartilhado fica no meio; as pontas são lisas
    borracha = mix(lin('#0d0e11'), lin('#22242a'), 0.35 * largo + 0.65 * grao * miolo)
    anel = ((np.abs(u - 0.055) < 0.012) | (np.abs(u - 0.945) < 0.012)) & F['cabo']
    cor = np.where(F['cabo'][:, None], np.where(anel[:, None], aco_, borracha), cor)
    rug = np.where(F['cabo'], np.where(anel, 0.22, 0.62 + 0.1 * grao), rug); met = np.where(F['cabo'] & ~anel, 0.0, met)
    alt = alt + F['cabo'] * (0.00028 * grao * miolo - 0.0002 * anel)
    furo = F['pomo'] & (np.hypot(X.P[:, 1] + 0.0035, X.P[:, 2] - 0.0572) < 0.0026) & (np.abs(X.N[:, 0]) > 0.5)      # o furo do fiel
    cor = np.where(furo[:, None], lin('#08090b'), cor); alt = alt - 0.0006 * furo; met = np.where(furo, 0.0, met)
    cor = mix(cor, np.clip(cor * 1.8 + 0.03, 0, 1), (quinas(X, 0.0008) * ~F['lamina'] * 0.5))
    return cor, emis, np.clip(rug, 0.04, 1), met, alt


def damasco(X):
    """Faca Damasco (épica): aço damasco em ondas na face, desbaste polido que ainda mostra as camadas; guarda e pomo de
    cobre, cabo de madeira escura envernizada com dois rebites."""
    F, s, e, v = _faca(X); n = X.n
    ondas = np.sin(2 * np.pi * (X.P[:, 1] * 170 + X.P[:, 2] * 45 + 2.4 * fbm(X.P * 70, 4, s=91))); camada = suave(-0.3, 0.6, ondas)
    face = mix(lin('#3f444d'), lin('#c9ced6'), camada)
    cor, emis, rug, alt = _lamina(X, F, s, e, v, face, mix(lin('#aeb5c0'), lin('#e9edf2'), camada), 1.0, lin('#fff6e6'), sulco=False)
    alt = alt + 0.00006 * camada * F['face']; met = np.ones(n)
    cobre = mix(lin('#8a4520'), lin('#e39a5c'), 0.25 + 0.75 * fbm(X.P * np.array([1500.0, 80.0, 1500.0]), 3, s=93))
    ferragem = F['guarda'] | F['pomo']; cor = np.where(ferragem[:, None], cobre, cor); rug = np.where(ferragem, 0.2, rug)
    veio = fbm(X.P * np.array([260.0, 260.0, 22.0]) + 2.0 * fbm(X.P * 30, 2, s=94)[:, None], 4, s=92); faixa = suave(0.35, 0.65, np.abs(np.sin(veio * 20.0)))
    madeira = mix(mix(lin('#3a1d0b'), lin('#6b3a18'), suave(0.3, 0.7, veio)), lin('#1f0f05'), 0.5 * faixa)
    rebite = F['cabo'] & (np.abs(X.N[:, 0]) > 0.55) & ((np.hypot(X.P[:, 1] + 0.003, X.P[:, 2] + 0.022) < 0.0032) | (np.hypot(X.P[:, 1] + 0.003, X.P[:, 2] - 0.026) < 0.0032))
    cor = np.where(F['cabo'][:, None], np.where(rebite[:, None], cobre, madeira), cor)
    rug = np.where(F['cabo'], np.where(rebite, 0.2, 0.3 + 0.2 * faixa), rug); met = np.where(F['cabo'] & ~rebite, 0.0, met)
    alt = alt + F['cabo'] * (-0.00006 * faixa + 0.0003 * rebite)
    cor = mix(cor, lin('#ffe2c2'), quinas(X, 0.0008) * ferragem * 0.5)
    return cor, emis, np.clip(rug, 0.04, 1), met, alt


def obsidiana(X):
    """Faca Obsidiana (lendária): lâmina de vidro vulcânico preto, lascada, com veios roxos acesos; o desbaste é vidro
    roxo translúcido que acende até o fio; guarda e pomo de cromo escuro, cabo preto com anéis acesos."""
    F, s, e, v = _faca(X); n = X.n; roxo = lin('#b54dff')
    F1, F2, ID, _ = worley(X.P / 0.0065, s=101); veio = 1 - suave(0.0, 0.05, F2 - F1); halo = (1 - suave(0.0, 0.16, F2 - F1)) * 0.3
    vidro = mix(lin('#050407'), lin('#1a1424'), fbm(X.P * 120, 3, s=102))
    face = mix(vidro, mix(roxo, lin('#ffffff'), 0.25), veio * 0.9) + roxo * halo[:, None] * 0.4
    cor, emis, rug, alt = _lamina(X, F, s, e, v, face, mix(lin('#3a1466'), lin('#c98bff'), (1 - e) ** 1.2), 1.6, lin('#f0d6ff'), sulco=False)
    rug = np.where(F['lamina'], 0.05, rug); alt = alt + 0.0002 * (ID - 0.5) * F['face'] * (1 - veio)                 # as lascas: cada célula num plano
    emis = emis + roxo[None, :] * ((veio + halo) * F['face'] + 0.35 * F['desbaste'] * (1 - e) ** 2)[:, None]
    met = np.where(F['lamina'], 0.15, 1.0)
    cromo = mix(lin('#1c1824'), lin('#4a4160'), fbm(X.P * 90, 3, s=104)); ferragem = F['guarda'] | F['pomo']
    cor = np.where(ferragem[:, None], cromo, cor); rug = np.where(ferragem, 0.14, rug)
    u, a = _cabo(X, F); anel = (np.abs(np.sin(u * np.pi * 7.0)) < 0.10) & F['cabo'] & (u > 0.08) & (u < 0.92)
    cabo = mix(lin('#0c0b0f'), lin('#241b30'), suave(0.4, 0.6, fbm(X.P * np.array([40.0, 40.0, 400.0]), 3, s=103)))
    cor = np.where(F['cabo'][:, None], np.where(anel[:, None], roxo * 0.8, cabo), cor); rug = np.where(F['cabo'], 0.42, rug); met = np.where(F['cabo'], 0.2, met)
    emis = emis + roxo[None, :] * (anel * 0.7 + quinas(X, 0.0008) * ferragem * 0.25)[:, None]; alt = alt - 0.00025 * anel
    return cor, emis, np.clip(rug, 0.04, 1), met, alt


# ---------------------------------------------------------------- a granada (a forma nova: formas_mao.granada)
def _granada(X):
    """As partes da granada e onde cada texel está na bola: (máscaras, a latitude −1…1, a longitude em radianos)."""
    m = X.mat; G = dict(bola=m == 0, espoleta=m == 1, alavanca=m == 2, pino=m == 3, argola=m == 4, arame=m >= 3)
    d = (X.P - formas_mao.BOLA_C) / formas_mao.BOLA_R; d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9
    return G, d[:, 1], np.arctan2(d[:, 2], d[:, 0]), d


def _ferragem(X, G, cor, rug, met, alt, espoleta, alavanca, arame=None):
    """A espoleta torneada (os anéis do torno e o topo), a alavanca e o arame do pino e da argola, por cima da bola."""
    torno = 0.5 + 0.5 * np.sin(X.P[:, 1] * 2 * np.pi / 0.0011); escova = fbm(X.P * np.array([60.0, 1500.0, 1500.0]), 2, s=781)
    e_ = np.asarray(espoleta); a_ = np.asarray(alavanca); w_ = lin('#c9ced6') if arame is None else np.asarray(arame)
    cor = np.where(G['espoleta'][:, None], e_ * (0.82 + 0.26 * torno)[:, None] if e_.ndim == 1 else e_, cor)
    cor = np.where(G['alavanca'][:, None], a_ * (0.88 + 0.2 * escova)[:, None] if a_.ndim == 1 else a_, cor)
    cor = np.where(G['arame'][:, None], w_ * (0.85 + 0.25 * escova)[:, None], cor)
    alt = alt + 0.00005 * torno * G['espoleta']
    return cor, rug, met, alt


def granada(X):
    """Granada (a de todo mundo): aço pintado de verde-oliva, com a casca de laranja da tinta, a costura do meio, a faixa
    amarela e as letras de estêncil; a tinta lascada mostra o aço; espoleta de zinco torneado, alavanca verde, arame claro."""
    G, lat, lon, d = _granada(X); n = X.n; largo = fbm(X.P * 40, 3, s=721); fino = fbm(X.P * 1100, 2, s=722)
    oliva = mix(lin('#2f3b20'), lin('#4a5c31'), 0.25 + 0.5 * largo) * (0.90 + 0.18 * lat)[:, None]
    faixa = suave(0.40, 0.43, lat) * suave(0.60, 0.57, lat)
    cor = mix(oliva, lin('#d7a614'), faixa * 0.95)
    # o estêncil: duas linhas de "letras" (blocos) de um lado e um losango do outro
    col = np.floor(lon * 34.0); lin_ = np.floor(lat * 22.0); letra = (_h(col, lin_, s=723) > 0.30) & (np.abs((lon * 34.0) % 1 - 0.5) < 0.34) & (np.abs((lat * 22.0) % 1 - 0.5) < 0.28)
    letra = letra & (lat > 0.10) & (lat < 0.28) & (np.abs(lon + 1.6) < 0.62)
    cor = np.where((letra & G['bola'])[:, None], mix(oliva, lin('#c9a23a'), 0.8), cor)
    costura = suave(0.035, 0.012, np.abs(lat + 0.02))
    lasca = suave(0.70, 0.76, fbm(X.P * 85, 3, s=724)) * (0.4 + 0.6 * suave(0.3, 0.7, fbm(X.P * 20, 2, s=725)))            # a tinta lascada
    lasca = np.maximum(lasca, quinas(X, 0.0012) * suave(0.35, 0.6, fbm(X.P * 60, 2, s=726))) * ~G['arame']
    rug = 0.48 + 0.12 * fino; met = np.zeros(n); alt = 0.00007 * fino + 0.0004 * costura * G['bola']
    cor, rug, met, alt = _ferragem(X, G, cor, rug, met, alt, lin('#8d939b'), mix(lin('#36431f'), lin('#4e6032'), largo))
    aco_ = mix(lin('#7b828c'), lin('#b9c0c9'), fbm(X.P * 300, 2, s=727))
    cor = mix(cor, aco_, lasca * (G['bola'] | G['alavanca']) * 0.9)
    metal = G['espoleta'] | G['arame'] | (lasca > 0.5)
    rug = np.where(G['espoleta'], 0.3, np.where(G['arame'], 0.2, rug - 0.15 * lasca)); met = np.where(metal, 1.0, 0.0)
    alt = alt - 0.00005 * lasca
    return cor, np.zeros((n, 3)), np.clip(rug, 0.04, 1), met, alt


def granada_carbono(X):
    """Granada Carbono (rara): casca de fibra de carbono em sarja sob verniz, faixa vermelha; espoleta anodizada preta,
    alavanca anodizada vermelha, arame escuro."""
    G, lat, lon, d = _granada(X); n = X.n
    a, b = lon * 22.0, lat * 26.0; trama = ((np.floor(a) + np.floor(b)) % 4 < 2); fio = np.where(trama, np.abs(np.sin(a * np.pi)), np.abs(np.sin(b * np.pi)))
    fibra = mix(lin('#0b0c0f'), lin('#30343c'), 0.25 + 0.75 * fio ** 0.6) * (0.9 + 0.2 * lat)[:, None]
    faixa = suave(0.40, 0.43, lat) * suave(0.60, 0.57, lat); vermelho = lin('#c2261a')
    cor = mix(fibra, vermelho, faixa); rug = np.full(n, 0.16); met = np.full(n, 0.35); alt = 0.00004 * fio * (1 - faixa) * G['bola']
    cor, rug, met, alt = _ferragem(X, G, cor, rug, met, alt, lin('#15161a'), mix(lin('#8f1810'), lin('#e0382a'), fbm(X.P * 30, 2, s=731)), lin('#3a3d44'))
    liso = G['espoleta'] | G['alavanca'] | G['arame']; rug = np.where(liso, 0.26, rug); met = np.where(liso, 1.0, met)
    q_ = quinas(X, 0.0008) * liso; cor = mix(cor, np.clip(cor * 2.0 + 0.05, 0, 1), q_ * 0.6)
    emis = vermelho[None, :] * (0.25 * faixa * G['bola'])[:, None]
    return cor, emis, rug, met, alt


def granada_neon(X):
    """Granada Neon (épica): casca preta fosca em placas hexagonais, as juntas e a faixa do meio acesas em ciano; um anel
    aceso na espoleta e um filete ao comprido da alavanca."""
    G, lat, lon, d = _granada(X); n = X.n; ciano = lin('#3fe6ff')
    F1, F2, ID, _ = worley(d * 3.4, s=741); junta = 1 - suave(0.02, 0.07, F2 - F1); halo = 1 - suave(0.05, 0.3, F2 - F1)
    placa = mix(lin('#0c0e12'), lin('#1f232b'), ID) * (0.9 + 0.2 * lat)[:, None]
    cinta = suave(0.075, 0.05, np.abs(lat + 0.02)); miolo = suave(0.045, 0.03, np.abs(lat + 0.02))
    cor = mix(placa, lin('#07080a'), np.maximum(junta, cinta)); acende = np.maximum(junta * 0.8, miolo) * G['bola']
    rug = np.where(junta > 0.5, 0.3, 0.55); met = np.full(n, 0.3); alt = (-0.0003 * junta - 0.0003 * cinta + 0.0002 * miolo) * G['bola']
    cor, rug, met, alt = _ferragem(X, G, cor, rug, met, alt, lin('#23262d'), lin('#1a1d23'), lin('#aeb6c2'))
    anel = G['espoleta'] & (np.abs(X.P[:, 1] - 0.0250) < 0.0016); filete = G['alavanca'] & (np.abs(X.P[:, 2]) < 0.0016) & (X.P[:, 1] < 0.03)
    acende = np.maximum(acende, np.maximum(anel, filete) * 1.0); liso = G['espoleta'] | G['alavanca'] | G['arame']
    rug = np.where(liso, 0.3, rug); met = np.where(liso, 1.0, met)
    cor = mix(cor, mix(ciano, lin('#ffffff'), 0.4), np.clip(acende, 0, 1))
    emis = ciano[None, :] * (acende + 0.12 * halo * G['bola'])[:, None]
    return cor, emis, rug, met, alt


def granada_magma(X):
    """Granada Magma (épica): placas de basalto com a lava acesa nas rachaduras; a ferragem é ferro queimado."""
    G, lat, lon, d = _granada(X); n = X.n
    F1, F2, ID, _ = worley(X.P / 0.013 + 0.35 * fbm(X.P * 90, 3, s=751)[:, None], s=752); g = F2 - F1
    racha = 1 - suave(0.03, 0.13, g); quente = 1 - suave(0.0, 0.045, g); halo = 1 - suave(0.05, 0.32, g); grao = fbm(X.P * 700, 3, s=753)
    rocha = mix(lin('#0e0a09'), lin('#3a2c26'), 0.2 + 0.5 * ID + 0.3 * (grao - 0.5)) * (0.9 + 0.2 * lat)[:, None]
    pulso = suave(0.25, 0.7, fbm(X.P * 30, 3, s=754))
    fogo = mix(mix(lin('#7a0f02'), lin('#ff5a10'), suave(0.0, 0.6, quente + 0.4 * racha)), lin('#ffe27a'), quente)
    so = G['bola']; cor = mix(rocha, fogo, racha * (0.55 + 0.45 * pulso) * so)
    rug = np.where(racha > 0.5, 0.35, 0.8); met = np.full(n, 0.05); alt = (0.0005 * suave(0.0, 0.16, g) + 0.00005 * grao) * so
    ferro = mix(lin('#1c1512'), lin('#4a372c'), fbm(X.P * 200, 3, s=755))
    cor, rug, met, alt = _ferragem(X, G, cor, rug, met, alt, ferro, ferro * 1.2, lin('#6b4a30'))
    liso = G['espoleta'] | G['alavanca'] | G['arame']; rug = np.where(liso, 0.4, rug); met = np.where(liso, 0.9, met)
    brasa = (G['espoleta'] & (np.abs(X.P[:, 1] - 0.0250) < 0.0012)) | (quinas(X, 0.0008) * G['alavanca'] > 0.5)
    emis = fogo * (racha * (0.4 + 0.6 * pulso) * so)[:, None] + lin('#ff3a08')[None, :] * (halo * 0.14 * pulso * so + 0.5 * brasa)[:, None]
    return cor, emis, rug, met, alt


def granada_ouro(X):
    """Granada Ouro (lendária): ouro polido com uma treliça de losangos gravada e frisos lisos; espoleta de ônix com anel
    de ouro, alavanca de ouro branco, arame dourado."""
    G, lat, lon, d = _granada(X); n = X.n; largo = fbm(X.P * 30, 3, s=761)
    t = np.clip(0.5 + 0.38 * lat + 0.3 * (largo - 0.5), 0, 1)
    au = mix(mix(lin('#8a4a08'), lin('#e09a18'), suave(0.0, 0.5, t)), lin('#ffe58a'), suave(0.5, 1.0, t))
    zona = suave(0.06, 0.10, np.abs(lat + 0.02)) * suave(0.80, 0.74, np.abs(lat + 0.02))               # a gravação fica entre o friso do meio e os polos
    tr = np.minimum(np.abs(np.sin(lon * 9.0 + lat * 7.0)), np.abs(np.sin(lon * 9.0 - lat * 7.0))); traco = suave(0.14, 0.06, tr) * zona
    flor = suave(0.90, 0.97, np.abs(np.sin(lon * 9.0 + lat * 7.0)) * np.abs(np.sin(lon * 9.0 - lat * 7.0))) * zona            # um ponto no meio de cada losango
    friso = suave(0.06, 0.045, np.abs(lat + 0.02)) + suave(0.045, 0.03, np.abs(np.abs(lat + 0.02) - 0.80))
    cor = mix(au, lin('#4a2804'), np.clip(traco + flor, 0, 1) * 0.85); cor = mix(cor, lin('#fff3b0'), np.clip(friso, 0, 1) * 0.5)
    rug = 0.13 + 0.3 * traco * G['bola']; met = np.ones(n); alt = (-0.0002 * traco - 0.00015 * flor + 0.00025 * np.clip(friso, 0, 1)) * G['bola']
    branco = mix(lin('#cfc7b0'), lin('#fff8e0'), 0.4 + 0.6 * largo)
    cor, rug, met, alt = _ferragem(X, G, cor, rug, met, alt, lin('#0b0b0f'), branco, lin('#e8b93a'))
    anel = G['espoleta'] & ((np.abs(X.P[:, 1] - 0.0250) < 0.0018) | (X.P[:, 1] > 0.0336) | (X.P[:, 1] < 0.0136))
    cor = np.where(anel[:, None], au, cor); onix = G['espoleta'] & ~anel
    rug = np.where(onix, 0.08, np.where(G['alavanca'] | G['arame'] | anel, 0.16, rug)); met = np.where(onix, 0.25, 1.0)
    q_ = quinas(X, 0.0008) * ~onix; cor = mix(cor, lin('#fff6c8'), q_ * 0.6)
    emis = cor * (0.10 * ~onix)[:, None]
    return cor, emis, rug, met, alt


# ---------------------------------------------------------------- o acabamento de fábrica (as armas sem pele)
# De que material é cada cor da paleta (reais.py; o AR-15 tem a paleta dele): o mais parecido desta lista.
MATERIAIS = dict(
    polimero=(0.016, 0.016, 0.018), oxidado=(0.023, 0.024, 0.026), aco=(0.045, 0.047, 0.05), aco_medio=(0.11, 0.115, 0.12), aco_claro=(0.30, 0.31, 0.33),
    madeira=(0.30, 0.125, 0.04), madeira_escura=(0.17, 0.065, 0.022), baquelite=(0.22, 0.05, 0.02), areia=(0.36, 0.26, 0.15), areia_escura=(0.25, 0.18, 0.10),
    latao=(0.55, 0.38, 0.12), cobre=(0.45, 0.2, 0.09), espoleta=(0.35, 0.3, 0.2), lente=(0.06, 0.16, 0.30), oliva=(0.075, 0.095, 0.055),
    casca=(0.32, 0.022, 0.018),          # o plástico vermelho do cartucho de escopeta (``reais.CASCA``)
)
_NOMES_MAT = list(MATERIAIS)


def material(X):
    """O material de cada texel (índice em ``MATERIAIS``): a cor da lista mais parecida com a que a paleta dava."""
    ref = np.log(np.array([MATERIAIS[n] for n in _NOMES_MAT]) + 0.004); c = np.log(X.base + 0.004)
    return ((c[:, None, :] - ref[None, :, :]) ** 2).sum(2).argmin(1)


def desgaste(X, larg=0.0011, s=0):
    """A tinta gasta na quina saliente: 1 na quina, 0 a ``larg`` dela, roída por um ruído (não é uma linha de régua)."""
    r = fbm(X.P * 260, 3, s=900 + s)
    return (1 - suave(0.0, larg * (0.35 + 0.9 * r), X.quina)) * suave(0.50, 0.72, fbm(X.P * 42, 3, s=901 + s))


def fabrica(X):
    """A arma como sai da fábrica, no desenho dos jogos de referência (Jhon, 20/11: "parecidas com as do Overwatch e do
    Valorant, com mais qualidade e detalhes"): cada material com a cor, o brilho e o grão dele — o polímero fosco e
    pontilhado, o aço oxidado azulado, o aço escovado ao comprido, a madeira com veio, a baquelite lustrosa —, a luz de
    cima, a quina gasta até o metal e o canto fundo mais escuro."""
    m = material(X); M = {n: m == k for k, n in enumerate(_NOMES_MAT)}; n = X.n
    cor = np.zeros((n, 3)); rug = np.full(n, 0.5); met = np.zeros(n); alt = np.zeros(n); gasto = np.tile(lin('#9aa3ad'), (n, 1)); forca = np.full(n, 0.5)
    largo, fino, escova = graos(X)

    def por(sel, c, r, me, a=0.0, g=None, f=None):
        cor[sel] = c if np.ndim(c) == 1 else c[sel]; rug[sel] = r if np.ndim(r) == 0 else r[sel]; met[sel] = me
        alt[sel] = a if np.ndim(a) == 0 else a[sel]
        if g is not None: gasto[sel] = g
        if f is not None: forca[sel] = f

    por(M['polimero'], mix(lin('#17181c'), lin('#24262c'), largo), 0.58 + 0.1 * fino, 0.0, 0.00004 * fino, lin('#4a4d55'), 0.35)
    ox = mix(lin('#1d2027'), lin('#343945'), 0.25 + 0.5 * largo + 0.2 * (escova - 0.5))
    por(M['oxidado'], ox, 0.36 + 0.14 * escova, 0.85, 0.000012 * escova, lin('#aab3be'), 0.75)
    aco = mix(lin('#2c3038'), lin('#4c525e'), 0.2 + 0.5 * largo + 0.4 * (escova - 0.5))
    por(M['aco'], aco, 0.32 + 0.16 * escova, 0.95, 0.000014 * escova, lin('#c2c9d2'), 0.7)
    por(M['aco_medio'], mix(lin('#5b616c'), lin('#8a919d'), 0.35 + 0.4 * escova + 0.25 * largo), 0.3 + 0.14 * escova, 1.0, 0.000014 * escova, lin('#dfe4ea'), 0.5)
    por(M['aco_claro'], mix(lin('#8f96a1'), lin('#d6dbe2'), 0.35 + 0.35 * escova + 0.3 * largo), 0.22 + 0.16 * escova, 1.0, 0.000016 * escova, lin('#ffffff'), 0.4)
    # a madeira: o veio corre ao comprido, com nós largos; verniz
    veio = fbm(X.P * np.array([240.0, 240.0, 9.0]) + 2.5 * fbm(X.P * 14, 2, s=805)[:, None], 4, s=804)
    faixa = suave(0.35, 0.65, np.abs(np.sin(veio * 22.0)))
    por(M['madeira'], mix(mix(lin('#8a4a1c'), lin('#b8702e'), largo), lin('#5a2c10'), 0.55 * faixa), 0.34 + 0.2 * faixa, 0.0, -0.00005 * faixa, lin('#d9a066'), 0.45)
    por(M['madeira_escura'], mix(mix(lin('#5e3013'), lin('#7c4520'), largo), lin('#3a1c0a'), 0.55 * faixa), 0.36 + 0.2 * faixa, 0.0, -0.00005 * faixa, lin('#b98452'), 0.4)
    nuvem = fbm(X.P * 70 + 3.0 * fbm(X.P * 30, 2, s=807)[:, None], 3, s=806)
    por(M['baquelite'], mix(lin('#6b1d0c'), lin('#a8421a'), suave(0.3, 0.7, nuvem)), 0.2 + 0.1 * nuvem, 0.0, 0.0, lin('#d98a55'), 0.35)
    por(M['areia'], mix(lin('#a8875a'), lin('#c9a777'), 0.2 + 0.6 * largo), 0.5 + 0.12 * fino, 0.15, 0.00003 * fino, lin('#e9d6b4'), 0.5)
    por(M['areia_escura'], mix(lin('#8a6c45'), lin('#a98a5e'), 0.2 + 0.6 * largo), 0.5 + 0.12 * fino, 0.15, 0.00003 * fino, lin('#dcc7a2'), 0.5)
    por(M['latao'], mix(lin('#b88a2e'), lin('#f0cc72'), escova), 0.24, 1.0, 0.0, lin('#fff0c0'), 0.4)
    por(M['cobre'], mix(lin('#a8562c'), lin('#e09060'), escova), 0.26, 1.0, 0.0, lin('#ffd2b0'), 0.4)
    por(M['espoleta'], mix(lin('#8f7a52'), lin('#c9b488'), escova), 0.3, 1.0, 0.0, lin('#f5e6c6'), 0.3)
    por(M['lente'], mix(lin('#0a1830'), lin('#2f6fb0'), suave(0.2, 0.9, X.alt)), 0.05, 0.6, 0.0, lin('#9fd0ff'), 0.2)
    por(M['oliva'], mix(lin('#3a4a2a'), lin('#56683c'), largo), 0.5 + 0.1 * fino, 0.1, 0.00003 * fino, lin('#a9b58c'), 0.5)
    por(M['casca'], mix(lin('#8e1a14'), lin('#b3261c'), 0.3 + 0.5 * largo), 0.42 + 0.08 * fino, 0.0, 0.00002 * fino, lin('#e08a7a'), 0.25)
    return uso_de_fabrica(X, cor, rug, met, alt, gasto, forca)


def graos(X):
    """Os três ruídos do acabamento de fábrica: a variação larga de tom (um palmo), o grão (1 mm) e os riscos ao comprido
    do cano (o aço escovado)."""
    return fbm(X.P * 22, 3, s=801), fbm(X.P * 900, 2, s=802), fbm(X.P * np.array([1400.0, 1400.0, 26.0]), 3, s=803)


def uso_de_fabrica(X, cor, rug, met, alt, gasto, forca, sob=None, risco=None):
    """O que a arma de fábrica ganha por cima da cor de cada material, igual em todas (o ``fabrica`` e o AR-15): a luz de
    cima, as manchas de mão, os riscos finos, a quina gasta até a cor ``gasto`` (``forca``: quanto cada material gasta) e
    o fio de luz na quina. ``sob``: onde o gasto mostra metal (sem ele, onde já é metal). ``risco``: 0..1 dos riscos (sem
    ele, os de sempre: um ruído esticado na diagonal, só no metal e na tinta)."""
    n = X.n
    # a luz de cima pintada na cor (o que olha para o céu é mais claro, a barriga mais escura) e um degradê pela altura
    cor = cor * (0.90 + 0.20 * X.Ns[:, 1] + 0.10 * (X.alt - 0.5))[:, None]
    # manchas largas de uso: mais lustroso onde a mão pega, um pouco mais claro
    uso = suave(0.55, 0.8, fbm(X.P * 34, 3, s=810)); rug = rug - 0.08 * uso; cor = cor * (1 + 0.10 * uso)[:, None]
    if risco is None:                                                     # riscos finos, poucos, na diagonal (só no metal e na tinta)
        risco = fbm(X.P @ np.array([[900.0, 30.0, 0.0], [-30.0, 700.0, 60.0], [0.0, -60.0, 24.0]]), 2, s=811)
        risco = suave(0.84, 0.90, risco) * (met > 0.1) * 0.22 * suave(0.45, 0.7, fbm(X.P * 30, 2, s=812))
    d = np.maximum(desgaste(X) * forca, risco * forca)
    sob = met > 0.5 if sob is None else sob
    cor = mix(cor, gasto, d * 0.7); rug = rug - 0.1 * d; met = np.maximum(met, 0.9 * d * sob)
    fio = quinas(X, 0.0009)                                               # o fio de luz na quina: a cor do próprio material, mais clara
    claro = np.clip(cor * 1.7 + 0.02, 0, 1)
    cor = mix(cor, claro, fio * 0.5)
    return cor, np.zeros((n, 3)), np.clip(rug, 0.04, 1), met, alt


# ---------------------------------------------------------------- o acabamento estilizado (a UCP, 28/11; o AR-15 saiu dele)
# Jhon, 28/11: "a textura dela [a UCP] e da ar15 é um tom de cor só"; depois, com os modelos de origem na mão ("coloquei
# na raiz 2 modelos glb dessas armas para você ver a textura e repintar essas duas armas baseada nela, obviamente com
# texturas melhor. se você ver, a ucp não tem a cor amarela e a ar15 não tem detalhes em verde"). As duas são do
# TastyTony (Sketchfab, CC BY 4.0): a "Low-Poly HK UCP" e a "Low-Poly AAC Honey Badger" (o nosso AR-15), triângulo a
# triângulo as mesmas malhas. Lá cada peça tem um material de cor lisa; no ``fabrica`` a cor vinha do material da lista
# mais parecido com a da paleta, e com isso a armação da UCP saía areia (na paleta dela, de ``reais.py``, vinha assim),
# o tubo e a peça de dentro do guarda-mão do AR-15 saíam verdes (o marrom escuro deles era "oliva") e o receptor de
# cima, cinza-claro.
# Aqui cada peça leva a cor do material dela na referência (um pouco mais clara: lá a luz do Sketchfab é mais forte que a
# do jogo) e o acabamento do que ela é: o polímero fosco, o metal com um brilho suave, a quina pegando luz, o canto
# fundo e o chanfro no relevo (``pintar``) — limpo, sem desgaste nem sujeira, como as referências. O AR-15 ficou assim
# "um tom de cor só" por peça, chapado ao lado da M4A4 na loja: ele guarda as cores daqui, mas com o acabamento de
# fábrica (``ar15_fabrica``, abaixo).
def estilizado(X, tabela, chave, pontilhado=None):
    """``tabela``: {chave: (cor sRGB, aspereza, metal)}; ``chave``: a de cada texel. Por cima, um nada de diferença de
    tom de uma ilha da malha para outra, a luz de cima pintada de leve e a quina mais clara. ``pontilhado``: 0..1 onde
    o polímero leva o pontilhado de pegada, só no relevo."""
    n = X.n; cor = np.zeros((n, 3)); rug = np.zeros(n); met = np.zeros(n); alt = np.zeros(n); j = _h(X.ilha, s=826)
    for k, (hexa, r, m) in tabela.items():
        sel = chave == k
        if sel.any(): cor[sel] = lin(hexa) * (0.96 + 0.08 * j[sel])[:, None]; rug[sel] = r + 0.04 * (j[sel] - 0.5); met[sel] = m
    if pontilhado is not None:
        F1, _, _, _ = worley(X.P / 0.0011, s=828)
        alt = alt - 0.00004 * (1 - suave(0.0, 0.55, F1)) * pontilhado; rug = rug + 0.06 * pontilhado
    cor = cor * (0.93 + 0.12 * X.Ns[:, 1])[:, None]                       # a luz de cima, de leve
    fio = quinas(X, 0.0011); cor = mix(cor, np.clip(cor * 1.7 + 0.03, 0, 1), fio * 0.55)    # a quina pegando luz
    rug = rug - 0.10 * fio * (met > 0.3)
    return cor, np.zeros((n, 3)), np.clip(rug, 0.06, 1), met, alt


def _chave_da_paleta(X, cores, padrao):
    """A cor (sRGB) que a paleta dava a cada texel, como chave: a de ``cores`` mais perto (a paleta é exata, mas a conta
    linear→sRGB arredonda)."""
    c = np.round(srgb(X.base) * 255).astype(int); ref = np.array(cores)
    d = ((c[:, None, :] - ref[None, :, :]) ** 2).sum(2); k = d.argmin(1)
    return np.where(d.min(1) <= 3 * 4 ** 2, k, -1), padrao


# A UCP da referência é toda preta, peça a peça em tons diferentes, com o cano cinza (o material de cada uma ao lado).
UCP_CORES = dict(
    armacao=('#2b2c2f', 0.72, 0.0),        # Material.003 (0,020): a armação de polímero e as miras
    ferrolho=('#33353a', 0.36, 0.70),      # Material.004 (0,027): o ferrolho, aço preto fosco
    comandos=('#1f2023', 0.62, 0.15),      # material_0 (0,010): o gatilho, as alavancas, o carregador
    cano=('#6c7076', 0.30, 0.95),          # Material.008 (0,124): o cano
    capuz=('#45423f', 0.40, 0.80),         # Material.007: a culatra do cano, à mostra na janela
    pinos=('#3c3e43', 0.36, 0.85),         # Material.006 (0,031): os pinos e o retém
    latao=('#d0a24a', 0.26, 1.0), cobre=('#c07848', 0.28, 1.0), espoleta=('#bfb2a0', 0.30, 1.0),
)


def ucp_fabrica(X):
    """A HK UCP como a "Low-Poly HK UCP" do TastyTony: a armação de polímero preto (o punho com o pontilhado no relevo), o
    ferrolho de aço preto com brilho, o gatilho, as alavancas e o carregador no preto mais fundo, o cano cinza, a culatra
    e os pinos de aço escuro, os cartuchos de latão."""
    k, _ = _chave_da_paleta(X, [(34, 34, 36), (41, 42, 44), (60, 61, 63), (147, 125, 95), (160, 149, 124), (179, 124, 85), (196, 166, 97)], None)
    nomes = np.array(['comandos', 'ferrolho', 'pinos', 'armacao', 'espoleta', 'cobre', 'latao', 'comandos'], dtype=object)
    chave = nomes[k]
    aco = chave == 'pinos'
    chave[aco & (X.area_ilha > 0.005)] = 'cano'; chave[aco & (X.area_ilha > 0.003) & (X.area_ilha <= 0.005)] = 'capuz'
    chave[(chave == 'armacao') & (X.peca == 1)] = 'ferrolho'                                 # as miras: no ferrolho, Material.003
    z, y = X.P[:, 2], X.P[:, 1]
    punho = suave(0.016, 0.024, z) * suave(-0.030, -0.040, y) * suave(-0.116, -0.108, y) * suave(0.0, 0.0012, X.quina) * (chave == 'armacao')
    return estilizado(X, UCP_CORES, chave, punho)


# O AR-15 é a "Low-Poly AAC Honey Badger": a paleta dele (``dados/ar15.npz``) tem as cores dos materiais de lá, uma por
# peça. (cor da paleta, sRGB) -> (material de lá: a cor nova, aspereza, metal, o acabamento — ``AR15_ACABAMENTOS``).
# A cor é a de lá; a aspereza e o metal não (Jhon, 28/11: "apenas deixe ela com mais aparência de metal"): lá quase tudo
# era fosco e meio plástico (metal 0,15 no receptor, 0 na coronha), e ao lado da M4A4 o AR-15 lia como brinquedo. Tudo o
# que é alumínio ou aço na arma de verdade é metal aqui (0,7 a 0,9 — o receptor de tinta um pouco menos), com aspereza
# de metal acetinado; só o punho fica polímero.
AR15_CORES = {
    (127, 115, 94): ('#c2b190', 0.32, 0.75, 'tinta'),      # Material.003: o receptor de baixo, areia
    (113, 102, 84): ('#b3a283', 0.32, 0.75, 'tinta'),      # Material.004: o receptor de cima, areia um tom abaixo
    (60, 59, 59): ('#3c3c3d', 0.36, 0.85, 'anodizado'),    # Material.012: o guarda-mão, alumínio preto
    (63, 62, 62): ('#3c3c3d', 0.36, 0.85, 'anodizado'),
    (56, 55, 55): ('#38393a', 0.36, 0.85, 'anodizado'),    # Material.017
    (44, 43, 43): ('#2e2e2f', 0.38, 0.85, 'aco'),          # Material.008: as miras, os pinos, as alavancas, a base da coronha
    (41, 41, 42): ('#2b2d2e', 0.42, 0.80, 'anodizado'),    # Material.013: o silenciador, grafite
    (34, 33, 33): ('#242425', 0.66, 0.0, 'polimero'),      # material_0: o punho, polímero preto (o único que não é metal)
    (0, 0, 0): ('#404041', 0.38, 0.80, 'anodizado'),       # Material.009: o carregador (e o ferrolho e os cartuchos, abaixo)
    (69, 70, 70): ('#5e6263', 0.40, 0.80, 'anodizado'),    # Material.010: a coronha, alumínio cinza
    (88, 69, 53): ('#6e5645', 0.34, 0.85, 'aco'),          # Material.014: o tubo de gás e o cano dentro do guarda-mão, marrom (era verde)
    (90, 81, 67): ('#7d715e', 0.38, 0.75, 'tinta'),        # Material.007: o tubo da coronha e a alavanca de manejo
    (95, 83, 75): ('#86756a', 0.38, 0.75, 'tinta'),        # Material.005: a tampa da janela e os trilhos da coronha
    (89, 91, 90): ('#6b6e6d', 0.32, 0.90, 'aco'),          # Material.011: as argolas da bandoleira
    (104, 103, 103): ('#7a7b7c', 0.30, 0.90, 'aco'),       # Material.016: o bloco de gás
    (95, 73, 62): ('#c07848', 0.28, 1.0, 'latao'),         # Material.001: as pontas de cobre
}
AR15_EXTRA = dict(ferrolho=('#4a4745', 0.38, 0.80, 'aco'), latao=('#d0a24a', 0.26, 1.0, 'latao'))   # Material.015 e Material
# O acabamento de cada tipo de peça, no desenho do ``fabrica`` (Jhon, 28/11: "aplique a textura de alta definição na ar15,
# assim como tem na m4a4"; "cuidado com a textura, quero padrão AAA+"): (o grão — 'fino', o de 1 mm, ou 'escova', o risco
# ao comprido —, quanto o tom varia em volta da cor da referência, quanto o grão sobe no relevo (m), a cor que a quina
# gasta e o risco mostram, quanto gasta, se o gasto mostra metal).
# A tinta areia é o Cerakote sobre o alumínio anodizado: a quina e o risco gastam até o metal (cinza, metálico), não até
# um bege mais claro — é o que desenha a peça clara de perto; e é lisa, sem relevo no grão (o de 1 mm, no relevo, fazia
# manchas de reboco na luz). O anodizado preto gasta até o alumínio cru; o polímero só clareia, sem metal.
AR15_ACABAMENTOS = dict(
    tinta=('fino', 0.30, 0.0, '#6f7276', 0.80, True),
    anodizado=('escova', 0.60, 0.000012, '#a4aab1', 0.70, True),
    aco=('escova', 0.60, 0.000014, '#bcc3cc', 0.70, True),
    polimero=('fino', 0.36, 0.00004, '#55575d', 0.35, False),
    latao=('escova', 0.40, 0.0, '#fff0c0', 0.40, True),
)
# Os riscos de verdade, três levas: (o rumo no plano da face (rad), o tamanho da célula (m): um risco no máximo por célula)
RISCOS = ((0.12, 0.007), (1.35, 0.009), (-0.55, 0.012))


def riscos_finos(X, s=0):
    """0..1: riscos que são traços — segmentos retos de 3 a 15 mm, de 0,15 a 0,35 mm de largura, afinando nas pontas,
    quase todos num rumo de cada leva —, juntos em poucos lugares, como o uso deixa. (O risco do ``fabrica`` é um ruído
    esticado: no metal escuro lê como risco, mas na tinta clara virava mancha.) Desenhados no plano de cada face, por
    ilha da malha: não atravessam de uma peça para a outra."""
    tot = np.zeros(X.n)
    for k, (rumo, celula) in enumerate(RISCOS):
        c, sn = np.cos(rumo), np.sin(rumo); q = (X.plano @ np.array([[c, -sn], [sn, c]])) / celula; i = np.floor(q).astype(np.int64)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                cx, cy = i[:, 0] + dx, i[:, 1] + dy
                def h(t): return _h(cx, cy, X.ilha, s=890 + 10 * k + t + s)
                tem = h(0) < 0.40
                th = (h(3) - 0.5) * 0.45; d = np.stack([np.cos(th), np.sin(th)], 1); meia = 0.22 + 0.85 * h(4)
                v = q - np.stack([cx + h(1), cy + h(2)], 1); t = np.clip((v * d).sum(1), -meia, meia)
                dist = np.linalg.norm(v - t[:, None] * d, axis=1) * celula
                largura = (0.00015 + 0.0002 * h(5)) * np.sqrt(np.clip(1 - (t / meia) ** 2, 0, 1))
                tot = np.maximum(tot, (1 - suave(0.4, 1.0, dist / np.maximum(largura, 1e-6))) * tem * (0.35 + 0.65 * h(6)))
    return tot * suave(0.42, 0.66, fbm(X.P * 26, 3, s=875 + s))


def ar15_exposto(X, receptor):
    """0..1: o quanto cada lugar pega uso — o alto (o trilho, as miras), o baixo (a base do carregador, o pé do punho), a
    coronha atrás, a boca do guarda-mão e do silenciador na frente, a boca do poço do carregador. No meio das faces
    largas o gasto quase não entra: a quina gasta por igual é o que denuncia a textura feita por programa."""
    cima = suave(0.70, 0.95, X.alt); baixo = suave(0.25, 0.03, X.alt)
    tras = suave(0.92, 1.0, X.u); frente = suave(0.215, 0.235, X.u) * suave(0.30, 0.25, X.u) + suave(0.04, 0.0, X.u)    # a boca do guarda-mão e a do silenciador
    poco = receptor * suave(-0.040, -0.058, X.P[:, 1])
    return np.clip(np.maximum.reduce([cima, baixo, tras, frente, poco]), 0, 1)


def ar15_fabrica(X):
    """O AR-15 como a "Low-Poly AAC Honey Badger" do TastyTony, com o acabamento de fábrica das outras armas: os
    receptores areia (tinta sobre alumínio, acetinada), o guarda-mão, as miras, o carregador e o silenciador pretos e
    grafite (alumínio anodizado, escovado ao comprido), a coronha de alumínio cinza, o punho de polímero, o tubo de gás
    marrom, o ferrolho de aço e os cartuchos de latão — nenhum verde, nenhuma marcação. Cada peça varia de tom em volta
    da cor da referência, gasta nas quinas que pegam uso e nos riscos (a tinta até o metal), lustra onde a mão pega e
    pega luz no fio (``uso_de_fabrica``)."""
    cores = list(AR15_CORES); k, _ = _chave_da_paleta(X, cores, None)
    tabela = {i: v for i, v in enumerate(AR15_CORES.values())}; tabela.update(AR15_EXTRA)
    chave = np.array([*range(len(cores)), 'fora'], dtype=object)[k]                            # fora da paleta: o preto do guarda-mão
    tabela['fora'] = AR15_CORES[(60, 59, 59)]
    mag = X.peca == 2
    chave[mag & (X.area_ilha < 0.003) & (k == cores.index((0, 0, 0)))] = 'latao'              # os cartuchos (Material)
    chave[X.peca == 1] = 'ferrolho'                                                            # Material.015
    n = X.n; largo, fino, escova = graos(X); j = _h(X.ilha, s=826) - 0.5                       # j: um nada de tom de uma peça para a outra
    cor = np.zeros((n, 3)); rug = np.zeros(n); met = np.zeros(n); alt = np.zeros(n); gasto = np.zeros((n, 3)); forca = np.zeros(n); sob = np.zeros(n, bool)
    tipo_de = np.empty(n, dtype=object)
    for c, (hexa, r, m, tipo) in tabela.items():
        sel = chave == c
        if not sel.any(): continue
        grao, varia, relevo, g, f, metal_sob = AR15_ACABAMENTOS[tipo]; gr = (fino if grao == 'fino' else escova)[sel]
        # o tom: a cor da referência no meio, mais escura e mais clara pelo palmo, pelo grão e de peça para peça
        # (o risco da escova aparece forte, como no aço da M4A4; o grão fino, de leve: na tinta clara ele virava mancha)
        peso = 1.0 if grao == 'escova' else 0.4
        tom = 1 + varia * (0.8 * (largo[sel] - 0.5) + 0.9 * peso * (gr - 0.5) + 0.25 * j[sel])
        cor[sel] = lin(hexa) * tom[:, None]; rug[sel] = r + 0.16 * peso * (gr - 0.5) - 0.04 * (largo[sel] - 0.5); met[sel] = m
        alt[sel] = relevo * gr; gasto[sel] = lin(g); forca[sel] = f; sob[sel] = metal_sob; tipo_de[sel] = tipo
    receptor = (k == cores.index((127, 115, 94))) & (chave != 'ferrolho')
    # o gasto só onde a arma pega uso; os riscos, linhas finas, mais no metal que no polímero
    forca = forca * (0.30 + 0.85 * ar15_exposto(X, receptor))
    risco = riscos_finos(X) * np.where(tipo_de == 'polimero', 0.35, 1.0) * 0.40
    return uso_de_fabrica(X, cor, rug, met, alt, gasto, forca, sob, risco)


# ---------------------------------------------------------------- as armas de 27/11 que entraram em 07/12 (SKS, Timberwolf, MP-153)
# O mesmo caminho do AR-15 (``ar15_fabrica``): cada peça com a cor do material dela **no modelo de origem** (a lição da
# UCP e do AR-15, 28/11: a cor inventada — a armação areia, o tubo verde — não era a da arma) e o acabamento do que ela é
# na arma de verdade. O material de origem de cada texel sai da célula da paleta de ``reais.py`` (uma por material).
# ``tabela``: {material: (cor linear ou '#hex', aspereza, metal, acabamento)}. Acabamentos (além dos do AR-15):
POR_PECA = dict(AR15_ACABAMENTOS,
    oxidado=('escova', 0.55, 0.000012, '#a9b1bb', 0.75, True),      # aço oxidado (azulado): gasta até o aço claro
    borracha=('fino', 0.22, 0.00005, None, 0.12, False),            # soleira, apoio do rosto, ocular: fosca, quase não gasta
    polimero=('fino', 0.36, 0.00004, None, 0.35, False),            # (o gasto do polímero é a própria cor, mais clara)
    madeira=('veio', 0.0, 0.0, None, 0.30, False),                  # nogueira envernizada: o veio ao comprido
    lente=('lente', 0.0, 0.0, None, 0.0, False),
    plastico=('fino', 0.22, 0.00003, None, 0.12, False),            # plástico injetado de brinquedo: lustroso, grão fino, quase não gasta (11/12)
    plastico_liso=('fino', 0.12, 0.00001, None, 0.08, False),       # o tanque soprado: mais liso ainda
)


def _material_de_origem(X, id_):
    """O material do arquivo de origem (o índice dele; os do cartucho feito por código: 100, 101, 102) de cada texel."""
    de = np.full(reais.LADO ** 2, -1); avulsas = [n for n, _ in reais.AVULSAS]
    for cel, (chave, _) in enumerate(reais._cores()):
        if chave[0] == id_: de[cel] = chave[1]
        elif chave[0] == 'avulsa': de[cel] = 100 + avulsas.index(chave[1])
    return de[X.mat]


def _exposto(X):
    """0..1: onde a arma pega uso — o alto (trilho, luneta), o baixo (carregador, pé do punho), a soleira e a boca."""
    return np.clip(np.maximum.reduce([suave(0.74, 0.96, X.alt), suave(0.22, 0.03, X.alt), suave(0.94, 1.0, X.u), suave(0.05, 0.0, X.u)]), 0, 1)


def por_peca(X, chave, tabela):
    """O acabamento de fábrica peça a peça (o desenho do ``ar15_fabrica``, com madeira, borracha e lente a mais)."""
    return uso_de_fabrica(X, *_pecas(X, chave, tabela))


def _pecas(X, chave, tabela):
    """As peças de ``por_peca`` antes do uso de fábrica: (cor, aspereza, metal, relevo, a cor do gasto, quanto gasta, se o
    gasto mostra metal, os riscos) — para o desenho de uma arma pôr o detalhe dela por cima antes do uso."""
    n = X.n; largo, fino, escova = graos(X); j = _h(X.ilha, s=826) - 0.5
    cor = np.zeros((n, 3)); rug = np.full(n, 0.5); met = np.zeros(n); alt = np.zeros(n); gasto = np.zeros((n, 3)); forca = np.zeros(n); sob = np.zeros(n, bool)
    macio = np.zeros(n, bool)
    for c, (base, r, m, tipo) in tabela.items():
        sel = chave == c
        if not sel.any(): continue
        b = lin(base) if isinstance(base, str) else np.asarray(base, float)
        grao, varia, relevo, g, f, metal_sob = POR_PECA[tipo]
        if grao == 'lente':
            cor[sel] = mix(lin('#0a1830'), lin('#2f6fb0'), suave(0.2, 0.9, X.alt[sel])); rug[sel] = 0.05; met[sel] = 0.6
            gasto[sel] = lin('#9fd0ff'); continue
        if grao == 'veio':
            veio = fbm(X.P[sel] * np.array([240.0, 240.0, 9.0]) + 2.5 * fbm(X.P[sel] * 14, 2, s=805)[:, None], 4, s=804)
            faixa = suave(0.35, 0.65, np.abs(np.sin(veio * 22.0)))
            cor[sel] = mix(b * (0.82 + 0.36 * largo[sel])[:, None], b * 0.52, 0.55 * faixa)
            rug[sel] = r + 0.2 * faixa; met[sel] = m; alt[sel] = -0.00005 * faixa; gasto[sel] = np.clip(b * 1.9, 0, 1); forca[sel] = f; macio[sel] = True
            continue
        gr = (fino if grao == 'fino' else escova)[sel]; peso = 1.0 if grao == 'escova' else 0.4
        tom = 1 + varia * (0.8 * (largo[sel] - 0.5) + 0.9 * peso * (gr - 0.5) + 0.25 * j[sel])
        cor[sel] = b * tom[:, None]; rug[sel] = r + 0.16 * peso * (gr - 0.5) - 0.04 * (largo[sel] - 0.5); met[sel] = m
        alt[sel] = relevo * gr; gasto[sel] = lin(g) if g else np.clip(b * 1.6 + 0.02, 0, 1); forca[sel] = f; sob[sel] = metal_sob
        macio[sel] = not metal_sob
    forca = forca * (0.30 + 0.85 * _exposto(X))
    risco = riscos_finos(X) * np.where(macio, 0.35, 1.0) * 0.40
    return cor, rug, met, alt, gasto, forca, sob, risco


def _clara(c, f=1.3, piso=0.018):
    """A cor do material de origem (linear), um pouco mais clara (a luz do jogo é mais fraca que a de lá) e nunca preto puro."""
    return np.maximum(np.asarray(c, float) * f, piso)


CARTUCHO = {100: ('#a3231a', 0.42, 0.0, 'polimero'), 101: ('#d0a24a', 0.26, 1.0, 'latao'), 102: ('#bfb2a0', 0.30, 1.0, 'latao')}
LATAO_, COBRE_, ESPOLETA_ = ('#d0a24a', 0.26, 1.0, 'latao'), ('#c07848', 0.28, 1.0, 'latao'), ('#bfb2a0', 0.30, 1.0, 'latao')

# SKS no chassi de alumínio (o "Sage"): o chassi em terra escura (a cor do Material.031 de lá — não é verde), o cano, a
# caixa e a tampa de aço oxidado, o ferrolho de aço claro, a coronha, o punho, a empunhadura e o carregador de polímero
# preto, a luneta e o silenciador de alumínio anodizado, os cartuchos de aço laqueado (o 7,62×39 de verdade) com a ponta
# de cobre.
SKS_CORES = {
    0: (_clara((0.029, 0.029, 0.029)), 0.36, 0.90, 'oxidado'), 1: (_clara((0.022, 0.022, 0.022)), 0.38, 0.85, 'oxidado'),
    2: (_clara((0.033, 0.033, 0.033)), 0.36, 0.85, 'aco'), 3: (_clara((0.025, 0.025, 0.025)), 0.38, 0.85, 'oxidado'),
    4: (_clara((0.033, 0.033, 0.033)), 0.36, 0.85, 'aco'), 5: (_clara((0.040, 0.039, 0.037)), 0.32, 0.90, 'aco'),
    6: (_clara((0.084, 0.083, 0.076), 1.6), 0.26, 1.0, 'aco'), 7: COBRE_, 8: (_clara((0.029, 0.030, 0.019), 1.8), 0.40, 0.60, 'tinta'), 9: ESPOLETA_,
    10: ('#1c1d20', 0.66, 0.0, 'polimero'), 11: (_clara((0.099, 0.088, 0.069), 1.25), 0.42, 0.70, 'tinta'),
    12: (_clara((0.019, 0.018, 0.017)), 0.38, 0.85, 'aco'), 13: (_clara((0.033, 0.033, 0.033)), 0.34, 0.85, 'aco'), 14: (_clara((0.022, 0.022, 0.022)), 0.38, 0.85, 'aco'),
    15: ('#202124', 0.56, 0.0, 'polimero'), 16: (_clara((0.029, 0.029, 0.029)), 0.36, 0.85, 'aco'), 17: ('#2b2c30', 0.52, 0.0, 'polimero'),
    18: (_clara((0.045, 0.047, 0.05)), 0.34, 0.90, 'aco'), 19: ('#1b1c1f', 0.64, 0.0, 'polimero'), 20: ('#1b1c1f', 0.64, 0.0, 'polimero'),
    21: (_clara((0.013, 0.013, 0.013), 1.6), 0.38, 0.85, 'anodizado'), 22: (_clara((0.017, 0.017, 0.017), 1.5), 0.34, 0.85, 'anodizado'),
    23: (_clara((0.046, 0.043, 0.041)), 0.32, 0.90, 'aco'), 24: (_clara((0.024, 0.024, 0.024)), 0.38, 0.85, 'anodizado'),
    25: (_clara((0.040, 0.040, 0.039)), 0.34, 0.90, 'aco'), 26: ('#2f6fb0', 0.05, 0.6, 'lente'), 27: (_clara((0.033, 0.032, 0.029)), 0.34, 0.90, 'aco'),
    28: (_clara((0.022, 0.022, 0.022)), 0.38, 0.85, 'aco'), 29: (_clara((0.012, 0.012, 0.012), 1.8), 0.46, 0.80, 'anodizado'),
}


def sks_fabrica(X):
    return por_peca(X, _material_de_origem(X, 'sks'), SKS_CORES)


# Timberwolf: o chassi e a coronha em areia (tinta sobre alumínio), o cano e a caixa num areia um tom abaixo (tinta sobre
# aço), o punho de polímero cor de terra, o freio de boca, o carregador e o ferrolho pretos, o apoio do rosto e a soleira
# de borracha, a luneta de alumínio anodizado preto com a ocular de borracha, os cartuchos de latão.
TIMBERWOLF_CORES = {
    0: (_clara((0.267, 0.202, 0.133), 1.08), 0.44, 0.65, 'tinta'), 1: (_clara((0.027, 0.027, 0.027)), 0.38, 0.85, 'oxidado'),
    2: (_clara((0.044, 0.044, 0.044)), 0.34, 0.90, 'aco'), 3: (_clara((0.173, 0.142, 0.112), 1.08), 0.40, 0.75, 'tinta'),
    4: ('#1d1e20', 0.80, 0.0, 'borracha'), 5: (_clara((0.202, 0.163, 0.120), 1.08), 0.38, 0.80, 'tinta'),
    6: LATAO_, 7: ESPOLETA_, 8: COBRE_, 9: (_clara((0.183, 0.133, 0.096), 1.05), 0.62, 0.0, 'polimero'),
    10: (_clara((0.017, 0.017, 0.017), 1.5), 0.34, 0.85, 'anodizado'), 11: (_clara((0.016, 0.016, 0.016), 1.6), 0.38, 0.85, 'anodizado'),
    12: (_clara((0.023, 0.022, 0.021), 1.4), 0.36, 0.85, 'anodizado'), 13: (_clara((0.026, 0.026, 0.026)), 0.34, 0.90, 'aco'),
    14: ('#151617', 0.78, 0.0, 'borracha'), 15: ('#2f6fb0', 0.05, 0.6, 'lente'), 16: (_clara((0.024, 0.022, 0.021), 1.4), 0.36, 0.85, 'anodizado'),
}


def timberwolf_fabrica(X):
    return por_peca(X, _material_de_origem(X, 'timberwolf'), TIMBERWOLF_CORES)


# A pistola d'água (11/12; Jhon: "deixe a textura da pistola de agua aaa+ tmb, igual vc faz com as armas"; 12/12: "melhore
# a textura da pistola, padrão AAA+, igual você fez com as outras armas do game"): plástico de brinquedo, como a Super
# Soaker 50 de verdade — o corpo amarelo-oliva, o tanque verde-escuro, o cano cinza-claro, o bico, o gatilho e a tampa de
# trás vermelho-tijolo, a haste da bomba bege (as cores são as do arquivo, um pouco mais vivas). Até 12/12 era uma cor por
# peça com a linha de molde e a casca de laranja, e lia chapada ao lado das outras armas. O que um brinquedo injetado tem
# e a malha não traz vai na textura e no relevo (``agua_fabrica``):
# - o corpo: a linha de molde ao comprido, as marcas redondas dos pinos extratores (``AGUA_PINOS``), o nome moldado em
#   relevo nos dois lados do receptor (``AGUA_LOGO`` — um nome inventado, nada de marca de verdade), a faixa pintada ao
#   longo do lado do cano (``AGUA_FAIXA``), as covinhas moldadas nos painéis do punho (``AGUA_PUNHO``), os sulcos
#   transversais na alça da bomba e a casca de laranja fina;
# - o tanque soprado: a água até ``AGUA_NIVEL`` (mais escura e mais fria por dentro, com o menisco claro na linha), as gotas
#   de condensação presas por dentro abaixo da linha (relevo e brilho), a parede mais escura onde se vê de raspão (o
#   plástico translúcido), a costura do sopro, a rosca helicoidal do gargalo (``AGUA_ROSCA``) e o adesivo de brinquedo nos
#   dois lados (``AGUA_ADESIVO``: creme, a listra laranja, o nome e o número; vinil mais liso, roído nos cantos);
# - o bico com os anéis moldados, a tampa de trás com as estrias de rosquear, o gatilho lustroso onde o dedo pega, o cano
#   com a emenda do molde.
AGUA_CORES = {
    0: ('#b23f36', 0.34, 0.0, 'plastico'),        # Material.002: o bico, o gatilho e a tampa de trás
    1: ('#c4c84a', 0.30, 0.0, 'plastico'),        # Material: o corpo
    2: ('#ddd8c8', 0.40, 0.0, 'plastico'),        # Material.004: a haste da bomba
    3: ('#3d7f4a', 0.22, 0.0, 'plastico_liso'),   # Material.001: o tanque
    4: ('#b9bcc0', 0.36, 0.0, 'plastico'),        # Material.003: o cano
}
AGUA_NIVEL = 0.095            # a altura da água no tanque (m, no espaço da arma): o tanque vai de 4,8 a 12,5 cm
AGUA_TANQUE = (0.086, 0.038)  # o eixo do tanque (a altura y; ele corre ao longo de z em x = 0) e o raio (m)
# as marcas dos pinos extratores nas faces de lado do corpo: (z, y) m, 2 mm de raio, rasas
AGUA_PINOS = ((-0.175, 0.010), (-0.105, 0.008), (-0.060, 0.090), (-0.015, -0.040), (0.045, -0.058), (0.125, 0.015))
# o nome moldado no receptor, nos dois lados: (texto, lado, z0 — onde o texto começa —, y do meio, altura da letra)
AGUA_LOGO = (('AQUA-50', -1, -0.060, 0.022, 0.0070), ('AQUA-50', 1, -0.022, 0.022, 0.0070))
AGUA_FAIXA = (-0.205, -0.085, 0.006, 0.013, '#e4582c')        # a faixa pintada ao longo do lado do cano: z de, z até, y de, y até, a cor (um fio verde-escuro corre embaixo dela)
AGUA_PUNHO = (0.014, 0.074, -0.142, -0.068)                   # o painel de covinhas do punho (z de, z até, y de, y até)
AGUA_ROSCA = (0.062, 0.098, 0.0045)                           # a rosca do gargalo do tanque: z de, z até, o passo (m)
AGUA_ADESIVO = dict(z=(-0.135, -0.045), meia=0.021, canto=0.006, fundo='#efe9d3', listra='#e4582c', texto='#1f4f2e', nome='AQUA', numero='50')


def _letras(texto, altura, u, v):
    """0..1: ``texto`` escrito com a letra maiúscula de ``altura`` m, lido no ponto (u, v) m — u ao longo da linha, a partir
    do começo do texto; v para baixo, a partir do meio da linha. Fora do texto, 0."""
    m, esc = _gravacao(texto, altura); h, w = m.shape
    ui = u / esc; vi = v / esc + h / 2; out = np.zeros(len(u))
    ok = (ui >= 0) & (ui < w - 1) & (vi >= 0) & (vi < h - 1)
    if ok.any():
        i, j = np.floor(ui[ok]).astype(int), np.floor(vi[ok]).astype(int); fu, fv = ui[ok] - i, vi[ok] - j
        out[ok] = (m[j, i] * (1 - fu) + m[j, i + 1] * fu) * (1 - fv) + (m[j + 1, i] * (1 - fu) + m[j + 1, i + 1] * fu) * fv
    return out


def _largura(texto, altura):
    """A largura do texto escrito (m)."""
    m, esc = _gravacao(texto, altura); return (m.shape[1] - 8) * esc


def _retangulo(u, v, meia_u, meia_v, canto):
    """A distância com sinal (m) à borda de um retângulo de cantos redondos centrado na origem (negativo = dentro)."""
    du = np.abs(u) - (meia_u - canto); dv = np.abs(v) - (meia_v - canto)
    return np.hypot(np.maximum(du, 0), np.maximum(dv, 0)) + np.minimum(np.maximum(du, dv), 0) - canto


def agua_fabrica(X):
    chave = _material_de_origem(X, 'agua')
    cor, rug, met, alt, gasto, forca, sob, risco = _pecas(X, chave, AGUA_CORES)
    P = X.P; x, y, z = P[:, 0], P[:, 1], P[:, 2]; Ns = X.Ns; lado = np.abs(Ns[:, 0])
    verm, corpo, haste, tanque, cano = (chave == k for k in range(5))
    # ---- o corpo (e a alça da bomba, que é da mesma peça de plástico)
    # a linha de molde: uma costura fina de 1 mm em x = 0 (as faces de cima e de baixo, onde o plano do meio corta a peça),
    # em relevo e um pouco mais áspera; no tanque soprado ela é mais fraca
    costura = 1 - suave(0.0004, 0.0011, np.abs(x))
    alt = alt + 0.00005 * costura * np.where(tanque, 0.4, 1.0); rug = rug + 0.14 * costura * ~tanque; cor = cor * (1 - 0.06 * costura * ~tanque)[:, None]
    # a casca de laranja do plástico injetado: um relevo miúdo, mais no corpo que no tanque
    alt = alt + 0.000012 * (fbm(P * 2200, 2, s=930) - 0.5) * np.where(tanque, 0.3, 1.0)
    # as marcas dos pinos extratores: círculos rasos nas faces de lado do corpo, com a borda um nada mais áspera
    faces = corpo & (lado > 0.7)
    for zc, yc in AGUA_PINOS:
        d = np.hypot(z - zc, y - yc); marca = suave(0.0022, 0.0016, d) * faces
        alt = alt - 0.00006 * marca; rug = rug + 0.12 * marca * (1 - suave(0.0012, 0.0004, d)); cor = cor * (1 - 0.04 * marca)[:, None]
    # o nome moldado em relevo nos dois lados do receptor: sobe 0,1 mm e clareia um nada (o fio de luz do relevo faz o resto)
    logo = gravado(X, faces & (np.abs(x) > 0.010), AGUA_LOGO)                       # (o receptor tem 3 cm de largura: as faces de fora estão a |x| 1,2–1,6 cm)
    alt = alt + 0.00010 * logo; cor = cor * (1 + 0.08 * logo)[:, None]; rug = rug - 0.06 * logo
    # a faixa pintada ao longo do lado do cano: tinta sobre o plástico, borda macia, um pouco mais lisa; a tinta falha na quina
    z0, z1, y0, y1, cor_faixa = AGUA_FAIXA
    ao_longo = suave(z0, z0 + 0.004, z) * suave(z1, z1 - 0.004, z) * faces * (1 - 0.8 * desgaste(X, 0.0009, s=3) * suave(0.4, 0.7, fbm(P * 90, 2, s=931)))
    faixa = ao_longo * suave(y0, y0 + 0.0012, y) * suave(y1, y1 - 0.0012, y)
    fio = ao_longo * suave(y0 - 0.0045, y0 - 0.0035, y) * suave(y0 - 0.0015, y0 - 0.0025, y)
    cor = mix(cor, lin(cor_faixa), faixa); cor = mix(cor, lin(AGUA_CORES[3][0]) * 0.8, fio)
    rug = rug - 0.05 * (faixa + fio); alt = alt + 0.00001 * (faixa + fio)
    # as covinhas moldadas nos painéis do punho: uma grade de covas de 1,2 mm a cada 3 mm, com a moldura lisa em volta
    pz0, pz1, py0, py1 = AGUA_PUNHO
    painel = faces & (z > pz0) & (z < pz1) & (y > py0) & (y < py1)
    if painel.any():
        idx = np.flatnonzero(painel); q = np.stack([z[idx], y[idx]], 1) / 0.003
        f1, _, _, _ = worley2(q, s=932); cova = suave(0.42, 0.22, f1)
        dentro = suave(pz0, pz0 + 0.003, z[idx]) * suave(pz1, pz1 - 0.003, z[idx]) * suave(py0, py0 + 0.003, y[idx]) * suave(py1, py1 - 0.003, y[idx])
        cova = cova * dentro
        alt[idx] -= 0.00005 * cova; rug[idx] += 0.10 * cova; cor[idx] *= (1 - 0.05 * cova)[:, None]
    # os sulcos transversais na alça da bomba (a peça da bomba, no plástico do corpo): onde os dedos puxam
    alca = corpo & (X.peca == 1)
    if alca.any():
        sulco = suave(0.25, 0.75, 0.5 + 0.5 * np.cos(2 * np.pi * z / 0.0045)) * alca
        alt = alt - 0.00005 * sulco; rug = rug + 0.08 * sulco
    # ---- o tanque soprado
    ye, raio = AGUA_TANQUE
    if tanque.any():
        it = np.flatnonzero(tanque); Pt = P[it]; xt, yt, zt = Pt[:, 0], Pt[:, 1], Pt[:, 2]; Nt = Ns[it]
        # a parede translúcida: mais escura e mais funda onde se vê de raspão (o alto e a barriga do tanque, vistos de lado)
        raspao = (1 - np.abs(Nt[:, 0])) ** 2
        cor[it] = mix(cor[it], cor[it] * np.array([0.72, 0.86, 0.80]), 0.55 * raspao)
        # a água: a metade de baixo mais escura e mais fria, com o menisco claro na linha
        nivel = suave(AGUA_NIVEL + 0.003, AGUA_NIVEL - 0.003, yt)
        cor[it] = cor[it] * (1 - 0.26 * nivel)[:, None] * mix(np.ones(3), np.array([0.92, 1.0, 1.08]), nivel)
        menisco = np.exp(-((yt - AGUA_NIVEL) / 0.0016) ** 2) * (np.abs(Nt[:, 1]) < 0.8)
        marca = np.exp(-((yt - AGUA_NIVEL - 0.004) / 0.0012) ** 2) * (np.abs(Nt[:, 1]) < 0.8) * suave(0.45, 0.7, fbm(Pt * 120, 2, s=936))   # a marca de maré: o calcário da água que secou
        cor[it] = cor[it] * (1 + 0.36 * menisco + 0.18 * marca)[:, None]; rug[it] += -0.10 * menisco + 0.12 * marca
        # as gotas de condensação presas por dentro: abaixo da linha d'água e um pouco acima, em metade das células
        f1, _, idg, _ = worley(Pt * 800, s=933)
        r = 0.22 + 0.22 * idg; gota = suave(r, r - 0.12, f1) * (idg > 0.5) * suave(AGUA_NIVEL + 0.012, AGUA_NIVEL - 0.004, yt)
        gota = gota * suave(-0.165, -0.155, zt) * suave(0.03, 0.02, zt)                  # só na barriga, não nas pontas
        alt[it] += 0.00004 * gota; rug[it] = np.where(gota > 0.3, 0.07, rug[it]); cor[it] *= (1 + 0.14 * gota)[:, None]
        # a rosca do gargalo: um fio helicoidal em relevo
        r0, r1, passo = AGUA_ROSCA; ang = np.arctan2(yt - ye, xt)
        fio = suave(0.2, 0.8, 0.5 + 0.5 * np.cos(2 * np.pi * (zt - r0) / passo + ang)) * suave(r0, r0 + 0.002, zt) * suave(r1, r1 - 0.002, zt)
        alt[it] += 0.00007 * fio; rug[it] += 0.06 * fio; cor[it] *= (1 - 0.05 * fio)[:, None]
        # o adesivo nos dois lados: um retângulo de cantos redondos em volta do equador, com a listra, o nome e o número;
        # vinil mais liso, um nada mais alto, roído nos cantos
        A = AGUA_ADESIVO; zc = (A['z'][0] + A['z'][1]) / 2; meia_u = (A['z'][1] - A['z'][0]) / 2
        v = raio * np.arcsin(np.clip((yt - ye) / raio, -1, 1))                            # o arco a partir do equador, para cima
        lado_t = np.sign(Nt[:, 0]); u = np.where(lado_t < 0, zt - zc, zc - zt)              # lido de fora, da esquerda para a direita
        d = _retangulo(u, v, meia_u, A['meia'], A['canto']); dentro = suave(0.0004, -0.0004, d) * (np.abs(Nt[:, 0]) > 0.35)
        roido = suave(0.004, 0.0, -d) * suave(0.50, 0.72, fbm(Pt * 260, 3, s=934)) * suave(0.0, 0.003, np.hypot(np.maximum(np.abs(u) - meia_u + 0.012, 0), np.maximum(np.abs(v) - A['meia'] + 0.012, 0)))
        adesivo = dentro * (1 - roido)
        fundo = np.tile(lin(A['fundo']), (len(it), 1))
        listra = suave(-0.0006, 0.0006, 0.0035 - np.abs(v + 0.011 - 0.10 * u))             # a listra laranja, inclinada, embaixo do nome
        fundo = mix(fundo, lin(A['listra']), listra)
        u_t = u + meia_u - 0.006                                                             # (``_letras`` lê v para baixo)
        nome = _letras(A['nome'], 0.0115, u_t, 0.006 - v)
        numero = _letras(A['numero'], 0.0165, u_t - _largura(A['nome'], 0.0115) - 0.0045, 0.004 - v)
        fundo = mix(fundo, lin(A['texto']), nome); fundo = mix(fundo, lin(A['listra']), numero * (1 - listra))
        fundo = fundo * (0.92 + 0.08 * fbm(Pt * 700, 2, s=935))[:, None]                   # o papel do adesivo, levemente manchado
        cor[it] = mix(cor[it], fundo, adesivo); rug[it] = rug[it] * (1 - adesivo) + (0.38 + 0.12 * nome + 0.12 * numero) * adesivo; met[it] *= (1 - adesivo)
        alt[it] += 0.00002 * adesivo
    # ---- as peças vermelhas: os anéis do bico, as estrias da tampa, o gatilho lustroso
    bico = verm & (z < -0.30)
    anel = suave(0.3, 0.8, 0.5 + 0.5 * np.cos(2 * np.pi * (z + 0.35) / 0.004)) * bico
    alt = alt + 0.00005 * anel; rug = rug + 0.06 * anel
    tampa = verm & (z > 0.14)
    estria = suave(0.35, 0.8, 0.5 + 0.5 * np.cos(28 * np.arctan2(y - 0.010, x))) * tampa * (np.abs(Ns[:, 2]) < 0.6)
    alt = alt + 0.00004 * estria; rug = rug + 0.06 * estria
    gatilho = verm & (z >= -0.30) & (z <= 0.14)
    rug = rug - 0.10 * gatilho * suave(-0.2, -0.8, Ns[:, 2])
    # ---- o cano: a emenda do molde e um lustro um pouco maior
    rug = rug - 0.04 * cano
    return uso_de_fabrica(X, cor, rug, met, alt, gasto, forca, sob, risco)


# MP-153: o arquivo veio sem cor (tudo cinza). As da arma de verdade: a coronha e a telha de nogueira envernizada, a
# caixa, o cano e a fita de aço oxidado, o ferrolho cromado, a alavanca, os pinos e o gatilho de aço, a soleira de
# borracha; o cartucho (feito por código) de plástico vermelho com o culote de latão.
MP153_CORES = {**CARTUCHO, **{
    0: ((0.34, 0.35, 0.37), 0.24, 1.0, 'aco'), 1: ('#5e3319', 0.36, 0.0, 'madeira'), 2: ((0.11, 0.115, 0.12), 0.30, 0.95, 'aco'),
    3: ((0.05, 0.052, 0.055), 0.34, 0.90, 'aco'), 4: ((0.030, 0.031, 0.034), 0.34, 0.90, 'oxidado'), 5: ((0.05, 0.052, 0.055), 0.32, 0.90, 'aco'),
    6: ('#1b1c1e', 0.82, 0.0, 'borracha'),
}}


# Refeita em 08/12 (Jhon: "mp153 ficou com textura low poly, deixe com AAA"): a malha tem 2,5 mil triângulos e o arquivo
# de origem veio sem cor; com uma cor por material e o veio de sempre, a madeira saía chapada e o metal, um preto só. O
# que uma escopeta de caça tem e a malha não traz vai na textura e no relevo:
# - a nogueira (``nogueira``): o veio ondulado ao comprido, em faixas largas, veios finos e veias escuras, a fibra
#   fina, os poros (tracinhos escuros ao comprido), tudo debaixo do verniz (lustroso; o poro é fosco e afunda);
# - o zigrinado: os painéis de losangos em relevo no punho e nos dois lados da telha, com a moldura riscada em volta
#   (``MP153_ZIGRINADO``: o eixo de cada painel no plano do lado da arma — z, y — e a meia largura);
# - a caixa de liga anodizada, acetinada, com a gravação do modelo e do calibre no lado esquerdo e o número no direito;
# - o cano e o tubo de aço oxidado azulado, escovado ao comprido; a fita com a serrilha antirreflexo atravessada;
# - a soleira de borracha estriada; o ferrolho cromado e polido.
MP153_NOGUEIRA = ('#7c4823', '#4e2a15', '#200f07')          # o veio claro, o do meio e o escuro (a veia, o poro)
MP153_ZIGRINADO = (((0.024, -0.004), (0.104, -0.050), 0.0150), ((-0.520, -0.012), (-0.300, -0.012), 0.0085))
MP153_PASSO = 0.0016                                        # o passo do zigrinado (m): 16 linhas por polegada
# as gravações: (texto, o lado — -1 esquerdo, +1 direito —, onde começa em z (m, a ponta de trás do texto no lado
# esquerdo; a da frente no direito), a altura do meio (y), a altura da letra (m))
MP153_GRAVACOES = (('MP-153', -1, -0.150, 0.006, 0.0062), ('12/76', -1, -0.150, -0.004, 0.0034), ('No 0945217', 1, -0.060, -0.016, 0.0030))
FONTE_GRAVACAO = os.path.join(RAIZ, 'assets', 'fonts', 'BarlowCondensed-SemiBold.ttf')
_gravacoes = {}


def _gravacao(texto, altura):
    """(a máscara do texto — 0..1, linhas de cima para baixo —, a largura dele em metros)."""
    if (texto, altura) not in _gravacoes:
        from PIL import Image, ImageDraw, ImageFont
        px = 96; fonte = ImageFont.truetype(FONTE_GRAVACAO, px); x0, y0, x1, y1 = fonte.getbbox(texto)
        im = Image.new('L', (x1 - x0 + 8, y1 - y0 + 8), 0); ImageDraw.Draw(im).text((4 - x0, 4 - y0), texto, 255, font=fonte)
        cap = fonte.getbbox('M'); escala = altura / (cap[3] - cap[1])     # m por pixel: a letra maiúscula com ``altura``
        _gravacoes[(texto, altura)] = (np.asarray(im, np.float32) / 255, escala)
    return _gravacoes[(texto, altura)]


def gravado(X, sel, gravacoes):
    """0..1: onde as gravações riscam os texels ``sel`` (faces de lado). O texto lê-se de fora: no lado esquerdo corre
    para a coronha (+z), no direito para a boca (-z)."""
    out = np.zeros(X.n); idx = np.flatnonzero(sel); P = X.P[idx]; lado_x = np.sign(X.Ns[idx, 0])
    for texto, lado, z0, y0, altura in gravacoes:
        m, esc = _gravacao(texto, altura); h, w = m.shape
        u = (P[:, 2] - z0) / esc if lado < 0 else (z0 - P[:, 2]) / esc; v = (y0 - P[:, 1]) / esc + h / 2
        ok = (lado_x == lado) & (u >= 0) & (u < w - 1) & (v >= 0) & (v < h - 1)
        if not ok.any(): continue
        ui, vi = np.floor(u[ok]).astype(int), np.floor(v[ok]).astype(int); fu, fv = u[ok] - ui, v[ok] - vi
        val = (m[vi, ui] * (1 - fu) + m[vi, ui + 1] * fu) * (1 - fv) + (m[vi + 1, ui] * (1 - fu) + m[vi + 1, ui + 1] * fu) * fv
        out[idx[ok]] = np.maximum(out[idx[ok]], val)
    return out


def nogueira(P, tons, s=0):
    """A nogueira envernizada nos pontos ``P`` (m): (cor, aspereza, relevo). ``tons``: o claro, o do meio e o escuro.

    O veio corre ao comprido da arma e **ondula**: tudo é desenhado numa coordenada "através do veio" torcida por
    ruídos largos, e nela vão faixas de tom de um a três centímetros, veios de poucos milímetros e, aqui e ali, uma veia
    escura marcada. (A primeira versão eram os anéis de crescimento a passo certo: saíam riscas iguais de régua, e a
    madeira lia como laminado.)"""
    claro, meio, escuro = (lin(t) for t in tons)
    g = P[:, 1] + 0.55 * P[:, 0] + 0.034 * (fbm(P * np.array([7.0, 7.0, 3.0]), 3, s=840 + s) - 0.5) + 0.009 * (fbm(P * np.array([30.0, 30.0, 9.0]), 2, s=841 + s) - 0.5)
    def ao_veio(através, comprido, s_): return fbm(np.stack([g * através, P[:, 2] * comprido, P[:, 0] * através * 0.25], 1), 3, s=s_ + s)
    larga, fina = ao_veio(70.0, 1.5, 842), ao_veio(420.0, 5.0, 843)
    veia = suave(0.60, 0.76, ao_veio(150.0, 2.2, 844)) * suave(0.35, 0.6, fbm(P * 11.0, 2, s=848 + s))
    fibra = fbm(P * np.array([1500.0, 1500.0, 18.0]), 3, s=845 + s)
    poro = suave(0.72, 0.86, fbm(P * np.array([2600.0, 2600.0, 95.0]), 2, s=846 + s))
    tom = 0.55 * larga + 0.45 * fina
    cor = mix(meio, claro, suave(0.42, 0.78, tom)); cor = mix(cor, escuro, 0.45 * suave(0.52, 0.22, tom) + 0.80 * veia)
    cor = cor * (0.90 + 0.20 * fibra)[:, None]; cor = mix(cor, escuro * 0.7, 0.55 * poro)
    # o verniz: lustroso; o veio claro reflete um pouco mais (o brilho atravessado da nogueira), o poro é fosco e afunda
    return cor, 0.19 + 0.09 * (1 - tom) + 0.30 * poro, -0.00004 * poro - 0.000015 * veia


def zigrinado(X, sel, paineis, passo):
    """Os painéis de zigrinado nos texels ``sel`` (a madeira, nas faces de lado): (o quanto cada texel é pirâmide — 0 no
    sulco, 1 no pico —, onde é painel, onde é a moldura riscada em volta)."""
    pico = np.zeros(X.n); dentro = np.zeros(X.n); moldura = np.zeros(X.n)
    idx = np.flatnonzero(sel & (np.abs(X.Ns[:, 0]) > 0.45)); q = X.P[idx][:, [2, 1]]
    d = np.full(len(idx), 9.0)
    for a, b, meia in paineis:
        a, b = np.array(a), np.array(b); ab = b - a; t = np.clip(((q - a) @ ab) / (ab @ ab), 0, 1)
        d = np.minimum(d, np.linalg.norm(q - (a + t[:, None] * ab), axis=1) - meia)
    c, sn = np.cos(np.radians(30)), np.sin(np.radians(30))
    fa = (q[:, 0] * c + q[:, 1] * sn) / passo; fb = (q[:, 0] * c - q[:, 1] * sn) / passo
    ta, tb = np.abs(fa - np.floor(fa) - 0.5) * 2, np.abs(fb - np.floor(fb) - 0.5) * 2      # 1 no sulco, 0 no meio do losango
    pico[idx] = 1 - np.maximum(ta, tb)
    dentro[idx] = 1 - suave(-0.0016, -0.0011, d)
    moldura[idx] = suave(-0.0016, -0.0012, d) * (1 - suave(-0.0007, -0.0003, d))
    return pico, dentro, moldura


def mp153_fabrica(X):
    de = _material_de_origem(X, 'mp153')
    cor, rug, met, alt, gasto, forca, sob, risco = _pecas(X, de, MP153_CORES)
    largo, fino, escova = graos(X); P = X.P
    # (os riscos de uso, de leve: na caixa preta e no cano azulado, com a força das outras armas, viravam rabiscos brancos;
    # 0,30 até 12/12 — na caixa redonda, vista de cima na primeira pessoa, ainda liam como rabisco)
    risco = risco * 0.10
    # --- a nogueira e o zigrinado
    mad = de == 1
    if mad.any():
        c, r, a = nogueira(P[mad], MP153_NOGUEIRA); cor[mad] = c; rug[mad] = r; alt[mad] = a
        gasto[mad] = np.clip(c * 1.45 + 0.01, 0, 1); forca[mad] = 0.18 * (0.30 + 0.85 * _exposto(X)[mad])
        pico, dentro, moldura = zigrinado(X, mad, MP153_ZIGRINADO, MP153_PASSO)
        # o painel não leva verniz: mais fosco e mais escuro no fundo do sulco, a pirâmide com o pico gasto e claro
        cor = mix(cor, cor * (0.42 + 0.62 * pico)[:, None], dentro); rug = rug + dentro * (0.26 - 0.10 * pico)
        alt = alt + 0.00034 * pico * dentro - 0.00022 * moldura
        cor = cor * (1 - 0.55 * moldura)[:, None]; risco = risco * (1 - dentro)
    # --- o aço: a caixa (anodizada, acetinada, gravada), o cano e o tubo (oxidado azulado), a fita serrilhada
    aco = de == 4
    if aco.any():
        caixa = aco & (P[:, 2] > -0.205)
        fita = aco & (P[:, 1] > 0.0385) & (P[:, 2] < -0.19)
        cano = aco & ~caixa & ~fita
        jato = fbm(P * 1900.0, 2, s=846)                                   # o jateado da caixa: um grão de 0,5 mm, sem direção
        cor[caixa] = lin('#1b1d21') * (0.86 + 0.22 * largo[caixa] + 0.16 * (jato[caixa] - 0.5))[:, None]
        rug[caixa] = 0.44 + 0.10 * (jato[caixa] - 0.5); met[caixa] = 0.88; alt[caixa] = 0.000010 * jato[caixa]
        gasto[caixa] = lin('#a4aab1'); sob[caixa] = True
        # o azul do óxido: mais azul onde a luz bate de raspão, quase preto de frente; escovado ao comprido
        azul = mix(lin('#10131a'), lin('#27303f'), 0.20 + 0.45 * largo + 0.50 * (escova - 0.5))
        cor[cano] = azul[cano]; rug[cano] = 0.24 + 0.14 * escova[cano]; met[cano] = 0.96; alt[cano] = 0.000012 * escova[cano]
        gasto[cano] = lin('#b9c1cb'); sob[cano] = True
        # a boca e a câmara gastam mais (a mão, a capa, o estojo): o óxido some até o aço
        forca[cano] = forca[cano] * (1 + 1.2 * suave(0.035, 0.0, X.u[cano]))
        serra = np.abs((P[:, 2] / 0.0011) % 1.0 - 0.5) * 2                 # a serrilha da fita: um risco a cada 1,1 mm
        em_cima = fita & (X.Ns[:, 1] > 0.6)
        cor[fita] = lin('#15171b') * (0.9 + 0.2 * largo[fita])[:, None]; rug[fita] = 0.50; met[fita] = 0.90; gasto[fita] = lin('#aab2bc'); sob[fita] = True
        alt[em_cima] = 0.00007 * serra[em_cima]; rug[em_cima] = 0.58; cor[em_cima] = cor[em_cima] * (0.78 + 0.30 * serra[em_cima])[:, None]
        g = gravado(X, caixa & (np.abs(X.Ns[:, 0]) > 0.7), MP153_GRAVACOES)
        cor = mix(cor, np.tile(lin('#8d939b'), (X.n, 1)), 0.85 * g); rug = rug + 0.12 * g; alt = alt - 0.00005 * g; risco = risco * (1 - g)
    # --- a soleira de borracha: estriada atrás, fosca
    sol = de == 6
    if sol.any():
        estria = np.abs((P[:, 1] / 0.0024) % 1.0 - 0.5) * 2; atras = sol & (X.Ns[:, 2] > 0.6)
        alt[atras] = 0.00016 * suave(0.25, 0.75, estria[atras]); cor[atras] = cor[atras] * (0.80 + 0.30 * estria[atras])[:, None]
        rug[sol] = 0.86
    # --- o ferrolho e a massa de mira: cromado polido, com o risco de correr na caixa ao comprido
    cromo = de == 0
    if cromo.any():
        corre = fbm(P[cromo] * np.array([2400.0, 2400.0, 14.0]), 3, s=847)
        cor[cromo] = mix(lin('#8e949c'), lin('#dfe3e8'), 0.35 + 0.55 * corre); rug[cromo] = 0.12 + 0.16 * corre; met[cromo] = 1.0
        alt[cromo] = 0.000008 * corre; gasto[cromo] = lin('#ffffff'); forca[cromo] = 0.25
    return uso_de_fabrica(X, cor, rug, met, alt, gasto, forca, sob, risco)



# ---------------------------------------------------------------- as peles do AR-15
def _ar15(X):
    """As partes do AR-15 pela cor da paleta dele: (o corpo bege, as peças pequenas de metal claro, os cartuchos, o resto escuro)."""
    carregador = X.peca == 2
    corpo = ~carregador & (X.sat >= 0.2); metal = ~carregador & ~corpo & (X.lum > 0.07); latao = carregador & (X.sat >= 0.2)
    return corpo, metal, latao, ~(corpo | metal | latao)


def _filigrana(X, celula=0.026, s=31):
    """Arabescos (uma espiral por célula, ramos entre elas) nas faces de lado e de cima: (o traço 0..1, a distância ao traço)."""
    q = X.plano / celula; F1, F2, ID, C = worley2(q, s=s)
    v = q - C; r = np.linalg.norm(v, axis=1); th = np.arctan2(v[:, 1], v[:, 0]) * np.where(ID > 0.5, 1, -1)
    esp = np.abs(np.sin(r * 2 * np.pi * 2.0 - th)); esp = np.where(r < 0.44, esp, 1.0)
    folha = np.where(np.abs(r - 0.45) < 0.05, np.abs(np.sin(th * 3 + ID * 6)) * 1.4, 1.0)
    ramo = (F2 - F1) * 6.0
    d = np.minimum(np.minimum(esp, folha), ramo)                          # 0 no meio do traço
    return 1 - suave(0.16, 0.30, d), d


def ouro(X):
    """AR-15 Ouro (lendária): ouro polido de joalheria no corpo, com arabescos finos gravados no meio de cada face e
    a moldura lisa em volta; o que era preto vira ônix lustroso com friso de ouro na quina; as peças pequenas, ouro
    branco. (Era ouro por igual, com a quina larga e clara: de perto parecia bloco amarelo — Jhon, 20/11.)"""
    corpo, metal, latao, escuro = _ar15(X); n = X.n
    largo = fbm(X.P * 18, 3, s=611); escova = fbm(X.P * np.array([1200.0, 1200.0, 20.0]), 3, s=612)
    # o ouro: do âmbar fundo ao amarelo claro, pela luz de cima e por uma variação larga (não é uma cor só)
    t = np.clip(0.45 + 0.38 * X.Ns[:, 1] + 0.30 * (largo - 0.5) + 0.10 * (escova - 0.5) + 0.18 * (X.alt - 0.5), 0, 1)
    au = mix(mix(lin('#8a4a08'), lin('#e09a18'), suave(0.0, 0.5, t)), lin('#ffe58a'), suave(0.5, 1.0, t))
    traco, d = _filigrana(X, 0.017)
    miolo = suave(0.0016, 0.0032, np.minimum(X.quina, X.canto)) * (X.eixo != 2) * corpo     # a gravação fica no meio da face; a beira é moldura lisa
    traco = traco * miolo
    fundo = suave(0.5, 0.2, fbm(X.P * 420, 2, s=613)) * miolo * (1 - traco)             # o fundo da gravação, pontilhado fosco
    cor = mix(au, au * 0.80, fundo * 0.6)
    cor = mix(cor, lin('#4a2804'), traco * 0.85)                          # o sulco escuro
    borda = (suave(0.30, 0.36, d) - suave(0.36, 0.48, d)) * miolo
    cor = mix(cor, lin('#fff3b0'), borda * 0.6)                           # a borda polida do sulco
    moldura = (suave(0.0012, 0.0016, np.minimum(X.quina, X.canto)) - suave(0.0016, 0.0022, np.minimum(X.quina, X.canto))) * (X.eixo != 2) * corpo
    cor = mix(cor, lin('#5a3306'), moldura * 0.7)                         # o filete que fecha a moldura
    onix = mix(lin('#07070a'), lin('#1a1922'), largo) * (0.9 + 0.25 * X.Ns[:, 1])[:, None]
    cor = np.where(escuro[:, None], onix, cor)
    branco = mix(lin('#cfc7b0'), lin('#fff8e0'), 0.4 + 0.3 * escova + 0.3 * largo)
    cor = np.where(metal[:, None], branco, cor)
    cor = np.where(latao[:, None], mix(lin('#b88a2e'), lin('#f0cc72'), escova), cor)
    q_ = quinas(X, 0.0008); friso = quinas(X, 0.0013) * escuro
    cor = mix(cor, lin('#f2c14a'), friso * 0.9)                           # o friso de ouro no ônix
    cor = mix(cor, lin('#fff6c8'), q_ * 0.6)
    eh_ouro = ~escuro | (friso > 0.4)
    rug = np.where(eh_ouro, 0.14 + 0.08 * escova + 0.3 * traco + 0.22 * fundo, 0.08 + 0.06 * largo)
    met = np.where(eh_ouro, 1.0, 0.25)
    emis = cor * (0.10 * eh_ouro)[:, None] + lin('#ffd060')[None, :] * (q_ * 0.10 * eh_ouro)[:, None]     # o ouro não apaga na sombra
    alt = -0.00020 * traco - 0.00004 * fundo + 0.000008 * escova * eh_ouro
    return cor, emis, rug, met, alt


def diamante(X):
    """AR-15 Diamante (lendária): cristal lapidado — facetas grandes, cada uma virada um pouco para um lado (o reflexo
    muda de faceta em faceta) e de um tom de gelo diferente, a aresta entre elas fina e clara, um fogo de cores fraco
    dentro; o que era preto é safira lapidada do mesmo jeito."""
    corpo, metal, latao, escuro = _ar15(X); n = X.n
    cel = 0.021
    F1, F2, ID, C = worley(X.P / cel, s=621)
    aresta = 1 - suave(0.010, 0.045, F2 - F1)
    # a faceta: um plano inclinado sorteado (o relevo) e um tom
    ang = ID * 2 * np.pi * 7.0; incl = np.stack([np.cos(ang), np.sin(ang * 1.7), np.sin(ang)], 1)
    rampa = ((X.P / cel - C) * incl).sum(1)                                # −1..1 dentro da faceta
    tom = _h(np.floor(ID * 4099), s=624)
    gelo = mix(mix(lin('#5fb4ee'), lin('#bfe6ff'), suave(0.0, 0.5, tom)), lin('#ffffff'), suave(0.45, 1.0, tom))
    gelo = mix(gelo, lin('#cdbcff'), suave(0.8, 0.95, _h(np.floor(ID * 997), s=622)) * 0.5)
    gelo = gelo * (0.84 + 0.26 * rampa)[:, None]
    # o fogo: um arco-íris fraco que muda com a faceta e com o lado para onde ela olha
    fase = ID * 6.0 + X.Ns[:, 0] * 2.0 + X.Ns[:, 1] * 1.3 + rampa * 0.8
    fogo = 0.5 + 0.5 * np.stack([np.cos(fase * 2 * np.pi), np.cos(fase * 2 * np.pi + 2.094), np.cos(fase * 2 * np.pi + 4.188)], 1)
    cor = mix(gelo, fogo, 0.10)
    safira = mix(mix(lin('#04102c'), lin('#0f3f9c'), suave(0.0, 0.6, tom)), lin('#3f8cf0'), suave(0.6, 1.0, tom)) * (0.8 + 0.35 * rampa)[:, None]
    cor = np.where(escuro[:, None], mix(safira, fogo, 0.03), cor)
    cor = np.where(metal[:, None], mix(lin('#dfe8f2'), lin('#ffffff'), tom), cor)
    cor = np.where(latao[:, None], mix(lin('#9fc4e8'), lin('#e8f4ff'), tom), cor)
    cor = mix(cor, np.where(escuro[:, None], lin('#9fd0ff'), lin('#ffffff')), aresta * 0.6)
    q_ = quinas(X, 0.0008); cor = mix(cor, lin('#ffffff'), q_ * 0.7)
    # as cintilações: uma estrela de quatro pontas em algumas facetas
    S1, _, SID, SC = worley(X.P / 0.008, s=623)
    v = X.P / 0.008 - SC; e1 = np.abs(v @ np.array([0.0, 0.7071, 0.7071])); e2 = np.abs(v @ np.array([0.7071, 0.5, -0.5]))
    estrela = np.maximum(1 - suave(0.0, 0.07, np.minimum(e1, e2)) , 1 - suave(0.04, 0.16, S1)) * (1 - suave(0.12, 0.42, S1))
    cint = (SID > 0.93) * estrela
    cor = mix(cor, lin('#ffffff'), cint)
    emis = lin('#dff3ff')[None, :] * (0.16 * aresta * ~escuro + 0.9 * cint + 0.25 * q_)[:, None] + lin('#3f8cff')[None, :] * (0.25 * aresta * escuro)[:, None]
    rug = np.where(aresta > 0.5, 0.2, 0.04 + 0.05 * tom)
    alt = 0.0006 * rampa * (1 - aresta)                                    # a faceta inclinada
    return cor, emis, rug, np.full(n, 0.6), alt


def lava(X):
    """AR-15 Lava (épica): placas de basalto com a lava acesa nas rachaduras (amarela no meio, laranja, vermelho na beira)."""
    corpo, metal, latao, escuro = _ar15(X); n = X.n
    F1, F2, ID, _ = worley(X.P / 0.023 + 0.35 * fbm(X.P * 60, 3, s=631)[:, None], s=632)
    g = F2 - F1
    racha = 1 - suave(0.02, 0.11, g); quente = 1 - suave(0.0, 0.035, g); halo = 1 - suave(0.05, 0.3, g)
    grao = fbm(X.P * 500, 3, s=633)
    rocha = mix(lin('#0e0a09'), lin('#3a2c26'), 0.2 + 0.5 * ID + 0.3 * (grao - 0.5)) * (0.9 + 0.2 * X.Ns[:, 1])[:, None]
    rocha = np.where(metal[:, None], mix(lin('#3b2410'), lin('#9a6a2c'), ID), rocha)
    pulso = suave(0.3, 0.75, fbm(X.P * 14, 3, s=634))                      # a lava não acende por igual
    fogo = mix(mix(lin('#7a0f02'), lin('#ff5a10'), suave(0.0, 0.6, quente + 0.4 * racha)), lin('#ffe27a'), quente)
    cor = mix(rocha, fogo, racha * (0.55 + 0.45 * pulso))
    cor = cor + lin('#ff3a08')[None, :] * (halo * 0.10 * pulso)[:, None]
    q_ = quinas(X, 0.0008); cor = mix(cor, lin('#5a463c'), q_ * 0.5 * (1 - racha))
    emis = fogo * (racha * (0.35 + 0.65 * pulso))[:, None] + lin('#ff3a08')[None, :] * (halo * 0.12 * pulso)[:, None]
    alt = 0.00045 * suave(0.0, 0.16, g) + 0.00004 * grao                   # a placa mais alta que a rachadura
    return cor, emis, np.where(racha > 0.5, 0.35, 0.78 + 0.12 * grao), np.full(n, 0.05), alt


PIXEL_BLOCO = float(os.environ.get('PIXEL_BLOCO', 2.6))      # cm; era 1,3 (Jhon, 24/11: "deve ser bem mais pixelada")


def pixel(X):
    """AR-15 8 Bit (épica): blocos de ``PIXEL_BLOCO`` cm, a luz em três degraus e contorno preto grosso — guarda-mão,
    coronha, carregador, caixa e cano laranja (os dois últimos eram pretos), o silenciador azul, punho creme, as peças
    pequenas amarelas. Era de blocos de 1,3 cm
    com contorno fino em cada quina do modelo, e de longe parecia um desenho sombreado, não pixel art (Jhon, 24/11, com
    uma AK em pixel art de referência: "a arma 8bit deve ser bem mais pixelada, esse é o estilo dela"): os blocos
    dobraram, um em cada três troca de tom (o "pontilhado" da pixel art) e o contorno ficou 2,5 vezes mais grosso."""
    corpo, metal, latao, escuro = _ar15(X); n = X.n
    y, z, x = X.P[:, 2] * 100, X.P[:, 1] * 100, -X.P[:, 0] * 100
    tam = PIXEL_BLOCO; qy, qz, qx = np.floor(y / tam), np.floor(z / tam), np.floor(x / tam)
    sorteio = _h(qy, qz, qx, s=641)
    tons = dict(azul=('#123a8c', '#2368d8', '#53a2ff'), laranja=('#8f3410', '#d4501c', '#f0702e'), creme=('#b8730f', '#f0a92e', '#ffd06b'), preto=('#141414', '#2a2a2a', '#454545'), amarelo=('#a88600', '#f2cf1d', '#fff27a'))
    silenciador = y < -32; guarda = (y >= -32) & (y < -6); coronha = y >= 13; punho = (y >= 0) & (y < 13) & (z < -3.5)
    laranjas = (guarda | coronha | latao) & ~metal; cremes = punho & ~metal & ~latao
    degrau = np.where(X.N[:, 1] > 0.3, 2, np.where(X.N[:, 1] < -0.3, 0, 1)); degrau = np.clip(degrau + (sorteio > 0.80) - (sorteio < 0.14), 0, 2)
    cor = np.zeros((n, 3))
    # Laranja e amarelo (Jhon, 24/11: "a 8bit é laranja e amarelo, sem a parte escura"): a caixa e o cano, que eram
    # pretos, ficam laranja; o preto é só o contorno. E um azul ("coloque um azul na 8bit também, em algum lugar"): o
    # silenciador, a peça grande que não é laranja.
    for k in range(3):
        sel = degrau == k
        cor[sel] = lin(tons['laranja'][k]); cor[sel & cremes] = lin(tons['creme'][k])
        cor[sel & metal & ~silenciador] = lin(tons['amarelo'][k])
        cor[sel & silenciador] = lin(tons['azul'][k])
    cor[~metal & ~cremes & ~silenciador & (X.N[:, 1] > 0.6) & (np.mod(qy, 4) == 0)] = lin('#ffb27a')
    contorno = (X.quina < 0.004) | (X.canto < 0.0025)
    cor = np.where(contorno[:, None], lin('#050505'), cor)
    return cor, np.zeros((n, 3)), np.full(n, 0.9), np.zeros(n)


FLAMES = [
    (-45.0, 1.15, 3.9, 1.4, 1.5, 0.2), (-39.5, 1.15, 3.3, 1.25, 1.2, 1.4), (-34.0, 1.15, 3.7, 1.35, 1.4, 2.3),    # silenciador
    (-27.0, -0.6, 6.3, 2.1, 2.5, 0.6), (-20.5, -0.6, 5.4, 1.8, 2.0, 1.9), (-14.0, -0.6, 6.2, 2.0, 2.4, 0.9),      # guarda-mão
    (-5.5, -4.3, 12.4, 3.9, 5.6, 0.9), (3.0, -4.3, 10.0, 3.2, 4.4, 2.1), (11.0, -4.3, 8.6, 2.8, 3.6, 1.6),        # caixa
]


def _flame(Y, Z, y0, z0, H, W, fase, grow=0.0, eps=0.06):
    """Língua de fogo esguia em S, nascendo em (y0, z0) (cm); a ponta varre para +y (a coronha)."""
    v = (Z - z0) / H; vc = np.clip(v, 0, 1); lean = 0.30 * H
    cen = y0 + lean * vc ** 2.3 - 0.07 * H * np.sin(np.pi * vc * 1.1)
    hw = W * (1 - vc) ** 0.95 * (0.30 + 0.70 * (1 - np.exp(-vc * 9.0))) * (1 + 0.08 * np.sin(6.0 * vc + fase)) + grow
    dentro = np.clip((hw - np.abs(Y - cen)) / eps + 0.5, 0, 1)
    vert = np.clip((v * H + grow) / eps + 0.5, 0, 1) * np.clip(((1 - v) * H + grow * 0.5) / eps + 0.5, 0, 1)
    return dentro * vert, vc


def _hexagonos(u, v, s):
    """Distância ao centro da célula hexagonal mais próxima (duas grades), em células."""
    h = s * 0.8660254
    def dist(du, dv):
        a = (u / s + du) % 1.0 - 0.5; b = (v / (2 * h) + dv) % 1.0 - 0.5
        return np.hypot(a * s, b * 2 * h)
    return np.minimum(dist(0.0, 0.0), dist(0.5, 0.5)) / s


def chamas(X):
    """AR-15 Ultimate (lendária): roxo e índigo com flames acesas de lado (três camadas e contorno escuro), colmeia
    discreta no que é escuro, quina clara. O desenho das flames está em ``FLAMES`` (y ao comprido, z a altura, em cm)."""
    corpo, metal, latao, escuro = _ar15(X); n = X.n
    y, z = X.P[:, 2] * 100, X.P[:, 1] * 100; nx = np.abs(X.N[:, 0])
    tz = suave(-5, 9, z)
    cor = np.zeros((n, 3))
    cor[corpo] = mix(lin('#1b0542'), lin('#4b1fa6'), tz[corpo] * 0.85 + 0.1 * suave(-50, 25, y[corpo]))
    cor[escuro] = mix(lin('#0a0618'), lin('#221247'), 0.25 * tz[escuro] + 0.33 * suave(-49, -40, -y[escuro]))
    cor[metal] = mix(lin('#8a5a12'), lin('#fde68a'), tz[metal]); cor[latao] = mix(lin('#a21caf'), lin('#f0abfc'), tz[latao])
    cor = cor * (0.92 + 0.14 * X.Ns[:, 1])[:, None]
    lado = suave(0.35, 0.7, nx)
    colmeia = suave(0.40, 0.48, _hexagonos(y, z, 1.5)) * lado * (escuro | metal)
    cor = mix(cor, lin('#7c3aed'), 0.2 * colmeia)
    portao = suave(0.30, 0.62, nx)
    f_out, f_mid, f_in, f_edge, f_halo, fa = (np.zeros(n) for _ in range(6)); lista = []
    for i, (y0, z0, H, W, lean, ph) in enumerate(FLAMES):
        if i >= 3:
            lista.append((y0 - 1.15 * W, z0, H * 0.50, W * 0.55, lean * 0.5, ph + 1)); lista.append((y0 + 1.2 * W, z0, H * 0.6, W * 0.6, lean * 0.6, ph + 2))
        lista.append((y0, z0, H, W, lean, ph))
    for (y0, z0, H, W, lean, ph) in lista:
        mo, a_ = _flame(y, z, y0, z0, H, W, ph); me, _ = _flame(y, z, y0, z0, H, W, ph, grow=0.26); mh, _ = _flame(y, z, y0, z0, H, W, ph, grow=0.7, eps=0.6)
        mm, _ = _flame(y, z, y0 + 0.10 * lean, z0 + 0.02 * H, H * 0.72, W * 0.62, ph + 0.5); mi, _ = _flame(y, z, y0 + 0.18 * lean, z0 + 0.04 * H, H * 0.45, W * 0.34, ph + 1.0)
        fa = np.where(mo > 0.5, a_, fa); k = mo > 0.02
        f_out = np.where(k, np.maximum(f_out * (1 - mo), mo), f_out); f_mid = np.where(k, mm, f_mid); f_in = np.where(k, mi, f_in)
        f_edge = np.maximum(f_edge, me); f_halo = np.maximum(f_halo, mh)
    f_out, f_edge, f_mid, f_in, f_halo = (f * portao for f in (f_out, f_edge, f_mid, f_in, f_halo))
    brilho = lin('#c026d3')
    cor = mix(cor, brilho, 0.35 * f_halo)
    cor = mix(cor, lin('#0a0414'), np.clip(f_edge - f_out, 0, 1) * 0.95)
    c_out = mix(lin('#7a1fe0'), lin('#f03cff'), suave(0.0, 0.9, fa)); c_mid = mix(lin('#ff5ff0'), lin('#ffd6fb'), fa); c_in = mix(lin('#f5d0fe'), lin('#ffffff'), fa)
    for f, c in ((f_out, c_out), (f_mid, c_mid), (f_in, c_in)): cor = mix(cor, c, f)
    rim = quinas(X, 0.0022); cor_rim = np.where(escuro[:, None], lin('#8b5cf6'), lin('#e9d5ff'))
    ra = rim * np.where(escuro, 0.55, 0.8) * (1 - 0.85 * f_out)
    cor = mix(cor, cor_rim, ra)
    emis = brilho[None, :] * (0.10 * f_halo)[:, None]
    for f, c, forca in ((f_out, c_out, 0.85), (f_mid, c_mid, 1.0), (f_in, c_in, 1.0)): emis = mix(emis, c * forca, f)
    emis = (emis + cor_rim * (ra * 0.30 * (1 - f_out))[:, None]) * 0.65
    fogo = np.clip(f_out + f_mid, 0, 1)
    return cor, emis, np.where(fogo > 0.3, 0.22, 0.34), np.where(metal | latao, 0.9, 0.55), 0.00012 * f_out


ESTILOS = dict(ucp_fabrica=ucp_fabrica, ar15_fabrica=ar15_fabrica, sks_fabrica=sks_fabrica, timberwolf_fabrica=timberwolf_fabrica, mp153_fabrica=mp153_fabrica, agua_fabrica=agua_fabrica, aco=aco, granada=granada, granada_carbono=granada_carbono, granada_neon=granada_neon, granada_magma=granada_magma, granada_ouro=granada_ouro, fabrica=fabrica, circuito=circuito, dragao=dragao, tigre=tigre, imperial=imperial, artico=artico, galaxia=galaxia,
               carbono=carbono, tempestade=tempestade, cobra=cobra, fenix=fenix, damasco=damasco, obsidiana=obsidiana,
               ouro=ouro, diamante=diamante, lava=lava, pixel=pixel, chamas=chamas)


# ---------------------------------------------------------------- gravar
def png(caminho, img):
    """img: L×L×3 (uint8)."""
    def bloco(tipo, dados): return struct.pack('>I', len(dados)) + tipo + dados + struct.pack('>I', zlib.crc32(tipo + dados) & 0xffffffff)
    linhas = b''.join(b'\x00' + img[y].tobytes() for y in range(img.shape[0]))
    dados = b'\x89PNG\r\n\x1a\n' + bloco(b'IHDR', struct.pack('>IIBBBBB', img.shape[1], img.shape[0], 8, 2, 0, 0, 0)) + bloco(b'IDAT', zlib.compress(linhas, 6)) + bloco(b'IEND', b'')
    open(caminho, 'wb').write(dados); return dados


IMPORT = """[remap]

importer="texture"
type="CompressedTexture2D"
{uid}
[params]

compress/mode=2
compress/high_quality={alta}
compress/normal_map={relevo}
mipmaps/generate=true
detect_3d/compress_to=0
"""


def importacao(caminho, relevo=False, alta=True):
    """O ``.import`` da textura: comprimida na placa com a compressão boa (a comum deixa o degradê do ouro em quadradinhos
    — era parte do "pixelado"), com mipmaps (a arma longe não cintila). É o mínimo: o Godot completa o resto e, por
    faltarem os caminhos de destino, importa de novo. O uid de antes fica."""
    imp = caminho + '.import'; uid = ''
    if os.path.exists(imp):
        for linha in open(imp, encoding='utf-8'):
            if linha.startswith('uid='): uid = linha
    with open(imp, 'w', encoding='utf-8') as fh:
        fh.write(IMPORT.format(uid=uid, alta='true' if alta else 'false', relevo=1 if relevo else 0))


def pecas_de(base):
    """[(arquivo, nó, malha)] da arma de origem, no espaço do punho (m). O AR-15 é o do Jhon (``dados/ar15.npz``: as
    peças e a paleta dele, guardadas de ``assets/armas/ar15`` antes de ganharem o UV novo)."""
    if base in formas_mao.FORMAS: return formas_mao.FORMAS[base]()          # a faca e a granada redesenhadas (20/11)
    if base != 'ar15': return reais.arma(base)['pecas']
    d = np.load(os.path.join(AQUI, 'dados', 'ar15.npz')); out = []
    for arquivo, no in (('corpo', ''), ('ferrolho', 'Ferrolho'), ('magazine', 'Magazine')):
        pos = d[arquivo + '_pos'].astype(float); fn = np.cross(pos[:, 1] - pos[:, 0], pos[:, 2] - pos[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-20
        out.append((arquivo, no, dict(pos=pos, normal=np.repeat(fn[:, None, :], 3, 1), uv=d[arquivo + '_uv'].astype(float))))
    return out


def cor_da_paleta(at):
    """A cor (linear) que cada triângulo tinha na paleta, e a célula dela."""
    cores = np.array([c for _, c in reais._cores()])
    uv = at.uv0[:, 0]; col = np.clip((uv[:, 0] * reais.LADO).astype(int), 0, reais.LADO - 1); lin_ = np.clip(((1 - uv[:, 1]) * reais.LADO).astype(int), 0, reais.LADO - 1)
    cel = np.clip(lin_ * reais.LADO + col, 0, len(cores) - 1); por_tri = cores[cel]
    return lambda uv, t: (por_tri[t], cel[t])


def cor_das_partes(pecas):
    """Nas peças de ``formas_mao`` não há paleta: o "material" de cada texel é a parte da peça (a lâmina, o cabo, a bola,
    a alavanca… — ``formas_mao.PARTES``) e a cor de antes, um cinza."""
    parte = np.concatenate([m['parte'] for _, _, m in pecas])
    return lambda uv, t: (np.full((len(t), 3), 0.2), parte[t])


def cor_do_ar15(at):
    """O mesmo para o AR-15: a paleta dele (256 px) no meio do UV de cada triângulo."""
    img = np.load(os.path.join(AQUI, 'dados', 'ar15.npz'))['paleta'].astype(float) / 255
    img = np.where(img <= 0.04045, img / 12.92, ((img + 0.055) / 1.055) ** 2.4); H, W = img.shape[:2]
    uv = at.uv0.mean(1); x = np.clip((uv[:, 0] % 1 * W).astype(int), 0, W - 1); y = np.clip(((1 - uv[:, 1] % 1) * H).astype(int), 0, H - 1)
    por_tri = img[y, x]; cel = y * W + x
    return lambda uv, t: (por_tri[t], cel[t])


def cor_da_faca():
    from PIL import Image
    img = np.asarray(Image.open(os.path.join(AQUI, 'dados', 'knifeColor.jpg')).convert('RGB'), float) / 255
    img = np.where(img <= 0.04045, img / 12.92, ((img + 0.055) / 1.055) ** 2.4); H, W = img.shape[:2]
    def f(uv, t):
        x = np.clip((uv[:, 0] % 1) * W, 0, W - 1).astype(int); y = np.clip((1 - uv[:, 1] % 1) * H, 0, H - 1).astype(int)
        return img[y, x], np.zeros(len(t), int)
    return f


def _vazar(img, cheio, passos=8):
    """Espalha a cor das cartas para os texels vazios em volta (o mipmap e o filtro não puxam preto para a borda)."""
    img = img.copy(); cheio = cheio.copy()
    for _ in range(passos):
        soma = np.zeros_like(img); n = np.zeros(cheio.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            c = np.roll(cheio, (dy, dx), (0, 1)); soma += np.roll(img, (dy, dx), (0, 1)) * c[..., None]; n += c
        novo = ~cheio & (n > 0); img[novo] = soma[novo] / n[novo][:, None]; cheio |= novo
    return img


def pintar(at, estilo, cor_base, metal=METAL, plano=False):
    """Roda o desenho em todos os texels (em lotes, para a memória não passar de uns centos de MB) e devolve as quatro
    imagens no tamanho de saída: cor (sRGB), emissão (sRGB), ORM e relevo (lineares), em uint8, e quanto acende.

    Por cima do que o desenho devolve entra o acabamento que é igual em toda arma: o canto fundo escurece (na cor e na
    oclusão) e o relevo arredonda a quina — a normal de cada face vira para a da vizinha perto da aresta —, mais o
    relevo do próprio desenho (``altura``, em metros: a gravação, a faceta, o veio)."""
    L = at.tamanho; Ls = at.saida; ss = at.amostras; n = len(at.cheio)
    saida = (at.cheio // L // ss) * Ls + (at.cheio % L) // ss
    peso = np.bincount(saida, minlength=Ls * Ls).astype(np.float32)
    def somar(dest, v, parte):
        for k in range(v.shape[1]): dest[:, k] += np.bincount(saida[parte], weights=v[:, k], minlength=Ls * Ls)
    cor_s, emis_s, orm_s, nrm_s = (np.zeros((Ls * Ls, 3)) for _ in range(4))
    H = np.zeros(L * L, np.float32); acende = 0
    for a in range(0, n, LOTE):
        parte = slice(a, min(a + LOTE, n)); X = Texels(at, cor_base, parte)
        cor, emis, rug, met, *resto = estilo(X)
        if resto: H[at.cheio[parte]] = resto[0]
        fundo = np.exp(-(X.canto / 0.0013) ** 2)                               # o canto fundo
        if not plano: cor = cor * ((1 - 0.42 * fundo) * (1 - 0.16 * np.exp(-X.canto / 0.0035)))[:, None]
        oclusao = 1 - 0.6 * np.exp(-X.canto / 0.002)
        somar(cor_s, np.clip(cor, 0, 1), parte); somar(emis_s, np.clip(emis, 0, 1), parte)
        somar(orm_s, np.stack([oclusao, np.clip(rug, 0.03, 1), np.clip(np.asarray(met, float) * metal, 0, 1)], 1), parte)
        acende += int((emis.max(1) > 0.05).sum())
    # o relevo: a inclinação da altura, medida na imagem (só entre texels da mesma carta)
    Himg = H.reshape(L, L); carta = np.where(at.tri >= 0, at.carta[np.maximum(at.tri, 0)], -1).reshape(L, L)
    def inclinacao(eixo):
        soma = np.zeros((L, L), np.float32); cont = np.zeros((L, L), np.float32)
        for passo in (1, -1):
            igual = np.roll(carta, -passo, eixo) == carta
            soma += np.where(igual, (np.roll(Himg, -passo, eixo) - Himg) * passo, 0); cont += igual
        return (soma / np.maximum(cont, 1)).ravel()
    gx = inclinacao(1) * at.escala; gy = inclinacao(0) * at.escala; del Himg, carta
    for a in range(0, n, LOTE):
        parte = slice(a, min(a + LOTE, n)); c = at.cheio[parte]; t = at.tri[c]; b = at.bary[parte].astype(float)
        Ns = (b[:, :, None] * at.vn[t]).sum(1); Ns /= np.linalg.norm(Ns, axis=1, keepdims=True) + 1e-20
        Tg = at.Tu[t] - Ns * (Ns * at.Tu[t]).sum(1, keepdims=True); Tg /= np.linalg.norm(Tg, axis=1, keepdims=True) + 1e-20
        Bt = np.cross(Ns, Tg); Bt *= np.sign((Bt * at.Tv[t]).sum(1, keepdims=True) + 1e-20)
        wq = 0.5 * (1 - np.clip(at.d_quina[parte] / BISEL, 0, 1)) ** 2; wc = 0.5 * (1 - np.clip(at.d_canto[parte] / FILETE, 0, 1)) ** 2
        N3 = Ns + wq[:, None] * (at.viz_quina[parte] - Ns) + wc[:, None] * (at.viz_canto[parte] - Ns)
        N3 /= np.linalg.norm(N3, axis=1, keepdims=True) + 1e-20
        nt = np.stack([(N3 * Tg).sum(1) - gx[c], (N3 * Bt).sum(1) + gy[c], np.maximum((N3 * Ns).sum(1), 0.05)], 1)
        nt /= np.linalg.norm(nt, axis=1, keepdims=True)
        somar(nrm_s, nt, parte)
    cheio = (peso > 0).reshape(Ls, Ls); p = np.maximum(peso, 1)[:, None]
    def imagem(soma, como):
        v = (soma / p).reshape(Ls, Ls, 3).astype(np.float32)
        if como == 'relevo':
            v[~cheio] = (0, 0, 1); v = _vazar(v, cheio); v /= np.linalg.norm(v, axis=2, keepdims=True) + 1e-12; v = v * 0.5 + 0.5
        else:
            v = _vazar(v, cheio)
            if como == 'cor': v = srgb(v)
        return np.round(np.clip(v, 0, 1) * 255).astype(np.uint8)
    return dict(D=imagem(cor_s, 'cor'), E=imagem(emis_s, 'cor'), ORM=imagem(orm_s, 'dado'), N=imagem(nrm_s, 'relevo')), acende / max(n, 1)


def fazer(id_, tamanho=None, amostras=None):
    P_ = PELES[id_]; base = P_['base']; L = tamanho or P_['tamanho']; ss = amostras or P_.get('amostras', AMOSTRAS)
    print(f"  {id_} ({P_['nome']}, {P_['estilo']}):")
    pecas = pecas_de(base)
    at = Atlas(pecas, L, ss)
    cor_base = cor_das_partes(pecas) if base in formas_mao.FORMAS else cor_do_ar15(at) if base == 'ar15' else cor_da_paleta(at)
    imagens, acende = pintar(at, ESTILOS[P_['estilo']], cor_base, P_.get('metal', METAL), P_.get('plano', False))
    pasta = os.path.join(ARMAS, id_); os.makedirs(pasta, exist_ok=True)
    nome = P_.get('textura') or 'T_' + ''.join(p.capitalize() for p in id_.split('_'))
    for k, img in imagens.items():
        caminho = os.path.join(pasta, f'{nome}_{k}.png'); png(caminho, img); importacao(caminho, relevo=k == 'N')
    print(f"    texturas: {nome}_D, _E, _ORM e _N ({L} px); acende {acende:.1%} da pele")
    # as peças no mundo: a mesma malha, com o UV novo e as normais lisas
    fichas = json.load(open(os.path.join(ARMAS, 'armas.json'), encoding='utf-8'))
    entrada = json.loads(json.dumps(fichas['armas'][base])); partes = []; k = 0
    # (a pele herda o 'externo' da arma de origem: tools/gerar_armas.py guarda as fichas externas quando refaz o armas.json)
    for velho in os.listdir(pasta):
        if velho.endswith('.obj') and id_ != base:
            try: os.remove(os.path.join(pasta, velho))
            except OSError: pass                      # sem permissão de apagar (a pasta ligada ao Claude): o arquivo de mesmo nome é regravado logo abaixo
    for arquivo, no, m in pecas:
        n = len(m['pos']); m = dict(pos=m['pos'], normal=at.vn[k:k + n], uv=at.uv[k:k + n]); k += n
        if base == 'faca':
            # no mundo a faca fica de pé na mão (a antiga: lâmina para +Y, o pomo em y = −8,4 cm); a nova tem a lâmina para −Z
            G = np.array([[1.0, 0, 0], [0, 0, -1], [0, 1, 0]]); pos = m['pos'] @ G.T; pos[..., 1] += -0.084 - pos[..., 1].min()
            m = dict(pos=pos, normal=m['normal'] @ G.T, uv=m['uv'])
        nomeobj = f'{arquivo}_{id_}.obj'; reais._obj(os.path.join(pasta, nomeobj), m)
        partes.append(dict(malha=f'res://src/assets/armas/{id_}/{nomeobj}', material=f'res://src/assets/armas/{id_}/{nome}_D.png', no=no))
    entrada['partes'] = partes; fichas['armas'][id_] = entrada
    if id_ == base:                                   # as peças de paleta de ``reais.py`` deram lugar a estas: não ficam na pasta
        for velho in os.listdir(pasta):
            if velho.endswith(('.obj', '.obj.import')) and f'_{id_}.obj' not in velho: os.remove(os.path.join(pasta, velho))
    json.dump(fichas, open(os.path.join(ARMAS, 'armas.json'), 'w', encoding='utf-8'), indent=1, ensure_ascii=False, sort_keys=True)
    open(os.path.join(ARMAS, 'armas.json'), 'a', encoding='utf-8').write('\n')
    # a primeira pessoa: o conjunto da arma de origem com o UV, as normais e o material novos
    na_mao(id_, base, pecas, at, nome)
    return at


def _sopa_do_ar15(E, pecas):
    """O ``ar15.glb`` do Jhon tem o fuzil com vértices divididos entre os triângulos; as outras armas (``conjuntos.py``)
    têm três vértices por triângulo, na ordem das peças. Aqui o fuzil e o carregador dele passam a ser assim também:
    os triângulos das peças de ``assets/armas/ar15`` (os mesmos, no espaço do punho), cada um preso ao osso que o
    triângulo de mesmo lugar tinha (o punho, o ferrolho, o gatilho, o carregador)."""
    from esqueleto import ARMA
    j = E.j; Bg, _ = E.ligacao('ik_hand_gun'); M = Bg @ ARMA; Mi = np.linalg.inv(M)
    grupos = dict(fuzil=[m for _, no, m in pecas if no != 'Magazine'], carregador=[m for _, no, m in pecas if no == 'Magazine'])
    for nome, malhas in grupos.items():
        no = [x for x in j['nodes'] if x.get('name') == nome][0]; prim = j['meshes'][no['mesh']]['primitives'][0]
        if 'indices' not in prim: continue
        pos = E.g.acc(prim['attributes']['POSITION']).astype(float); idx = E.g.acc(prim['indices']).reshape(-1, 3).astype(int)
        juntas = E.g.acc(prim['attributes']['JOINTS_0'])[:, 0][idx[:, 0]]
        meio = ((np.c_[pos, np.ones(len(pos))] @ Mi.T)[:, :3])[idx].mean(1)
        P = np.concatenate([m['pos'] for m in malhas]); alvo = P.mean(1); osso = np.zeros(len(P), np.uint8); longe = 0.0
        for a in range(0, len(P), 400):
            d = np.linalg.norm(alvo[a:a + 400, None, :] - meio[None, :, :], axis=2); k = d.argmin(1); osso[a:a + 400] = juntas[k]; longe = max(longe, d.min(1).max())
        if longe > 0.004: raise SystemExit(f"PELE ERRO: o {nome} do ar15.glb não é o de assets/armas/ar15 (triângulo a {longe * 1000:.1f} mm do mais perto)")
        p = P.reshape(-1, 3); J = np.zeros((len(p), 4), np.uint8); J[:, 0] = np.repeat(osso, 3); W = np.zeros((len(p), 4), np.float32); W[:, 0] = 1
        fn = np.zeros((len(p), 3), np.float32); fn[:, 2] = 1
        novo = {'attributes': {'POSITION': E._cru(((np.c_[p, np.ones(len(p))] @ M.T)[:, :3]).astype(np.float32), 5126, 'VEC3', 34962),
                               'NORMAL': E._cru(fn, 5126, 'VEC3', 34962), 'TEXCOORD_0': E._cru(np.zeros((len(p), 2), np.float32), 5126, 'VEC2', 34962),
                               'JOINTS_0': E._cru(J, 5121, 'VEC4', 34962), 'WEIGHTS_0': E._cru(W, 5126, 'VEC4', 34962)}, 'mode': 4}
        if 'material' in prim: novo['material'] = prim['material']
        j['meshes'][no['mesh']] = {'name': nome, 'primitives': [novo]}


def _forma_nova(E, base, pecas):
    """Põe no conjunto a malha de ``formas_mao`` no lugar da antiga. Cada pedaço vai para o osso dele com a matriz que
    levava a peça antiga ao lugar dela na mão (``dados/na_mao.json``, medida no conjunto de ``conjuntos.py`` antes da
    troca: a faca inteira no osso Bolt; na granada, o corpo no Bolt, o pino no Trigger e a argola, já aberta, no
    Magazine). As animações são as mesmas."""
    ficha = json.load(open(os.path.join(AQUI, 'dados', 'na_mao.json'), encoding='utf-8'))[base]; j = E.j
    no = [n for n in j['nodes'] if n.get('name') == ficha['no']][0]; M = {o['osso']: np.array(o['matriz']) for o in ficha['ossos']}
    P, J = [], []
    for arquivo, no_peca, m in pecas:
        osso = np.where(m['parte'] == 4, 'Magazine', 'Trigger') if no_peca == 'Pino' else np.full(len(m['pos']), 'Bolt')
        for nome_osso in ('Bolt', 'Trigger', 'Magazine'):
            if not (osso == nome_osso).any(): continue
            sel = osso == nome_osso; p = m['pos'][sel].reshape(-1, 3); A = M[nome_osso]; _, k = E.ligacao(nome_osso)
            if base == 'faca': p = formas_mao.rolar(p, float(os.environ.get('FACA_GIRO', formas_mao.GIRO_NA_MAO)))
            P.append(p @ A[:, :3].T + A[:, 3]); jj = np.zeros((len(p), 4), np.uint8); jj[:, 0] = k; J.append(jj)
        assert (np.diff((osso == 'Magazine').astype(int)) >= 0).all()          # a argola vem depois do pino: a ordem do atlas é a da malha
    P = np.concatenate(P); J = np.concatenate(J); W = np.zeros((len(P), 4), np.float32); W[:, 0] = 1
    prim = j['meshes'][no['mesh']]['primitives'][0]; prim.pop('indices', None)
    prim['attributes'] = {'POSITION': E._cru(P.astype(np.float32), 5126, 'VEC3', 34962), 'JOINTS_0': E._cru(J, 5121, 'VEC4', 34962), 'WEIGHTS_0': E._cru(W, 5126, 'VEC4', 34962)}
    j['meshes'][no['mesh']]['primitives'] = [prim]


def na_mao(id_, base, pecas, at, nome):
    import shutil
    from esqueleto import Esqueleto
    origem = os.path.join(FP, base + '.glb'); destino = os.path.join(FP, id_ + '.glb')
    if id_ != base: shutil.copy(origem, destino)
    E = Esqueleto(destino); j = E.j
    if base == 'ar15': _sopa_do_ar15(E, pecas)
    if base in formas_mao.FORMAS: _forma_nova(E, base, pecas)
    # as texturas não vão dentro do .glb: ele aponta para as de assets/armas/<id>/ (as mesmas da arma no mundo — uma
    # cópia só no projeto, com a mesma importação)
    def textura(sufixo):
        j.setdefault('images', []).append({'uri': f'../{id_}/{nome}_{sufixo}.png', 'name': f'{nome}_{sufixo}'})
        j.setdefault('samplers', []).append({'magFilter': 9729, 'minFilter': 9987, 'wrapS': 33071, 'wrapT': 33071})
        j.setdefault('textures', []).append({'sampler': len(j['samplers']) - 1, 'source': len(j['images']) - 1})
        return len(j['textures']) - 1
    orm = textura('ORM')
    j['materials'].append({'name': id_, 'pbrMetallicRoughness': {'baseColorTexture': {'index': textura('D')}, 'metallicRoughnessTexture': {'index': orm},
                                                                'metallicFactor': 1.0, 'roughnessFactor': 1.0},
                           'normalTexture': {'index': textura('N')}, 'occlusionTexture': {'index': orm},
                           'emissiveTexture': {'index': textura('E')}, 'emissiveFactor': [1.0, 1.0, 1.0]})
    mat = len(j['materials']) - 1
    # os triângulos de cada malha, na ordem em que conjuntos.abrir pôs as peças: o fuzil (tudo menos o carregador) e o carregador
    k = 0; por_no = {'corpo': [], 'carregador': []}
    for arquivo, no, m in pecas:
        n = len(m['pos']); por_no['carregador' if no == 'Magazine' else 'corpo'].append(np.arange(k, k + n)); k += n
    trocados = 0
    for no in j['nodes']:
        if 'mesh' not in no or no.get('name') == 'bracos': continue
        tris = por_no['carregador' if no.get('name') == 'carregador' else 'corpo']
        for p in j['meshes'][no['mesh']]['primitives']:
            pos = E.g.acc(p['attributes']['POSITION']).astype(float).reshape(-1, 3, 3)
            if not tris or len(np.concatenate(tris)) != len(pos):
                raise SystemExit(f"PELE ERRO: {id_}: a malha {no.get('name')} tem {len(pos)} triângulos, o atlas {len(np.concatenate(tris)) if tris else 0}")
            t = np.concatenate(tris)
            uv = at.uv[t].copy(); uv[..., 1] = 1 - uv[..., 1]                                    # o v do glTF é de cima para baixo
            # as normais lisas, no espaço da malha: a mesma conta do atlas (os leques de faces), com as faces daqui
            fn = np.cross(pos[:, 1] - pos[:, 0], pos[:, 2] - pos[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-20
            leque = at.leque[t]; _, lq = np.unique(leque, return_inverse=True); lq = lq.reshape(-1)
            soma = np.zeros((lq.max() + 1, 3)); np.add.at(soma, lq, np.repeat(fn, 3, axis=0) * at.peso_canto[t].reshape(-1, 1))
            vn = soma[lq]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-20
            # a tangente: para onde o u cresce na face; o sinal diz para que lado fica o "para cima" da textura
            d1 = pos[:, 1] - pos[:, 0]; d2 = pos[:, 2] - pos[:, 0]; u1 = uv[:, 1] - uv[:, 0]; u2 = uv[:, 2] - uv[:, 0]
            det = u1[:, 0] * u2[:, 1] - u2[:, 0] * u1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)
            Tf = (d1 * u2[:, [1]] - d2 * u1[:, [1]]) / det[:, None]; Bf = -(d2 * u1[:, [0]] - d1 * u2[:, [0]]) / det[:, None]
            Tc = np.repeat(Tf, 3, axis=0); Tc = Tc - vn * (vn * Tc).sum(1, keepdims=True); mod = np.linalg.norm(Tc, axis=1, keepdims=True)
            Tc = np.where(mod > 1e-9, Tc / np.maximum(mod, 1e-20), np.cross(vn, [0.0, 1.0, 0.0]) + 1e-6)
            Tc /= np.linalg.norm(Tc, axis=1, keepdims=True) + 1e-20
            w = np.where((np.cross(vn, Tc) * np.repeat(Bf, 3, axis=0)).sum(1) < 0, -1.0, 1.0)
            p['attributes']['TEXCOORD_0'] = E._cru(uv.reshape(-1, 2).astype(np.float32), 5126, 'VEC2', 34962)
            p['attributes']['NORMAL'] = E._cru(vn.astype(np.float32), 5126, 'VEC3', 34962)
            p['attributes']['TANGENT'] = E._cru(np.c_[Tc, w].astype(np.float32), 5126, 'VEC4', 34962)
            for sobra in ('COLOR_0', 'COLOR_1'): p['attributes'].pop(sobra, None)
            p['material'] = mat; trocados += 1
    E.podar(); E.salvar()
    print(f"    primeira pessoa: fp/{id_}.glb ({trocados} malhas com o UV, as normais e o material novos)")


def reaplicar(bases):
    """Depois de ``conjuntos.py`` refazer o conjunto de uma arma (com a malha e a paleta de antes), devolve a ele o UV, as
    normais e o material das texturas — e refaz os conjuntos das peles dela, que são cópias dele. Não redesenha textura
    nenhuma: só o atlas é recalculado (segundos por arma). Arma que ainda não tem as texturas (nunca passou por
    ``fazer``) fica como está."""
    ids = [i for i, p in PELES.items() if p['base'] in bases]
    ids.sort(key=lambda i: (PELES[i]['base'] != i, list(PELES).index(i)))
    feitos = []
    for id_ in ids:
        P_ = PELES[id_]; base = P_['base']; nome = P_.get('textura') or 'T_' + ''.join(p.capitalize() for p in id_.split('_'))
        if not os.path.exists(os.path.join(ARMAS, id_, f'{nome}_D.png')) or not os.path.exists(os.path.join(FP, base + '.glb')): continue
        pecas = pecas_de(base); at = Atlas(pecas, P_['tamanho'], P_.get('amostras', AMOSTRAS)); na_mao(id_, base, pecas, at, nome); feitos.append(id_)
    ficha_fp(feitos)
    return feitos


def ficha_fp(ids):
    """As entradas ``<id>`` de ``fp/bracos.json``: a da arma de origem, com o arquivo novo."""
    caminho = os.path.join(FP, 'bracos.json'); d = json.load(open(caminho, encoding='utf-8'))
    for id_ in ids:
        base = PELES[id_]['base']
        if id_ == base: continue
        chave = [k for k, v in d.items() if base in v.get('armas', [])][0]
        e = json.loads(json.dumps(d[chave])); e['armas'] = [id_]; e['arquivo'] = f'res://src/assets/armas/fp/{id_}.glb'; d[id_] = e
    json.dump(d, open(caminho, 'w', encoding='utf-8'), indent=1, ensure_ascii=False, sort_keys=True); open(caminho, 'a', encoding='utf-8').write('\n')


if __name__ == '__main__':
    args = sys.argv[1:]; tam = am = None
    if '--tamanho' in args: i = args.index('--tamanho'); tam = int(args[i + 1]); del args[i:i + 2]
    if '--amostras' in args: i = args.index('--amostras'); am = int(args[i + 1]); del args[i:i + 2]
    # as armas de origem primeiro: a pele parte do conjunto da arma dela
    ids = sorted(args or list(PELES), key=lambda i: (PELES[i]['base'] != i, list(PELES).index(i)))
    for id_ in ids: fazer(id_, tam, am)
    ficha_fp(ids)
