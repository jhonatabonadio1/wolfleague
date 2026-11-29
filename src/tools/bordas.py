#!/usr/bin/env python3
"""Gera as bordas de nível (assets/ui/bordas/M_T.png e coral.png), no estilo do Overwatch 2.

    python3 tools/bordas.py                      # grava em assets/ui/bordas/
    python3 tools/bordas.py --prancha /tmp/p.png # e a prancha de conferência
    python3 tools/bordas.py --so 3               # só um metal (1-6, ou "coral")

M é o metal (1 Bronze, 2 Prata, 3 Ouro, 4 Platina, 5 Diamante, 6 Mestre; o
Bronze vai do nível 1 ao 599) e T o desenho dentro do metal (0 a 9, um a
cada 10 níveis). Cada desenho soma uma peça ao anterior, para a borda
crescer à vista:

    0 aro chanfrado             5 + crista em cima, com joia
    1 + placa de aço atrás      6 + duas asas descendo dos lados
      e rebites nos vértices    7 asas de três lâminas, maiores
    2 + ombros embaixo          8 + presas: duas garras subindo pelos lados
    3 + placas laterais           (o louro do lobo)
    4 placas maiores, com       9 + coroa de cinco pontas e a joia grande
      fenda de luz

Os metais diferem na cor, no brilho da joia e da fenda (Platina, Diamante e
Mestre são acesos) e no halo baixado na imagem (Prata leve, Ouro quente,
Platina azul, Diamante ciano, Mestre violeta).

**Coral** (`coral.png`) é a borda do nível 3000, uma só: a faixa coral do jiu-jítsu —
o aro em segmentos vermelho e preto com filete de ouro, asas de quatro lâminas
alternando as duas cores, presas e coroa de ouro, rubi na crista e halo
vermelho. O jogo põe o brilho animado por cima (FrameShine, modo coral).

Cada peça é pintada sozinha como metal polido (relevo por mapa de altura com
platô e chanfro, luz principal de cima à esquerda, luz de contorno de baixo à
direita, reflexo do ambiente em faixas, risco de escova) e ganha um filete
escuro em volta, então peça sobre peça continua legível. O miolo do hexágono é
vazado: é onde o jogo desenha a foto de perfil (RankBadge.cs); o número e as
estrelas o jogo desenha por cima, no vértice de baixo (LevelPlate.cs) — por
isso a diferença entre os desenhos fica nos lados e em cima, e o que vai
embaixo são só ombros largos, que aparecem ao lado da placa.

Geometria que o jogo conhece (não mude sem mudar lá): o aro tem o vértice em
292 de 1024 (HexBadge.FrameVertex) e o vão da foto começa em 269
(RankBadge.Window = 0,262). 512 px, desenhado a 1024 e reduzido.

Precisa de: pip install pillow numpy
"""
import argparse
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 1024
C = S / 2
R = 292          # raio do aro (vértice)
GROSSO = 46      # espessura do aro: o vão da foto começa em R - 23 = 269
OUT = 512
COS30 = math.cos(math.radians(30))

# escuro, médio, claro, brilho — o metal pinta o reflexo com estas cores
# (o ouro tinge tudo de amarelo; a prata quase não tinge). Começa no 1, o
# Bronze: o Iniciante (ferro, 0) saiu a pedido do Jhon (28/11: "tire esse
# iniciante, começa a partir do bronze"); os níveis 1 a 99 usam o bronze.
METAIS = {
    1: ((52, 20, 8), (158, 80, 38), (238, 160, 98), (255, 226, 192)),          # Bronze (cobre)
    2: ((38, 46, 60), (146, 158, 178), (226, 232, 242), (255, 255, 255)),      # Prata
    3: ((86, 42, 2), (208, 138, 22), (255, 216, 92), (255, 250, 222)),         # Ouro
    4: ((52, 62, 88), (168, 186, 216), (234, 242, 255), (255, 255, 255)),      # Platina (cromo branco-azulado)
    5: ((10, 60, 100), (70, 190, 232), (196, 244, 255), (255, 255, 255)),      # Diamante (cristal, iridescente)
    6: ((36, 14, 78), (118, 66, 204), (198, 160, 255), (244, 234, 255)),       # Mestre (ametista)
}
# a luz da joia e da fenda de cada metal, e quanto ela acende (0 apagada, 1 cheia)
JOIAS = {
    1: ((255, 176, 72), 0.25),
    2: ((188, 222, 255), 0.3),
    3: ((255, 236, 150), 0.5),
    4: ((160, 220, 255), 0.9),
    5: ((120, 240, 255), 1.0),
    6: ((222, 110, 255), 1.0),
}
# o halo baixado na imagem, por metal: cor e força
HALOS = {2: ((200, 216, 240), 0.12), 3: ((255, 190, 70), 0.18), 4: ((150, 200, 255), 0.32), 5: ((80, 220, 255), 0.5), 6: ((178, 90, 255), 0.6)}
# metais ásperos (martelados): a força do grão no relevo (nenhum hoje)
ASPEREZA = {}
# metal iridescente: o brilho muda de cor com a inclinação (Diamante)
IRIS = {5: ((120, 255, 240), (255, 170, 240))}

