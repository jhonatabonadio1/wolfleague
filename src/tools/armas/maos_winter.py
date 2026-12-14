#!/usr/bin/env python3
"""
A manga do casaco da Eve Winter nas mãos de primeira pessoa (Jhon, 11/12: "o braço da eve em primeira pessoa (eve
winter) tá muito branco e claro, deixe com mais aparência de casaco").

    python3 src/tools/armas/maos_winter.py [--saida PASTA]

Parte das texturas que já estão em assets/personagens/eve_winter/ (maos_cor, maos_orm, maos_relevo: a luva, a pele e
o bracelete ficam como estão) e repinta só a manga, que era um branco estourado sem desenho, como a manga de um
casaco acolchoado de neve, a cor do casaco dela em terceira pessoa (humano_humano_w_color.jpg):

- **gomos** em anel em volta do antebraço (as câmaras de pluma, 5,6 cm cada), cheios no meio e com a costura funda
  entre um e outro — é a costura que dá a sombra e tira o "lençol branco";
- o **punho de malha canelada** na boca da manga, onde ela encontra a luva (3,8 cm, as canelas ao longo do braço);
- o **nylon** por cima: um branco-gelo (não branco puro: albedo de ~0,6, o que um tecido claro reflete de verdade),
  com as dobras da foto das mãos originais bem de leve, o grão do ripstop e um brilho um pouco maior nos gomos
  (rugosidade ~0,5) que nas costuras.

Onde é manga, luva ou pele vem das ilhas da malha original (tools/armas/maos.py, ``classe_do_vertice``); o anel e a
canela vêm da posição de cada ponto do braço em relação ao osso (``lowerarm_l`` → ``hand_l``), rasterizada no atlas.

Precisa de: numpy, scipy e pillow.
"""
import os, sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
import maos
from maos import L, ALT, lin, srgb, suave, ruido, rasterizar, classe_do_vertice, ilhas

PASTA = os.path.join(AQUI, '..', '..', 'assets', 'personagens', 'eve_winter')

PERIODO = 5.6          # cm entre uma costura e outra (um gomo do acolchoado)
PUNHO = 3.8            # cm do punho de malha, a partir da boca da manga
CANELAS = 40           # canelas do punho em volta do braço
COR_NYLON = '#c4c8ce'  # o branco-gelo do casaco, no alto do gomo (um tom abaixo do branco: era o que estourava)
COR_COSTURA = '#8e9299'
COR_PUNHO = '#c3c1bc'  # a malha do punho, um pouco mais quente e mais escura


def manga_no_atlas():
    """Por pixel do atlas das mãos: a classe (0 manga, 1 luva, 2 pele), a distância ao pulso ao longo do braço (cm),
    o ângulo em volta dele, e a luz da foto original (para as dobras)."""
    g = maos.Glb(maos.FONTE); j = g.json
    prim = j['meshes'][0]['primitives'][0]; at = prim['attributes']
    pos = g.acc(at['POSITION']).astype(float); uv = g.acc(at['TEXCOORD_0']).astype(float)
    idx = g.acc(prim['indices']).reshape(-1, 3).astype(int)
    sk = j['skins'][0]; ibm = g.acc(sk['inverseBindMatrices']).reshape(-1, 4, 4)
    ossos = {j['nodes'][k]['name']: np.linalg.inv(ibm[i].T)[:3, 3] for i, k in enumerate(sk['joints'])}
    cls = classe_do_vertice(uv, ilhas(len(pos), idx))

    esq = idx[(pos[idx[:, 0], 0] > 0)]                                    # as duas mãos dividem as ilhas: pinta-se pela esquerda
    val, cheio = rasterizar(uv, esq, np.c_[np.eye(3)[cls], pos].astype(np.float32))
    longe, (iy, ix) = ndi.distance_transform_edt(~cheio, return_indices=True)
    val = val[iy, ix]; qual = val[..., :3].argmax(2); P = val[..., 3:].astype(float)

    pulso, cotovelo = ossos['hand_l'], ossos['lowerarm_l']
    a = cotovelo - pulso; a /= np.linalg.norm(a)
    t = (P - pulso) @ a
    ref = np.array([0.0, 1.0, 0.0]); u = np.cross(a, ref); u /= np.linalg.norm(u); v = np.cross(a, u)
    d = P - (pulso[None, None, :] + a[None, None, :] * t[..., None])
    ang = np.arctan2(d @ v, d @ u)

    foto = Image.open(maos.PELE).convert('RGB').resize((L, ALT), Image.LANCZOS)
    lum = ((np.asarray(foto, np.float32) / 255.0) ** 2.2) @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    # a boca da manga: o menor t da manga na malha (como o bracelete mede)
    boca = t[(qual == 0) & cheio].min()
    return qual, t, ang, lum, boca


