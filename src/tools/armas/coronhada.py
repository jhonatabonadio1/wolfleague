#!/usr/bin/env python3
"""
A coronhada do AR-15 em primeira pessoa (pedido do Jhon, 18/11: "coronhada deve
ser uma animação de bater com a arma: ele vira a arma para a frente e bate com a
lateral dela").

    python3 tools/armas/coronhada.py assets/armas/fp/ar15.glb [outro.glb ...]
        [--ficha assets/armas/fp/bracos.json]

Um clipe novo no conjunto, `coronhada` (0,40 s): a arma recolhe um instante para
o ombro já virando, gira até a coronha vir para a frente (o cano passa para a
esquerda e aponta para trás) e é socada com a coronha; depois volta. É a dos
fuzis; a da pistola, de uma mão, é do `coronhada_pistola.py`.

Diferente da mira (tools/armas/mira.py), aqui não dá para mexer o conjunto
inteiro: girando tudo junto, os cotovelos (os braços acabam neles) apareciam no
meio da tela. Então **só a arma se move, e os braços a acompanham**: para cada
quadro, as mãos ficam onde estavam na arma e o cotovelo é recalculado com o
ombro parado (cinemática inversa de dois ossos, o cotovelo dobrando para o mesmo
lado da pose parada). Os dedos ficam como estão.

Rodar de novo troca o clipe antigo pelo novo.
"""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'rugido'))
import mira
from mira import Conjunto, euler, rigido, matq, FPS

NOME = 'coronhada'
DURA = 0.40
# tempo (s): (pitch, yaw, roll) em graus; (x, y, z) em metros, no espaço do olho
# (x direita, y cima, -z frente). yaw +: cano para a esquerda.
# Refeita a pedido do Jhon (18/11: "mais rápida, uma coronhada rápida e uma leve
# empurrada com a arma"; 19/11: "coronhada deve ser mais rápida"): o golpe chega
# em 0,075 s, a arma segue empurrando um pouco e volta.
# 26/11 ("ajuste para ficar mais próximo de uma coronhada"; "estou achando meio
# lento das armas"; "melhore o dinamismo e a fluidez"): quem bate é a **coronha**.
# A arma chega atravessada e não para: a coronha segue, socada da borda da tela
# para o meio (a arma gira até 90° e anda 5 cm para a esquerda e 4 para a
# frente depois do golpe); antes ficava parada a 74°, de lado. Além de 90° o
# braço direito passa por dentro da câmera. Não fica mais parada no fim (eram 0,06 s) e
# volta em 0,16 s em vez de 0,20; o resto do tempo do clipe (até 0,40 s, o da
# regra) é a arma assentando. O caminho entre as chaves é contínuo (``Curva``, sem
# parar em cada chave como antes).
CHAVES = [
    (0.000, (0, 0, 0), (0.000, 0.000, 0.000)),
    (0.032, (5, 24, -8), (0.000, 0.012, 0.040)),      # recolhe para o ombro, já virando
    (0.075, (-5, 80, -16), (-0.085, 0.045, -0.075)),   # o golpe: a arma atravessada, a coronha na frente
    (0.120, (-7, 90, -18), (-0.135, 0.050, -0.115)),   # a coronha segue, socada para o meio da tela
    (0.165, (-5, 84, -16), (-0.105, 0.047, -0.090)),   # começa a voltar
    (0.290, (1, -4, 1), (0.004, -0.004, 0.008)),       # passa um pouco do lugar
    (0.350, (0, 0, 0), (0.000, 0.000, 0.000)),
    (0.400, (0, 0, 0), (0.000, 0.000, 0.000)),
]

# O golpe deslocado, por arma (m, no olho; some no começo e no fim do clipe, acompanhando o giro). Nas armas que ficam mais
# baixas e à direita na tela (as de luneta) e na escopeta (a mão direita no pescoço da coronha, mais alta) o braço
# direito, que vem do ombro, passava a menos de 3,3 cm do olho no golpe — o plano de corte da câmera — e via-se o braço
# por dentro (Jhon, 07/12: "a coronhada, tô vendo por dentro do braço direito, isso não pode"). Medido na pele das mãos
# padrão: M4A4, AK-74 e SCAR-H ficam a 8–9 cm do olho; com o deslocamento, estas também (``EXTRA`` vale para a arma e
# para as pinturas dela: o começo do nome do arquivo).
EXTRA = dict(timberwolf=(0.10, 0.0, 0.03), sks=(0.10, 0.0, 0.03))


