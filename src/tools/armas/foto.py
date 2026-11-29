#!/usr/bin/env python3
"""
A foto de uma arma **sem abrir janela** (28/11): o modelo do mundo (``assets/armas/armas.json``: as peças e as texturas de
``peles.py``) desenhado por programa, na mesma pose, câmera e luzes de ``scripts/tools/WeaponPhotos.cs`` — de perfil, o cano
para a direita, câmera ortogonal um pouco de cima e de trás, três luzes de estúdio e um céu claro —, em fundo transparente.

    python3 src/tools/armas/foto.py ucp [sks ...]                 # grava src/assets/ui/armas/<id>.png (768×384)
    python3 src/tools/armas/foto.py --lado-a-lado saida.png ucp deagle   # as armas dadas, uma embaixo da outra, na mesma luz

Para que serve: (1) a foto da loja de uma arma nova quando não dá para rodar o ``fotos_armas.tscn`` (ele pede vídeo: a
janela do jogo toma o teclado e o mouse de quem está no computador) — **provisória**: quando der, rode o
``fotos_armas.tscn`` e a foto do Godot fica no lugar; (2) conferir a textura de uma arma ao lado de outra, na mesma luz.

Não é o renderizador do Godot: a cor, a aspereza, o metal e o relevo entram numa conta simples (difuso, brilho e o
reflexo do céu), sem sombra de uma peça na outra. Serve para ver o material e o desenho, não o brilho exato.

Precisa de numpy e Pillow.
"""
import json, os, sys
import numpy as np
from PIL import Image

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))
ARMAS = os.path.join(RAIZ, 'src', 'assets', 'armas')
SAIDA = os.path.join(RAIZ, 'src', 'assets', 'ui', 'armas')
W, H, SS = 768, 384, 3

# as luzes do WeaponPhotos: (giro x, giro y em graus, energia, cor)
LUZES = (((-48, -28), 2.4, (1.0, 0.97, 0.92)), ((20, -150), 0.7, (0.8, 0.88, 1.0)), ((-30, 165), 1.5, (1.0, 1.0, 1.0)))
CEU_ALTO, CEU_HORIZONTE, CHAO = np.array((0.82, 0.86, 0.92)), np.array((0.95, 0.95, 0.96)), np.array((0.32, 0.34, 0.38))
OLHO = np.array((2.6, 0.42, 0.5))


def _res(caminho): return os.path.join(RAIZ, caminho.replace('res://', ''))


def _obj(caminho):
    """(pos n×3×3, uv n×3×2, normal n×3×3) de um .obj de triângulos soltos (os de ``reais._obj``)."""
    v, vt, vn, f = [], [], [], []
    for l in open(caminho):
        p = l.split()
        if not p: continue
        if p[0] == 'v': v.append([float(x) for x in p[1:4]])
        elif p[0] == 'vt': vt.append([float(x) for x in p[1:3]])
        elif p[0] == 'vn': vn.append([float(x) for x in p[1:4]])
        elif p[0] == 'f': f.append([[int(x) - 1 for x in q.split('/')] for q in p[1:4]])
    v, vt, vn, f = np.array(v), np.array(vt), np.array(vn), np.array(f)
    return v[f[:, :, 0]], vt[f[:, :, 1]], vn[f[:, :, 2]]


def _lin(img): return np.where(img <= 0.04045, img / 12.92, ((img + 0.055) / 1.055) ** 2.4)


def _textura(caminho, linear=False):
    if not os.path.exists(caminho): return None
    a = np.asarray(Image.open(caminho).convert('RGB'), float) / 255
    return a if linear else _lin(a)


def _amostra(tex, uv):
    h, w = tex.shape[:2]; x = np.clip(uv[:, 0] % 1.0 * w, 0, w - 1.001); y = np.clip((1 - uv[:, 1] % 1.0) * h, 0, h - 1.001)
    x0, y0 = x.astype(int), y.astype(int); fx, fy = (x - x0)[:, None], (y - y0)[:, None]
    return (tex[y0, x0] * (1 - fx) + tex[y0, x0 + 1] * fx) * (1 - fy) + (tex[y0 + 1, x0] * (1 - fx) + tex[y0 + 1, x0 + 1] * fx) * fy


