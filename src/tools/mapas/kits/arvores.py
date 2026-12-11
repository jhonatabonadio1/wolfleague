"""
As copas das árvores dos kits de paleta, refeitas (a Cidade, dez/2026).

A árvore do kit é uma bolha de poucas faces, cada uma de um tom: de perto, lê-se cada triângulo (Jhon: "meio roblox").
``copa`` troca as faces verdes de uma peça por uma copa em **gomos** — várias esferas amassadas, juntas, com a normal
puxada para fora do meio da copa: a luz desliza de um gomo para o outro e a árvore fica redonda, cheia, sem faceta.
O tronco e os galhos (o que não é verde) ficam como estão. ``alisar`` só troca a normal das faces verdes pela média das
vizinhas (o pinheiro em andares: fica o desenho, sai a faceta).

As duas mexem na peça **do kit carregado** (``kit.pecas[nome]``), antes de a ``Montagem`` pôr as peças: o mapa que
chama é que ganha a árvore nova. O material das faces continua saindo da cor da paleta (``kits/detalhe.py``: o verde é
folhagem), e o acabamento da folhagem é do shader (``superficie.gdshader``, ``folhagem``).
"""
import numpy as np



def _cores(kit, uv):
    from PIL import Image
    if not hasattr(kit, '_tex_inteira'): kit._tex_inteira = np.asarray(Image.open(kit.textura).convert('RGB'), float) / 255
    t = kit._tex_inteira; H, W = t.shape[:2]; c = uv.mean(1)
    return t[np.clip((c[:, 1] % 1 * H).astype(int), 0, H - 1), np.clip((c[:, 0] % 1 * W).astype(int), 0, W - 1)]


def _verdes(kit, p):
    """As faces verdes de uma peça (a mesma conta de ``detalhe.Faces.verde``)."""
    cor = _cores(kit, p.uv); mx, mn = cor.max(1), cor.min(1); d = mx - mn; r, g, b = cor[:, 0], cor[:, 1], cor[:, 2]
    with np.errstate(divide='ignore', invalid='ignore'):
        h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60.0
    h = np.where(d > 1e-6, h, 0.0); s = np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0.0)
    return (h >= 55) & (h <= 165) & (s >= 0.28), cor


def icosfera(divisoes=2):
    """Uma esfera de triângulos iguais: (vértices na esfera de raio 1, faces)."""
    f = (1 + 5 ** 0.5) / 2
    v = [(-1, f, 0), (1, f, 0), (-1, -f, 0), (1, -f, 0), (0, -1, f), (0, 1, f), (0, -1, -f), (0, 1, -f), (f, 0, -1), (f, 0, 1), (-f, 0, -1), (-f, 0, 1)]
    t = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    v = [np.array(x, float) / np.linalg.norm(x) for x in v]
    for _ in range(divisoes):
        meio = {}; novo = []

        def m(a, b):
            k = (min(a, b), max(a, b))
            if k not in meio:
                x = v[a] + v[b]; v.append(x / np.linalg.norm(x)); meio[k] = len(v) - 1
            return meio[k]
        for a, b, c in t:
            ab, bc, ca = m(a, b), m(b, c), m(c, a); novo += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
        t = novo
    return np.array(v), np.array(t)


