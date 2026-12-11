#!/usr/bin/env python3
"""
As juntas dos dedos da terceira pessoa, como dedo de gente (Jhon, 11/12: "tem muito dedo torto").

    python3 src/tools/personagens/blender/juntas_dos_dedos.py eve                 # mede todas as armas
    python3 src/tools/personagens/blender/juntas_dos_dedos.py eve mp153 --gravar  # conserta o .json

A mão da terceira pessoa copia a da primeira osso por osso (`mao_manny_anim.py`), e a da primeira pessoa
fecha cada junta por mistura entre duas poses (`armas/pegada.py`): a junta do meio e a da ponta de um dedo,
que são dobradiças, saíam dobradas de lado ou torcidas (o mínimo direito em quase todas as armas: 26° de lado
e 35° de torção na junta do meio; o indicador direito da MP-153: 85° de lado). Na tela da primeira pessoa
quase nada disso aparece — a câmera vê a mão por um lado só —, mas no corpo visto de fora o dedo fica torto.

Aqui cada dedo é refeito com as juntas que um dedo tem, **sem sair do lugar**:

- a junta do meio (02) e a da ponta (03) só dobram (giro em Z), dentro do que um dedo dobra;
- a da base (01) dobra, abre para o lado até ``LADO_BASE`` graus e gira em volta de si só ``TORCE_BASE`` graus
  além do repouso;
- o polegar: a base (01) fica como está, a do meio (02) dobra e abre pouco, a da ponta (03) só dobra;
- as dobras são escolhidas (mínimos quadrados, quadro a quadro) para as juntas e a ponta do dedo ficarem
  onde a primeira pessoa as põe: o dedo continua tocando a arma no mesmo ponto.

O que sobra de diferença (mm) sai no relato: onde ela é grande, a pose de lá não é de dedo, e é lá que se
conserta (`armas/conjuntos.py`).

Espaço do osso do glTF (o do jogo): o osso anda em −X, dobra em Z (fechar é +), abre em Y, torce em X. O
`.json` guarda, por quadro, a rotação local de cada osso e a posição local dos da mão (a palma de lá fecha
deslizando os nós). A ponta (04) não tem osso no `.json`: a posição dela vem do `humano.glb`.

Só precisa de numpy (o Python do Blender tem): o `mao_manny_anim.py` chama `endireitar_dados` antes de
gravar, e este arquivo roda sozinho para medir ou consertar um `.json` que já existe.
"""
import base64
import json
import math
import os
import struct
import sys

import numpy as np

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.normpath(os.path.join(AQUI, '..', '..', '..'))     # src/

DEDOS = ('index', 'middle', 'ring', 'pinky')

# O que cada junta faz (graus). Dobra: (para trás, fechada).
DOBRA_BASE = (-25.0, 95.0)      # 01: a base levanta um pouco além da linha da mão
DOBRA_MEIO = (0.0, 110.0)       # 02: dobradiça, não vai para trás
DOBRA_PONTA = (-8.0, 85.0)      # 03: apertada contra uma coisa, a ponta cede uns graus para trás
LADO_BASE = 20.0                # 01: o dedo abre para o lado
TORCE_BASE = 10.0               # 01: quanto gira em volta de si além do repouso (a pele cede; o osso quase não)
# O polegar: a junta do meio (02) e a da ponta (03).
POLEGAR_DOBRA_MEIO = (-15.0, 65.0)
POLEGAR_LADO_MEIO = 15.0
POLEGAR_TORCE_MEIO = 12.0
POLEGAR_DOBRA_PONTA = (-25.0, 85.0)   # a ponta do polegar vai para trás de verdade (apertando)

# O peso de cada ponto no ajuste (a junta do meio, a da ponta, a ponta do dedo) e o de ficar perto da dobra
# de lá (m por radiano: só desempata).
PESOS = (1.0, 1.0, 1.5)
PESO_LA = 0.0008


# ------------------------------------------------------------------ rotações

def _rot(q):
    """A matriz de um quatérnio (x, y, z, w)."""
    x, y, z, w = q
    n = math.sqrt(x * x + y * y + z * z + w * w) or 1.0
    x, y, z, w = x / n, y / n, z / n, w / n
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def _qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def partes(q):
    """Um quatérnio em dobra (Z), lado (Y) e torção (X), em radianos: q = balanço(lado, dobra) · torção."""
    x, y, z, w = q
    n = math.sqrt(x * x + w * w)
    if n < 1e-9:
        tw = (0.0, 0.0, 0.0, 1.0)
    else:
        tw = (x / n, 0.0, 0.0, w / n)
    sw = _qmul(q, (-tw[0], 0.0, 0.0, tw[3]))
    if sw[3] < 0:
        sw = tuple(-v for v in sw)
    a = 2.0 * math.acos(max(-1.0, min(1.0, sw[3])))
    s = math.sqrt(max(1e-18, 1.0 - sw[3] * sw[3]))
    torce = 2.0 * math.atan2(tw[0], tw[3])
    torce = (torce + math.pi) % (2 * math.pi) - math.pi
    return a * sw[2] / s, a * sw[1] / s, torce


