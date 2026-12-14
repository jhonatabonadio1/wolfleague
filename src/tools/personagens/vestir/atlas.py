"""
As contas de textura do `vestir.py`, só com numpy. As imagens são de baixo para cima, como as do Blender: a
linha 0 é v = 0.
"""
import numpy as np


def degrau(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def pontos_do_uv(uv, T):
    """Quem é dono de cada ponto de uma textura de T × T: `uv` são os triângulos no mapa (n, 3, 2), e volta,
    para cada ponto coberto, o índice dele (linha × T + coluna), o triângulo e o lugar dentro dele (as três
    frações que somam 1). Um ponto de folga em volta de cada triângulo: a borda da ilha também é dele; onde
    dois disputam o ponto, fica o que o tem mais para dentro."""
    tex_i, tex_t, tex_b = [], [], []
    for k, p in enumerate(np.asarray(uv, dtype=np.float64) * T):
        x0, x1 = int(max(np.floor(p[:, 0].min()) - 1, 0)), int(min(np.ceil(p[:, 0].max()) + 1, T - 1))
        y0, y1 = int(max(np.floor(p[:, 1].min()) - 1, 0)), int(min(np.ceil(p[:, 1].max()) + 1, T - 1))
        d = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
        if x1 < x0 or y1 < y0 or abs(d) < 1e-9:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        b0 = ((p[1, 1] - p[2, 1]) * (xs - p[2, 0]) + (p[2, 0] - p[1, 0]) * (ys - p[2, 1])) / d
        b1 = ((p[2, 1] - p[0, 1]) * (xs - p[2, 0]) + (p[0, 0] - p[2, 0]) * (ys - p[2, 1])) / d
        b2 = 1.0 - b0 - b1
        folga = 1.0 / max(abs(d) ** 0.5, 1.0)
        m = (b0 >= -folga) & (b1 >= -folga) & (b2 >= -folga)
        if not m.any():
            continue
        iy, ix = np.nonzero(m)
        tex_i.append((iy + y0) * T + (ix + x0))
        tex_t.append(np.full(len(iy), k))
        tex_b.append(np.stack([b0[m], b1[m], b2[m]], 1))
    tex_i = np.concatenate(tex_i); tex_t = np.concatenate(tex_t); tex_b = np.concatenate(tex_b)
    ordem = np.argsort(-tex_b.min(1), kind='stable')
    tex_i, tex_t, tex_b = tex_i[ordem], tex_t[ordem], tex_b[ordem]
    _, primeiro = np.unique(tex_i, return_index=True)
    return tex_i[primeiro], tex_t[primeiro], tex_b[primeiro]


def misturar(valores, tri, fracoes):
    """`valores` por triângulo e canto (n_tri, 3, k) → um por ponto (n_pontos, k)."""
    v = valores[tri]
    return (v * fracoes[:, :, None]).sum(1)


def ler(px, uv):
    """A cor da imagem em cada lugar do mapa (entre os quatro pontos vizinhos)."""
    h, w = px.shape[:2]
    x = np.clip(uv[:, 0] * w - 0.5, 0, w - 1.001); y = np.clip(uv[:, 1] * h - 0.5, 0, h - 1.001)
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); fx = (x - x0)[:, None]; fy = (y - y0)[:, None]
    return (px[y0, x0] * (1 - fx) + px[y0, x0 + 1] * fx) * (1 - fy) + (px[y0 + 1, x0] * (1 - fx) + px[y0 + 1, x0 + 1] * fx) * fy


def caber(px, largura, altura):
    """A imagem no tamanho pedido: pela média de 2 × 2 enquanto sobra o dobro (sem serrilhado), e o resto
    entre os pontos vizinhos."""
    while px.shape[0] >= 2 * altura and px.shape[1] >= 2 * largura:
        px = (px[0::2, 0::2] + px[1::2, 0::2] + px[0::2, 1::2] + px[1::2, 1::2]) * 0.25
    if px.shape[0] == altura and px.shape[1] == largura:
        return px
    ys, xs = np.meshgrid((np.arange(altura) + 0.5) / altura, (np.arange(largura) + 0.5) / largura, indexing='ij')
    return ler(px, np.stack([xs.ravel(), ys.ravel()], 1)).reshape(altura, largura, -1)


def sangrar(cheio, tem, vezes=8):
    """A folga entre as ilhas: a cor do vizinho que tem dono (o filtro da textura lê um pouco além da ilha)."""
    cheio = cheio.copy(); tem = tem.copy()
    for _ in range(vezes):
        soma = np.zeros_like(cheio); conta = np.zeros(tem.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            soma += np.roll(cheio * tem[:, :, None], (dy, dx), (0, 1)); conta += np.roll(tem, (dy, dx), (0, 1))
        novo = ~tem & (conta > 0)
        cheio[novo] = (soma / np.maximum(conta, 1)[:, :, None])[novo]
        tem |= novo
    return cheio


def jpeg_limpo(arquivo):
    """Tira do JPEG os blocos de metadados (EXIF e o perfil de cor: APP1 a APP15). O Blender 5.3 os grava, e
    o Godot não abriu a imagem com eles ("Error loading image", 12/12) — nem solta, nem de dentro do glb."""
    b = open(arquivo, 'rb').read()
    out, i = bytearray(b[:2]), 2
    while i + 4 <= len(b) and b[i] == 0xFF:
        marca, tam = b[i + 1], int.from_bytes(b[i + 2:i + 4], 'big')
        if marca == 0xDA:      # o começo dos dados: o resto vai inteiro
            break
        if not 0xE1 <= marca <= 0xEF:
            out += b[i:i + 2 + tam]
        i += 2 + tam
    out += b[i:]
    open(arquivo, 'wb').write(out)