ACO = ((8, 10, 14), (38, 43, 52), (80, 88, 100), (122, 130, 142))               # a placa de trás
# a borda do 3000 (Jhon, 28/11: "o último nível borda black"): obsidiana
# polida e ouro, com o vermelho-coral só nas luzes
OBSIDIANA = ((2, 2, 5), (20, 19, 26), (58, 55, 68), (120, 116, 132))
ONIX = ((4, 3, 8), (32, 28, 42), (104, 96, 126), (196, 188, 214))              # a obsidiana mais polida (aro, presas)
OURO = METAIS[3]
RUBI = (255, 64, 72)

LUZ = np.array([-0.45, -0.7, 0.55]); LUZ /= np.linalg.norm(LUZ)
MEIO = LUZ + np.array([0, 0, 1.0]); MEIO /= np.linalg.norm(MEIO)
CONTRA = np.array([0.5, 0.65, 0.4]); CONTRA /= np.linalg.norm(CONTRA)          # luz de contorno
MEIO2 = CONTRA + np.array([0, 0, 1.0]); MEIO2 /= np.linalg.norm(MEIO2)

_RNG = np.random.default_rng(7)
_ESCOVA = None


# ---------------------------------------------------------------- formas

def hexagono(r, cx=C, cy=C):
    return [(cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a in range(-90, 270, 60)]


def regular(cx, cy, r, n, rot=-90):
    return [(cx + r * math.cos(math.radians(rot + 360 * i / n)), cy + r * math.sin(math.radians(rot + 360 * i / n))) for i in range(n)]


def lamina(x, y, ang, comp, larg, curva=0.0, base=0.3, pico=0.3):
    """Lâmina: sai de (x, y) no ângulo `ang` (graus, y para baixo). A largura
    começa em `base` × larg, chega a larg em `pico` do comprimento e afina até
    a ponta; a espinha arqueia por `curva` (fração do comprimento)."""
    a = math.radians(ang)
    ux, uy = math.cos(a), math.sin(a)
    px, py = -uy, ux
    esq, dir_ = [], []
    n = 26
    for i in range(n + 1):
        t = i / n
        cx = x + ux * comp * t + px * comp * curva * math.sin(math.pi * t)
        cy = y + uy * comp * t + py * comp * curva * math.sin(math.pi * t)
        if t < pico:
            w = larg * (base + (1 - base) * t / pico)
        else:
            w = larg * (1 - (t - pico) / (1 - pico)) ** 0.85
        esq.append((cx + px * w * 0.5, cy + py * w * 0.5))
        dir_.append((cx - px * w * 0.5, cy - py * w * 0.5))
    return esq + dir_[::-1]


def garra(x, y, ang, comp, larg, curva=0.0):
    """Garra: grossa na raiz, afinando até a ponta, arqueada."""
    return lamina(x, y, ang, comp, larg, curva, base=1.0, pico=0.001)


def espinha(x, y, ang, comp, curva=0.0, de=0.08, ate=0.8):
    """A linha do meio de uma lâmina ou garra (a mesma conta de `lamina`),
    do trecho `de` ao `ate` do comprimento: onde vai a ranhura gravada."""
    a = math.radians(ang)
    ux, uy = math.cos(a), math.sin(a)
    px, py = -uy, ux
    pontos = []
    for i in range(27):
        t = i / 26
        if de <= t <= ate:
            pontos.append((x + ux * comp * t + px * comp * curva * math.sin(math.pi * t),
                           y + uy * comp * t + py * comp * curva * math.sin(math.pi * t)))
    return pontos


def segmentos(r_fora, r_dentro, folga):
    """Os seis segmentos de uma faixa hexagonal, com `folga` px livres em
    cada vértice: os embutidos do aro."""
    fora, dentro = hexagono(r_fora), hexagono(r_dentro)
    formas = []
    for i in range(6):
        a, b = fora[i], fora[(i + 1) % 6]
        d, c_ = dentro[i], dentro[(i + 1) % 6]
        ux, uy = b[0] - a[0], b[1] - a[1]
        n = math.hypot(ux, uy); ux, uy = ux / n * folga, uy / n * folga
        formas.append([(a[0] + ux, a[1] + uy), (b[0] - ux, b[1] - uy), (c_[0] - ux, c_[1] - uy), (d[0] + ux, d[1] + uy)])
    return formas


def placa_lateral(cx, cy, larg, alt):
    """Placa alongada na vertical, de ponta em cima e embaixo."""
    w, h = larg / 2, alt / 2
    return [(cx, cy - h), (cx + w, cy - h + w), (cx + w, cy + h - w), (cx, cy + h), (cx - w, cy + h - w), (cx - w, cy - h + w)]


def espelho(forma):
    return [(2 * C - x, y) for x, y in forma]


def par(forma):
    """A forma do lado direito e a espelhada à esquerda."""
    return [forma, espelho(forma)]


# ---------------------------------------------------------------- pintura

def _mascara(forma_ou_img):
    if isinstance(forma_ou_img, Image.Image):
        return forma_ou_img
    m = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m).polygon(forma_ou_img, fill=255)
    return m