def copa(kit, nome, semente=1, gomos=7, divisoes=2, fora=0.55):
    """Troca as faces verdes da peça ``nome`` por uma copa de ``gomos`` esferas amassadas. ``fora``: quanto a normal de
    cada gomo é puxada para a direção que sai do meio da copa (0 = cada gomo uma bola; 1 = a copa uma bola só)."""
    p = kit.pecas[nome]; verde, cor = _verdes(kit, p)
    if not verde.any(): return p
    rnd = np.random.default_rng(semente); q = p.pos[verde].reshape(-1, 3); lo, hi = q.min(0), q.max(0); meio = (lo + hi) / 2; raio = (hi - lo) / 2
    # os verdes da paleta desta árvore, do mais escuro ao mais claro: os gomos de baixo levam o escuro, os de cima o claro
    uvs = p.uv[verde].mean(1); brilho = cor[verde].max(1); ordem = np.argsort(brilho)
    tons = [uvs[ordem[int(k * (len(ordem) - 1))]] for k in (0.15, 0.5, 0.85)]
    V, F = icosfera(divisoes)
    # onde vai cada gomo: um grande no meio, um no alto, os outros em volta (a copa enche a caixa da de antes)
    # (a copa nova enche a caixa da de antes, até embaixo: o que a bolha tapava — o alto da barra de colisão do tronco,
    # a parede invisível da beira atrás da árvore — continua tapado; TiroDeCimaCidade)
    centros = [(np.array([0.0, -0.08, 0.0]), 0.86), (np.array([0.05, 0.50, -0.05]), 0.52)]
    for k in range(gomos - 2):
        a = 2 * np.pi * (k + rnd.uniform(-0.25, 0.25)) / (gomos - 2); y = rnd.uniform(-0.42, 0.22)
        centros.append((np.array([np.cos(a) * 0.50, y, np.sin(a) * 0.50]), rnd.uniform(0.48, 0.58)))
    pos, nor, uv = [], [], []
    for c, r in centros:
        fase = rnd.uniform(0, 6.28, 3); amassa = np.array([1.0, rnd.uniform(0.78, 0.92), 1.0])
        # a bola com calombos (três senos), amassada na altura
        calombo = 1.0 + 0.10 * (np.sin(V[:, 0] * 3.1 + fase[0]) * np.sin(V[:, 1] * 2.7 + fase[1]) + 0.6 * np.sin(V[:, 2] * 4.3 + fase[2]))
        P = (c + V * calombo[:, None] * r * amassa) * raio + meio
        N = V / amassa; N /= np.linalg.norm(N, axis=1, keepdims=True)
        S = (P - meio) / raio; S /= np.maximum(np.linalg.norm(S, axis=1, keepdims=True), 1e-6)
        N = N * (1 - fora) + S * fora; N /= np.linalg.norm(N, axis=1, keepdims=True)
        tom = tons[0] if c[1] < -0.15 else tons[2] if c[1] > 0.2 else tons[1]
        Pf, Nf = P[F], N[F]
        # a frente do triângulo para fora (a ordem dos vértices): o desenho mostra os dois lados, mas a colisão que se
        # tira de uma malha só segura de frente — de costas, o raio atravessava a copa (TiroDeCimaCidade)
        avesso = (np.cross(Pf[:, 1] - Pf[:, 0], Pf[:, 2] - Pf[:, 0]) * Nf.sum(1)).sum(1) < 0
        Pf[avesso] = Pf[avesso][:, ::-1]; Nf[avesso] = Nf[avesso][:, ::-1]
        pos.append(Pf); nor.append(Nf); uv.append(np.tile(tom, (len(F), 3, 1)))
    fica = ~verde
    # (na própria peça: a cena de demonstração já guardou a peça em cada item, não o nome)
    caixa = (p.lo, p.hi, p.tam)
    p.__init__(nome, np.concatenate([p.pos[fica]] + pos), np.concatenate([p.normal[fica]] + nor), np.concatenate([p.uv[fica]] + uv))
    # a caixa da peça continua a de antes: é por ela que o mapa acha o pé do tronco (a barra de colisão) e encosta a
    # peça nas outras — com a caixa da copa nova o tronco de colisão saía de onde se vê o tronco (TiroDeCimaCidade)
    p.lo, p.hi, p.tam = caixa
    return p


def alisar(kit, nome, angulo=70.0, tudo=False):
    """Tira a faceta da peça ``nome``: a normal de cada vértice passa a ser a média das faces que se encontram nele e
    fazem menos de ``angulo`` graus com a face (a quina viva continua viva). Só as faces verdes — a folhagem —, ou a
    peça inteira com ``tudo`` (o carro, o barril, o hidrante: o que é redondo e o kit fez em gomos)."""
    p = kit.pecas[nome]; onde = np.ones(len(p.pos), bool) if tudo else _verdes(kit, p)[0]
    if not onde.any(): return p
    P = p.pos[onde]; g = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); area = np.linalg.norm(g, axis=1, keepdims=True); g = g / np.maximum(area, 1e-12)
    g = np.where((g * p.normal[onde].sum(1)).sum(1, keepdims=True) < 0, -g, g)
    lim = np.cos(np.radians(angulo)); N = p.normal.copy(); novo = np.zeros_like(P)
    _, vert = np.unique(np.round(P.reshape(-1, 3), 3), axis=0, return_inverse=True); vert = vert.reshape(-1, 3)
    em = {}
    for i in range(len(P)):
        for v in vert[i]: em.setdefault(int(v), []).append(i)
    em = {v: np.array(l) for v, l in em.items()}
    for i in range(len(P)):
        for k in range(3):
            viz = em[int(vert[i, k])]; ok = viz[(g[viz] @ g[i]) > lim]; n = (g[ok] * area[ok]).sum(0)
            novo[i, k] = n / max(np.linalg.norm(n), 1e-9)
    N[onde] = novo
    p.normal = N
    return p