def _de_cima(recolhe, bate, passa=1.15, tempos=(0.050, 0.092, 0.132, 0.180, 0.300)):
    """As chaves de um golpe de cima para baixo: a arma arma para o alto e para trás (``recolhe``: (pitch, yaw, roll) em
    graus e (x, y, z) em metros, no olho), desce atravessando a tela até ``bate``, segue um pouco além (``passa``) e
    volta passando um nada do lugar. ``tempos``: quando acaba de armar, quando bate, o fim do que segue, o começo da
    volta e o instante em que passa do lugar."""
    (rr, rm), (br, bm) = ((np.asarray(g, float), np.asarray(m, float)) for g, m in (recolhe, bate)); t1, t2, t3, t4, t5 = tempos
    return [(0.000, (0, 0, 0), (0.0, 0.0, 0.0)), (t1, tuple(rr), tuple(rm)), (t2, tuple(br), tuple(bm)),
            (t3, tuple(br * np.array([1.0, 1.10, 1.05])), tuple(bm * passa)), (t4, tuple(br * 0.92), tuple(bm * 0.92)),
            (t5, (-2, -3, 2), (0.004, -0.005, 0.010)), (0.360, (0, 0, 0), (0.0, 0.0, 0.0)), (0.400, (0, 0, 0), (0.0, 0.0, 0.0))]


# O golpe próprio de uma arma, no lugar de ``CHAVES``. A MP-153 (Jhon, 08/12: "na câmera primeira pessoa, a mão e o braço
# direito não devem aparecer, somente o braço esquerdo segurando a arma na frente"): com a arma atravessada a 90° a
# coronha vem para o meio da tela e a mão direita, que mora no pescoço dela, vem junto — o antebraço enchia a tela.
# A primeira saída foi um golpe de lado (a arma virava 46° e ia para a direita e para baixo): a mão ficava de fora, mas
# a arma passava rente à borda de baixo da tela, pequena, e o golpe não tinha peso (Jhon, 08/12: "coronhada da MP-153
# tá feia demais, capriche nela"). O alcance dos braços só deixa a arma ir uns 7 cm para a frente sem a mão direita
# entrar em quadro; o que é livre é o giro em volta do punho. Então ela bate **de cima para baixo, com a telha e o
# cano**: arma para o alto e para trás em 0,05 s (o cano sobe 42°, passa do alto da tela, a mão esquerda sobe com ele),
# desce na diagonal atravessando o meio da tela e chega em 0,09 s deitada de lado (virada 44°, tombada 56°: vê-se o
# flanco da arma inteiro), segue 15% e volta. Procurado por conta, numa cópia do conjunto: nenhum ponto da pele do
# braço direito em quadro o clipe inteiro, os braços a 99% do alcance, as mãos a 2 mm do lugar delas na arma.
# Mais agressiva (Jhon, 08/12, depois de ver a primeira: "coronhada também pode ficar mais agressiva"): arma mais alto
# (o cano sobe 52°, o punho recua 6,5 cm), desce mais depressa (0,032 s do alto ao golpe), bate mais atravessada e
# segue 22% além; e a câmera leva o tranco (``TRANCOS``).
GOLPES = dict(mp153=_de_cima(((52, -14, 20), (0.03, 0.03, 0.065)), ((12, 44, -58), (0.012, -0.052, -0.07)), 1.22, (0.058, 0.090, 0.126, 0.190, 0.310)))
# O tranco da câmera no golpe de uma arma: (tempo, (pitch, yaw, roll) em graus) — vai no osso da câmera do conjunto
# (``interaction``, como nos outros clipes). A cabeça acompanha a arma subindo, mergulha com o golpe e volta.
TRANCOS = dict(mp153=((0.0, (0.0, 0.0, 0.0)), (0.058, (1.6, -0.7, -0.9)), (0.092, (-3.4, 1.5, 2.4)), (0.128, (-2.2, 0.9, 1.4)), (0.200, (0.7, -0.3, -0.4)),
                      (0.300, (0.0, 0.0, 0.0)), (0.400, (0.0, 0.0, 0.0))))