def de_partes(dobra, lado, torce):
    """O quatérnio de (dobra, lado, torção), radianos."""
    a = math.sqrt(dobra * dobra + lado * lado)
    if a < 1e-12:
        sw = (0.0, 0.0, 0.0, 1.0)
    else:
        s = math.sin(a / 2.0) / a
        sw = (0.0, lado * s, dobra * s, math.cos(a / 2.0))
    q = _qmul(sw, (math.sin(torce / 2.0), 0.0, 0.0, math.cos(torce / 2.0)))
    return q if q[3] >= 0 else tuple(-v for v in q)


def _rz(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0.0], [s, c, 0.0], [0.0, 0.0, 1.0]])


# ------------------------------------------------------------------ um dedo

def _pontos_dedo(x, p2, p3, p4):
    """A junta do meio, a da ponta e a ponta do dedo (no espaço do osso de cima da base), com a base em
    (dobra, lado, torção) e as outras duas só dobrando."""
    r1 = _rot(de_partes(x[0], x[1], x[2]))
    r2 = r1 @ _rz(x[3])
    a = r1 @ p2
    b = a + r2 @ p3
    return np.concatenate((a, b, b + r2 @ _rz(x[4]) @ p4))


def _pontos_polegar(x, p3, p4):
    """A junta da ponta e a ponta do polegar (no espaço da base), com a do meio em (dobra, lado, torção) e a
    da ponta só dobrando."""
    r2 = _rot(de_partes(x[0], x[1], x[2]))
    a = r2 @ p3
    return np.concatenate((a, a + r2 @ _rz(x[3]) @ p4))


def _ajustar(f, x0, alvo, pesos, baixo, alto, la):
    """Mínimos quadrados com limites (Gauss-Newton amortecido, jacobiano por diferenças): os pontos de f(x) nos
    do alvo, e x perto de ``la`` (peso PESO_LA) para desempatar."""
    x = np.clip(np.asarray(x0, float), baixo, alto)

    def res(v):
        return np.concatenate(((f(v) - alvo) * pesos, (v - la) * PESO_LA))
    r = res(x)
    custo = float(r @ r)
    amortece = 1e-4
    for _ in range(30):
        J = np.empty((len(r), len(x)))
        for i in range(len(x)):
            d = np.zeros(len(x))
            d[i] = 1e-5
            J[:, i] = (res(x + d) - r) / 1e-5
        A = J.T @ J
        g = J.T @ r
        melhorou = False
        for _ in range(8):
            passo = np.linalg.solve(A + amortece * np.diag(np.diag(A) + 1e-12), -g)
            xn = np.clip(x + passo, baixo, alto)
            rn = res(xn)
            cn = float(rn @ rn)
            if cn < custo:
                melhorou = cn < custo * (1 - 1e-7)
                x, r, custo = xn, rn, cn
                amortece = max(amortece * 0.3, 1e-9)
                break
            amortece *= 6.0
        if not melhorou:
            break
    return x


def endireitar_dedo(q1, q2, q3, p2, p3, p4, rep_torce, antes=None):
    """Um dedo (as rotações locais da base, do meio e da ponta; as posições locais do meio, da ponta e do fim)
    com as juntas de dedo, no mesmo lugar. Devolve (q1, q2, q3, erro em m, x): ``x`` serve de partida ao quadro
    seguinte (``antes``)."""
    r1 = _rot(q1)
    r2 = r1 @ _rot(q2)
    a = r1 @ p2
    b = a + r2 @ p3
    alvo = np.concatenate((a, b, b + r2 @ _rot(q3) @ p4))
    d1, l1, t1 = partes(q1)
    la = np.array([d1, l1, t1, partes(q2)[0], partes(q3)[0]])
    g = math.radians
    baixo = np.array([g(DOBRA_BASE[0]), -g(LADO_BASE), rep_torce - g(TORCE_BASE), g(DOBRA_MEIO[0]), g(DOBRA_PONTA[0])])
    alto = np.array([g(DOBRA_BASE[1]), g(LADO_BASE), rep_torce + g(TORCE_BASE), g(DOBRA_MEIO[1]), g(DOBRA_PONTA[1])])
    pesos = np.repeat(PESOS, 3)
    la = np.clip(la, baixo, alto)

    def f(v):
        return _pontos_dedo(v, p2, p3, p4)
    x = _ajustar(f, la if antes is None else antes, alvo, pesos, baixo, alto, la)
    if antes is not None:
        # a partida do quadro anterior segura o movimento liso; a de lá, quando ela chega mais perto
        y = _ajustar(f, la, alvo, pesos, baixo, alto, la)
        if np.linalg.norm((f(y) - alvo) * pesos) < np.linalg.norm((f(x) - alvo) * pesos) - 5e-4:
            x = y
    erro = float(np.max(np.linalg.norm((f(x) - alvo).reshape(3, 3), axis=1)))
    return de_partes(x[0], x[1], x[2]), de_partes(x[3], 0.0, 0.0), de_partes(x[4], 0.0, 0.0), erro, x


