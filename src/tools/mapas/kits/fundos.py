"""
As imagens de fundo dos mapas de kit (``Mapa.panorama``): o horizonte recortado, com transparência, que vai em quatro
painéis em volta do mapa — a cidade ao longe (prédios em três planos, janelas, antenas, caixas d'água) e a serra do
deserto. Desenhadas aqui (Pillow), sem foto de ninguém: ``python3 tools/mapas/kits/fundos.py``.
"""
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
W, H = 4096, 1024


# Os quatro planos da cidade ao longe, de trás para a frente:
# (a cor da sombra, a cor do lado do sol, a altura — fração do painel —, a largura em px, o desfoque)
PLANOS_CIDADE = (((166, 182, 208), (188, 198, 216), (0.34, 0.78), (70, 170), 2.2),
                 ((138, 156, 188), (172, 180, 200), (0.26, 0.62), (80, 190), 1.4),
                 ((112, 130, 166), (164, 166, 180), (0.18, 0.48), (90, 220), 0.8),
                 ((90, 104, 140), (158, 150, 156), (0.10, 0.30), (110, 260), 0.0))


def cidade(arquivo='cidade', semente=19, bruma=(214, 220, 230), planos=PLANOS_CIDADE, torre=0.10, bruma_de=0.55, geral=(0.42, 0.28, 0.14, 0.0)):
    """A cidade ao longe (refeita em dez/2026; Jhon: "esse fundo da cidade também pode melhorar, tá bem mal feito" — era
    uma fileira de recortes brancos com pontinhos de janela). Agora são quatro planos pintados como o ar pinta: o de
    trás quase da cor do céu, o da frente mais escuro e mais quente; cada prédio com um lado no sol e outro na sombra
    (lê-se o volume), faixas de andar em vez de pontos, coroas diferentes (recuo, agulha, caixa d'água, grua), e a base
    de todos se desfazendo na bruma. O painel emenda na volta (os prédios da ponta entram dos dois lados).

    ``torre``: a fração dos prédios que passam dos outros; ``bruma_de``: de que altura do painel (fração, de cima) para
    baixo a base se desfaz na bruma; ``geral``: quanto de bruma cada plano inteiro leva, do de trás ao da frente. Com os valores padrão sai o ``cidade.png`` da Cidade; a Obra chama com os dela."""
    rnd = random.Random(semente); im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for plano, (sombra, sol, alto, largo, borrao) in enumerate(planos):
        cam = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(cam); x = -rnd.randint(0, 80); predios = []
        while x < W:
            w = rnd.randint(*largo); h = int(H * rnd.uniform(*alto))
            if rnd.random() < torre: h = int(h * 1.45)                       # a torre que passa das outras
            predios.append((x, w, min(h, int(H * 0.94)), rnd.random(), rnd.random())); x += w + rnd.randint(-10, 34)
        for x0, w, h, tipo, sorte in predios:
            for x in (x0, x0 - W, x0 + W):                                   # emenda na volta
                if x + w < 0 or x > W: continue
                topo = H - h; lado = int(w * (0.28 + 0.18 * sorte))          # a face no sol, à esquerda
                d.rectangle([x, topo, x + w, H], fill=sombra + (255,)); d.rectangle([x, topo, x + lado, H], fill=sol + (255,))
                # as faixas de andar: um tom abaixo, largas, de fora a fora (de longe o vidro é uma faixa, não um ponto)
                passo = (30, 26, 22, 18)[3 - plano] if plano else 14; faixa = tuple(int(c * 0.90) for c in sombra); faixa_sol = tuple(int(c * 0.93) for c in sol)
                if sorte < 0.72:
                    for y in range(topo + passo, H - 4, passo):
                        d.rectangle([x + lado + 4, y, x + w - 4, y + passo * 0.42], fill=faixa + (255,)); d.rectangle([x + 3, y, x + lado - 2, y + passo * 0.42], fill=faixa_sol + (255,))
                else:                                                        # a fachada de pilares: riscos em pé
                    for xx in range(int(x + lado + 6), int(x + w - 4), max(8, passo // 2)): d.rectangle([xx, topo + 8, xx + 2, H], fill=faixa + (255,))
                # a coroa
                if tipo < 0.22:
                    r = int(w * 0.18); d.rectangle([x + r, topo - h * 0.07, x + w - r, topo], fill=sombra + (255,)); d.rectangle([x + r, topo - h * 0.07, x + r + lado * 0.6, topo], fill=sol + (255,))
                elif tipo < 0.34:
                    r = int(w * 0.18); d.rectangle([x + r, topo - h * 0.06, x + w - r, topo], fill=sombra + (255,)); d.rectangle([x + r * 2, topo - h * 0.11, x + w - r * 2, topo], fill=sombra + (255,))
                    d.line([(x + w / 2, topo - h * 0.11), (x + w / 2, topo - h * 0.11 - 40 - 60 * sorte)], fill=sombra + (255,), width=3)
                elif tipo < 0.46: d.polygon([(x, topo), (x + lado, topo - w * 0.32), (x + w, topo)], fill=sombra + (255,)); d.polygon([(x, topo), (x + lado, topo - w * 0.32), (x + lado, topo)], fill=sol + (255,))
                elif tipo < 0.58:                                            # a caixa d'água nos pés
                    cx = x + w * (0.3 + 0.4 * sorte); d.rectangle([cx - 13, topo - 34, cx + 13, topo - 12], fill=sombra + (255,)); d.polygon([(cx - 15, topo - 34), (cx, topo - 46), (cx + 15, topo - 34)], fill=sombra + (255,))
                    d.line([(cx - 10, topo - 12), (cx - 12, topo)], fill=sombra + (255,), width=2); d.line([(cx + 10, topo - 12), (cx + 12, topo)], fill=sombra + (255,), width=2)
                elif tipo < 0.66 and plano >= 2:                             # a grua de uma obra
                    cx = x + w * 0.5; alt = 90 + 60 * sorte; d.line([(cx, topo), (cx, topo - alt)], fill=sombra + (255,), width=4)
                    d.line([(cx - 40, topo - alt + 6), (cx + 130, topo - alt + 6)], fill=sombra + (255,), width=3); d.line([(cx, topo - alt - 16), (cx + 130, topo - alt + 6)], fill=sombra + (255,), width=1)
                elif tipo < 0.78: d.rectangle([x + w * 0.55, topo - 16, x + w * 0.85, topo], fill=sombra + (255,))
        if borrao: cam = cam.filter(ImageFilter.GaussianBlur(borrao))
        # a bruma: a base de cada plano vai para a cor do ar, e o plano inteiro um pouco (mais o de trás)
        px = cam.load(); geral_ = geral[plano]
        import numpy as np
        a = np.asarray(cam, float); y = np.linspace(0, 1, H)[:, None, None]; sobe = np.clip((y - bruma_de) / (1 - bruma_de), 0, 1) ** 1.6 * 0.75
        mistura = np.clip(geral_ + sobe, 0, 1); a[..., :3] = a[..., :3] * (1 - mistura) + np.array(bruma, float) * mistura
        im = Image.alpha_composite(im, Image.fromarray(a.astype('uint8'), 'RGBA'))
    im.paste((0, 0, 0, 0), (0, H - 6, W, H))          # a última linha não vaza para o alto do painel (a textura repete)
    im.save(os.path.join(RAIZ, 'assets', 'mapas', 'fundos', f'{arquivo}.png'))


def obra():
    """O centro da cidade visto do alto do prédio da Obra (Jhon, 11/12: "coloque um fundo de cidade igual tem no mapa
    cidade, tô achando ele muito pelado"): a mesma pintura da Cidade, com os prédios altos — a Obra está a 50 m, entre
    torres — e a base de cada um se desfazendo mais embaixo, no branco das nuvens (o painel vai até dentro do mar de
    nuvens do precipício, e as torres parecem nascer dele). Mais torres que passam das outras, prédios mais largos."""
    # (os planos mais escuros que os da Cidade, e com menos bruma: o painel fica a 192 m, dentro da névoa do mapa, que
    # já clareia tudo por conta própria — com as cores da Cidade as torres saíam quase brancas contra o céu)
    planos = (((150, 168, 200), (178, 190, 212), (0.50, 0.92), (90, 220), 2.0),
              ((116, 136, 176), (160, 170, 194), (0.42, 0.80), (100, 240), 1.2),
              ((86, 104, 146), (150, 152, 170), (0.34, 0.66), (110, 270), 0.6),
              ((62, 74, 110), (140, 130, 140), (0.26, 0.52), (130, 320), 0.0))
    cidade('obra', semente=23, bruma=(222, 226, 234), planos=planos, torre=0.16, bruma_de=0.66, geral=(0.30, 0.16, 0.06, 0.0))


def serra():
    """O horizonte do deserto: dunas largas e redondas em três planos (Jhon, 20/11: "montes mais arredondados e largos"),
    a de trás clara e azulada pela distância, com a face de sombra de cada duna."""
    import math
    rnd = random.Random(11); im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for plano, (cor, alto, ondas, sombra) in enumerate((((222, 200, 176), 0.62, (2, 3, 5), 0.93), ((206, 174, 136), 0.44, (3, 4, 7), 0.9), ((186, 148, 104), 0.27, (4, 5, 9), 0.86))):
        cam = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(cam)
        fases = [rnd.uniform(0, 2 * math.pi) for _ in ondas]
        def topo(x):          # senos de período inteiro: o painel emenda na volta
            t = 2 * math.pi * x / W; y = sum(math.sin(t * k + f) / (i + 1.4) for i, (k, f) in enumerate(zip(ondas, fases)))
            return H - int(H * alto * (0.72 + 0.2 * y))
        pts = [(x, topo(x)) for x in range(0, W + 1, 8)]
        d.polygon([(0, H)] + pts + [(W, H)], fill=cor + (255,))
        # a face de sombra: do alto de cada duna para a direita, uma faixa mais escura que acompanha a curva
        escuro = tuple(int(c * sombra) for c in cor)
        for i in range(1, len(pts) - 1):
            if pts[i][1] < pts[i - 1][1] or pts[i + 1][1] <= pts[i][1]: continue
            j = i
            while j < len(pts) - 1 and pts[j + 1][1] > pts[j][1]: j += 1
            if j - i > 6: d.polygon(pts[i:j + 1] + [(pts[j][0], H), (pts[i][0] + (pts[j][0] - pts[i][0]) // 3, H)], fill=escuro + (255,))
        im = Image.alpha_composite(im, cam.filter(ImageFilter.GaussianBlur(0.8)))
    im.paste((0, 0, 0, 0), (0, H - 6, W, H))
    im.save(os.path.join(RAIZ, 'assets', 'mapas', 'fundos', 'serra.png'))


def neon():
    """O horizonte do Neon (Jhon, 20/11: "prédios bem altos, com letreiros", como a cidade à noite das referências):
    arranha-céus em três planos contra a noite — os de trás roxos de névoa, os da frente quase pretos —, cada um com as
    janelas acesas na cor dele (ciano, magenta, âmbar), faixas de LED, letreiros em pé e a luz de aviso no alto."""
    rnd = random.Random(23); im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    luzes = [(60, 220, 255), (255, 70, 200), (255, 170, 60), (150, 110, 255), (90, 255, 170), (255, 255, 255)]
    planos = (((70, 44, 110), (0.55, 0.98), (90, 190), 0.55), ((40, 28, 78), (0.38, 0.82), (80, 200), 0.8), ((16, 14, 36), (0.20, 0.56), (90, 230), 1.0))
    for plano, (cor, alto, largo, brilho) in enumerate(planos):
        cam = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(cam); x = -rnd.randint(0, 80)
        while x < W:
            w = rnd.randint(*largo); h = int(H * rnd.uniform(*alto)); topo = H - h; luz = rnd.choice(luzes)
            luz = tuple(int(c * brilho + cor[i] * (1 - brilho)) for i, c in enumerate(luz))
            d.rectangle([x, topo, x + w, H], fill=cor + (255,))
            tipo = rnd.random()
            if tipo < 0.3:                                                   # a coroa em degraus e a agulha
                d.rectangle([x + w * 0.18, topo - h * 0.06, x + w * 0.82, topo], fill=cor + (255,)); d.rectangle([x + w * 0.38, topo - h * 0.11, x + w * 0.62, topo], fill=cor + (255,))
                d.line([(x + w / 2, topo - h * 0.11), (x + w / 2, topo - h * 0.11 - rnd.randint(40, 110))], fill=cor + (255,), width=3)
                d.ellipse([x + w / 2 - 4, topo - h * 0.11 - 8, x + w / 2 + 4, topo - h * 0.11], fill=(255, 60, 60, 255))
            elif tipo < 0.5: d.polygon([(x, topo), (x + w * 0.5, topo - w * 0.7), (x + w, topo)], fill=cor + (255,))
            elif tipo < 0.65: d.polygon([(x, topo), (x, topo - w * 0.35), (x + w, topo)], fill=cor + (255,))
            estilo = rnd.random()
            if estilo < 0.4:                                                 # janelas em grade, umas acesas
                pw, ph = (10, 14) if plano == 2 else (7, 10) if plano == 1 else (5, 7)
                for wy in range(topo + 16, H - 8, ph + pw - 2):
                    for wx in range(x + 8, x + w - pw - 4, pw + 6):
                        r = rnd.random()
                        if r < 0.5: d.rectangle([wx, wy, wx + pw, wy + ph], fill=tuple(int(c * (0.55 + 0.45 * rnd.random())) for c in luz) + (255,))
            elif estilo < 0.75:                                              # faixas de LED por andar
                passo = rnd.choice((14, 18, 24))
                for wy in range(topo + 12, H - 8, passo): d.rectangle([x + 6, wy, x + w - 6, wy + max(2, passo // 5)], fill=luz + (255,))
            else:                                                            # filetes em pé
                passo = rnd.choice((10, 14))
                for wx in range(x + 8, x + w - 6, passo): d.rectangle([wx, topo + 10, wx + 2, H], fill=luz + (255,))
            if rnd.random() < 0.5 and w > 110:                               # o letreiro em pé, com os "caracteres" em blocos
                lw = rnd.randint(26, 40); lh = int(h * rnd.uniform(0.25, 0.5)); lx = x + rnd.randint(8, w - lw - 8); ly = topo + rnd.randint(20, max(21, h // 4))
                cl = rnd.choice(luzes); d.rectangle([lx, ly, lx + lw, ly + lh], fill=tuple(int(c * 0.22) for c in cl) + (255,), outline=cl + (255,), width=3)
                for k in range(ly + 8, ly + lh - lw, lw):
                    for _ in range(3):
                        a, b = rnd.randint(4, lw - 12), rnd.randint(0, lw - 14); d.rectangle([lx + a, k + b, lx + a + rnd.randint(4, 10), k + b + rnd.randint(3, 8)], fill=cl + (255,))
            x += w + rnd.randint(-10, 30)
        if plano < 2: cam = cam.filter(ImageFilter.GaussianBlur(1.4 - 0.6 * plano))
        im = Image.alpha_composite(im, cam)
    # o clarão de cada luz (o ar úmido da noite) e a névoa roxa que sobe do chão
    clarao = im.filter(ImageFilter.GaussianBlur(9)); im = Image.alpha_composite(im, Image.blend(Image.new('RGBA', (W, H), (0, 0, 0, 0)), clarao, 0.55))
    nev = Image.new('RGBA', (W, H), (0, 0, 0, 0)); dn = ImageDraw.Draw(nev)
    for y in range(H // 2, H): dn.line([(0, y), (W, y)], fill=(120, 60, 170, int(150 * ((y - H / 2) / (H / 2)) ** 1.6)))
    im = Image.alpha_composite(im, nev)
    im.paste((0, 0, 0, 0), (0, H - 6, W, H))
    im.save(os.path.join(RAIZ, 'assets', 'mapas', 'fundos', 'neon.png'))


def ceu_noite():
    """O céu do Neon (``assets/mapas/ceus/noite_neon.hdr``, 2048 × 1024): noite azul-violeta, mais clara e magenta no
    horizonte (a luz da cidade no ar), a faixa da galáxia atravessando, estrelas — e escuro embaixo."""
    import numpy as np
    w, h = 2048, 1024; rnd = np.random.default_rng(31)
    v = (np.arange(h) + 0.5) / h; u = (np.arange(w) + 0.5) / w; lat = (0.5 - v) * np.pi; lon = (u - 0.5) * 2 * np.pi
    LA, LO = np.meshgrid(lat, lon, indexing='ij'); alt = np.clip(LA / (np.pi / 2), -1, 1)
    def rampa(x, a, b): return np.clip((x - a) / (b - a), 0, 1)
    topo = np.array([0.010, 0.012, 0.050]); meio = np.array([0.050, 0.030, 0.150]); horiz = np.array([0.42, 0.14, 0.50]); chao = np.array([0.020, 0.012, 0.035])
    t = rampa(alt, 0.0, 1.0)[..., None]
    ceu = horiz * (1 - rampa(alt, 0.0, 0.22)[..., None]) + meio * (rampa(alt, 0.0, 0.22) * (1 - rampa(alt, 0.22, 0.8)))[..., None] + topo * rampa(alt, 0.22, 0.8)[..., None]
    ceu += horiz * (np.exp(-(alt / 0.10) ** 2) * (0.6 + 0.4 * np.sin(LO * 2 + 1.0)))[..., None] * 0.5          # o clarão da cidade, mais forte de um lado
    # a galáxia: uma faixa inclinada, de nuvens claras
    D = np.stack([np.cos(LA) * np.sin(LO), np.sin(LA), np.cos(LA) * np.cos(LO)], -1); eixo = np.array([0.35, 0.55, 0.76]); eixo /= np.linalg.norm(eixo)
    dist = np.abs(D @ eixo)
    def ruido(escala, semente):
        r = np.random.default_rng(semente); p = r.random((h // escala + 2, w // escala + 2))
        p = np.kron(p, np.ones((escala, escala)))[:h, :w]
        from PIL import Image as _I, ImageFilter as _F
        return np.asarray(_I.fromarray(np.uint8(p * 255)).filter(_F.GaussianBlur(escala * 0.6)), float) / 255
    nuvem = 0.6 * ruido(64, 1) + 0.3 * ruido(24, 2) + 0.1 * ruido(8, 3)
    faixa = np.exp(-(dist / 0.16) ** 2) * rampa(nuvem, 0.35, 0.75) * rampa(alt, 0.02, 0.3)
    ceu += faixa[..., None] * np.array([0.30, 0.16, 0.50]) + (np.exp(-(dist / 0.05) ** 2) * rampa(alt, 0.05, 0.3))[..., None] * np.array([0.10, 0.10, 0.22])
    # as estrelas: mais onde a galáxia passa; umas poucas grandes
    n = 5200; ys = (np.arccos(rnd.uniform(0.02, 1, n)) / np.pi * h).astype(int).clip(0, h - 1); xs = rnd.integers(0, w, n)
    forca = rnd.uniform(0.3, 1.0, n) ** 3 * (1 + 3 * faixa[ys, xs]); cor = np.stack([rnd.uniform(0.75, 1, n), rnd.uniform(0.8, 1, n), np.ones(n)], 1)
    est = np.zeros((h, w, 3)); np.add.at(est, (ys, xs), cor * forca[:, None] * 2.2)
    grandes = rnd.integers(0, n, 60)
    for k in grandes:
        y, x = ys[k], xs[k]
        for dy, dx, g in ((0, 1, 0.5), (0, -1, 0.5), (1, 0, 0.5), (-1, 0, 0.5), (0, 2, 0.2), (0, -2, 0.2), (2, 0, 0.2), (-2, 0, 0.2)):
            if 0 <= y + dy < h: est[y + dy, (x + dx) % w] += cor[k] * g * 2.5
    ceu += est * rampa(alt, 0.03, 0.2)[..., None]
    ceu = np.where((alt < 0)[..., None], chao * (1 + 2 * np.exp(alt * 8))[..., None], ceu)
    # Radiance .hdr sem compressão (RGBE)
    m = np.maximum(ceu.max(2), 1e-9); e = np.ceil(np.log2(m)).astype(int); f = ceu / (2.0 ** e)[..., None]
    rgbe = np.zeros((h, w, 4), np.uint8); rgbe[..., :3] = np.clip(f * 256, 0, 255).astype(np.uint8); rgbe[..., 3] = np.clip(e + 128, 0, 255)
    um = (rgbe[..., 0] == 1) & (rgbe[..., 1] == 1) & (rgbe[..., 2] == 1); rgbe[um, 0] = 2          # (1, 1, 1, e) é repetição no formato antigo
    rgbe[(rgbe[..., 0] == 2) & (rgbe[..., 1] == 2), 1] = 3                                          # e (2, 2, …) abre uma linha comprimida
    with open(os.path.join(RAIZ, 'assets', 'mapas', 'ceus', 'noite_neon.hdr'), 'wb') as arq:
        arq.write(b"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y %d +X %d\n" % (h, w)); arq.write(rgbe.tobytes())


def nuvens(lado=512, semente=7):
    """O ruído das nuvens do céu calculado (``assets/mapas/ceus/ceu_nuvens.gdshader``), que se repete sem emenda nos
    quatro lados: no vermelho a forma grande (as massas de nuvem), no verde a média (os gomos: células arredondadas),
    no azul o miúdo (a borda esfiapada). Cada canal é espalhado de 0 a 1 por igual (a ``cobertura`` do céu passa a
    ser, de fato, a fração dele que é nuvem)."""
    import numpy as np
    rng = np.random.default_rng(semente); fx = np.fft.fftfreq(lado)[:, None] * lado; fy = np.fft.fftfreq(lado)[None, :] * lado; f = np.hypot(fx, fy); f[0, 0] = 1.0

    def manchas(expoente, de=1.0, ate=1e9):
        """Ruído de espectro 1/f^expoente (só as ondas entre ``de`` e ``ate`` por lado): repete-se por construção."""
        e = (rng.normal(size=(lado, lado)) + 1j * rng.normal(size=(lado, lado))) / f ** expoente * ((f >= de) & (f <= ate))
        return np.fft.ifft2(e).real

    def gomos(pontos):
        """Células arredondadas: 1 no meio de cada uma, 0 na divisa (a distância ao ponto mais perto, no toro)."""
        p = rng.random((pontos, 2)) * lado; yy, xx = np.mgrid[0:lado, 0:lado]; d = np.full((lado, lado), 1e9)
        for x, y in p:
            dx = np.abs(xx - x); dy = np.abs(yy - y); d = np.minimum(d, np.hypot(np.minimum(dx, lado - dx), np.minimum(dy, lado - dy)))
        return 1.0 - d / d.max()

    def igual(a):
        """Espalha os valores de 0 a 1 por igual (cada valor vira a fração dos pontos que ficam abaixo dele)."""
        o = np.argsort(a, axis=None); r = np.empty(a.size); r[o] = np.linspace(0.0, 1.0, a.size); return r.reshape(a.shape)

    grande = igual(manchas(1.75, 2, 40) + 0.35 * (gomos(14) - 0.5) * manchas(1.75, 2, 40).std() * 4)
    media = igual(0.6 * gomos(60) + 0.4 * gomos(180) + 0.5 * igual(manchas(1.5, 6, 90)))
    miudo = igual(manchas(1.2, 16, 200) + 0.3 * gomos(700))
    im = Image.fromarray((np.dstack([grande, media, miudo]) * 255 + 0.5).astype(np.uint8), 'RGB')
    im.save(os.path.join(RAIZ, 'assets', 'mapas', 'ceus', 'nuvens_ruido.png'))


if __name__ == '__main__':
    os.makedirs(os.path.join(RAIZ, 'assets', 'mapas', 'fundos'), exist_ok=True)
    os.makedirs(os.path.join(RAIZ, 'assets', 'mapas', 'ceus'), exist_ok=True)
    quais = sys.argv[1:] or ['cidade', 'obra', 'serra', 'neon', 'ceu_noite', 'nuvens']
    for q in quais: globals()[q]()
    print('fundos:', ', '.join(quais))