CAMERA = 'interaction'
if os.environ.get('CORONHADA_EXTRA'): EXTRA['*'] = tuple(float(v) for v in os.environ['CORONHADA_EXTRA'].split(','))


def _da_arma(tabela, path, padrao):
    nome = os.path.basename(path).split('.')[0]
    return next((v for k, v in tabela.items() if nome == k or nome.startswith(k + '_')), padrao)


def extra_de(path):
    if '*' in EXTRA: return np.array(EXTRA['*'])
    return np.array(_da_arma(EXTRA, path, (0.0, 0.0, 0.0)), float)


def chaves_de(path): return _da_arma(GOLPES, path, CHAVES)


_curvas = {}


def pose(t, chaves=None):
    chaves = CHAVES if chaves is None else chaves
    if id(chaves) not in _curvas:
        from esqueleto import Curva                 # aqui dentro: o esqueleto.py importa este módulo (rot, arco)
        _curvas[id(chaves)] = (Curva(*[(t_, g) for t_, g, _ in chaves]), Curva(*[(t_, m) for t_, _, m in chaves]))
    return _curvas[id(chaves)][0](t), _curvas[id(chaves)][1](t)

def rot(m):
    """A rotação pura de uma 4×4 com escala uniforme."""
    r = m[:3, :3].copy()
    return r / np.linalg.norm(r, axis=0, keepdims=True)

def arco(a, b):
    """A menor rotação que leva a direção a na direção b."""
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b)
    v = np.cross(a, b); c = float(np.dot(a, b)); s = np.linalg.norm(v)
    if s < 1e-9: return np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]) / s
    ang = np.arctan2(s, c)
    return np.eye(3) + np.sin(ang) * k + (1 - np.cos(ang)) * (k @ k)