def endireitar_polegar(q2, q3, p3, p4, rep_torce, antes=None):
    """O polegar (a junta do meio e a da ponta; a base fica): a do meio dobra e abre pouco, a da ponta só dobra."""
    r2 = _rot(q2)
    a = r2 @ p3
    alvo = np.concatenate((a, a + r2 @ _rot(q3) @ p4))
    d2, l2, t2 = partes(q2)
    la = np.array([d2, l2, t2, partes(q3)[0]])
    g = math.radians
    baixo = np.array([g(POLEGAR_DOBRA_MEIO[0]), -g(POLEGAR_LADO_MEIO), rep_torce - g(POLEGAR_TORCE_MEIO), g(POLEGAR_DOBRA_PONTA[0])])
    alto = np.array([g(POLEGAR_DOBRA_MEIO[1]), g(POLEGAR_LADO_MEIO), rep_torce + g(POLEGAR_TORCE_MEIO), g(POLEGAR_DOBRA_PONTA[1])])
    pesos = np.repeat((1.0, 1.5), 3)
    la = np.clip(la, baixo, alto)

    def f(v):
        return _pontos_polegar(v, p3, p4)
    x = _ajustar(f, la if antes is None else antes, alvo, pesos, baixo, alto, la)
    erro = float(np.max(np.linalg.norm((f(x) - alvo).reshape(2, 3), axis=1)))
    return de_partes(x[0], x[1], x[2]), de_partes(x[3], 0.0, 0.0), erro, x


# ------------------------------------------------------------------ o .json

def repouso_do_glb(caminho):
    """De cada nó do glb: (rotação, translação) de repouso."""
    with open(caminho, 'rb') as f:
        f.read(12)
        n, _ = struct.unpack('<I4s', f.read(8))
        j = json.loads(f.read(n))
    return {nd['name']: (tuple(nd.get('rotation', (0.0, 0.0, 0.0, 1.0))), np.array(nd.get('translation', (0.0, 0.0, 0.0)), float))
            for nd in j['nodes'] if 'name' in nd}