def _escova():
    """Riscos horizontais de escova, uma vez só, do tamanho da tela."""
    global _ESCOVA
    if _ESCOVA is None:
        ruido = (_RNG.random((S, S // 24)) * 255).astype(np.uint8)
        _ESCOVA = np.asarray(Image.fromarray(ruido).resize((S, S), Image.BILINEAR), dtype=np.float32) / 255.0
    return _ESCOVA


_GRAO = None


def _grao():
    """Grão de metal martelado, uma vez só, do tamanho da tela."""
    global _GRAO
    if _GRAO is None:
        ruido = (np.random.default_rng(3).random((S // 6, S // 6)) * 255).astype(np.uint8)
        g = Image.fromarray(ruido).resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(1.5))
        _GRAO = np.asarray(g, dtype=np.float32) / 255.0 - 0.5
    return _GRAO


def _ambiente(up):
    """O que o metal reflete, pela direção vertical do reflexo (`up` 1 é o
    céu a pino, −1 o chão): céu claro com um clarão perto do horizonte, a
    linha do horizonte escura, chão escuro com a faixa clara do piso. É a
    linha do horizonte que faz um metal parecer metal."""
    ceu = 0.62 + 0.3 * np.clip(up, 0, 1) + 0.28 * np.exp(-((up - 0.16) ** 2) / 0.012)
    chao = 0.16 + 0.42 * np.exp(-((up + 0.42) ** 2) / 0.03) + 0.1 * np.clip(-up, 0, 1)
    horizonte = np.exp(-(up ** 2) / 0.0022)
    env = np.where(up >= 0, ceu, chao)
    return env * (1 - 0.75 * horizonte)


def metal(mascara, paleta, relevo=7.0, altura=9, tom=1.0, chanfro=0.5, escova=0.035, sulcos=None, aspereza=0.0, iris=None):
    """Pinta a máscara como metal polido: platô no meio e chanfro na beira
    (`chanfro` 1 é o relevo todo arredondado, 0,3 uma quina viva), o reflexo
    do ambiente com linha de horizonte, a luz principal (brilho duro e
    sheen largo, esticado pelo risco de escova), a luz de contorno, o
    fresnel nas beiras. `sulcos` é uma máscara de ranhuras cavadas no
    relevo; `aspereza` põe grão martelado; `iris` são duas cores entre as
    quais o brilho muda com a inclinação (metal iridescente). Devolve RGBA
    do tamanho da tela."""
    caixa = mascara.getbbox()
    if not caixa:
        return Image.new("RGBA", (S, S))
    pad = 30
    x0, y0 = max(caixa[0] - pad, 0), max(caixa[1] - pad, 0)
    x1, y1 = min(caixa[2] + pad, S), min(caixa[3] + pad, S)
    crop = mascara.crop((x0, y0, x1, y1))
    a = np.asarray(crop, dtype=np.float32) / 255.0
    b = np.asarray(crop.filter(ImageFilter.GaussianBlur(altura)), dtype=np.float32) / 255.0
    h = np.clip((b - 0.5 + chanfro / 2) / chanfro, 0, 1)
    h = h * h * (3 - 2 * h)
    if sulcos is not None:
        s = np.asarray(sulcos.crop((x0, y0, x1, y1)).filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float32) / 255.0
        h = h - s * 0.5
    if aspereza > 0:
        h = h + _grao()[y0:y1, x0:x1] * aspereza * 0.12
    gy, gx = np.gradient(h)
    nx, ny, nz = -gx * relevo * 10, -gy * relevo * 10, np.ones_like(h)
    norma = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx, ny, nz = nx / norma, ny / norma, nz / norma

    # o reflexo: a direção refletida do olhar (0, 0, 1) é 2(n·v)n − v
    ry = 2 * nz * ny
    env = _ambiente(-ry)
    # a luz principal: brilho duro, sheen largo e o brilho esticado na horizontal (escova)
    ndh = np.clip(nx * MEIO[0] + ny * MEIO[1] + nz * MEIO[2], 0, 1)
    nyz = np.sqrt(ny * ny + nz * nz) + 1e-6
    ndh_x = np.clip((ny * MEIO[1] + nz * MEIO[2]) / nyz, 0, 1)        # só a inclinação vertical: esticado em x
    spec = ndh ** 60 * 0.75 + ndh_x ** 50 * 0.45 + ndh ** 8 * 0.18
    contra = np.clip(nx * MEIO2[0] + ny * MEIO2[1] + nz * MEIO2[2], 0, 1) ** 20
    dif = np.clip(nx * LUZ[0] + ny * LUZ[1] + nz * LUZ[2], 0, 1)
    fresnel = (1 - nz) ** 2.5
    risco = (_escova()[y0:y1, x0:x1] - 0.5) * escova * (1 + 2 * ndh ** 4)
    v = np.clip((0.1 + 0.72 * env + 0.28 * dif + 0.2 * fresnel) * tom + risco, 0, 1.25)

    escuro, medio, claro, brilho = (np.array(c, dtype=np.float32) for c in paleta)
    paradas = [(0.0, escuro * 0.35), (0.3, escuro), (0.6, medio), (0.88, claro), (1.25, brilho)]
    cor = np.zeros(v.shape + (3,), dtype=np.float32)
    for (t0, c0), (t1, c1) in zip(paradas, paradas[1:]):
        k = np.clip((v - t0) / (t1 - t0), 0, 1)[..., None]
        dentro = ((v >= t0) & (v <= t1))[..., None]
        cor = np.where(dentro, c0 + (c1 - c0) * k, cor)
    # o brilho tem a cor do metal claro misturada com branco (o ouro brilha amarelo)
    luz = brilho * 0.55 + 255 * 0.45
    if iris:
        c1, c2 = (np.array(c, dtype=np.float32) for c in iris)
        k = ((nx + 1) / 2)[..., None]
        luz = (c1 + (c2 - c1) * k) * 0.6 + 255 * 0.4
        cor = cor + (c1 + (c2 - c1) * k) * (0.28 * fresnel)[..., None]
    cor = cor + spec[..., None] * luz + contra[..., None] * (brilho * 0.5)
    cor = np.clip(cor, 0, 255)
    rgba = np.dstack([cor, a * 255]).astype(np.uint8)
    out = Image.new("RGBA", (S, S))
    out.paste(Image.fromarray(rgba, "RGBA"), (x0, y0))
    return out


def peca(tela, forma, paleta, contorno=5, sombra=True, cor_contorno=None, **kw):
    """Uma peça: sombra (larga e a de contato), filete escuro em volta e o metal por cima."""
    mas = _mascara(forma)
    escuro = paleta[0]
    if sombra:
        for raio, dx, dy, alfa in ((10, 6, 11, 140), (3, 2, 4, 120)):
            s = mas.filter(ImageFilter.GaussianBlur(raio))
            cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
            cam.paste(Image.new("RGBA", (S, S), (0, 0, 0, alfa)), (dx, dy), s)
            tela.alpha_composite(cam)
    if contorno:
        borda_ = mas.filter(ImageFilter.MaxFilter(contorno * 2 + 1))
        cor = cor_contorno or tuple(int(c * 0.4) for c in escuro)
        cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        cam.paste(Image.new("RGBA", (S, S), tuple(cor) + (255,)), (0, 0), borda_)
        tela.alpha_composite(cam)
    tela.alpha_composite(metal(mas, paleta, **kw))


def halo(tela, mascara, cor, raio=24, alfa=0.5):
    """Um clarão da cor em volta da máscara (a luz que a peça joga no fundo)."""
    mas = _mascara(mascara)
    a = mas.filter(ImageFilter.GaussianBlur(raio))
    cam = Image.new("RGBA", (S, S), tuple(cor) + (0,))
    cam.putalpha(a.point(lambda v: int(min(255, v * 1.6) * alfa)))
    tela.alpha_composite(cam)


def gema(tela, cx, cy, r, cor, brilho=0.5, n=6, rot=-90, escuro=(10, 10, 16)):
    """Uma joia lapidada: corpo com a luz entrando de cima à esquerda, uma
    mesa mais clara no meio, um ponto de brilho e, acesa, o clarão em volta."""
    forma = regular(cx, cy, r, n, rot)
    mas = _mascara(forma)
    if brilho > 0:
        halo(tela, mas, cor, raio=r * 0.9, alfa=0.7 * brilho)
    # filete escuro
    cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cam.paste(Image.new("RGBA", (S, S), tuple(escuro) + (255,)), (0, 0), mas.filter(ImageFilter.MaxFilter(5)))
    tela.alpha_composite(cam)
    # o corpo
    x0, y0, x1, y1 = int(cx - r - 4), int(cy - r - 4), int(cx + r + 5), int(cy + r + 5)
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    d = np.sqrt((xx - (cx - r * 0.3)) ** 2 + (yy - (cy - r * 0.35)) ** 2) / r
    cor_ = np.array(cor, dtype=np.float32)
    clara = np.clip(cor_ * 0.45 + 255 * 0.55 + 20, 0, 255)
    escura = cor_ * 0.28
    k1 = np.clip(d / 0.75, 0, 1)[..., None]
    k2 = np.clip((d - 0.75) / 0.6, 0, 1)[..., None]
    rgb = clara + (cor_ - clara) * (k1 * k1 * (3 - 2 * k1))
    rgb = rgb + (escura - rgb) * k2
    # luz acesa: o miolo mais claro ainda
    rgb = rgb + (255 - rgb) * (brilho * 0.35 * np.exp(-d * d * 2.2))[..., None]
    alfa = np.asarray(mas.crop((x0, y0, x1, y1)), dtype=np.float32)
    corpo = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), alfa]).astype(np.uint8), "RGBA")
    cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cam.paste(corpo, (x0, y0))
    tela.alpha_composite(cam)
    # as facetas (triângulos do centro aos vértices, alternando claro e
    # escuro), a mesa (a face de cima) e o ponto de brilho
    mesa = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    dm = ImageDraw.Draw(mesa)
    for i in range(n):
        tri = [(cx, cy), forma[i], forma[(i + 1) % n]]
        dm.polygon(tri, fill=(255, 255, 255, 34) if i % 2 == 0 else (0, 0, 0, 40))
    dm.polygon(regular(cx - r * 0.08, cy - r * 0.1, r * 0.5, n, rot + 180 / n), fill=(255, 255, 255, 80))
    dm.ellipse((cx - r * 0.55, cy - r * 0.62, cx - r * 0.2, cy - r * 0.28), fill=(255, 255, 255, 210))
    tela.alpha_composite(mesa)


def fenda(tela, cx, cy, larg, alt, cor, brilho=1.0):
    """Uma fenda de luz vertical numa placa: o núcleo quase branco e o clarão."""
    forma = [(cx - larg / 2, cy - alt / 2 + larg / 2), (cx, cy - alt / 2), (cx + larg / 2, cy - alt / 2 + larg / 2),
             (cx + larg / 2, cy + alt / 2 - larg / 2), (cx, cy + alt / 2), (cx - larg / 2, cy + alt / 2 - larg / 2)]
    mas = _mascara(forma)
    # a canaleta escura em volta (a fenda é um rasgo na placa)
    cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cam.paste(Image.new("RGBA", (S, S), (0, 0, 0, 255)), (0, 0), mas.filter(ImageFilter.MaxFilter(7)))
    tela.alpha_composite(cam)
    if brilho <= 0:
        cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        cam.paste(Image.new("RGBA", (S, S), tuple(int(c * 0.5) for c in cor) + (255,)), (0, 0), mas)
        tela.alpha_composite(cam)
        return
    halo(tela, mas, cor, raio=10, alfa=0.9 * brilho)
    cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cam.paste(Image.new("RGBA", (S, S), tuple(cor) + (255,)), (0, 0), mas)
    tela.alpha_composite(cam)
    nucleo = mas.filter(ImageFilter.MinFilter(5))
    cam = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cam.paste(Image.new("RGBA", (S, S), (255, 255, 255, int(200 * brilho))), (0, 0), nucleo)
    tela.alpha_composite(cam)


def anel(r_fora, r_dentro):
    m = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(m)
    d.polygon(hexagono(r_fora), fill=255)
    d.polygon(hexagono(r_dentro), fill=0)
    return m


# ---------------------------------------------------------------- as peças

# onde cada peça fica (lado direito; o esquerdo é espelhado)
X_LADO = C + (R + GROSSO / 2) * COS30          # a face de fora do aro, no meio da aresta vertical
PLACA_X = X_LADO + 22                          # o centro da placa lateral


def leque_de_asas(leque, x, y):
    formas = []
    for i, (ang, comp, larg) in enumerate(leque):
        formas.append(lamina(x - i * 4, y + i * 14, ang, comp, larg, curva=-0.08, base=0.55, pico=0.4))
    return formas


def asas(t):
    """As lâminas largas que descem dos lados, por trás do aro: duas no 6,
    três no 7+. Nascem na placa lateral."""
    if t < 6:
        return []
    if t == 6:
        return leque_de_asas([(34, 185, 78), (60, 150, 66)], PLACA_X - 6, C + 62)
    return leque_de_asas([(26, 215, 84), (48, 190, 74), (70, 158, 64)], PLACA_X - 6, C + 56)


def presas(t, tamanho=1.0, larg=66):
    """Duas garras grossas subindo pelos lados, de baixo para cima, arqueadas
    para fora e com a ponta virando para dentro: o louro do lobo (8 e 9)."""
    if t < 8:
        return []
    x0, y0 = C + 232, C + R + 22
    x1, y1 = C + 364, C - 160 - 50 * (tamanho - 1)
    ang = math.degrees(math.atan2(y1 - y0, x1 - x0))
    comp = math.hypot(x1 - x0, y1 - y0)
    return [garra(x0, y0, ang, comp, larg, curva=0.26)]


def espinha_das_presas(tamanho=1.0):
    x0, y0 = C + 232, C + R + 22
    x1, y1 = C + 364, C - 160 - 50 * (tamanho - 1)
    ang = math.degrees(math.atan2(y1 - y0, x1 - x0))
    comp = math.hypot(x1 - x0, y1 - y0)
    linha = espinha(x0, y0, ang, comp, curva=0.26, de=0.1, ate=0.78)
    return [linha, [(2 * C - x, y) for x, y in linha]]


def coroa(t, n=5):
    """Pontas em leque em cima, atrás da crista (9)."""
    if t < 9:
        return []
    formas = []
    for i in sorted(range(-(n // 2), n // 2 + 1), key=abs, reverse=True):
        comp = 150 - abs(i) * 26
        formas.append(garra(C + i * 40, C - R - 4, -90 + i * 16, comp, 40, curva=0.0))
    return formas


def ombros():
    """Duas barras ao longo das arestas de baixo, por fora do aro: aparecem
    dos lados da placa do número (a placa cobre o vértice de baixo)."""
    p0 = (C, C + R)
    d = (COS30, -0.5)
    n = (0.5, COS30)
    o, th = GROSSO / 2 + 10, 36
    s0, s1 = 0.44, 0.98
    pontos = []
    for s, lado in ((s0, 0), (s1, 0), (s1, 1), (s0, 1)):
        k = o + th * lado
        recuo = 12 * lado * (1 if s == s1 else -1)
        pontos.append((p0[0] + d[0] * R * s + n[0] * k + d[0] * recuo, p0[1] + d[1] * R * s + n[1] * k + d[1] * recuo))
    return pontos


def placas(t):
    """As placas laterais: pequenas no 3, maiores do 4 em diante."""
    if t < 3:
        return []
    alt = 150 if t == 3 else 200
    return [placa_lateral(PLACA_X, C, 54, alt)]


def crista(t, escala=1.0):
    if t < 5:
        return None
    if t >= 9:
        escala *= 1.15
    top = C - R
    return [(C, top - 86 * escala), (C + 38 * escala, top - 26 * escala), (C + 26 * escala, top + 14),
            (C - 26 * escala, top + 14), (C - 38 * escala, top - 26 * escala)]


def rebites(t):
    if t < 1:
        return []
    return [regular(x, y, 13, 24) for x, y in hexagono(R)]


def sulco_de(linha, largura=4):
    """Máscara de uma ranhura ao longo de uma linha (a espinha de uma garra)."""
    m = Image.new("L", (S, S), 0)
    if len(linha) > 1:
        ImageDraw.Draw(m).line(linha, fill=255, width=largura, joint="curve")
    return m


def embutido(paleta):
    """A cor do embutido escuro de um metal: aço com um terço do tom dele,
    para o fundo escuro ser do mesmo mundo que o filete."""
    return tuple(tuple(int(a * 0.68 + b * 0.32) for a, b in zip(ac, pa)) for ac, pa in zip(ACO, paleta))


def sulco_do_aro(r=R + 5, largura=5):
    """A ranhura gravada no meio do aro: uma linha hexagonal cavada no relevo."""
    m = Image.new("L", (S, S), 0)
    h = hexagono(r)
    ImageDraw.Draw(m).line(h + [h[0]], fill=255, width=largura, joint="curve")
    return m


def borda(m, t):
    """Uma borda comum: o metal do nível como estrutura e filete, o
    embutido escuro (aço com o tom do metal) nos segmentos do aro, nas
    lâminas alternadas das asas e na ranhura das presas, e as luzes do
    metal. É a mesma construção da borda do 3000, com os papéis trocados
    (lá o corpo é preto e o filete é ouro)."""
    paleta = METAIS[m]
    fundo_ = embutido(paleta)
    joia, acesa = JOIAS[m]
    grao = dict(aspereza=ASPEREZA.get(m, 0.0), iris=IRIS.get(m))
    filete = tuple(int(c * 0.45) for c in paleta[0])
    tela = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # atrás do aro, de trás para a frente: coroa, asas, presas, placa de aço, ombros
    for forma in coroa(t):
        peca(tela, forma, paleta, contorno=4, relevo=7.0, altura=6, chanfro=0.42, **grao)
    for i, forma in enumerate(asas(t)):
        pal = paleta if i % 2 == 0 else fundo_
        for f in par(forma):
            peca(tela, f, pal, contorno=4, cor_contorno=filete, relevo=6.5, altura=7, chanfro=0.45, tom=1.05, **grao)
    if t >= 8:
        for f, linha in zip(par(presas(t, larg=84)[0]), espinha_das_presas()):
            peca(tela, f, paleta, contorno=4, relevo=7.0, altura=9, chanfro=0.5, tom=1.04, sulcos=sulco_de(linha, 6), **grao)
    if t >= 1:   # a placa de aço escuro atrás do aro: o segundo tom
        peca(tela, anel(R + GROSSO / 2 + 16, R - GROSSO / 2 - 2), ACO, contorno=4, relevo=4.0, altura=10, chanfro=0.7, tom=0.95)
    if t >= 2:   # os ombros: aparecem dos lados da placa do número
        for f in par(ombros()):
            peca(tela, f, paleta, contorno=4, relevo=7.0, altura=8, chanfro=0.4, tom=1.0, **grao)

    # o aro: o metal chanfrado, os seis embutidos escuros com a ranhura, o lábio de dentro
    peca(tela, anel(R + GROSSO / 2, R - GROSSO / 2), paleta, contorno=5, relevo=9.0, altura=10, chanfro=0.36, tom=1.06, **grao)
    for seg in segmentos(R + 11, R - 11, 20):
        peca(tela, seg, fundo_, contorno=2, sombra=False, cor_contorno=filete, relevo=5.0, altura=5, chanfro=0.6, tom=1.0,
             sulcos=sulco_do_aro(R, 3) if t >= 1 else None)
    labio = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    peca(labio, anel(R - GROSSO / 2 - 2, R - GROSSO / 2 - 12), paleta, contorno=2, sombra=False, relevo=6.0, altura=4, chanfro=0.6, tom=0.8, **grao)
    tela.alpha_composite(labio)

    # na frente do aro: rebites, placas laterais, crista
    for forma in rebites(t):
        peca(tela, forma, paleta, contorno=3, sombra=False, relevo=9.0, altura=7, chanfro=0.9, tom=1.1)
    for forma in placas(t):
        for f in par(forma):
            peca(tela, f, paleta, contorno=4, relevo=7.0, altura=9, chanfro=0.4, tom=1.05, **grao)
    if t >= 4:   # a fenda de luz nas placas
        for x in (PLACA_X, 2 * C - PLACA_X):
            fenda(tela, x, C, 12, 118, joia, brilho=acesa)
    if t == 3:   # a placa pequena leva só um rebite
        for x in (PLACA_X, 2 * C - PLACA_X):
            peca(tela, regular(x, C, 11, 24), paleta, contorno=3, sombra=False, relevo=9.0, altura=6, chanfro=0.9, tom=1.1)
    if crista(t):
        peca(tela, crista(t), paleta, contorno=4, relevo=7.0, altura=8, chanfro=0.4, tom=1.08, **grao)
        gema(tela, C, C - R - (40 if t >= 9 else 34), 22 if t >= 9 else 15, joia, brilho=acesa, n=6)
    if t >= 7:   # joia pequena no pé de cada asa
        for x in (PLACA_X + 4, 2 * C - PLACA_X - 4):
            gema(tela, x, C + 118, 9, joia, brilho=acesa * 0.7, n=4)

    if m in HALOS:   # metais altos: a luz que a borda joga em volta
        cor, forca = HALOS[m]
        fundo = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        halo(fundo, tela.split()[3], cor, raio=26, alfa=forca)
        fundo.alpha_composite(tela)
        tela = fundo
    return tela


def coral():
    """A borda do nível 3000: preta (Jhon, 28/11: "o último nível borda
    black"). Obsidiana polida com os filetes, a coroa e os rebites de ouro, e
    o vermelho-coral só nas luzes: a fenda, o rubi e o halo."""
    tela = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ouro_escuro = tuple(int(c * 0.55) for c in OURO[1])

    # a coroa de sete pontas de ouro; asas de quatro lâminas de obsidiana com
    # o fio de ouro; e as presas grandes de ônix por cima
    for forma in coroa(9, n=7):
        peca(tela, forma, OURO, contorno=4, relevo=6.0, altura=6, chanfro=0.5)
    leque = [(20, 232, 88), (40, 208, 78), (60, 180, 70), (80, 150, 62)]
    for i, forma in enumerate(leque_de_asas(leque, PLACA_X - 6, C + 50)):
        pal = OBSIDIANA if i % 2 == 0 else ONIX
        for f in par(forma):
            peca(tela, f, pal, contorno=4, cor_contorno=ouro_escuro, relevo=5.5, altura=7, chanfro=0.55, tom=1.1)
    for f, linha in zip(par(presas(9, tamanho=1.15, larg=96)[0]), espinha_das_presas(1.15)):
        peca(tela, f, ONIX, contorno=4, cor_contorno=ouro_escuro, relevo=6.0, altura=9, chanfro=0.6, tom=1.15, sulcos=sulco_de(linha, 7))
    # a placa de trás e os ombros, em obsidiana com o fio de ouro
    peca(tela, anel(R + GROSSO / 2 + 24, R - GROSSO / 2 - 2), OBSIDIANA, contorno=4, cor_contorno=ouro_escuro, relevo=4.0, altura=10, chanfro=0.7)
    for f in par(ombros()):
        peca(tela, f, OBSIDIANA, contorno=4, cor_contorno=ouro_escuro, relevo=6.0, altura=8, chanfro=0.45)

    # o aro: ouro por baixo e, por cima, os seis segmentos de ônix (o ouro
    # fica nos filetes e nos vértices), com a ranhura gravada
    peca(tela, anel(R + GROSSO / 2 + 2, R - GROSSO / 2), OURO, contorno=5, relevo=8.0, altura=12, chanfro=0.42, tom=1.06)
    for seg in segmentos(R + 14, R - 14, 18):
        peca(tela, seg, ONIX, contorno=2, sombra=False, cor_contorno=ouro_escuro, relevo=5.0, altura=5, chanfro=0.6, tom=1.15,
             sulcos=sulco_do_aro(R, 4))
    labio = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    peca(labio, anel(R - GROSSO / 2 - 2, R - GROSSO / 2 - 12), OURO, contorno=2, sombra=False, relevo=6.0, altura=4, chanfro=0.6, tom=0.8)
    tela.alpha_composite(labio)

    # rebites de ouro, placas laterais de obsidiana com o fio de ouro e a fenda vermelha, crista de ouro com o rubi
    for forma in rebites(1):
        peca(tela, forma, OURO, contorno=3, sombra=False, relevo=9.0, altura=7, chanfro=0.9, tom=1.1)
    for f in par(placa_lateral(PLACA_X, C, 58, 224)):
        peca(tela, f, OBSIDIANA, contorno=4, cor_contorno=ouro_escuro, relevo=6.5, altura=9, chanfro=0.45, tom=1.1)
    for x in (PLACA_X, 2 * C - PLACA_X):
        fenda(tela, x, C, 13, 136, RUBI, brilho=1.0)
        gema(tela, x, C - 96, 8, RUBI, brilho=0.8, n=4)
        gema(tela, x, C + 96, 8, RUBI, brilho=0.8, n=4)
    peca(tela, crista(9, escala=1.12), OURO, contorno=4, relevo=6.5, altura=8, chanfro=0.45, tom=1.08)
    gema(tela, C, C - R - 46, 26, RUBI, brilho=1.0, n=6)
    for x in (PLACA_X + 6, 2 * C - PLACA_X - 6):
        gema(tela, x, C + 124, 10, RUBI, brilho=0.8, n=4)

    # o halo vermelho, mais contido: a borda é preta, a luz é que é coral
    fundo = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    halo(fundo, tela.split()[3], (255, 56, 52), raio=30, alfa=0.42)
    fundo.alpha_composite(tela)
    return fundo


def reduzir(tela, nome):
    # o que importa é o metal, não a cauda do halo: só o que tem corpo conta
    caixa = tela.split()[3].point(lambda v: 255 if v > 40 else 0).getbbox()
    if caixa and (caixa[0] <= 1 or caixa[1] <= 1 or caixa[2] >= S - 1 or caixa[3] >= S - 1):
        print(f"aviso: {nome} encosta na beira da tela {caixa}")
    return tela.resize((OUT, OUT), Image.LANCZOS)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--saida", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "ui", "bordas"))
    p.add_argument("--prancha", nargs="?", const="/tmp/prancha_bordas.png", help="grava a prancha de conferência (caminho opcional)")
    p.add_argument("--so", help="só um metal (1-6) ou 'coral', para testar")
    a = p.parse_args()
    os.makedirs(a.saida, exist_ok=True)
    metais = list(METAIS) if a.so is None else ([] if a.so == "coral" else [int(a.so)])
    todas = {}
    for m in metais:
        for t in range(10):
            img = reduzir(borda(m, t), f"{m}_{t}")
            img.save(os.path.join(a.saida, f"{m}_{t}.png"), optimize=True)
            todas[(m, t)] = img
    if a.so is None or a.so == "coral":
        img = reduzir(coral(), "coral")
        img.save(os.path.join(a.saida, "coral.png"), optimize=True)
        todas[("coral", 0)] = img
    print(f"{len(todas)} bordas em {os.path.abspath(a.saida)}")
    if a.prancha:
        cel = 160
        linhas = sorted({m for m, _ in todas}, key=lambda m: (isinstance(m, str), m))
        pr = Image.new("RGBA", (cel * 10, cel * len(linhas)), (10, 17, 25, 255))
        for (m, t), img in todas.items():
            pr.alpha_composite(img.resize((cel, cel), Image.LANCZOS), (t * cel, linhas.index(m) * cel))
        pr.save(a.prancha)
        print(f"prancha em {a.prancha}")


if __name__ == "__main__":
    main()