def fazer(path, ficha=None):
    c = Conjunto(path, limpar=False); j = c.j
    j['animations'] = [a for a in j['animations'] if a['name'] != NOME]
    parado = c.clip('parado')
    N = lambda nome: c.names.index(nome)
    W = lambda nome: c.world(parado, N(nome), 0.0)

    gun = N('ik_hand_gun'); G0 = W('ik_hand_gun'); Wpai = c.world(parado, c.parent[gun], 0.0)
    pivo = W('Grip')[:3, 3]
    bracos = []
    for lado in ('l', 'r'):
        S = W(f'upperarm_{lado}')[:3, 3]; E0 = W(f'lowerarm_{lado}')[:3, 3]; H0 = W(f'hand_{lado}')
        bracos.append(dict(lado=lado, S=S, E0=E0, H0=H0, L1=np.linalg.norm(E0 - S), L2=np.linalg.norm(H0[:3, 3] - E0),
                           Rc=rot(W(f'clavicle_{lado}')), Ru0=rot(W(f'upperarm_{lado}')), Rl0=rot(W(f'lowerarm_{lado}')), Rh0=rot(H0)))

    n = int(round(DURA * FPS)) + 1
    ts = np.arange(n) / FPS; ts[-1] = DURA
    gt = np.zeros((n, 3)); gq = np.zeros((n, 4))
    quats = {(b['lado'], osso): np.zeros((n, 4)) for b in bracos for osso in ('upperarm', 'lowerarm', 'hand')}
    estica = 0.0
    extra = extra_de(path); chaves = chaves_de(path)
    for i, t in enumerate(ts):
        giro, move = pose(float(t), chaves); move = np.asarray(move, float) + extra * min(abs(giro[1]) / 80.0, 1.0)
        Rd = euler(*giro); D = rigido(move, Rd, pivo)
        L = np.linalg.inv(Wpai) @ D @ G0
        gt[i] = L[:3, 3]; gq[i] = matq(rot(L))
        for b in bracos:
            H = (D @ b['H0'])[:3, 3]; S = b['S']
            alcance = (b['L1'] + b['L2']) * 0.995
            d = np.linalg.norm(H - S); estica = max(estica, d / (b['L1'] + b['L2']))
            if d > alcance: H = S + (H - S) / d * alcance; d = alcance
            eixo = (H - S) / d
            a = (b['L1'] ** 2 - b['L2'] ** 2 + d * d) / (2 * d); h = np.sqrt(max(b['L1'] ** 2 - a * a, 0.0))
            polo = b['E0'] - S; polo = polo - np.dot(polo, eixo) * eixo; polo /= np.linalg.norm(polo)
            E = S + eixo * a + polo * h
            Ru = arco(b['E0'] - S, E - S) @ b['Ru0']
            Rl = arco(b['H0'][:3, 3] - b['E0'], H - E) @ b['Rl0']
            Rh = Rd @ b['Rh0']
            quats[(b['lado'], 'upperarm')][i] = matq(b['Rc'].T @ Ru)
            quats[(b['lado'], 'lowerarm')][i] = matq(Ru.T @ Rl)
            quats[(b['lado'], 'hand')][i] = matq(Rl.T @ Rh)
    for q in [gq] + list(quats.values()):
        for i in range(1, n):
            if np.dot(q[i], q[i - 1]) < 0: q[i] = -q[i]

    # O clipe: tudo parado como no começo do "parado", menos a arma e os braços.
    meus = {(gun, 'translation'), (gun, 'rotation')} | {(N(f'{osso}_{lado}'), 'rotation') for (lado, osso) in quats}
    tranco = _da_arma(TRANCOS, path, None); cam = None
    if tranco is not None and CAMERA in c.names and (N(CAMERA), 'translation') in parado:
        from esqueleto import Curva
        curva = Curva(*tranco); cam = parado[(N(CAMERA), 'translation')]['v'][0] + np.array([curva(float(t)) for t in ts]); meus.add((N(CAMERA), 'translation'))
    t_in = c.add_times(ts); dois = c.add_times([0.0, DURA])
    samplers, channels = [], []
    def por(node, caminho, entrada, saida, interp):
        samplers.append({'input': entrada, 'output': saida, 'interpolation': interp})
        channels.append({'sampler': len(samplers) - 1, 'target': {'node': node, 'path': caminho}})
    for (node, caminho), ch in parado.items():
        if (node, caminho) in meus: continue
        tipo = {1: 'SCALAR', 3: 'VEC3', 4: 'VEC4'}[ch['v'].shape[1]]
        por(node, caminho, dois, c.g.add_acc(np.stack([ch['v'][0], ch['v'][0]]), tipo), 'STEP')
    por(gun, 'translation', t_in, c.g.add_acc(gt, 'VEC3'), 'LINEAR')
    por(gun, 'rotation', t_in, c.g.add_acc(gq, 'VEC4'), 'LINEAR')
    if cam is not None: por(N(CAMERA), 'translation', t_in, c.g.add_acc(cam.astype(np.float32), 'VEC3'), 'LINEAR')
    for (lado, osso), q in quats.items():
        por(N(f'{osso}_{lado}'), 'rotation', t_in, c.g.add_acc(q, 'VEC4'), 'LINEAR')
    j['animations'].append({'name': NOME, 'channels': channels, 'samplers': samplers, 'extras': {'coronhada': 1}})
    c.g.save(path)

    # Confere: no golpe as mãos seguem na arma.
    feito = Conjunto(path, limpar=False); clipe = feito.clip(NOME); erro = 0.0
    for t in (0.09, 0.17, 0.21):
        Gt = feito.world(clipe, gun, t)
        for lado in ('l', 'r'):
            mao = feito.world(clipe, N(f'hand_{lado}'), t)[:3, 3]
            devia = (Gt @ np.linalg.inv(G0) @ W(f'hand_{lado}'))[:3, 3]
            erro = max(erro, np.linalg.norm(mao - devia))
    print(f"{os.path.basename(path)}: {NOME} {DURA:.2f} s, {n} quadros; braço mais esticado a {estica * 100:.0f}% do alcance; mãos fora da arma no máximo {erro * 1000:.1f} mm")

    if ficha:
        dados = json.load(open(ficha, encoding='utf-8'))
        for chave, e in dados.items():
            if isinstance(e, dict) and e.get('arquivo', '').endswith(os.path.basename(path)):
                e['animacoes'][NOME] = {'clipe': NOME, 'de': 0.0, 'ate': DURA}
        json.dump(dados, open(ficha, 'w', encoding='utf-8'), indent=1, ensure_ascii=False, sort_keys=True); open(ficha, 'a', encoding='utf-8').write('\n')


if __name__ == '__main__':
    args = sys.argv[1:]; ficha = None
    if '--ficha' in args:
        k = args.index('--ficha'); ficha = args[k + 1]; del args[k:k + 2]
    for p in args: fazer(p, ficha)