def _abrir(clipe, n_ossos, n_pos):
    raw = base64.b64decode(clipe['dados'])
    v = np.array(struct.unpack('<%dh' % (len(raw) // 2), raw), dtype=np.int64).reshape(clipe['quadros'], n_ossos * 4 + 7)
    raw = base64.b64decode(clipe['pos'])
    p = np.array(struct.unpack('<%dh' % (len(raw) // 2), raw), dtype=np.int64).reshape(clipe['quadros'], n_pos * 3)
    return v, p


def _q16(x):
    return max(-32767, min(32767, int(round(x * 32767))))


def endireitar_dados(dados, repouso, relato=None):
    """Conserta as juntas dos dedos de todos os clipes de ``dados`` (o dicionário do .json), no lugar.
    ``repouso``: de `repouso_do_glb` do personagem. ``relato``: uma lista que recebe, por clipe, (nome, o maior
    erro em m, o osso e o quadro dele). Devolve o maior erro (m)."""
    ossos, com_pos = dados['ossos'], dados['posicoes']
    io = {n: i for i, n in enumerate(ossos)}
    ip = {n: i for i, n in enumerate(com_pos)}
    pior_geral = 0.0
    for nome, clipe in dados['clipes'].items():
        v, p = _abrir(clipe, len(ossos), len(com_pos))
        pior = (0.0, '', 0)
        for s in ('r', 'l'):
            if f'index_01_{s}' not in io:
                continue
            antes = {}
            for k in range(clipe['quadros']):
                def q(n_):
                    return tuple(v[k, io[n_] * 4:io[n_] * 4 + 4] / 32767.0)

                def pos(n_):
                    return p[k, ip[n_] * 3:ip[n_] * 3 + 3] / 10000.0

                def por(n_, quat):
                    v[k, io[n_] * 4:io[n_] * 4 + 4] = [_q16(c) for c in quat]
                for d in DEDOS:
                    n1, n2, n3 = (f'{d}_0{i}_{s}' for i in (1, 2, 3))
                    q1, q2, q3, erro, x = endireitar_dedo(q(n1), q(n2), q(n3), pos(n2), pos(n3), repouso[f'{d}_04_{s}'][1],
                                                          partes(repouso[n1][0])[2], antes.get(d))
                    antes[d] = x
                    por(n1, q1)
                    por(n2, q2)
                    por(n3, q3)
                    if erro > pior[0]:
                        pior = (erro, n1[:-5] + '_' + s, k)
                n2, n3 = f'thumb_02_{s}', f'thumb_03_{s}'
                q2, q3, erro, x = endireitar_polegar(q(n2), q(n3), pos(n3), repouso[f'thumb_04_{s}'][1], partes(repouso[n2][0])[2], antes.get('thumb'))
                antes['thumb'] = x
                por(n2, q2)
                por(n3, q3)
                if erro > pior[0]:
                    pior = (erro, 'thumb_' + s, k)
        clipe['dados'] = base64.b64encode(struct.pack('<%dh' % v.size, *[int(c) for c in v.reshape(-1)])).decode('ascii')
        if relato is not None:
            relato.append((nome,) + pior)
        pior_geral = max(pior_geral, pior[0])
    return pior_geral


def medir_dados(dados, limite=12.0):
    """As juntas fora do que um dedo faz: {(osso, o quê): (graus, clipe, quadro)}. Nas dobradiças (02 e 03),
    lado, torção e dobra para trás acima de ``limite`` graus; na base, lado acima de 30°, torção acima de 25°."""
    ossos, com_pos = dados['ossos'], dados['posicoes']
    achados = {}
    for nome, clipe in dados['clipes'].items():
        v, _ = _abrir(clipe, len(ossos), len(com_pos))
        for i, o in enumerate(ossos):
            pt = o.split('_')
            if len(pt) != 3 or pt[1] not in ('01', '02', '03') or (pt[0] == 'thumb' and pt[1] != '03'):
                continue
            for k in range(clipe['quadros']):
                dobra, lado, torce = (math.degrees(a) for a in partes(tuple(v[k, i * 4:i * 4 + 4] / 32767.0)))
                prob = []
                if pt[1] == '01':
                    prob = [('lado', lado, 30.0), ('torce', torce, 25.0), ('para trás', min(dobra, 0.0), 35.0)]
                else:
                    folga = 3.0 if pt[0] == 'thumb' else 0.0
                    prob = [('lado', lado, limite + folga), ('torce', torce, limite + folga),
                            ('para trás', min(dobra, 0.0), 30.0 if pt[0] == 'thumb' else limite)]
                for tipo, valor, teto in prob:
                    if abs(valor) > teto and abs(valor) > abs(achados.get((o, tipo), (0.0,))[0]):
                        achados[(o, tipo)] = (valor, nome, k)
    return achados


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    gravar = '--gravar' in sys.argv
    personagem = args[0]
    pasta = os.path.join(RAIZ, 'assets/personagens', personagem)
    armas = args[1:] or sorted(f[:-5] for f in os.listdir(os.path.join(pasta, 'animacoes')) if f.endswith('.json'))
    repouso = repouso_do_glb(os.path.join(pasta, 'humano.glb'))
    for arma in armas:
        caminho = os.path.join(pasta, 'animacoes', arma + '.json')
        with open(caminho, encoding='utf-8') as f:
            dados = json.load(f)
        antes = medir_dados(dados)
        relato = []
        pior = endireitar_dados(dados, repouso, relato)
        depois = medir_dados(dados)
        print(f'{personagem} {arma}: juntas fora {len(antes)} -> {len(depois)}; o dedo sai do lugar até {pior * 1000:.1f} mm', flush=True)
        for (o, tipo), (valor, clipe, k) in sorted(antes.items()):
            print(f'    era: {o:12s} {tipo:10s} {valor:+5.0f}°  ({clipe} q{k})')
        if '--erros' in sys.argv:
            print('    fora do lugar (mm): ' + ', '.join(f'{nome} {erro * 1000:.1f} ({osso} q{k})' for nome, erro, osso, k in relato))
        else:
            for nome, erro, osso, k in relato:
                if erro > 0.004:
                    print(f'    {nome}: {osso} a {erro * 1000:.1f} mm de onde a primeira pessoa o põe (q{k})')
        if gravar:
            with open(caminho, 'w', encoding='utf-8', newline='\n') as f:
                json.dump(dados, f, ensure_ascii=False, separators=(',', ':'))
                f.write('\n')


if __name__ == '__main__':
    main()