def _dir(gx, gy):
    """Para onde a luz vai (a DirectionalLight3D aponta para −Z da base dela: Ry(gy)·Rx(gx))."""
    a, b = np.radians(gx), np.radians(gy); d = np.array([0.0, np.sin(a), -np.cos(a)])
    return np.array([d[0] * np.cos(b) + d[2] * np.sin(b), d[1], -d[0] * np.sin(b) + d[2] * np.cos(b)])


def _ceu(d):
    """A cor do céu numa direção (n×3): o alto, o horizonte e o chão."""
    y = d[:, 1:2]; cima = np.clip(y, 0, 1) ** 0.5; baixo = np.clip(-y, 0, 1) ** 0.5
    return np.where(y >= 0, CEU_HORIZONTE + (CEU_ALTO - CEU_HORIZONTE) * cima, CEU_HORIZONTE * 0.75 + (CHAO - CEU_HORIZONTE * 0.75) * baixo)


def desenhar(id_, w=W, h=H, ss=SS):
    """A foto (h×w×4, uint8, RGBA) da arma ``id_``."""
    ficha = json.load(open(os.path.join(ARMAS, 'armas.json'), encoding='utf-8'))['armas'][id_]
    P, UV, N, MAT = [], [], [], []; texs = []
    for parte in ficha['partes']:
        p, uv, n = _obj(_res(parte['malha'])); d = _res(parte['material'])
        if d not in [t[0] for t in texs]:
            texs.append((d, _textura(d), _textura(d.replace('_D.png', '_ORM.png'), True) if d.endswith('_D.png') else None,
                         _textura(d.replace('_D.png', '_N.png'), True) if d.endswith('_D.png') else None))
        P.append(p); UV.append(uv); N.append(n); MAT.append(np.full(len(p), [t[0] for t in texs].index(d)))
    P, UV, N, MAT = np.concatenate(P), np.concatenate(UV), np.concatenate(N), np.concatenate(MAT)
    q = P.reshape(-1, 3); lo, hi = q.min(0), q.max(0); P = P - (lo + hi) / 2; tam = hi - lo
    # a câmera: ortogonal, de OLHO para a origem
    f = -OLHO / np.linalg.norm(OLHO); r = np.cross(f, [0.0, 1.0, 0.0]); r /= np.linalg.norm(r); u = np.cross(r, f)
    lado = max(tam[1] * 1.3, tam[2] * 1.12 / (w / h))                    # a altura do quadro, em metros
    Wp, Hp = w * ss, h * ss; esc = Hp / lado
    X = (P @ r) * esc + Wp / 2; Y = Hp / 2 - (P @ u) * esc; Z = P @ f      # Z cresce para longe da câmera
    zbuf = np.full((Hp, Wp), np.inf); tri_de = np.full((Hp, Wp), -1, int); bar = np.zeros((Hp, Wp, 3), np.float32)
    for k in np.argsort(Z.mean(1)):
        x, y, z = X[k], Y[k], Z[k]; x0, x1 = int(max(np.floor(x.min()), 0)), int(min(np.ceil(x.max()), Wp - 1)); y0, y1 = int(max(np.floor(y.min()), 0)), int(min(np.ceil(y.max()), Hp - 1))
        if x1 < x0 or y1 < y0: continue
        den = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
        if abs(den) < 1e-9: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        a = ((y[1] - y[2]) * (gx - x[2]) + (x[2] - x[1]) * (gy - y[2])) / den; b = ((y[2] - y[0]) * (gx - x[2]) + (x[0] - x[2]) * (gy - y[2])) / den; c = 1 - a - b
        dentro = (a >= -1e-4) & (b >= -1e-4) & (c >= -1e-4); zz = a * z[0] + b * z[1] + c * z[2]
        s = dentro & (zz < zbuf[y0:y1 + 1, x0:x1 + 1])
        if not s.any(): continue
        zbuf[y0:y1 + 1, x0:x1 + 1][s] = zz[s]; tri_de[y0:y1 + 1, x0:x1 + 1][s] = k; bar[y0:y1 + 1, x0:x1 + 1][s] = np.stack([a[s], b[s], c[s]], 1)
    cheio = tri_de >= 0; t = tri_de[cheio]; b = bar[cheio].astype(float)
    uv = (b[:, :, None] * UV[t]).sum(1); n = (b[:, :, None] * N[t]).sum(1); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-20
    cor = np.full((len(t), 3), 0.3); orm = np.tile([1.0, 0.5, 0.3], (len(t), 1))
    # a tangente de cada triângulo (para onde o u cresce), para o relevo
    d1, d2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; u1, u2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]
    det = u1[:, 0] * u2[:, 1] - u2[:, 0] * u1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)
    Tg = (d1 * u2[:, [1]] - d2 * u1[:, [1]]) / det[:, None]; Bt = (d2 * u1[:, [0]] - d1 * u2[:, [0]]) / det[:, None]
    for i, (_, D, ORM, NR) in enumerate(texs):
        s = MAT[t] == i
        if not s.any() or D is None: continue
        cor[s] = _amostra(D, uv[s])
        if ORM is not None: orm[s] = _amostra(ORM, uv[s])
        if NR is not None:
            nt = _amostra(NR, uv[s]) * 2 - 1; tg = Tg[t[s]]; tg = tg - n[s] * (n[s] * tg).sum(1, keepdims=True); tg /= np.linalg.norm(tg, axis=1, keepdims=True) + 1e-20
            bt = np.cross(n[s], tg); bt *= np.sign((bt * Bt[t[s]]).sum(1, keepdims=True) + 1e-20)
            nn = tg * nt[:, [0]] + bt * nt[:, [1]] + n[s] * nt[:, [2]]; n[s] = nn / (np.linalg.norm(nn, axis=1, keepdims=True) + 1e-20)
    n = np.where(((n * -f).sum(1) < 0)[:, None], -n, n)                  # a face de trás (malha de duas faces) olha para a câmera
    ao, rug, met = orm[:, [0]], np.clip(orm[:, [1]], 0.05, 1), orm[:, [2]]; v = -f
    f0 = 0.04 * (1 - met) + cor * met; difuso = cor * (1 - met)
    luz = difuso * _ceu(n) * 1.1 * ao                                        # a luz do céu
    refl = 2 * (n @ v)[:, None] * n - v; fres = f0 + (1 - f0) * (1 - np.clip(n @ v, 0, 1))[:, None] ** 5
    luz += fres * _ceu(refl) * (1 - rug) ** 1.5 * ao * 0.9 + f0 * _ceu(n) * rug * 0.35       # o céu refletido (nítido no liso, espalhado no áspero)
    for (gx, gy), energia, c in LUZES:
        L = -_dir(gx, gy); nl = np.clip(n @ L, 0, 1)[:, None]; hv = L + v; hv /= np.linalg.norm(hv)
        brilho = 2.0 / (rug ** 4 + 1e-4) - 2.0; esp = (brilho + 8) / 25.0 * np.clip(n @ hv, 0, 1)[:, None] ** brilho
        luz += (difuso / np.pi * 2.2 + f0 * esp * 0.35) * nl * energia * np.array(c)
    luz = luz * 0.9; luz = (luz * (2.51 * luz + 0.03)) / (luz * (2.43 * luz + 0.59) + 0.14)       # curva de filme
    srgb = np.where(luz <= 0.0031308, luz * 12.92, 1.055 * np.clip(luz, 0, 1) ** (1 / 2.4) - 0.055)
    img = np.zeros((Hp, Wp, 4)); img[cheio, :3] = np.clip(srgb, 0, 1); img[cheio, 3] = 1.0
    img[..., :3] *= img[..., 3:]                                         # reduz com a cor multiplicada pela opacidade (a borda não escurece)
    pequena = img.reshape(h, ss, w, ss, 4).mean((1, 3)); a = pequena[..., 3:]; pequena[..., :3] = np.where(a > 1e-6, pequena[..., :3] / np.maximum(a, 1e-6), 0)
    return np.round(np.clip(pequena, 0, 1) * 255).astype(np.uint8)


if __name__ == '__main__':
    a = sys.argv[1:]
    if a and a[0] == '--lado-a-lado':
        saida, ids = a[1], a[2:]; folha = Image.new('RGB', (W, H * len(ids)), (46, 50, 60))
        for k, id_ in enumerate(ids):
            im = Image.fromarray(desenhar(id_), 'RGBA'); folha.paste(im, (0, k * H), im)
        folha.save(saida); print(saida)
    else:
        os.makedirs(SAIDA, exist_ok=True)
        for id_ in a:
            Image.fromarray(desenhar(id_), 'RGBA').save(os.path.join(SAIDA, id_ + '.png')); print(os.path.join(SAIDA, id_ + '.png'))