def pintar_manga(t, ang, lum, boca):
    """A cor (linear), a rugosidade, a oclusão e a altura da manga, por pixel do atlas."""
    g = ndi.gaussian_filter
    Y, X = np.mgrid[0:ALT, 0:L].astype(np.float32)
    s = t - boca                                                           # cm desde a boca da manga
    punho = suave(PUNHO + 0.35, PUNHO - 0.35, s)                           # 1 no punho de malha, 0 no nylon

    # --- os gomos: anéis em volta do braço; cheio no meio (h alto), costura funda entre um e outro
    f = ((s - PUNHO) / PERIODO) % 1.0
    cheio = (0.5 - 0.5 * np.cos(2 * np.pi * f)) ** 0.65                     # 0 na costura, 1 no meio do gomo
    costura = np.exp(-(np.minimum(f, 1 - f) * PERIODO / 0.32) ** 2)         # a linha da costura, ~3 mm
    n1 = ruido((ALT, L), 110, 11); n2 = ruido((ALT, L), 9, 12); n3 = ruido((ALT, L), 38, 13)
    # as dobras da foto, de leve: o nylon enruga pouco, mas enruga
    dobra = np.clip(g(lum, 2.5) / (g(lum, 30.0) + 0.004), 0.5, 1.8) - 1.0
    grade = np.maximum(suave(0.9, 1.0, np.cos(X * 2 * np.pi / 9.0)), suave(0.9, 1.0, np.cos(Y * 2 * np.pi / 9.0)))  # o fio do ripstop
    sombra = 0.66 + 0.34 * cheio                                           # a luz presa entre os gomos
    cor_nylon = (lin(COR_NYLON) * sombra[..., None] + lin(COR_COSTURA) * (1 - sombra)[..., None] * 0.0)
    cor_nylon = cor_nylon * (1 - 0.42 * costura)[..., None]
    cor_nylon = cor_nylon * (0.97 + 0.06 * (n1 - 0.5) + 0.05 * (n2 - 0.5) + 0.10 * dobra - 0.03 * grade)[..., None]
    h_nylon = 0.11 * cheio - 0.035 * costura + 0.012 * dobra + 0.002 * grade + 0.005 * (n3 - 0.5)
    rug_nylon = 0.46 + 0.14 * (1 - cheio) + 0.06 * (n2 - 0.5) + 0.25 * costura
    ocl_nylon = 0.6 + 0.4 * cheio - 0.25 * costura

    # --- o punho: malha canelada, as canelas ao longo do braço
    canela = 0.5 + 0.5 * np.cos(ang * CANELAS)
    fio = 0.5 + 0.5 * np.cos(s * 2 * np.pi / 0.35)                        # as carreiras do tricô
    cor_punho = lin(COR_PUNHO) * (0.78 + 0.26 * canela + 0.06 * (fio - 0.5) + 0.06 * (n2 - 0.5))[..., None]
    h_punho = 0.03 * canela + 0.004 * fio
    rug_punho = 0.88 + 0.05 * (n2 - 0.5)
    ocl_punho = 0.75 + 0.2 * canela
    # a borda do punho com o nylon: um friso escuro de 3 mm (a costura que prende a malha)
    friso = np.exp(-((s - PUNHO) / 0.16) ** 2)

    cor = cor_nylon * (1 - punho)[..., None] + cor_punho * punho[..., None]
    cor = cor * (1 - 0.5 * friso)[..., None]
    h = h_nylon * (1 - punho) + h_punho * punho - 0.03 * friso
    rug = rug_nylon * (1 - punho) + rug_punho * punho
    ocl = ocl_nylon * (1 - punho) + ocl_punho * punho - 0.3 * friso
    return cor, np.clip(rug, 0.04, 1), np.clip(ocl, 0.2, 1), h


def main():
    saida = PASTA
    if '--saida' in sys.argv: saida = sys.argv[sys.argv.index('--saida') + 1]
    os.makedirs(saida, exist_ok=True)

    qual, t, ang, lum, boca = manga_no_atlas()
    manga = qual == 0
    cor, rug, ocl, h = pintar_manga(t, ang, lum, boca)

    # o relevo da altura, como maos.py (verde para cima)
    forca = 26.0
    gx = ndi.sobel(h, axis=1) / 8.0 * forca; gy = ndi.sobel(h, axis=0) / 8.0 * forca
    n = np.stack([-gx, gy, np.ones_like(gx)], 2); n /= np.linalg.norm(n, axis=2, keepdims=True)

    u8 = lambda v: np.round(np.clip(v, 0, 1) * 255).astype(np.uint8)
    atual = {k: np.asarray(Image.open(os.path.join(PASTA, f'maos_{k}.png')).convert('RGB')).copy() for k in ('cor', 'orm', 'relevo')}
    # a emenda com a luva: a manga entra 2 px na borda, para a costura não mostrar o branco de antes
    m = ndi.binary_dilation(manga, iterations=2)
    atual['cor'][:ALT][m] = u8(srgb(cor))[m]
    orm = np.stack([ocl, rug, np.zeros_like(rug)], 2)
    atual['orm'][:ALT][m] = u8(orm)[m]
    atual['relevo'][:ALT][m] = u8(n * 0.5 + 0.5)[m]
    for k, img in atual.items():
        Image.fromarray(img).save(os.path.join(saida, f'maos_{k}.png'), optimize=True)
    print(f"manga da Eve Winter: {m.sum()} px repintados; boca da manga a {boca:.1f} cm do pulso; texturas em {os.path.relpath(saida)}")


if __name__ == '__main__':
    main()
