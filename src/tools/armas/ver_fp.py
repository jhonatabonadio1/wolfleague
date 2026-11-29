"""Conferir a primeira pessoa sem abrir o jogo: o quadro da primeira pessoa como o jogador vê — a arma do conjunto e as mãos do jogo (a pele de
pegada.Pele) na pose de um clipe num instante, com a abertura do conjunto (63,09° na vertical) e o corte da câmera.

    python3 src/tools/armas/ver_fp.py <arquivo.glb> <saida.png> clipe:t [clipe:t ...]   (uma imagem por quadro, lado a lado em grade)
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
sys.path.insert(0, os.path.join(RAIZ, 'src/tools/armas'))
from esqueleto import Esqueleto
from mira import Conjunto
import pegada

W, H = 960, 540
FOV = 63.09; CORTE = 0.015 / 0.45
F = (H / 2) / np.tan(np.radians(FOV / 2))
LUZ = np.array([-0.35, 0.75, 0.55]); LUZ /= np.linalg.norm(LUZ)


def quadro(path, clipe, t, pele, E=None, c=None):
    E = E or Esqueleto(path); c = c or Conjunto(path, limpar=False)
    cl = c.clip(clipe); tris, cores = [], []
    for no, cor in (('fuzil', (150, 156, 168)), ('carregador', (120, 128, 150)), ('faca', (190, 190, 200)), ('granada', (110, 130, 90))):
        if not any(n.get('name') == no and 'mesh' in n for n in c.j['nodes']): continue
        v = c.skinned(cl, no, t).reshape(-1, 3, 3); tris.append(v); cores += [cor] * len(v)
    # a raiz no instante do clipe, e não a do parado: os clipes de mira (``mira.py``) levam o conjunto inteiro pela raiz
    pose = E.pose_do_clipe(clipe, t); P = pele.em(E, pose, c.world(cl, E.raiz_no, t)); T = P[pele.tri]
    lado = np.array([pele.dono[i[0]].endswith('_r') for i in pele.tri])
    tris.append(T); cores += [(196, 150, 120) if r else (176, 134, 108) for r in lado]
    tri = np.concatenate(tris); cores = np.array(cores, float)
    if os.environ.get('VISTA'):                                                       # outra câmera: yaw,pitch em volta de um ponto do olho, a uma distância
        yaw, pitch, px, py, pz, dist = (float(v) for v in os.environ['VISTA'].split(','))
        a, b = np.radians(yaw), np.radians(pitch)
        Ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]); Rx = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
        p0 = np.array([px, py, pz]); tri = (tri - p0) @ (Rx @ Ry).T + np.array([0, 0, -dist])
    img = Image.new('RGB', (W, H), (34, 38, 48)); dr = ImageDraw.Draw(img)
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
    meio = tri.mean(1); vira = (n * meio).sum(1) > 0; n[vira] *= -1               # a face que olha para a câmera
    luz = np.clip(0.35 + 0.65 * (n @ LUZ), 0.15, 1.0)
    ordem = np.argsort(meio[:, 2])                                                   # do mais longe (z mais negativo) ao mais perto
    for k in ordem:
        q = tri[k]
        if (q[:, 2] > -CORTE).any(): continue                                        # o que a câmera corta
        x = W / 2 + F * q[:, 0] / -q[:, 2]; y = H / 2 - F * q[:, 1] / -q[:, 2]
        if x.max() < -50 or x.min() > W + 50 or y.max() < -50 or y.min() > H + 50: continue
        c_ = tuple(int(v) for v in np.clip(cores[k] * luz[k], 0, 255))
        dr.polygon(list(zip(x, y)), fill=c_)
    dr.line([(W / 2 - 8, H / 2), (W / 2 + 8, H / 2)], fill=(255, 80, 80)); dr.line([(W / 2, H / 2 - 8), (W / 2, H / 2 + 8)], fill=(255, 80, 80))
    dr.text((8, 6), f'{os.path.basename(path)}  {clipe} {t:.2f}s', fill=(230, 230, 230))
    return img


if __name__ == '__main__':
    path, saida = sys.argv[1], sys.argv[2]; pedidos = sys.argv[3:]
    pele = pegada.Pele(); E = Esqueleto(path); c = Conjunto(path, limpar=False)
    imgs = []
    for p in pedidos:
        nome, t = p.rsplit(':', 1)
        if nome not in [a['name'] for a in c.j['animations']]: print('sem clipe', nome); continue
        t = min(float(t), E.duracao(nome)); imgs.append(quadro(path, nome, t, pele, E, c))
    cols = 2 if len(imgs) > 1 else 1; rows = (len(imgs) + cols - 1) // cols
    folha = Image.new('RGB', (W * cols, H * rows), (0, 0, 0))
    for k, im in enumerate(imgs): folha.paste(im, ((k % cols) * W, (k // cols) * H))
    folha.save(saida); print(saida)
