#!/usr/bin/env python3
"""
Os conjuntos de primeira pessoa das armas que o Jhon trouxe em 19/11 (M4A4, AK-74, SCAR-H,
SVD, Desert Eagle e a granada V40; ``reais.py``) e da faca do jogo, "com precisão e
naturalidade igual à do Unreal".

    python3 tools/armas/conjuntos.py [m4a4 ak74 scar svd deagle faca choque]
        [--ficha assets/armas/fp/bracos.json]

Cada conjunto é o ``ar15.glb`` com a arma trocada: o mesmo esqueleto, as mesmas mãos (no
jogo, as mãos padrão) e a câmera. A arma é rigada como o AR-15: o corpo no osso ``Grip``,
o carregador (com as balas dele) no ``Magazine``, o ferrolho no ``Bolt``.

De onde vem o movimento:

- **Fuzis** (M4A4, AK-74, SCAR-H, SVD): das animações do AR-15 — as do Jhon e as do
  tutorial da Unreal. A arma faz o mesmo movimento (com o coice e o peso de cada uma), o
  ferrolho vai e volta a cada tiro, a mão direita fica no punho com o indicador no gatilho
  e a esquerda é levada para o guarda-mão e para o carregador de cada arma; os braços são
  recalculados.
- **Desert Eagle, faca e granada**: animadas aqui, por chaves, sobre a respiração, o
  balanço do andar e o saque do AR-15 (é o que dá a mesma "mão" a todas). Na Desert
  Eagle, a pegada, o saque e as recargas vêm da P9 (``RefP9``, ``dados/p9.npz``).

Depois de montar, a mira (``mira.py``) e a coronhada (``coronhada.py``) entram por cima,
como no AR-15.
"""
import json, os, shutil, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from esqueleto import *
import reais, recarga, uasset

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(os.path.dirname(AQUI))
FP = os.path.join(RAIZ, 'assets', 'armas', 'fp')
FONTE = os.path.join(FP, 'ar15.glb')
FPS = 60.0
OSSO = {'': 'Grip', 'Magazine': 'Magazine', 'Ferrolho': 'Bolt', 'Pino': 'Trigger'}


def na_arma(x=0.0, y=0.0, z=0.0):
    """Um deslocamento dado no espaço da arma (m), como 4×4 no osso da arma (cm)."""
    return mover(-100 * x, 100 * z, 100 * y)


def levar(m, M):
    """A malha (no espaço da arma) levada pela 4×4 M."""
    R = M[:3, :3]
    return dict(pos=m['pos'] @ R.T + M[:3, 3], normal=m['normal'] @ R.T, uv=m['uv'])


def abrir(id_, no_arma='fuzil', na_mao=None, osso=None, antes=None):
    """O conjunto novo: o AR-15 com as malhas da arma trocadas. Devolve (novo, o AR-15 de origem).
    ``na_mao``: onde a peça fica em relação ao punho (faca, granada); ``osso``: o osso de todas as peças;
    ``antes``: uma função que rearruma as peças antes de irem para a mão (a granada separa a argola do pino)."""
    destino = os.path.join(FP, id_ + '.glb'); shutil.copy(FONTE, destino)
    E = Esqueleto(destino); AR = Esqueleto(FONTE); A = reais.arma(id_)
    mat = material_texturas(E, A['texturas'], id_) if 'texturas' in A else E.material_paleta(reais.paleta(), 'paleta', metal=0.45, rugosidade=0.5)
    pecas = [(a, no, m if na_mao is None else levar(m, na_mao)) for a, no, m in (antes(A['pecas']) if antes else A['pecas'])]
    corpo = [(m, (osso.get(no) if isinstance(osso, dict) else osso) or OSSO[no]) for _, no, m in pecas if no != 'Magazine']
    mag = [(m, 'Magazine') for _, no, m in pecas if no == 'Magazine']
    E.por_malha('fuzil', corpo, mat, None if no_arma == 'fuzil' else no_arma)
    if mag: E.por_malha('carregador', mag, mat)
    else: E.tirar_no('carregador')
    return E, AR


def material_texturas(E, texturas, nome):
    """O material de um modelo de artista com texturas próprias, embutidas no .glb: a faca do jogo (``texturas`` é a pasta
    ``dados/``, com knifeColor/knifeMetallic/knifeNormal.jpg) ou o machado (``{papel: caminho}`` com ``cor``, ``orm`` e
    ``normal``, de ``reais._texturas_machado``)."""
    j = E.j
    if isinstance(texturas, dict): arquivos = dict(texturas)
    else: arquivos = dict(cor=os.path.join(texturas, 'knifeColor.jpg'), orm=os.path.join(texturas, 'knifeMetallic.jpg'), normal=os.path.join(texturas, 'knifeNormal.jpg'))
    def textura(papel):
        caminho = arquivos[papel]; dados = open(caminho, 'rb').read()
        while len(E.g.bin) % 4: E.g.bin.append(0)
        off = len(E.g.bin); E.g.bin += dados
        j['bufferViews'].append({'buffer': 0, 'byteOffset': off, 'byteLength': len(dados)})
        j.setdefault('images', []).append({'bufferView': len(j['bufferViews']) - 1, 'mimeType': 'image/png' if caminho.endswith('.png') else 'image/jpeg',
                                           'name': os.path.splitext(os.path.basename(caminho))[0]})
        j.setdefault('samplers', []).append({'magFilter': 9729, 'minFilter': 9987})
        j.setdefault('textures', []).append({'sampler': len(j['samplers']) - 1, 'source': len(j['images']) - 1})
        return len(j['textures']) - 1
    orm = textura('orm')
    j['materials'].append({'name': nome, 'doubleSided': True, 'normalTexture': {'index': textura('normal')}, 'occlusionTexture': {'index': orm},
                           'pbrMetallicRoughness': {'baseColorTexture': {'index': textura('cor')}, 'metallicRoughnessTexture': {'index': orm}, 'roughnessFactor': 0.55 if not isinstance(texturas, dict) else 1.0}})
    return len(j['materials']) - 1


def fechar(E, ficha, entrada):
    """Tira os clipes do AR-15 que não foram refeitos, grava e põe a entrada na ficha."""
    feitos = set(entrada['animacoes'])
    E.j['animations'] = [a for a in E.j['animations'] if a['name'] in feitos]
    E.tirar_no('bracos'); E.podar()       # os braços do AR-15 não vão junto: no jogo entram as mãos padrão (ViewModel.Maos)
    E.salvar()
    if ficha:
        entrada['camera'] = CAMERA                                        # o jogo gira a câmera com este osso (ViewModel.Rig)
        d = json.load(open(ficha, encoding='utf-8')); d[entrada.pop('chave')] = entrada
        json.dump(d, open(ficha, 'w', encoding='utf-8'), indent=1, ensure_ascii=False, sort_keys=True); open(ficha, 'a', encoding='utf-8').write('\n')


def clipes_da_ficha(E, nomes):
    return {n: {'clipe': n, 'de': 0.0, 'ate': round(E.duracao(n), 4)} for n in nomes}


# ---------------------------------------------------------------- o movimento de referência
class Movimento:
    """
    O que a arma e a câmera fazem em cada animação de fuzil do tutorial (os .uasset em
    ``assets/pacotes/infima/``): por clipe, o movimento da arma a partir da pose parada,
    **no espaço dela** (serve para qualquer arma, em qualquer lugar da tela), e o giro
    da cabeça, que no jogo vira o movimento da câmera.
    """
    ARQUIVOS = dict(parado='Idle_Loop', andar='Walk_F_Loop', tiro='Fire', sacar='Equip', guardar='Holster', recarga='Reload')

    def __init__(self, AR, fonte=recarga.FONTE):
        self.fps = 30.0; self.clipes = {}
        P = AR.parado; Ro = rot(AR.R2O)
        def poses(arquivo):
            ossos, n, _ = uasset.curvas(recarga.achar(f'A_FP_AssaultRifle_{arquivo}.uasset', fonte)); out = []
            for k in range(n):
                p = dict(P)
                for nome, (T, Q) in ossos.items():
                    if nome != 'root' and nome in AR.c.names: p[AR.N(nome)] = (T[k], Q[k])
                out.append(p)
            return out
        ref = poses('Idle_Pose')[0]; G0 = AR.arma_de(ref); H0 = rot(AR.mundo(ref, 'head'))
        for nome, arquivo in self.ARQUIVOS.items():
            ds, cs = [], []
            for p in poses(arquivo):
                ds.append(np.linalg.inv(G0) @ AR.arma_de(p))
                R = Ro @ rot(AR.mundo(p, 'head')) @ H0.T @ Ro.T
                cs.append(np.degrees([np.arcsin(np.clip(-R[1, 2], -1, 1)), np.arctan2(R[0, 2], R[2, 2]), np.arctan2(R[1, 0], R[1, 1])]))
            self.clipes[nome] = (ds, np.array(cs))

    def duracao(self, nome): return (len(self.clipes[nome][0]) - 1) / self.fps

    def _em(self, nome, t):
        ds, cs = self.clipes[nome]; x = min(max(t * self.fps, 0.0), len(ds) - 1.0); i = min(int(x), len(ds) - 2); return ds, cs, i, x - i

    def arma(self, nome, t, forca=1.0):
        """O movimento da arma no instante t do clipe (4×4 no espaço do osso da arma), vezes ``forca``."""
        ds, _, i, u = self._em(nome, t); return parte(entre(ds[i], ds[i + 1], u), forca)

    def camera(self, nome, t, forca=1.0):
        """(pitch, yaw, roll) da câmera, em graus."""
        _, cs, i, u = self._em(nome, t); return (cs[i] * (1 - u) + cs[i + 1] * u) * forca


CAMERA = 'interaction'      # o osso que carrega o movimento da câmera: a translação dele é (pitch, yaw, roll) em graus


def construir(E, nome, dur, quadro, base):
    """
    Grava um clipe a partir de ``quadro(t)``, que diz, para cada instante:

    - ``G``: a arma (4×4 no espaço da raiz);
    - ``pega``: ``{'r': 4×4, 'l': 4×4}``, cada mão presa na arma (no espaço do osso dela);
    - ``livre``: ``{'l': 4×4}``, mão solta, com o alvo no espaço da raiz;
    - ``dedos``: ``{'r': pose de dedos, 'l': ...}``;
    - ``pecas``: ``{osso: 4×4}``, o movimento de cada peça no espaço da arma;
    - ``cam``: (pitch, yaw, roll) da câmera, em graus;
    - ``pulso``: os lados (``'r'``, ``'l'``) em que o antebraço se alinha com a mão (``pulso_reto``).

    ``base`` é a pose de partida (o corpo e o lado para onde os cotovelos dobram).
    """
    n = int(round(dur * FPS)) + 1; quadros = []; falta = 0.0
    for k in range(n):
        pose, f = posar(E, quadro(min(k / FPS, dur)), base); falta = max(falta, f); quadros.append(pose)
    E.gravar_clipe(nome, quadros, dur)
    return falta


def posar(E, q, base):
    """A pose de um quadro (o que ``construir`` grava): devolve (pose, o alcance que faltou)."""
    # ``corpo``: a pose de onde saem os ombros e o lado para onde os cotovelos dobram neste quadro (por omissão, a de base)
    cam = E.N(CAMERA); corpo = q.get('corpo', base); pose = dict(corpo); falta = 0.0
    for lado, dedos in q.get('dedos', {}).items(): E.por_dedos(pose, dedos)
    falta = max(falta, E.prender(pose, q['G'], q.get('pega', {}), corpo))
    for lado, alvo in q.get('livre', {}).items():
        falta = max(falta, E.braco(pose, lado, alvo, corpo)); E.por_local(pose, f'ik_hand_{lado}', E.mundo(pose, E.mao[lado]))
    for lado in q.get('braco', ()): antebraco_pela_mao(E, pose, lado, maximo=q.get('braco_max', 18.0))      # ``braco_max``: até quanto o pulso dobra (graus)
    for lado, f in q.get('antebraco', {}).items():                     # o antebraço na direção dada (no osso da arma): o da P9
        antebraco_pela_mao(E, pose, lado, direcao=rot(E.arma_de(pose)) @ np.asarray(f, float))
    for lado in q.get('pulso', ()):                                       # o pulso não quebra: a mão cede, e a arma vai com ela
        K = pulso_reto(E, pose, lado)
        if K is not None and lado in q.get('pega', {}):
            pose = dict(base)
            for _, dedos in q.get('dedos', {}).items(): E.por_dedos(pose, dedos)
            E.prender(pose, K @ q['G'], q.get('pega', {}), base)
            for l2, alvo in q.get('livre', {}).items(): E.braco(pose, l2, alvo, base); E.por_local(pose, f'ik_hand_{l2}', E.mundo(pose, E.mao[l2]))
    for osso, D in q.get('pecas', {}).items():
        i = E.N(osso); m = D @ trs(*base[i]); pose[i] = (m[:3, 3], matq(rot(m)))
    if q.get('torcao', getattr(E, 'torcer', False)):                     # (o conjunto que pede: ``E.torcer``)
        for lado in 'rl': cotovelo_dobradica(E, pose, lado)
        torcer_antebracos(E, pose, q.get('torcao_fixa', getattr(E, 'torcao_fixa', None)))
    pose[cam] = (np.array(q.get('cam', (0.0, 0.0, 0.0)), float), base[cam][1])
    return pose, falta


def dobra_do_pulso(E, pose, lado):
    """Quantos graus a mão está dobrada em relação ao antebraço (0 = em linha, como na pose de costura)."""
    la, hd = E.N(f'lowerarm_{lado}'), E.N(f'hand_{lado}'); Wl, Wh = E.mundo(pose, la), E.mundo(pose, hd); f = Wh[:3, 3] - Wl[:3, 3]; f /= np.linalg.norm(f)
    Bh, _ = E.ligacao(f'hand_{lado}'); Bl, _ = E.ligacao(f'lowerarm_{lado}'); Rh = rot(Bh); Rh = Rh / np.linalg.norm(Rh, axis=0, keepdims=True); d = Bh[:3, 3] - Bl[:3, 3]
    Rw = rot(Wh); Rw = Rw / np.linalg.norm(Rw, axis=0, keepdims=True)
    return float(np.degrees(np.arccos(np.clip(np.dot(f, Rw @ (Rh.T @ (d / np.linalg.norm(d)))), -1.0, 1.0))))


def pulso_reto(E, pose, lado, maximo=40.0):
    """
    Não deixa o pulso quebrar (relato do Jhon, 19/11, com a granada: "cuidado com as articulações da mão,
    assim ficou torto e estranho"). Com a mão solta (faca, granada), ela ia para onde o gesto pedia e o
    braço era resolvido depois: o antebraço chegava de baixo e a mão dobrava 90° no pulso.
    O ombro e o cotovelo ficam onde estão (o braço vem de onde um braço vem); quem cede é a mão: gira em
    torno do pulso até sobrar no máximo ``maximo`` graus de dobra. Devolve esse giro (4×4 no espaço da
    raiz, para levar a arma junto) ou None se o pulso já está bom.
    """
    la, hd = E.N(f'lowerarm_{lado}'), E.N(f'hand_{lado}')
    Wl, Wh = E.mundo(pose, la), E.mundo(pose, hd); C, H = Wl[:3, 3], Wh[:3, 3]; f = (H - C) / np.linalg.norm(H - C)
    Bh, _ = E.ligacao(f'hand_{lado}'); Bl, _ = E.ligacao(f'lowerarm_{lado}')
    Rh = rot(Bh); Rh = Rh / np.linalg.norm(Rh, axis=0, keepdims=True); d = Bh[:3, 3] - Bl[:3, 3]
    Rw = rot(Wh); Rw = Rw / np.linalg.norm(Rw, axis=0, keepdims=True)
    reto = Rw @ (Rh.T @ (d / np.linalg.norm(d)))                         # onde o antebraço estaria com o pulso reto
    ang = float(np.degrees(np.arccos(np.clip(np.dot(f, reto), -1.0, 1.0))))
    if ang <= maximo: return None
    eixo = np.cross(reto, f); eixo /= np.linalg.norm(eixo)
    K = trs(np.zeros(3), eixo_angulo(eixo, ang - maximo)); K[:3, 3] = H - K[:3, :3] @ H
    return K


def com_pulso(E, G, pega, base, lado='r'):
    """A arma em G já corrigida pelo ``pulso_reto`` da mão ``lado`` (até três voltas): para quem precisa saber onde a
    arma fica de verdade antes de montar o quadro (peças que saem dela, a outra mão que vem até ela)."""
    for _ in range(3):
        pose = dict(base); E.prender(pose, G, pega, base); K = pulso_reto(E, pose, lado)
        if K is None: break
        G = K @ G
    return G


def mao_pelo_braco(E, base, lado, olho, rolo=0.0, dobra=(0.0, 0.0)):
    """
    A mão a partir do braço, para o pulso nunca quebrar: o pulso vai ao ponto ``olho`` (x, y, z no espaço
    do olho, m), o cotovelo sai da cinemática inversa com o ombro de ``base``, e a mão fica na linha do
    antebraço, girada ``rolo`` graus em torno dele (pronação) e com uma dobra pequena de pulso
    (``dobra`` = graus em dois eixos da mão). Devolve a mão (4×4 no espaço da raiz).
    """
    ua, la, hd = (E.N(f'{o}_{lado}') for o in ('upperarm', 'lowerarm', 'hand'))
    S = E.mundo(base, ua)[:3, 3]; W = (E.O2R @ np.append(np.asarray(olho, float), 1.0))[:3]
    L1, L2 = np.linalg.norm(base[la][0]), np.linalg.norm(base[hd][0]); d = min(np.linalg.norm(W - S), (L1 + L2) * 0.985); eixo = (W - S) / np.linalg.norm(W - S)
    a = (L1 ** 2 - L2 ** 2 + d * d) / (2 * d); h = np.sqrt(max(L1 ** 2 - a * a, 0.0))
    polo = E.mundo(base, la)[:3, 3] - S; polo = polo - np.dot(polo, eixo) * eixo; polo /= np.linalg.norm(polo)
    C = S + eixo * a + polo * h; f = (S + eixo * d - C) / L2
    Bh, _ = E.ligacao(f'hand_{lado}'); Bl, _ = E.ligacao(f'lowerarm_{lado}'); Rb = rot(Bh); Rb = Rb / np.linalg.norm(Rb, axis=0, keepdims=True)
    db = Bh[:3, 3] - Bl[:3, 3]; db /= np.linalg.norm(db)
    # Sem torcer o antebraço: a mão parte de onde o antebraço resolvido a deixaria com o pulso solto (a mesma conta do
    # braço: o antebraço da pose de base levado para a direção nova), e o rolo é o que se torce a partir daí. Girar a mão
    # a partir da pose de costura torcia o pulso em 90° e a manga estrangulava ("o pulso ficou torto", Jhon, 19/11).
    Wl = E.mundo(base, la); fb = E.mundo(base, hd)[:3, 3] - Wl[:3, 3]; Rl = rot(Bl); Rl = Rl / np.linalg.norm(Rl, axis=0, keepdims=True)
    R = rot(trs(np.zeros(3), eixo_angulo(f, rolo))) @ arco(fb, f) @ rot(Wl) @ (Rl.T @ Rb) @ rot(giro(pitch=dobra[0], yaw=dobra[1]))
    H = np.eye(4); H[:3, :3] = R; H[:3, 3] = W
    return H


def antebraco_pela_mao(E, pose, lado, maximo=18.0, direcao=None):
    """O contrário de ``pulso_reto``, para movimento que já veio de um animador (a faca): a mão fica exatamente onde a
    animação a pôs e quem se ajeita é o braço — o antebraço vem para a linha da mão (sobra no máximo ``maximo`` graus de
    dobra) e o cotovelo e o ombro, fora da tela, vão para onde for preciso. Com ``direcao`` (no espaço da raiz), o
    antebraço vai exatamente nela (do cotovelo para o pulso): o pulso dobrado de quem segura a pistola com as duas mãos."""
    cl, ua, la, hd = (E.N(f'{o}_{lado}') for o in ('clavicle', 'upperarm', 'lowerarm', 'hand'))
    Wu, Wl, Wh = (E.mundo(pose, i) for i in (ua, la, hd)); S, C, H = Wu[:3, 3], Wl[:3, 3], Wh[:3, 3]
    L1, L2 = np.linalg.norm(C - S), np.linalg.norm(H - C); f = (H - C) / L2
    Bh, _ = E.ligacao(f'hand_{lado}'); Bl, _ = E.ligacao(f'lowerarm_{lado}'); Rh = rot(Bh); Rh = Rh / np.linalg.norm(Rh, axis=0, keepdims=True)
    d = Bh[:3, 3] - Bl[:3, 3]; Rw = rot(Wh); Rw = Rw / np.linalg.norm(Rw, axis=0, keepdims=True); reto = Rw @ (Rh.T @ (d / np.linalg.norm(d)))
    ang = float(np.degrees(np.arccos(np.clip(np.dot(f, reto), -1.0, 1.0))))
    if direcao is not None: f2 = np.asarray(direcao, float) / np.linalg.norm(direcao)
    elif ang <= maximo: return
    else: th = np.radians(ang); t = 1.0 - maximo / ang; f2 = np.sin((1 - t) * th) * f + np.sin(t * th) * reto; f2 /= np.linalg.norm(f2)
    C2 = H - L2 * f2; S2 = C2 - L1 * (C2 - S) / np.linalg.norm(C2 - S)
    pai = E.mundo(pose, E.c.parent[cl]); pose[cl] = (pose[cl][0] + rot(pai).T @ (S2 - S), pose[cl][1])
    Wc = E.mundo(pose, cl); Ru = arco(C - S, C2 - S2) @ rot(Wu); Rl = arco(H - C, H - C2) @ rot(Wl)
    pose[ua] = (pose[ua][0], matq(rot(Wc).T @ Ru)); pose[la] = (pose[la][0], matq(Ru.T @ Rl)); pose[hd] = (pose[hd][0], matq(Rl.T @ rot(Wh)))


# Os ossos de torção do antebraço (``lowerarm_twist_01`` perto do pulso, ``_02`` no meio): quanto do giro da mão em volta
# do antebraço cada um leva. A pele do antebraço é quase toda deles (o ``lowerarm`` só pesa perto do cotovelo); nos clipes do
# animador do AR-15 eles seguem a mão — o de perto do pulso inteiro, o do meio metade (medido na recarga: 1,08 e 0,54 na
# direita, 0,98 e 0,49 na esquerda). Os clipes feitos aqui giravam a mão e deixavam os dois onde estavam no parado do
# AR-15: a pele do pulso torcia entre a mão e a manga, estrangulada (Jhon, 12/12: "pulsos tortos em todas as animações";
# "pulso torto, cuidado", na mão da bomba da pistola d'água).
TORCAO = (('lowerarm_twist_01', 1.0), ('lowerarm_twist_02', 0.5))
# O giro da mão em volta do antebraço (graus, em relação à pose de costura, com o cotovelo como dobradiça) vai, nos clipes do
# animador do AR-15, de −160 (a esquerda debaixo do guarda-mão, a palma para cima) a −7 (a esquerda pegando o carregador); a
# direita fica entre −76 e −20. O rig é espelhado: o mesmo número é o mesmo gesto nos dois braços. O meio da faixa decide
# para que lado da volta o giro conta (``torcer_antebracos``): −300 e +60 são a mesma mão, mas não o mesmo antebraço.
TORCAO_MEIO = -82.0


def _repouso_local(E, osso, pai):
    """O giro de ``osso`` em relação a ``pai`` na pose de costura da malha dos braços (3×3)."""
    cache = E.__dict__.setdefault('_repouso_local', {})
    if (osso, pai) not in cache:
        no = [n for n in E.j['nodes'] if 'mesh' in n and 'skin' in n and E.N(osso) in E.j['skins'][n['skin']]['joints']][0]
        pele = E.j['skins'][no['skin']]; ibm = E.g.acc(pele['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        def R(n): m = np.linalg.inv(ibm[pele['joints'].index(E.N(n))])[:3, :3]; return m / np.linalg.norm(m, axis=0, keepdims=True)
        cache[(osso, pai)] = R(pai).T @ R(osso)
    return cache[(osso, pai)]


def _torcao(R):
    """Quanto R gira em volta do eixo x (graus), tirada a dobra: o osso aponta em x, e isto é o giro dele em volta de si."""
    q = matq(R); q = q if q[3] >= 0 else -q
    return float(np.degrees(2.0 * np.arctan2(q[0], q[3])))


def cotovelo_dobradica(E, pose, lado):
    """O cotovelo só dobra, como o do animador: nos clipes do AR-15 o antebraço gira em relação ao braço só em volta do eixo
    z dos dois (o desvio é 0,00 no parado e no saque; a torção no cotovelo, no máximo 2,6° na recarga), e o z aponta sempre
    contra n = braço × antebraço (z·n = −1,00 nos dois braços, em todos os quadros). A cinemática inversa (``E.braco``,
    ``antebraco_pela_mao``) leva cada osso pelo arco mais curto e deixava o braço e o antebraço girados em volta deles
    mesmos, cada um de um jeito (na faca e no machado, z·n ia de −1 a +1): o cotovelo torcia ou dobrava para trás dentro da
    pele, e a mão ficava girada até 150° em relação ao antebraço. Aqui os dois giram em volta de si até o z cair em −n; as
    posições não mudam, e a mão fica como estava — o giro que sobra nela é o do antebraço (``torcer_antebracos``)."""
    cl, ua, la, hd = (E.N(f'{o}_{lado}') for o in ('clavicle', 'upperarm', 'lowerarm', 'hand'))
    Wc, Wu, Wl, Wh = (E.mundo(pose, i) for i in (cl, ua, la, hd))
    n = np.cross(Wl[:3, 3] - Wu[:3, 3], Wh[:3, 3] - Wl[:3, 3]); tam = np.linalg.norm(n)
    if tam < 1e-3 * np.linalg.norm(Wl[:3, 3] - Wu[:3, 3]) * np.linalg.norm(Wh[:3, 3] - Wl[:3, 3]): return     # o braço esticado: não há plano
    def unit(R): return R / np.linalg.norm(R, axis=0, keepdims=True)
    Ru, Rl, Rh = unit(rot(Wu)), unit(rot(Wl)), unit(rot(Wh)); z = -n / tam
    def com_z(R):                                                        # R girada em volta do próprio x (o osso) até o z cair em ``z``
        x = R[:, 0]; zz = z - np.dot(z, x) * x; zz /= np.linalg.norm(zz); return np.c_[x, np.cross(zz, x), zz]
    Ru2, Rl2 = com_z(Ru), com_z(Rl)
    pose[ua] = (pose[ua][0], matq(unit(rot(Wc)).T @ Ru2)); pose[la] = (pose[la][0], matq(Ru2.T @ Rl2)); pose[hd] = (pose[hd][0], matq(Rl2.T @ Rh))


def eixos_da_mao(E, lado, pose=None):
    """Os eixos do pulso no espaço local da mão: ``x`` (o osso), ``n`` (para onde a palma olha, perpendicular ao osso) e
    ``a`` = x × n; e o sinal que leva o desvio para o lado do polegar. A palma é o lado para onde os dedos fecham (a ponta
    do médio em ``pose``, que precisa ter a mão fechada: o parado de qualquer arma)."""
    cache = E.__dict__.setdefault('_eixos_da_mao', {})
    if lado not in cache:
        Hi = np.linalg.inv(E.mundo(pose, E.N(f'hand_{lado}')))
        def loc(n): return (Hi @ E.mundo(pose, E.N(n)))[:3, 3]
        def unit(v): return v / np.linalg.norm(v)
        x = np.array([1.0, 0.0, 0.0]); dedos = unit(loc(f'middle_01_{lado}'))
        at = loc(f'index_01_{lado}') - loc(f'pinky_01_{lado}'); at = unit(at - np.dot(at, dedos) * dedos)
        n = unit(np.cross(dedos, at)); n = n if np.dot(loc(f'middle_03_{lado}') - loc(f'middle_01_{lado}'), n) > 0 else -n
        n = unit(n - np.dot(n, x) * x); a = np.cross(x, n)
        cache[lado] = (np.c_[x, n, a], 1.0 if np.dot(at, a) > 0 else -1.0, float(np.sign(np.dot(dedos, -x))))
    return cache[lado]


def pulso_anatomico(E, pose, lado):
    """O antebraço e o pulso de uma pose, como um corpo os move (com o cotovelo já como dobradiça): o giro do antebraço em
    volta dele (pronação e supinação; graus, ``TORCAO_MEIO`` ± 180: −160 é a palma para cima, 0 para baixo), e a dobra do
    pulso, que tem dois eixos: a flexão (+: a palma vai para o antebraço; −: o dorso) e o desvio (+: para o lado do
    polegar; −: do mindinho). Nessa ordem (o giro, depois o desvio, depois a flexão), como em ``mao_pelo_pulso``."""
    M, s_a, s_x = eixos_da_mao(E, lado, pose)
    Lh = _repouso_local(E, f'hand_{lado}', f'lowerarm_{lado}'); D = Lh.T @ qmat(pose[E.N(f'hand_{lado}')][1])
    B = M.T @ D @ M
    delta = np.degrees(np.arcsin(np.clip(B[0, 2], -1.0, 1.0))); phi = np.degrees(np.arctan2(-B[0, 1], B[0, 0])); tau = np.degrees(np.arctan2(-B[1, 2], B[2, 2]))
    tau = TORCAO_MEIO + (tau - TORCAO_MEIO + 180.0) % 360.0 - 180.0
    return float(tau), float(-phi * s_x), float(delta * s_a * s_x)


def giro_do_antebraco(E, pose, lado):
    """Quanto a mão está girada em volta do antebraço (graus, ``TORCAO_MEIO`` ± 180; ``pulso_anatomico``)."""
    return pulso_anatomico(E, pose, lado)[0]


def mao_pelo_pulso(E, corpo, lado, pulso, giro, flexao=0.0, desvio=0.0):
    """A mão pelo braço (12/12; Jhon: "pulsos tortos em todas as animações"): o pulso em ``pulso`` (olho, m), o cotovelo
    pela cinemática inversa a partir de ``corpo`` (``E.braco``: para o lado em que ele está lá, ``com_cotovelo``), o
    antebraço girado ``giro`` e o pulso dobrado ``flexao`` e ``desvio`` (``pulso_anatomico``). Devolve a mão (4×4 da raiz).
    Feita assim, a mão nunca pede ao pulso o que um pulso não faz: quem anda é o braço."""
    P = dict(corpo); alvo = np.eye(4); alvo[:3, 3] = (E.O2R @ np.append(np.asarray(pulso, float), 1.0))[:3]
    E.braco(P, lado, alvo, corpo); cotovelo_dobradica(E, P, lado)
    M, s_a, s_x = eixos_da_mao(E, lado, corpo)
    def R(eixo, g): return rot(trs(np.zeros(3), eixo_angulo(eixo, g)))
    B = R((1.0, 0.0, 0.0), giro) @ R((0.0, 1.0, 0.0), desvio * s_a * s_x) @ R((0.0, 0.0, 1.0), -flexao * s_x)
    Lh = _repouso_local(E, f'hand_{lado}', f'lowerarm_{lado}'); Rl = rot(E.mundo(P, E.N(f'lowerarm_{lado}'))); Rl = Rl / np.linalg.norm(Rl, axis=0, keepdims=True)
    H = np.eye(4); H[:3, :3] = Rl @ Lh @ (M @ B @ M.T); H[:3, 3] = E.mundo(P, E.N(f'hand_{lado}'))[:3, 3]
    return H


def com_cotovelo(E, corpo, lado, direcao):
    """``corpo`` com o braço de ``lado`` girado no ombro até o cotovelo apontar para ``direcao`` (olho): é o lado para onde
    a cinemática inversa dobra o cotovelo (``E.braco`` usa o do corpo). A direção deve cruzar a linha do ombro ao pulso:
    paralela a ela, o cotovelo não tem lado e pula de um para o outro entre um quadro e o seguinte."""
    c = dict(corpo); cl, ua, la = (E.N(f'{o}_{lado}') for o in ('clavicle', 'upperarm', 'lowerarm'))
    Wc, Wu = E.mundo(c, cl), E.mundo(c, ua); S, Cc = Wu[:3, 3], E.mundo(c, la)[:3, 3]
    d = E.O2R[:3, :3] @ np.asarray(direcao, float); d = d / np.linalg.norm(d) * np.linalg.norm(Cc - S)
    Rc = rot(Wc); Rc = Rc / np.linalg.norm(Rc, axis=0, keepdims=True)
    c[ua] = (c[ua][0], matq(Rc.T @ (arco(Cc - S, d) @ rot(Wu)))); return c


def torcer_antebracos(E, pose, fixa=None):
    """Os ossos de torção dos dois antebraços seguem o giro da mão (``TORCAO``), ou ficam no giro dado em ``fixa``
    ({lado: graus}): é o que um clipe da referência pede quando leva a mão aonde um antebraço não vai (``pistola``)."""
    for lado in 'rl':
        a = fixa[lado] if fixa and lado in fixa else giro_do_antebraco(E, pose, lado)
        for osso, k in TORCAO:
            j = E.N(f'{osso}_{lado}'); L = _repouso_local(E, f'{osso}_{lado}', f'lowerarm_{lado}')
            pose[j] = (pose[j][0], matq(L @ qmat(eixo_angulo((1.0, 0.0, 0.0), k * a))))


def por_ombro(E, pose, lado, x, y, z):
    """Leva o ombro para um ponto do olho (m). O do rig do AR-15 fica acima da câmera: com a mão
    solta (faca, granada), o braço atravessaria a tela vindo de cima."""
    cl = E.N(f'clavicle_{lado}'); ua = E.N(f'upperarm_{lado}')
    alvo = (E.O2R @ np.array([x, y, z, 1.0]))[:3]; pai = E.mundo(pose, E.c.parent[cl])
    pose[cl] = (pose[cl][0] + rot(pai).T @ (alvo - E.mundo(pose, ua)[:3, 3]), pose[cl][1])


def arma_no_olho(E, x, y, z, pitch=0.0, yaw=0.0, roll=0.0):
    """A arma (o osso dela, no espaço da raiz) com o punho em (x, y, z) do olho e o giro dado."""
    return rigida(E.O2R @ mover(x, y, z) @ giro(pitch, yaw, roll) @ np.linalg.inv(ARMA))


def no_olho(E, x, y, z, pitch=0.0, yaw=0.0, roll=0.0):
    """Um alvo solto (para uma mão), dado no espaço do olho, como 4×4 da raiz."""
    return rigida(E.O2R @ mover(x, y, z) @ giro(pitch, yaw, roll) @ np.linalg.inv(ARMA))


# ---------------------------------------------------------------- armas longas
# lugar: a arma em relação à do AR-15, no olho (m). apoio: a mão esquerda em relação ao guarda-mão do AR-15.
# carregador: o carregador em relação ao do AR-15. ferrolho: quanto ele recua no tiro (m).
LONGAS = dict(
    m4a4=dict(lugar=(0.0, -0.004, 0.014), recarga_forca=1.12, apoio=na_arma(), carregador=na_arma(z=-0.008, y=-0.004), ferrolho=0.07,
              tiro=dict(dur=0.5, forca=1.0, lento=1.0, cam=1.0), sacar=0.5, guardar=0.5, parado=dict(dur=2.3, forca=1.0), andar=dict(dur=0.8, forca=1.0), recarga=2.3),
    ak74=dict(fechar=dict(), lugar=(0.0, -0.004, 0.0), apoio=na_arma(z=-0.030, y=-0.010), carregador=na_arma(z=-0.035, y=-0.025), ferrolho=0.09,
              tiro=dict(dur=0.5, forca=1.3, lento=1.0, cam=1.3), sacar=0.55, guardar=0.5, parado=dict(dur=2.3, forca=1.0), andar=dict(dur=0.82, forca=1.15), recarga=2.5),
    scar=dict(fechar=dict(), lugar=(0.006, -0.022, 0.0), apoio=na_arma(z=-0.020, y=0.004), carregador=na_arma(z=-0.018, y=0.010), ferrolho=0.08,
              tiro=dict(dur=0.5, forca=1.55, lento=1.1, cam=1.6), sacar=0.6, guardar=0.55, parado=dict(dur=2.3, forca=1.1), andar=dict(dur=0.86, forca=1.35), recarga=2.9),
    svd=dict(fechar=dict(), lugar=(0.030, -0.050, -0.040), apoio=na_arma(z=-0.070), carregador=na_arma(z=-0.058, y=0.030), ferrolho=0.09,
             tiro=dict(dur=0.8, forca=2.4, lento=1.4, cam=2.2), sacar=0.6, guardar=0.5, parado=dict(dur=2.6, forca=1.0), andar=dict(dur=0.86, forca=1.1), recarga=3.0),
    # ---- as de 27/11 (pegadas próprias: ``empunhadura_vertical``, ``punho_na_coronha``, ``CicloDoFerrolho``, ``cartuchos``)
    # SKS: a esquerda fecha na empunhadura vertical (o meio dela, medido na malha: z −36,45 cm, 4 cm de grossura)
    # (o lugar: mais baixa e à direita, como a SVD — com a do AR-15 a luneta tapava o meio da tela no parado)
    # ``bico``: o carregador "bico de pato" entra e sai girando em volta do bico da frente (docs/ARSENAL.md), não reto como
    # o do AR. ``alavanca``: onde a mão direita pega a alavanca de manejo para soltar o ferrolho na recarga vazia (ele fica
    # aberto no último tiro: ``aberto`` na ficha, o mesmo curso do tiro).
    # ``rolo`` 30° (11/12; era -22°): a mão esquerda gira em volta do cabo até o antebraço chegar por trás e pela esquerda,
    # que é de onde o braço esquerdo vem. Com -22° o pulso ficava dobrado 62° aqui e 57° no corpo visto de fora, e o ombro
    # esquerdo torcia 100° na corrida (Jhon, 11/12: "braço torto"); com 30°, 3° e 52°. Os dedos fecham de novo no cabo,
    # cada um como um dedo (``fechar_como_dedo``): os quatro em punho, o indicador junto (antes ia esticado sob o trilho).
    sks=dict(empunhadura=dict(centro=(float(os.environ.get('SKS_X', 0.0)), float(os.environ.get('SKS_Y', -0.074)), float(os.environ.get('SKS_Z', -0.3645))), rolo=float(os.environ.get('SKS_ROLO', 30.0))), lugar=(0.030, -0.036, -0.035), coice=dict(sobe=3.6, recua=0.022, tomba=2.2, vira=0.8), apoio=na_arma(), carregador=na_arma(z=-0.103, y=0.005), ferrolho=0.075,
             bico=dict(pivo=(0.0, 0.012, -0.262), graus=26.0, curso=0.018), alavanca=dict(centro=(0.040, 0.050, -0.200), eixo=(1.0, 0.0, 0.0), rolo=110.0),      # (rolo: a mão vem de baixo, o antebraço fora da frente da câmera)
             tiro=dict(dur=0.55, forca=1.7, lento=1.15, cam=1.7), sacar=0.6, guardar=0.55, parado=dict(dur=2.4, forca=1.35), andar=dict(dur=0.86, forca=1.6), recarga=2.8),
    # Timberwolf: de ferrolho — o tiro traz o ciclo da culatra; vazio, a recarga também (``recarga_vazia``)
    timberwolf=dict(fechar=dict(), lugar=(0.030, -0.050, -0.040), apoio=na_arma(z=-0.090), carregador=na_arma(z=-0.019, y=0.045), ferrolho=0.0,
                    ferrolho_manual=dict(de=0.14), tiro=dict(dur=0.9, forca=2.6, lento=1.5, cam=2.4), sacar=0.65, guardar=0.55,
                    parado=dict(dur=2.6, forca=1.0), andar=dict(dur=0.9, forca=1.15), recarga=3.0),
    # MP-153: sem punho (a direita no pescoço da coronha), cartucho a cartucho; a esquerda na telha.
    # Jhon, 08/12: "na câmera primeira pessoa, a mão e o braço direito não devem aparecer, somente o braço esquerdo
    # segurando a arma na frente"; "o cotovelo do terceira pessoa do lado direito tá pra cima"; "o recarregar dá passando
    # por dentro do gatilho a mão, deve ir um pouco mais à frente". As três coisas saem daqui:
    # - ``coronha``: o eixo da mão quase em pé (``baixo``; era (0, -0.8, 0.6), deitado como o pescoço) e girada -20° em
    #   volta dele (``rolo``): o antebraço vem de baixo e de fora, não deitado em cima da coronha. A terceira pessoa copia
    #   esta mão osso por osso — o cotovelo dela desceu de 92–104° para 51–63° do "para baixo". ``fecha``: os três dedos
    #   de baixo em punho (soltos, o médio esticava ao longo da caixa e era o que sobrava da mão direita na tela);
    # - ``lugar`` 3 cm mais perto (z era -0.040), ``inclina`` (o cano 2° para cima em volta da mão de apoio: a coronha
    #   desce) e ``sacar_perto``: com isso nenhum ponto da pele do braço direito cai dentro da tela, em nenhum clipe;
    # - ``escopeta``: a ``janela`` de carga 7 cm à frente (z era -0.065, encostada no guarda-mato) e o polegar empurrando
    #   de baixo e de lado (``aponta``; era (0, 0.30, -1)): o punho e a raiz do polegar passavam por dentro do guarda-mato.
    mp153=dict(fechar=dict(telha=dict()), coronha=dict(centro=(0.0, -0.022, 0.037), baixo=(0.0, -0.96, 0.28), rolo=-45.0, afasta=0.004, reta=(0.7, -0.6, 0.3), z=(0.0, 0.14)), lugar=(0.018, -0.020, -0.010), inclina=dict(graus=2.0, pivo=(0.0, -0.17, -0.39)), apoio=na_arma(z=-0.125), coice=dict(sobe=7.5, recua=0.040, tomba=4.5, vira=1.5, volta=0.46, treme=4.0),
               carregador=na_arma(), ferrolho=0.075, tiro=dict(dur=0.6, forca=2.2, lento=1.3, cam=2.3), sacar=0.6, guardar=0.55,
               parado=dict(dur=2.4, forca=1.35), andar=dict(dur=0.86, forca=1.6), recarga=2.5, mira_so_de_fora=True, sacar_perto=0.058,
               escopeta=dict(janela=(0.0, -0.010, -0.135), rolo=90.0, pose=(0.0, -0.005, 0.03, 30.0, 18.0, -105.0), tempos=(0.35, 0.62, 0.35),
                             ciclo=(0.17, 0.26, 0.50, 0.66, 0.88))),
)


def _guarda_mao(AR, P, G0, id_, frente=0.20, tras=0.08):
    """(a pose do AR-15 com as mãos onde ficam na arma ``id_``, o guarda-mão dela como sólido)."""
    import pegada
    pega = {'r': AR.mao_na_arma(AR.parado, 'r'), 'l': LONGAS[id_]['apoio'] @ AR.mao_na_arma(AR.parado, 'l')}
    prova = dict(P); AR.prender(prova, G0, pega, P)
    zm = (np.linalg.inv(G0 @ ARMA) @ AR.mundo(prova, AR.N('hand_l')))[2, 3]
    tri = np.vstack([m['pos'] for _, _, m in reais.arma(id_)['pecas']]); q = tri.reshape(-1, 3)
    fundo = q[(q[:, 2] > zm - 0.16) & (q[:, 2] < zm - 0.06)][:, 1].min() - 0.012      # o fundo do guarda-mão: o carregador, atrás, fica de fora
    return prova, pegada.Solido.de_malha(tri, zm - frente, zm + tras, acima=fundo)


def fechar_no_guarda_mao(AR, P, G0, id_, reta=(-0.25, -1.0, 0.0)):
    """A mão esquerda fechada no guarda-mão da arma ``id_`` **como na M4A4**, que é a pegada aprovada: a palma tão
    encostada quanto lá e cada falange à distância do guarda-mão que tem lá. Devolve (o apoio novo — no lugar de
    ``LONGAS[id]['apoio']`` —, os dedos, um resumo das medidas em mm)."""
    import pegada
    pele = pegada.Pele(); M = Maos(AR)
    la, solido_m4 = _guarda_mao(AR, P, G0, 'm4a4'); ref = pegada.distancias(AR, la, 'l', solido_m4, pele)
    prova, solido = _guarda_mao(AR, P, G0, id_); antes = pegada.distancias(AR, prova, 'l', solido, pele)
    andou, dedos, ficou = pegada.pegar_como(AR, prova, 'l', solido, ref, AR.dedos_de(P, 'l'), M.fechada('l', 1.0), reta, pele=pele)
    pontas = [(d, '03') for d in pegada.FALANGES]
    resumo = dict(palma=(round(ref['palma'] * 1000, 1), round(antes['palma'] * 1000, 1), round(ficou['palma'] * 1000, 1)),
                  pontas_dos_dedos={d: (round(ref[k] * 1000, 1), round(antes[k] * 1000, 1), round(ficou[k] * 1000, 1)) for d, k in zip(pegada.FALANGES, pontas)})
    return na_arma(*(-andou)) @ LONGAS[id_]['apoio'], dedos, resumo


def fechar_na_telha(AR, P, G0, id_, reta=(0.0, -1.0, 0.0), afasta=0.0, macio=0.002, raiz=False):
    """A mão esquerda fechada na telha **desta** arma, dedo a dedo (a MP-153): a telha encosta na palma vindo de cima e
    cada dedo — o polegar também — dobra até as três falanges tocarem a madeira (``pegada.pegar``, como a empunhadura da
    SKS). O ``fechar_no_guarda_mao`` copia da M4A4 a distância de cada falange ao guarda-mão; numa telha de 4 cm de
    largura (o guarda-mão da M4A4 tem 5,5) a mão ficava aberta do tamanho do da M4A4, com a base do polegar a 5 cm da
    madeira e a raiz dos dedos a 1 cm (Jhon, 08/12: "a mão esquerda precisa ter uma pegada melhor na arma, tem um vão
    na mão"). Devolve (o apoio novo, os dedos, as medidas)."""
    import pegada
    M = Maos(AR); pele = pegada.Pele()
    prova, solido = _guarda_mao(AR, P, G0, id_)
    ab, fe = M.aberta('l'), M.fechada('l', 1.0)
    onde, dedos, medidas = pegada.pegar(AR, prova, 'l', solido, np.eye(4), ab, fe, reta=reta, pele=pele, afasta=afasta, macio=macio, raiz=raiz)
    # O indicador dobra como o médio: sozinho, a procura deitava-o esticado por baixo da telha, apontando para o cano (as
    # três falanges encostam assim), com os outros três fechados no lado da madeira.
    for k, w in zip(('01', '02', '03'), medidas['juntas']['middle']):
        i = AR.N(f'index_{k}_l'); dedos[i] = (ab[i][0], slerp(ab[i][1], fe[i][1], w))
    return na_arma(*(-onde[:3, 3])) @ LONGAS[id_]['apoio'], dedos, medidas



# ---------------------------------------------------------------- as pegadas próprias (as armas de 27/11)
# Nas armas de antes as mãos ficam onde ficam no AR-15: a direita no punho, a esquerda no guarda-mão. Três das de 27/11
# pedem outra mão: a SKS tem empunhadura vertical (a esquerda fecha nela como a direita fecha no punho), a MP-153 não tem
# punho (a direita segura o pescoço da coronha, mais alto e deitado) e o Timberwolf é de ferrolho (a direita larga o punho
# a cada tiro para abrir e fechar a culatra). Todas partem da mão aprovada do AR-15 e fecham os dedos na malha de cada
# arma (``pegada.pegar``), para a pele encostar sem atravessar.
MEIO_DO_PUNHO = np.array([0.0, -0.065, 0.035])     # o meio do punho do AR-15 (m, espaço da arma), na altura da palma


def mao_no_bastao(M, lado, centro, baixo, rolo=0.0):
    """A mão ``lado`` fechada num bastão como a direita no punho do AR-15 (a esquerda, espelhada): o punho dela vai para
    ``centro`` (m, espaço da arma) com o eixo — do indicador ao mindinho — em ``baixo``, girada ``rolo`` graus em volta
    dele. Devolve a mão no osso da arma (cm)."""
    b = np.asarray(baixo, float); b /= np.linalg.norm(b); R = np.eye(4); R[:3, :3] = arco(-SOBE, b)
    W = em_torno(centro, trs(np.zeros(3), eixo_angulo(b, rolo))) @ mover(*centro) @ R @ mover(*(-MEIO_DO_PUNHO))
    return da_arma(W) @ (M.punho if lado == 'r' else M.espelhada())


def _pontos(id_, onde):
    """Os pontos da superfície da arma (m) que ``onde(pontos)`` escolhe."""
    import pegada
    tri = np.vstack([m['pos'] for _, no, m in reais.arma(id_)['pecas'] if no != 'Magazine']); q = pegada.amostrar(tri, 0.002)
    return q[onde(q)]


def punho_fechado(AR, P, G0, F, solido, lado, reta, dedos, pele, faixa=(0.05, 1.2)):
    """A mão ``lado`` (em ``F``, no osso da arma) fechada em punho em volta de ``solido``: os quatro dedos na mesma dobra
    do punho do AR-15 (``Maos.fechada``, ``aperto`` de ``faixa``), o polegar como está em ``dedos``; para cada dobra a
    mão recua na ``reta`` até nenhuma parte dela — palma e dedos — entrar no cabo, e fica a dobra em que os dedos mais
    abraçam (as duas falanges da ponta de cada um o mais perto do cabo). Devolve (a mão, os dedos, o resumo em mm)."""
    import pegada
    M = Maos(AR); s_ = '_' + lado; d = np.asarray(reta, float); d /= np.linalg.norm(d)
    quatro = [AR.N(f'{f}_0{k}{s_}') for f in ('index', 'middle', 'ring', 'pinky') for k in (1, 2, 3)]
    mao = np.array([n.endswith(s_) and n.startswith(('hand', 'index', 'middle', 'ring', 'pinky')) for n in pele.dono])
    pontas = {f: np.array([n in (f'{f}_02{s_}', f'{f}_03{s_}') for n in pele.dono])[mao] for f in ('index', 'middle', 'ring', 'pinky')}
    raizes = np.array([n.startswith(('hand',) + tuple(f'{f}_01' for f in ('index', 'middle', 'ring', 'pinky'))) for n in pele.dono])[mao]    # (a carne da palma e da raiz cede como na procura)
    def montar(Fm, dd):
        prova = dict(P); AR.por_dedos(prova, dd); pega = {lado: Fm}
        if lado == 'l': pega['r'] = AR.mao_na_arma(P, 'r')
        AR.prender(prova, G0, pega, P); A = np.linalg.inv(AR.arma_de(prova) @ ARMA); return pele.em(AR, prova, A, mao)
    # (uma mão fechada em volta do cabo é um anel: não sai dele de lado. Então a mão fica onde a procura a encostou e só
    # recua um pouco na ``reta`` — até 1,5 cm, a palma cedendo para os dedos caberem —, e de todas as combinações de
    # dobra e recuo em que nada entra mais de 1,5 mm no cabo, fica a que deixa as pontas dos dedos mais encostadas)
    melhor = None
    for aperto in np.arange(faixa[0], faixa[1] + 1e-9, 0.05):
        fe = M.fechada(lado, float(aperto)); dd = dict(dedos); dd.update({i: fe[i] for i in quatro})
        Q = montar(F, dd)
        for recua in np.arange(-0.010, 0.0151, 0.0025):
            f = solido.fora(Q + d * recua)
            if os.environ.get('DEPURA_PUNHO') and abs(recua) < 1e-6:
                nomes = np.array(pele.dono)[mao]; print('PUNHO', round(float(aperto), 2), recua, {o: round(float(f[nomes == o].min()) * 1000, 1) for o in sorted(set(nomes)) if f[nomes == o].min() < -0.0015})
            if f[~raizes].min() < -0.0015 or f[raizes].min() < -0.0035: continue
            gaps = [max(float(f[pontas[k]].min()), 0.0) for k in pontas]
            custo = float(np.mean(gaps)) + 0.2 * recua
            if melhor is None or custo < melhor[0]: melhor = (custo, aperto, recua, dd, {k: round(float(f[pontas[k]].min()) * 1000, 1) for k in pontas})
    if melhor is None: return F, dedos, dict(aperto=None)
    _, aperto, recua, dd, perto = melhor
    return na_arma(*(d * recua)) @ F, dd, dict(aperto=round(float(aperto), 2), recua_mm=round(float(recua) * 1000, 1), pontas_mm=perto)


def fechar_como_dedo(AR, P, G0, lado, pega, dedos, aberta, tri, pele, quais=('index', 'middle', 'ring', 'pinky'), macio=(0.003, 0.0015, 0.0015),
                     passo=4.0, toque=0.0005, perto=0.14):
    """Os dedos ``quais`` da mão ``lado`` (já na arma: ``pega``, a mão no osso da arma) fecham como um dedo fecha em
    volta de uma coisa: a base dobra até a pele da primeira falange tocar a arma (ou a de alguma das seguintes começar a
    entrar), depois a junta do meio, depois a da ponta. As duas de cima são dobradiças — só dobram, no eixo em que um
    dedo dobra (``juntas_dos_dedos``: o osso anda em X, dobra em Z) —, e a base abre para o lado só o que a pose
    ``aberta`` abre (até 15°). A pele é a das mãos padrão contra a malha de verdade (``tri``, n×3×3, m, no espaço da
    arma); ``macio``: quanto a carne de cada falange pode ceder (m). Devolve (os dedos, {dedo: [as três dobras em
    graus, a que distância cada falange fica em mm]})."""
    import pegada
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'personagens', 'blender'))
    import juntas_dos_dedos as jd
    outro = 'r' if lado == 'l' else 'l'
    pr = dict(P); AR.por_dedos(pr, dedos); AR.prender(pr, G0, {outro: AR.mao_na_arma(P, outro), lado: pega}, P)
    A = np.linalg.inv(AR.arma_de(pr) @ ARMA)
    da_mao = np.array([n.endswith('_' + lado) for n in pele.dono])
    meio = pele.em(AR, pr, A, da_mao).mean(0)
    tri = tri[(np.linalg.norm(tri - meio, axis=2) < perto).any(1)]             # só a arma que está perto da mão
    limite = (jd.DOBRA_BASE, jd.DOBRA_MEIO, jd.DOBRA_PONTA)
    out, medidas = dict(dedos), {}
    for f in quais:
        js = [AR.N(f'{f}_{k}_{lado}') for k in ('01', '02', '03')]
        segs = [pele.dono == f'{f}_{k}_{lado}' for k in ('01', '02', '03')]
        d1, l1, t1 = jd.partes(tuple(aberta[js[0]][1]))
        ang = [float(np.clip(np.degrees(d1), *limite[0])), float(np.clip(np.degrees(jd.partes(tuple(aberta[js[1]][1]))[0]), *limite[1])),
               float(np.clip(np.degrees(jd.partes(tuple(aberta[js[2]][1]))[0]), *limite[2]))]
        l1 = float(np.clip(l1, -np.radians(15.0), np.radians(15.0)))

        def por(a):
            pr[js[0]] = (aberta[js[0]][0], np.array(jd.de_partes(np.radians(a[0]), l1, t1)))
            pr[js[1]] = (aberta[js[1]][0], np.array(jd.de_partes(np.radians(a[1]), 0.0, 0.0)))
            pr[js[2]] = (aberta[js[2]][0], np.array(jd.de_partes(np.radians(a[2]), 0.0, 0.0)))

        def fora(a, j):
            """A distância da falange j e a menor das seguintes (m), com as dobras ``a``."""
            por(a)
            d = [float(pegada.fora_da_malha(pele.em(AR, pr, A, s), tri).min()) for s in segs[j:]]
            return d[0], min(d[1:]) if len(d) > 1 else 1.0

        def cabe(a, j):
            dj, dr = fora(a, j)
            return dj >= -macio[j] and dr >= -macio[min(j + 1, 2)], dj
        for j in range(3):
            a = list(ang)
            # (se aberta já entra, abre até caber)
            while not cabe(a, j)[0] and a[j] - passo >= limite[j][0]: a[j] -= passo
            while a[j] + passo <= limite[j][1]:
                b = list(a); b[j] += passo
                ok, dj = cabe(b, j)
                if not ok:
                    for _ in range(4):                                         # entre a que cabe e a que entra
                        m = list(a); m[j] = (a[j] + b[j]) / 2
                        if cabe(m, j)[0]: a = m
                        else: b = m
                    break
                a = b
                if dj < toque: break                                           # tocou: esta junta para
            ang = a
        por(ang)
        for i in js: out[i] = pr[i]
        medidas[f] = [round(x) for x in ang] + [round(float(pegada.fora_da_malha(pele.em(AR, pr, A, s), tri).min()) * 1000, 1) for s in segs]
    return out, medidas


def empunhadura_vertical(AR, P, id_, centro, baixo=(0.0, -1.0, 0.0), rolo=0.0, reta=(-0.6, 0.0, 0.8), raio=0.03, teto=-0.03, afasta=0.006, macio=0.003, junto_fecha=True, reta_no_rolo=-22.0):
    """A mão esquerda fechada na empunhadura vertical (a SKS): parte da direita do punho, espelhada, levada ao meio da
    empunhadura; a empunhadura (até ``teto``, onde começa o guarda-mão) vira sólido, a palma encosta vindo de trás e
    da esquerda e cada dedo fecha até tocar. Devolve (o apoio — como em ``LONGAS[id]['apoio']`` —, os dedos, as medidas).

    O cabo tem 4 cm de grossura (o punho do AR-15, 3): com a palma encostada como no punho, a raiz dos dedos ficava
    dentro dele e dedo nenhum achava dobra que não o atravessasse — ficavam todos abertos, o indicador para cima
    (a primeira olhada, 28/11). A palma fica ``afasta`` aquém (é ela que cede num cabo grosso) e a carne da raiz do
    dedo pode ceder ``macio``. E a mão fica baixa no cabo: os quatro dedos têm 9,3 cm de altura e o cabo, 8 — o
    indicador logo abaixo do guarda-mão, o mindinho com metade para fora, por baixo."""
    import pegada
    M = Maos(AR); pele = pegada.Pele(); G0 = AR.arma_de(P)
    F = mao_no_bastao(M, 'l', centro, baixo, rolo)
    c = np.asarray(centro, float)
    cabo = _pontos(id_, lambda q: (np.abs(q[:, 2] - c[2]) < raio) & (q[:, 1] < teto) & (np.abs(q[:, 0]) < 0.04))
    partes = [cabo[(cabo[:, 1] >= y) & (cabo[:, 1] < y + 0.012)] for y in np.arange(cabo[:, 1].min(), cabo[:, 1].max(), 0.01)]
    solido = pegada.Solido(*[k for k in partes if len(k) > 8 and np.ptp(k, axis=0).min() > 1e-4])
    prova = dict(P); AR.prender(prova, G0, {'r': AR.mao_na_arma(P, 'r'), 'l': F}, P)
    ab, fe = M.aberta('l'), M.fechada('l', 1.0)
    # (a reta em que o cabo vem encostar na palma foi acertada com a mão sem giro: gira junto com ela)
    reta = trs(np.zeros(3), eixo_angulo(np.asarray(baixo, float) / np.linalg.norm(baixo), rolo - reta_no_rolo))[:3, :3] @ np.asarray(reta, float)
    onde, dedos, medidas = pegada.pegar(AR, prova, 'l', solido, np.eye(4), ab, fe, reta=reta, pele=pele, afasta=afasta, macio=macio)
    F = na_arma(*(-onde[:3, 3])) @ F
    # **Os quatro dedos juntos, num punho fechado** (Jhon, 08/12, vendo a terceira pessoa: "dedos tortos, deveriam estar
    # juntos em uma mão fechada"): a procura dedo a dedo achava para cada um a dobra que mais encosta — num cabo de 4 cm
    # cada dedo dobrava diferente, e de fora a mão parecia aberta em leque. Agora os quatro fecham **juntos, na mesma
    # dobra** (a do punho fechado do AR-15, de ``M.fechada``), o máximo que dá sem nenhum entrar mais que ``macio`` no
    # cabo; o polegar fica o da procura.
    if junto_fecha:
        # **Cada dedo fecha como um dedo** (11/12; Jhon, vendo a terceira pessoa: "tem muito dedo torto"): até aqui o
        # indicador, o anelar e o mínimo copiavam a dobra do médio por mistura entre a pose aberta e a dele, e a mistura
        # de duas rotações inteiras dobra a junta do meio de lado — além de o indicador não achar dobra que coubesse e
        # ficar esticado por baixo do trilho. Agora a base dobra até a pele dela tocar o cabo, depois a junta do meio,
        # depois a ponta, cada uma só em volta do eixo em que um dedo dobra (``fechar_como_dedo``), contra a malha de
        # verdade. O polegar fica o da procura.
        tri = np.vstack([m_['pos'] for _, no_, m_ in reais.arma(id_)['pecas'] if no_ != 'Magazine'])
        dedos, medidas['mm']['punho'] = fechar_como_dedo(AR, P, G0, 'l', F, dedos, ab, tri, pele)
    return F @ np.linalg.inv(AR.mao_na_arma(AR.parado, 'l')), dedos, medidas


def punho_na_coronha(AR, P, id_, centro, baixo, rolo=0.0, reta=(0.5, 0.7, 0.5), z=(0.0, 0.16), afasta=0.0, macio=0.003, raiz=False, fecha=None, torce=0.0, gatilho=True):
    """A mão direita no pescoço da coronha (a MP-153, sem punho de pistola): fechada nele como no punho do AR-15 — o
    meio da mão em ``centro`` (m, espaço da arma), o eixo do indicador ao mindinho em ``baixo``, girada ``rolo`` em volta
    dele; ``fecha``: quanto o médio, o anelar e o mínimo fecham em punho (sem ele, cada dedo fecha até tocar). O pescoço vira sólido, encosta na palma vindo de baixo e da
    esquerda (``reta``) e cada dedo fecha até tocar. Devolve (a mão no osso da arma, os dedos, as medidas)."""
    import pegada
    M = Maos(AR); pele = pegada.Pele(); G0 = AR.arma_de(P)
    if os.environ.get('CORONHA_PROCURA'):                                  # (para procurar: centro z, inclinação do eixo, rolo)
        cz, incl, ro = (float(v) for v in os.environ['CORONHA_PROCURA'].split(','))
        centro = (centro[0], centro[1], cz); baixo = (0.0, -np.cos(np.radians(incl)), np.sin(np.radians(incl))); rolo = ro
    if os.environ.get('CORONHA_RETA'): reta = tuple(float(v) for v in os.environ['CORONHA_RETA'].split(','))
    punho = mao_no_bastao(M, 'r', centro, baixo, rolo)
    if torce: punho = da_arma(em_torno(np.asarray(centro, float), giro(roll=float(os.environ.get('TORCE', torce))))) @ punho
    elif os.environ.get('TORCE'): punho = da_arma(em_torno(np.asarray(centro, float), giro(roll=float(os.environ['TORCE'])))) @ punho
    pescoco = _pontos(id_, lambda q: (q[:, 2] > z[0]) & (q[:, 2] < z[1]) & (q[:, 1] > -0.12) & (q[:, 1] < 0.06))
    partes = [pescoco[(pescoco[:, 2] >= a) & (pescoco[:, 2] < a + 0.017)] for a in np.arange(z[0], z[1], 0.015)]
    solido = pegada.Solido(*[k for k in partes if len(k) > 8 and np.ptp(k, axis=0).min() > 1e-4])
    prova = dict(P); AR.prender(prova, G0, {'r': punho}, P)
    # **Nada da mão dentro da madeira** (Jhon, 08/12, vendo a terceira pessoa: "punho alto, dedo torto, não tá
    # segurando a arma corretamente"; "cuidado com a mão e dedos dentro da arma"). Medido na malha de verdade, a palma e
    # a raiz dos dedos ficam fora, mas a procura (que mede contra uma casca convexa por fatias do pescoço) fechava o médio,
    # o anelar e o mínimo até a ponta deles parar no meio do pescoço — 13 a 17 mm dentro da madeira. Na primeira pessoa
    # não se vê; de fora, sim. Agora cada um deles dobra (de aberto a 30% além do que a procura deu) até a dobra em que
    # as duas falanges da ponta mais encostam na madeira sem entrar — como a mão da SKS na empunhadura.
    onde, dedos, medidas = pegada.pegar(AR, prova, 'r', solido, np.eye(4), M.aberta('r'), M.fechada('r', 1.0), reta=reta, pele=pele, afasta=afasta, macio=macio, raiz=raiz)
    tri = np.vstack([m_['pos'] for _, no_, m_ in reais.arma(id_)['pecas'] if no_ != 'Magazine'])
    final = na_arma(*(-onde[:3, 3])) @ punho; ab = M.aberta('r'); medidas['mm']['dedos'] = {}
    for d in (('middle', 'ring', 'pinky') if gatilho else ('index', 'middle', 'ring', 'pinky')):
        js = [AR.N(f'{d}_0{k}_r') for k in (1, 2, 3)]; pontas_d = np.array([n in (f'{d}_02_r', f'{d}_03_r') for n in pele.dono])
        def tentar(t):
            tenta = dict(dedos)
            for i in js: tenta[i] = (ab[i][0], slerp(ab[i][1], dedos[i][1], t))
            pr = dict(P); AR.por_dedos(pr, tenta); AR.prender(pr, G0, {'r': final}, P)
            A = np.linalg.inv(AR.arma_de(pr) @ ARMA); return tenta, float(pegada.fora_da_malha(pele.em(AR, pr, A, pontas_d), tri).min())
        provas = [(t,) + tentar(t) for t in np.arange(0.0, 1.301, 0.05)]
        boas = [x for x in provas if x[2] > -0.0015]
        t, tenta, fd = min(boas, key=lambda x: (round(max(x[2], 0.0), 3), -x[0])) if boas else max(provas, key=lambda x: x[2])
        dedos = tenta; medidas['mm']['dedos'][d] = (round(float(t), 2), round(fd * 1000, 1))
    return na_arma(*(-onde[:3, 3])) @ punho, dedos, medidas


# ---- o ferrolho do Timberwolf: gira em volta do eixo dele (a alavanca, à direita, sobe) e corre para trás
FERROLHO_EIXO = np.array([0.0, 0.0351, 0.0])          # o eixo do ferrolho (m): x e y; corre ao longo de z
FERROLHO_BOLA = np.array([0.045, -0.019, -0.030])     # a bola da alavanca (m)
FERROLHO_HASTE = np.array([0.016, 0.015, -0.030])     # onde a alavanca sai do ferrolho
FERROLHO_ROLO = 120.0                                   # a mão girada em volta da haste (graus): o antebraço vem de baixo


def ferrolho_manual(giro_graus, curso):
    """O ferrolho com a alavanca erguida ``giro_graus`` e corrido ``curso`` m para trás (4×4 no osso da arma)."""
    return da_arma(mover(0.0, 0.0, curso) @ em_torno(FERROLHO_EIXO, giro(roll=giro_graus)))


def mao_na_alavanca(M):
    """A mão direita na bola da alavanca: o anel do polegar e do indicador nela, o punho para baixo, ao longo da haste."""
    baixo = FERROLHO_BOLA - FERROLHO_HASTE
    # onde o indicador fecha no punho do AR-15, e não o meio da palma: o que pega a bola é o anel do polegar e do indicador
    anel = np.array([0.0, -0.040, 0.020])
    b = baixo / np.linalg.norm(baixo); R = np.eye(4); R[:3, :3] = arco(-SOBE, b)
    # (``FERROLHO_ROLO``: a mão girada em volta da haste, para o antebraço vir de baixo e de fora, e não por cima da coronha)
    return da_arma(em_torno(FERROLHO_BOLA, trs(np.zeros(3), eixo_angulo(b, FERROLHO_ROLO))) @ mover(*FERROLHO_BOLA) @ R @ mover(*(-anel))) @ M.punho


class CicloDoFerrolho:
    """O ciclo de um fuzil de ferrolho depois do tiro, em segundos a partir de ``de``: a mão direita larga o punho, pega a
    bola da alavanca, ergue, puxa (o estojo sai), empurra, abaixa e volta ao punho; a arma tomba um pouco para a esquerda
    enquanto isso (para o ferrolho aparecer) e a câmera acompanha os trancos."""
    def __init__(self, de=0.10, ritmo=1.0, giro_graus=62.0, curso=0.105, tomba=9.0):
        k = ritmo; t = lambda x: de + x * k
        self.vai = Chaves((t(0.0), 0.0), (t(0.17), 1.0), (t(0.80), 1.0), (t(0.99), 0.0))
        self.gira = Chaves((t(0.17), 0.0), (t(0.25), giro_graus), (t(0.62), giro_graus), (t(0.70), 0.0))
        self.corre = Chaves((t(0.27), 0.0), (t(0.40), curso), (t(0.46), curso), (t(0.60), 0.0))
        self.tomba = Chaves((t(0.0), 0.0), (t(0.22), 1.0), (t(0.72), 1.0), (t(1.02), 0.0))
        self.inclina = tomba; self.de = de; self.k = k; self.fim = t(1.05)
        self.estojo = t(0.40)                         # quando o estojo sai (o som da culatra aberta)

    def arma(self, t, pivo):
        """O tombo da arma (4×4 no espaço da arma, em volta do punho)."""
        u = self.tomba(t); return em_torno(pivo, giro(pitch=-2.5 * u, yaw=3.0 * u, roll=self.inclina * u))

    def camera(self, t):
        a, b = self.de + 0.27 * self.k, self.de + 0.60 * self.k   # o tranco de puxar e o de fechar
        return np.array((-0.7 * mola(t - a, 6, 0.5) + 0.9 * mola(t - b, 7, 0.5), 0.5 * mola(t - a, 6, 0.5), -0.6 * mola(t - b, 7, 0.5)))


RECARGA_PERTO = 0.0          # quanto a arma longa vem para a câmera no meio da recarga (m): com os ombros do animador, não precisa


def longa(id_, mov, ficha=None):
    S = LONGAS[id_]; E, AR = abrir(id_)
    P = AR.parado; G0 = AR.arma_de(P)
    lugar = mover(*S['lugar'])
    if 'inclina' in S:                                                    # o cano sobe em volta da mão de apoio: a coronha (e a mão direita nela) desce
        lugar = lugar @ em_torno(np.array(S['inclina']['pivo'], float), giro(pitch=S['inclina']['graus']))
    lugar = rigida(AR.O2R @ lugar @ AR.R2O)                               # o deslocamento, no espaço da raiz
    Gp = lugar @ G0                                                       # a arma parada
    pega = {'r': AR.mao_na_arma(P, 'r'), 'l': S['apoio'] @ AR.mao_na_arma(P, 'l')}
    dedos_r0 = AR.dedos_de(P, 'r')
    if 'coronha' in S:                                                    # sem punho de pistola: a direita no pescoço da coronha
        pega['r'], dedos_r0, medidas = punho_na_coronha(AR, P, id_, **S['coronha'])
        print(f"  {id_}: a mão direita no pescoço da coronha, em mm — {medidas['mm']}")
    if S.get('coronha', {}).get('gatilho', True):
        dedos_r, sobra = Maos(AR).no_gatilho(dedos_r0, reais.arma(id_)['gatilho'], punho=pega['r'] if 'coronha' in S else None); P = dict(P); AR.por_dedos(P, dedos_r)
        print(f"  {id_}: o indicador fica a {sobra:.1f} mm do gatilho")
    else:
        # (o indicador fora do gatilho, deitado ao lado da caixa: ``punho_na_coronha(gatilho=False)``)
        dedos_r = dedos_r0; P = dict(P); AR.por_dedos(P, dedos_r); print(f"  {id_}: o indicador descansa fora do guarda-mato")
    apoio = S['apoio']; dedos_l = AR.dedos_de(P, 'l')
    propria = 'fechar' in S or 'empunhadura' in S                        # a esquerda tem pegada própria (os dedos dela entram na recarga)
    if 'empunhadura' in S:
        # a SKS: a esquerda na empunhadura vertical, fechada como a direita no punho
        apoio, dedos_l, medidas = empunhadura_vertical(AR, P, id_, **S['empunhadura']); pega['l'] = apoio @ AR.mao_na_arma(AR.parado, 'l'); AR.por_dedos(P, dedos_l)
        print(f"  {id_}: a mão esquerda na empunhadura vertical, em mm — {medidas['mm']}")
    elif 'fechar' in S:
        # A mão esquerda fecha no guarda-mão **desta** arma (Jhon, 19/11: "todas as armas devem estar com os dedos
        # segurando a arma, M4A4 tá perfeita"): com os dedos do AR-15, num guarda-mão mais baixo as pontas ficavam no ar,
        # acima dele. A palma encosta por baixo e cada dedo dobra até ficar como fica na M4A4 (``pegada.pegar_como``).
        if 'telha' in S['fechar']:
            apoio, dedos_l, medidas = fechar_na_telha(AR, P, G0, id_, **S['fechar']['telha']); pega['l'] = apoio @ AR.mao_na_arma(AR.parado, 'l'); AR.por_dedos(P, dedos_l)
            print(f"  {id_}: a mão esquerda fechada na telha, em mm — {medidas['mm']}")
        else:
            apoio, dedos_l, medidas = fechar_no_guarda_mao(AR, P, G0, id_, **S['fechar']); pega['l'] = apoio @ AR.mao_na_arma(AR.parado, 'l'); AR.por_dedos(P, dedos_l)
            print(f"  {id_}: a mão esquerda no guarda-mão, em mm (na M4A4, aqui antes, aqui agora) — palma {medidas['palma']}; pontas dos dedos {medidas['pontas_dos_dedos']}")
    mag = AR.N('Magazine'); Mm0 = trs(*P[mag])
    feitos = {}
    def laco(nome, dur, forca):                                          # parado e andar: o clipe da referência, no tempo pedido
        k = mov.duracao(nome) / dur
        return construir(E, nome, dur, lambda t: dict(G=Gp @ mov.arma(nome, t * k, forca), pega=pega, cam=mov.camera(nome, t * k)), P)
    feitos['parado'] = laco('parado', S['parado']['dur'], S['parado']['forca'])
    feitos['andar'] = laco('andar', S['andar']['dur'], S['andar']['forca'])
    # as bases da mira: a mesma respiração e o mesmo passo, quase parados e sem câmera (``mirar`` as usa e as tira)
    kp, ka = mov.duracao('parado') / S['parado']['dur'], mov.duracao('andar') / S['andar']['dur']
    if id_ in MIRAS:                                                     # (a escopeta não sobe ao olho: sem bases de mira)
        feitos['parado_mira'] = construir(E, 'parado_mira', S['parado']['dur'], lambda t: dict(G=Gp @ mov.arma('parado', t * kp, 0.22), pega=pega), P)
        feitos['andar_mira'] = construir(E, 'andar_mira', S['andar']['dur'], lambda t: dict(G=Gp @ mov.arma('andar', t * ka, 0.25), pega=pega), P)
    T = S['tiro']                                                        # o tiro: o coice da referência, mais forte e (no fuzil de precisão) mais lento para voltar
    vai = Chaves((0, 0), (0.008, 0), (0.035, 1), (0.05, 1), (0.095, 0), (T['dur'], 0), facil=False)      # o ferrolho recua e volta
    def coice(t): return Gp @ mov.arma('tiro', t / T['lento'] if t > 0.07 else t, T['forca'])
    def camera_do_tiro(t): return mov.camera('tiro', t / T['lento'] if t > 0.07 else t, T['cam'])
    if 'coice' in S:
        # Um coice a mais, por cima do da referência (Jhon, 07/12, da SKS e da MP-153: "falta dinamismo nos tiros, estou
        # achando-as muito paradas e estáticas"): o cano sobe ``sobe`` graus em volta do ombro e a arma recua ``recua`` m num
        # tranco de três centésimos, tomba ``tomba`` graus e volta assentando como mola; a câmera leva um quarto disso.
        Ck = S['coice']; env = Chaves((0, 0.0), (0.03, 1.0), (0.085, 0.72), (0.20, 0.20), (Ck.get('volta', 0.36), 0.0)); ombro = Ck.get('pivo', (0.0, -0.03, 0.14))
        def tranco(t):
            e = float(env(t)); w = mola(t - 0.03, Ck.get('treme', 5.0), 0.35)
            return da_arma(mover(0.0, 0.25 * Ck['recua'] * e, Ck['recua'] * e) @ em_torno(ombro, giro(pitch=Ck['sobe'] * (e + 0.25 * w), yaw=Ck.get('vira', 0.0) * w, roll=Ck.get('tomba', 0.0) * 0.6 * (e + w))))
        coice_ref, camera_ref = coice, camera_do_tiro
        def coice(t): return coice_ref(t) @ tranco(t)
        def camera_do_tiro(t): return camera_ref(t) + np.array((0.22 * Ck['sobe'] * float(env(t)), 0.0, -0.25 * Ck.get('tomba', 0.0) * mola(t - 0.03, 5.0, 0.4)))
        T = dict(T, dur=max(T['dur'], Ck.get('volta', 0.36) + 0.14))
    if 'ferrolho_manual' in S:
        # Fuzil de ferrolho (o Timberwolf): o tiro não mexe no ferrolho; depois do coice, a mão direita abre e fecha a culatra.
        C = CicloDoFerrolho(**S['ferrolho_manual']); M_ = Maos(AR); na_bola = mao_na_alavanca(M_); dedos_bola = M_.fechada('r', 1.0)
        pivo = MEIO_DO_PUNHO
        def ciclar(t):
            w = C.vai(t); B = ferrolho_manual(C.gira(t), C.corre(t)); G = coice(t) @ da_arma(C.arma(t, pivo))
            # a mão vai pelo lado de fora da arma (um arco de 4 cm para a direita), não por dentro da coronha
            fora = np.sin(np.pi * min(max(w, 0.0), 1.0)) if 0.0 < w < 1.0 else 0.0
            out = dict(G=G, pega={'l': pega['l']}, pecas={'Bolt': B}, cam=camera_do_tiro(t) + C.camera(t))
            if w <= 0: out['pega']['r'] = pega['r']
            else:
                out['livre'] = {'r': rigida(G @ na_arma(0.04 * fora, 0.01 * fora, 0.0) @ entre(pega['r'], B @ na_bola, w))}
                out['dedos'] = {'r': misturar_dedos(dedos_r, dedos_bola, min(1.0, w * 1.4))}; out['braco'] = ('r',)
            return out
        T = dict(T, dur=max(T['dur'], C.fim + 0.12))
        feitos['tiro'] = construir(E, 'tiro', T['dur'], ciclar, P)
    else:
        feitos['tiro'] = construir(E, 'tiro', T['dur'], lambda t: dict(G=coice(t), pega=pega, pecas={'Bolt': na_arma(z=S['ferrolho'] * vai(t))}, cam=camera_do_tiro(t)), P)
    for nome in ('sacar', 'guardar'):                                    # o saque e o guardar da referência (1,0 e 0,7 s), no tempo do jogo
        k = mov.duracao(nome) / S[nome]
        # ``sacar_perto`` (a MP-153): no começo do saque (e no fim do guardar) a arma vem tantos metros para a câmera — a
        # mão direita, que nesta arma não aparece em quadro nenhum, cruzava o canto de baixo da tela enquanto a arma subia.
        def perto(t, nome=nome):
            u = t / S[nome] if nome == 'sacar' else 1.0 - t / S[nome]
            return rigida(AR.O2R @ mover(0.0, 0.0, S.get('sacar_perto', 0.0) * (1.0 - suave(u / 0.6))) @ AR.R2O)
        feitos[nome] = construir(E, nome, S[nome], lambda t, nome=nome, k=k, perto=perto: dict(G=perto(t) @ Gp @ mov.arma(nome, t * k), pega=pega, cam=mov.camera(nome, t * k, 0.6)), P)
    # a recarga: a do AR-15 (a da referência, já sobre a pose do Jhon), com a mão esquerda levada ao carregador desta arma
    dur = S['recarga']; k = AR.duracao('recarga') / dur; kc = mov.duracao('recarga') / dur
    def recarregar(t):
        ta = t * k; antes = AR.pose_do_clipe('recarga', ta)
        G = Gp @ parte(np.linalg.inv(G0) @ AR.arma_de(antes), S.get('recarga_forca', 1.3)); w = recarga_peso(ta)      # o gesto da arma, maior (Jhon, 19/11: "mais movimento na câmera e no braço")
        # No meio do gesto, enquanto a mão esquerda está fora do guarda-mão, a arma vem um nada para a câmera: o começo do
        # braço, que aparecia no giro para encaixar o carregador, fica fora da tela (Jhon, 19/11: "dá para ver resquícios
        # do movimento onde não deveria; aproxima pouquíssima da câmera já resolve").
        G = rigida(AR.O2R @ mover(0.0, 0.0, RECARGA_PERTO * (1 - w)) @ AR.R2O) @ G
        leva = entre(S['carregador'], apoio, w)
        D = trs(*antes[mag]) @ np.linalg.inv(Mm0)                         # o movimento do carregador, no espaço da arma
        Dm = S['carregador'] @ D @ np.linalg.inv(S['carregador']); mao_l = leva @ AR.mao_na_arma(antes, 'l')
        if 'bico' in S:
            # O carregador de bico de pato: perto do alojamento ele gira em volta do bico (a traseira desce primeiro e
            # sobe por último, até a trava estalar); a mão, que o segura, gira junto.
            Bc = S['bico']; perto = suave(np.linalg.norm(D[:3, 3]) / (100 * Bc['curso']))
            K = da_arma(em_torno(Bc['pivo'], giro(pitch=Bc['graus'] * perto)))
            mao_l = parte(Dm @ K @ np.linalg.inv(Dm), 1 - w) @ mao_l; Dm = Dm @ K
        # os ombros e os cotovelos são os do animador neste instante (com os da pose parada, o cotovelo esquerdo passava na
        # frente da câmera quando a mão ia buscar o carregador: um vulto escuro de um décimo de segundo)
        return dict(G=G, corpo=antes, pega={'r': pega['r'], 'l': mao_l}, dedos={'r': dedos_r, 'l': misturar_dedos(AR.dedos_de(antes, 'l'), dedos_l, w) if propria else AR.dedos_de(antes, 'l')},
                    pecas={'Magazine': Dm}, cam=mov.camera('recarga', recarga.relogio(ta), 2.8))
    if 'escopeta' in S:
        # a escopeta de tubo não troca carregador: entra na pose de carregar, um cartucho por vez, e sai (``cartuchos``)
        feitos.update(cartuchos(E, AR, id_, S['escopeta'], Gp, pega, dedos_r, dedos_l, P))
    else:
        feitos['recarga'] = construir(E, 'recarga', dur, recarregar, P)
    if 'alavanca' in S:
        # A semiautomática cujo ferrolho fica aberto no último tiro (a SKS): a recarga vazia é a troca com ele aberto e,
        # no fim, a direita larga o punho, puxa a alavanca de manejo um nada e solta — o ferrolho bate à frente.
        Al = S['alavanca']; M_ = Maos(AR); aberto = S['ferrolho']; puxa = Al.get('puxa', 0.014)
        na_alav = mao_no_bastao(M_, 'r', Al['centro'], Al['eixo'], Al.get('rolo', 0.0)); dedos_alav = M_.fechada('r', Al.get('aperto', 1.1))
        vai = Chaves((0.0, 0.0), (0.20, 1.0), (0.36, 1.0), (0.60, 0.0))
        corre = Chaves((0.0, aberto), (0.20, aberto), (0.30, aberto + puxa), (0.325, aberto + puxa), (0.365, 0.0), (0.7, 0.0), facil=False)
        FIM = 0.66
        def vazia_semi(t):
            if t < dur:
                q = recarregar(t); q['pecas']['Bolt'] = na_arma(z=aberto); return q
            u = t - dur; w = vai(u); z = corre(u); zm = z if u <= 0.325 else aberto + puxa      # solta: a alavanca foge da mão
            tranco = mola(u - 0.365, 7, 0.5)
            G = Gp @ da_arma(em_torno(MEIO_DO_PUNHO, giro(pitch=-0.8 * suave(u / 0.2) * (1 - suave((u - 0.36) / 0.25)) - 1.4 * tranco, roll=5.0 * suave(u / 0.2) * (1 - suave((u - 0.38) / 0.25)))))
            out = dict(G=G, pega={'l': pega['l']}, pecas={'Bolt': na_arma(z=z)}, dedos={'l': dedos_l},
                       cam=np.array((0.5 * mola(u - 0.30, 6, 0.5) - 0.9 * tranco, 0.3 * tranco, -0.4 * tranco)))
            if w <= 0: out['pega']['r'] = pega['r']; out['dedos']['r'] = dedos_r
            else:
                fora = np.sin(np.pi * min(w, 1.0)) if w < 1.0 else 0.0
                out['livre'] = {'r': rigida(G @ na_arma(0.03 * fora, -0.01 * fora, 0.0) @ entre(pega['r'], na_arma(z=zm) @ na_alav, w))}
                out['dedos']['r'] = misturar_dedos(dedos_r, dedos_alav, min(1.0, w * 1.4)); out['braco'] = ('r',)
            return out
        feitos['recarga_vazia'] = construir(E, 'recarga_vazia', dur + FIM, vazia_semi, P)
    if 'ferrolho_manual' in S:
        # Vazio, o fuzil de ferrolho troca o carregador e ainda tem de pôr bala na câmara: a recarga e o ciclo da culatra.
        C2 = CicloDoFerrolho(**dict(S['ferrolho_manual'], de=0.02)); M_ = Maos(AR); na_bola = mao_na_alavanca(M_); dedos_bola = M_.fechada('r', 1.0)
        def vazia(t):
            if t < dur: return recarregar(t)
            u = t - dur; w = C2.vai(u); B = ferrolho_manual(C2.gira(u), C2.corre(u)); G = Gp @ da_arma(C2.arma(u, MEIO_DO_PUNHO))
            out = dict(G=G, pega={'l': pega['l']}, pecas={'Bolt': B}, cam=C2.camera(u), dedos={'l': dedos_l})
            if w <= 0: out['pega']['r'] = pega['r']
            else:
                fora = np.sin(np.pi * min(w, 1.0)) if w < 1.0 else 0.0
                out['livre'] = {'r': rigida(G @ na_arma(0.04 * fora, 0.01 * fora, 0.0) @ entre(pega['r'], B @ na_bola, w))}
                out['dedos']['r'] = misturar_dedos(dedos_r, dedos_bola, min(1.0, w * 1.4)); out['braco'] = ('r',)
            return out
        feitos['recarga_vazia'] = construir(E, 'recarga_vazia', dur + C2.fim + 0.10, vazia, P)
    for nome, falta in feitos.items(): print(f"  {id_}.{nome}: {E.duracao(nome):.2f} s, alcance que faltou {falta * 10:.1f} mm")
    entrada = dict(chave=id_, armas=[id_], arquivo=f'res://src/assets/armas/fp/{id_}.glb', ajuste=[0.0, 0.0, 0.0], fiel=True, fov=63.09, sacar=True,
                   animacoes=clipes_da_ficha(E, feitos), cano=boca(E, reais.arma(id_)['cano']))
    if 'alavanca' in S or 'escopeta' in S: entrada['aberto'] = S['ferrolho']      # o ferrolho fica aberto depois do último tiro (``ViewModel``)
    if S.get('mira_so_de_fora'): entrada['mira_so_de_fora'] = True               # a primeira pessoa não usa os clipes de mira (``ViewModel.HasSights``)
    fechar(E, ficha, entrada)
    return E.path


def cartuchos(E, AR, id_, C, Gp, pega, dedos_r, dedos_l, base):
    """
    A recarga da escopeta de tubo (a MP-153), em três clipes que o jogo encadeia (``ViewModel.Rig``):

    - ``recarga_entra``: a arma tomba para a direita e sobe um pouco (a janela de carga, embaixo da caixa, vira para o
      olho) e a mão esquerda larga a telha e vai para baixo da janela;
    - ``recarga_um``: um cartucho — a mão desce para fora da tela, volta com um cartucho na ponta dos dedos, enfia o
      bico dele na janela, deita-o e **o polegar o empurra para dentro do tubo**; termina como começou, e o jogo toca
      um por cartucho;
    - ``recarga_sai``: a arma volta e a mão volta para a telha.

    O cartucho é uma peça da arma (``reais.cartucho_12``, no osso do carregador): mora dentro do tubo, sob a telha, e só
    sai de lá na mão, fora da tela.

    A arma não fica parada enquanto isso (Jhon, 07/12: "o recarregar dela tá muito estático, falta movimentação da arma
    ao colocar as balas; ela precisa empurrar as balas com o dedo"): quando a mão sai para buscar o cartucho a arma
    desvira um pouco e desce; quando o bico entra na janela ela leva um tranco para cima; quando o polegar empurra,
    ela vai para a frente e o cano mergulha, e volta assentando como mola.
    """
    M = Maos(AR)
    repouso = np.array(reais.ARMAS[id_]['cartucho'], float); janela = np.array(C['janela'], float)
    def cartucho_em(culote, inclina=0.0, vira=0.0):
        """O movimento do cartucho (osso da arma) do repouso até o culote em ``culote``, com o bico erguido ``inclina`` graus e virado ``vira`` para a esquerda."""
        return da_arma(em_torno(culote, giro(pitch=inclina, yaw=vira)) @ mover(*(np.asarray(culote, float) - repouso)))
    guardado = cartucho_em(np.array(C.get('guardado', (0.0, -0.045, 0.25))))

    # A arma na pose de carregar: **deitada de lado, a barriga virada para a câmera**, o cano para cima e para dentro.
    # A janela de carga fica embaixo da caixa: com a arma só tombada 36° (a pose de antes) a câmera via o lado e o alto
    # dela, a mão esquerda sumia atrás da caixa e o polegar direito enchia a tela (Jhon, 07/12: "pulso está torto ao
    # recarregar, ele pode ir mais para trás, não preciso ver a mão do lado direito"; "foque na mão esquerda"). Procurada
    # por conta: a janela a um terço da altura abaixo do meio da tela, a 30 cm do olho, de frente para ele; o pescoço
    # da coronha (a mão direita) fora da tela, por baixo.
    x, y, z, pitch, yaw, roll = C['pose']
    pivo = (AR.R2O @ Gp)[:3, 3]
    Gl = rigida(AR.O2R @ mover(x, y, z) @ em_torno(pivo, giro(pitch, yaw, roll)) @ AR.R2O) @ Gp
    def arma_na(u): return entre(Gp, Gl, u)
    def mexer(G, dx=0.0, dy=0.0, dz=0.0, pitch=0.0, yaw=0.0, roll=0.0):
        """A arma G com um movimento a mais, no espaço do olho, girando em volta do punho."""
        return rigida(AR.O2R @ mover(dx, dy, dz) @ em_torno(pivo, giro(pitch, yaw, roll)) @ AR.R2O) @ G

    # **A mão segura o cartucho e não entra na arma** (refeita em 08/12; Jhon: "a bala não tá vindo na mão, ela tá
    # surgindo em cima e não tá combinando com a mão colocando mais balas nela"; e, vendo uma tentativa em que a mão
    # atravessava a caixa e o guarda-mato: "isso não pode acontecer, mão por dentro da arma, deixe perfeito, movimento do
    # braço, pulso").
    # - **A mão**: de palma para cima embaixo da caixa, os dedos para a direita da arma e o polegar para a frente e para
    #   cima (``aponta``) — posta pela ponta do polegar esticado encostada atrás do culote do cartucho deitado na janela,
    #   que é a pose de empurrar. **Esse jeito não muda**: a mão só anda (girando-a com o cartucho, os dedos ou o punho
    #   entravam na barriga da arma ou no guarda-mato; duas tentativas de 08/12).
    # - **O cartucho vem pinçado**: deitado na polpa do polegar, paralelo a ele, com o indicador fechado por cima — antes
    #   ele ia solto à frente da ponta do polegar, fora da mão. Chegando embaixo da janela, enfia o bico e deita girando
    #   em cima do polegar; o indicador larga; o polegar escorrega para trás do culote e o empurra para o tubo (a mão
    #   acompanha ``acompanha`` do caminho).
    # - **Conferido aqui mesmo** (``dentro_da_arma``): a pele da mão e do punho contra a arma (a caixa, a telha e o
    #   guarda-mato com o vão tapado) em cada pose do caminho; só as pontas do polegar e dos dois dedos podem entrar, na
    #   janela.
    # **Onde o cartucho mora enquanto não está na mão**: dentro da coronha (``guardado``), fora da tela. Ele morava no
    # tubo, sob a telha, e ia de lá para a mão — que o pega fora da tela — em um quadro, riscando a tela de cima a baixo:
    # era o cartucho "surgindo em cima". A ida do tubo para a coronha acontece por dentro da arma, no primeiro quadro do
    # ``recarga_entra`` (a barriga ainda para baixo), e a volta, no último do ``recarga_sai``.
    import pegada
    ab, fe = M.aberta('l'), M.fechada('l', 1.0); polegar = {AR.N(f'thumb_0{k}_l') for k in (1, 2, 3)}; indicador = [AR.N(f'index_0{k}_l') for k in (1, 2, 3)]
    def dedos_em(fecha, pol): return {i: (ab[i][0], slerp(ab[i][1], fe[i][1], pol if i in polegar else fecha)) for i in ab}
    dedos_soltos, dedos_larga = dedos_em(0.32, 0.25), dedos_em(*C.get('empurra', (0.28, 0.02)))
    RAIO, POLPA, RECUO = 0.0105, C.get('polpa', 0.009), C.get('recuo', 0.018)    # o raio do cartucho, a meia grossura do polegar, e quanto da ponta do polegar fica debaixo do cartucho
    Ail = np.linalg.inv(Gl @ ARMA); pele_ = pegada.Pele(); t3 = AR.N('thumb_03_l'); t1 = AR.N('thumb_01_l'); i3 = AR.N('index_03_l')
    def posar(Hm, dedos):
        prova = dict(base); AR.por_dedos(prova, dedos); AR.prender(prova, Gl, {'r': pega['r'], 'l': Hm}, base); return prova
    def ponta(prova, osso, comp):
        return (Ail @ AR.mundo(prova, osso) @ np.append(prova[osso][0] / np.linalg.norm(prova[osso][0]) * comp, 1.0))[:3]
    def polegar_de(Hm, dedos):
        """(a base do polegar, a ponta dele) no espaço da arma (m), com a arma na pose de carregar, a mão em ``Hm`` e os dedos dados."""
        prova = posar(Hm, dedos); return (Ail @ AR.mundo(prova, t1))[:3, 3], ponta(prova, t3, C.get('falange', 2.6))
    casca = pegada.Solido.de_malha(np.vstack([m['pos'] for _, no, m in reais.arma(id_)['pecas'] if no != 'Magazine']), -0.60, 0.40, fatia=0.02)
    def dentro_da_arma(Hm, dedos, quais):
        """Quantos pontos da pele dos ossos da mão esquerda que começam por ``quais`` entram mais de 2 mm na arma."""
        m = np.array([n.endswith('_l') and n.startswith(quais) for n in pele_.dono]); return int((casca.fora(pele_.em(AR, posar(Hm, dedos), Ail, m)) < -0.002).sum())
    def por_osso(Hm, dd): return {o: n for o in ('hand', 'lowerarm', 'thumb_01', 'thumb_02', 'index_01', 'index_02', 'middle', 'ring', 'pinky') if (n := dentro_da_arma(Hm, dd, (o,)))}
    # a pose de empurrar: a ponta do polegar, esticado, atrás do meio do culote, apontando ao longo de ``aponta``
    aponta = np.asarray(C.get('aponta', (-0.4, 0.8, -1.0)), float); aponta /= np.linalg.norm(aponta); atras = janela + np.array(C.get('toque', (0.0, -0.001, 0.003)))
    Hb = mao_no_bastao(M, 'l', janela + np.array(C.get('mao', (-0.020, -0.034, 0.042))), (0.0, 0.0, 1.0), C.get('rolo', 90.0))
    for _ in range(3):                                                    # (o braço cede um pouco a cada volta: três bastam)
        b0, p0 = polegar_de(Hb, dedos_larga); R = np.eye(4); R[:3, :3] = arco(p0 - b0, aponta)
        Hb = da_arma(em_torno(p0, R)) @ Hb; b0, p0 = polegar_de(Hb, dedos_larga); Hb = na_arma(*(atras - p0)) @ Hb
    b0, p0 = polegar_de(Hb, dedos_larga)
    def mao_com_a_ponta_em(alvo): return na_arma(*(np.asarray(alvo, float) - p0)) @ Hb      # o mesmo jeito, a ponta do polegar noutro lugar
    # o cartucho na polpa do polegar: paralelo a ele, do lado da barriga da arma
    SOBE, VIRA = float(np.degrees(np.arcsin(aponta[1]))), float(np.degrees(np.arctan2(-aponta[0], -aponta[2])))
    cima = np.array([0.0, 1.0, 0.0]) - aponta * aponta[1]; cima /= np.linalg.norm(cima)
    def eixo_de(sobe, vira): return giro(pitch=sobe, yaw=vira)[:3, :3] @ np.array([0.0, 0.0, -1.0])
    def sob(culote, sobe, vira):
        """Onde fica a ponta do polegar com o cartucho (o culote em ``culote``, o bico erguido ``sobe`` e virado ``vira``) deitado na polpa dele."""
        return np.asarray(culote, float) + eixo_de(sobe, vira) * RECUO - cima * (RAIO + POLPA)
    # o caminho do cartucho (o culote a partir da janela, o bico erguido, virado): chega por baixo e por trás paralelo ao
    # polegar, enfia o bico, deita na janela, vai para o tubo
    CHEGA, BICO, POCO = (np.array(C.get('chega', (0.0, -0.050, 0.028))), SOBE, VIRA), (np.array([0.0, -0.017, 0.008]), 13.0, 0.4 * VIRA), (np.zeros(3), 0.0, 0.0)
    FUNDO, EMPURRA = C.get('fundo', 0.055), C.get('acompanha', 0.70)      # até onde o cartucho entra no tubo, e quanto disso o polegar acompanha
    def passo(a, b, u): return tuple(x * (1 - u) + y * u for x, y in zip(a, b))
    Hc = mao_com_a_ponta_em(sob(janela, SOBE, VIRA)); na_mao = np.linalg.inv(cartucho_em(janela, SOBE, VIRA)) @ Hc      # a mão em relação ao cartucho que ela carrega
    # o indicador fecha por cima do cartucho até a ponta encostar nele: a pinça
    def do_indicador(w):
        d_ = dict(dedos_larga)
        for i in indicador: d_[i] = (ab[i][0], slerp(ab[i][1], fe[i][1], w))
        return d_
    def folga_do_indicador(w):
        pt = ponta(posar(Hc, do_indicador(w)), i3, 2.2) - janela; d = eixo_de(SOBE, VIRA); t = np.clip(pt @ d, 0.0, 0.070); return float(np.linalg.norm(pt - t * d))
    pinca = min(np.arange(0.0, 1.21, 0.05), key=lambda w: abs(folga_do_indicador(w) - (RAIO + 0.007))); dedos_cart = do_indicador(pinca)
    solta = mao_com_a_ponta_em(janela + np.array(C.get('solta', (0.0, -0.050, 0.040))))    # a mão vazia: abaixo e atrás da janela
    fora_da_tela = lambda G: rigida(AR.O2R @ mover(-0.02, -0.26, 0.10) @ AR.R2O) @ G @ solta
    entra_ = {nome: por_osso(Hm, dd) for nome, Hm, dd in (('chega', mao_com_a_ponta_em(sob(janela + CHEGA[0], CHEGA[1], CHEGA[2])), dedos_cart),
              ('bico', mao_com_a_ponta_em(sob(janela + BICO[0], BICO[1], BICO[2])), dedos_cart), ('na janela', mao_com_a_ponta_em(sob(janela, 0.0, 0.0)), dedos_larga),
              ('atrás do culote', Hb, dedos_larga), ('empurrou', mao_com_a_ponta_em(atras + np.array([0.0, 0.0, -FUNDO * EMPURRA])), dedos_larga), ('vazia', solta, dedos_soltos))}
    print(f"  {id_}: a mão no cartucho — o polegar aponta a {np.degrees(np.arccos(np.clip((p0 - b0) @ aponta / np.linalg.norm(p0 - b0), -1, 1))):.0f}° do pedido, a ponta a {np.linalg.norm(p0 - atras) * 1000:.1f} mm de trás do culote; "
          f"o indicador fecha {pinca:.2f} e a ponta fica a {folga_do_indicador(pinca) * 1000:.1f} mm do eixo do cartucho (raio 10,5); pele da mão e do punho dentro da arma, por pose: {entra_}")
    feitos = {}

    ENTRA, UM, SAI = C['tempos']
    def entrar(t):
        u = suave(t / ENTRA); w = suave((t - 0.05) / (ENTRA - 0.05)); G = mexer(arma_na(u), dy=-0.010 * np.sin(np.pi * u), pitch=-2.0 * np.sin(np.pi * u))
        return dict(G=G, pega={'r': pega['r']}, livre={'l': entre(G @ pega['l'], G @ solta, w)}, dedos={'r': dedos_r, 'l': misturar_dedos(dedos_l, dedos_soltos, w)},
                    pecas={'Magazine': guardado if t > 1e-6 else da_arma(np.eye(4))}, cam=(-1.6 * np.sin(np.pi * u), 0.8 * u, -2.0 * u))
    feitos['recarga_entra'] = construir(E, 'recarga_entra', ENTRA, entrar, base)

    # um cartucho: os instantes (frações de UM) em que a mão some, pega, chega embaixo da janela, deita o cartucho nela e
    # acaba de empurrar; entre deitar e empurrar, o polegar sai de baixo do cartucho e vai para trás do culote
    some, pegou, chegou, deitou, empurrou = np.array(C['ciclo']) * UM; atras_em = deitou + 0.35 * (empurrou - deitou)
    def um(t):
        fim = 1 - suave((t - (UM - 0.07)) / 0.07)                         # (os trancos acabam antes do fim: o clipe emenda nele mesmo)
        longe = np.sin(np.pi * min(max(t / chegou, 0.0), 1.0)) ** 2       # a mão foi buscar: a arma desvira e desce
        t_bico = (chegou + deitou) / 2; t_dedo = atras_em
        entra = mola(t - t_bico, 6.0, 0.45) * fim; dedo = mola(t - t_dedo, 5.5, 0.40) * fim
        G = mexer(arma_na(1.0), dx=0.004 * longe, dy=-0.010 * longe + 0.009 * entra + 0.003 * dedo, dz=-0.016 * dedo,
                  pitch=-1.8 * longe + 2.6 * entra - 3.6 * dedo, yaw=-1.5 * longe + 0.8 * dedo, roll=7.0 * longe - 3.0 * entra + 1.5 * dedo)
        livre = None; peca = guardado; dedos = dedos_soltos
        if t < some:                                                      # a mão vazia desce para fora da tela
            livre = entre(G @ solta, fora_da_tela(G), suave(t / some))
        elif t < pegou:                                                   # lá embaixo pega o cartucho (ele vem da coronha, fora da tela)
            v = (t - some) / (pegou - some); livre = fora_da_tela(G); dedos = misturar_dedos(dedos_soltos, dedos_cart, suave(v))
            if v > 0.5: peca = np.linalg.inv(G) @ livre @ np.linalg.inv(na_mao)
        elif t < chegou:                                                  # volta com ele pinçado até embaixo da janela, o bico para cima
            livre = entre(fora_da_tela(G), G @ mao_com_a_ponta_em(sob(janela + CHEGA[0], CHEGA[1], CHEGA[2])), suave((t - pegou) / (chegou - pegou))); dedos = dedos_cart
            peca = np.linalg.inv(G) @ livre @ np.linalg.inv(na_mao)
        elif t < deitou:                                                  # enfia o bico na janela e deita o cartucho nela, em cima do polegar; o indicador larga
            v = (t - chegou) / (deitou - chegou)
            d, sb, vr = passo(CHEGA, BICO, suave(v / 0.5)) if v < 0.5 else passo(BICO, POCO, suave((v - 0.5) / 0.5))
            peca = cartucho_em(janela + d, sb, vr); livre = G @ mao_com_a_ponta_em(sob(janela + d, sb, vr)); dedos = misturar_dedos(dedos_cart, dedos_larga, suave((v - 0.15) / 0.45))
        elif t < atras_em:                                                # o polegar sai de baixo do cartucho e vai para trás do culote
            v = suave((t - deitou) / (atras_em - deitou)); peca = cartucho_em(janela); dedos = dedos_larga
            livre = G @ mao_com_a_ponta_em(sob(janela, 0.0, 0.0) * (1 - v) + atras * v + np.array([0.0, -0.006, 0.010]) * np.sin(np.pi * v))    # (por fora: desce e recua um nada no meio do caminho)
        elif t < empurrou:                                                # e empurra para dentro do tubo
            v = suave((t - atras_em) / (empurrou - atras_em)); peca = cartucho_em(janela + np.array([0.0, 0.0, -FUNDO * v])); dedos = dedos_larga
            livre = G @ mao_com_a_ponta_em(atras + np.array([0.0, 0.0, -FUNDO * EMPURRA * v]))
        else:                                                             # entrou: o cartucho volta à coronha por dentro da arma e a mão desce
            v = suave((t - empurrou) / (UM - empurrou)); peca = cartucho_em(janela + np.array([0.0, 0.0, -FUNDO])) if t < empurrou + 0.02 else guardado
            livre = entre(G @ mao_com_a_ponta_em(atras + np.array([0.0, 0.0, -FUNDO * EMPURRA])), G @ solta, v); dedos = misturar_dedos(dedos_larga, dedos_soltos, v)
        return dict(G=G, pega={'r': pega['r']}, livre={'l': livre}, dedos={'r': dedos_r, 'l': dedos}, pecas={'Magazine': peca},
                    cam=(0.5 * entra - 0.9 * dedo, 0.3 * longe, -0.6 * longe + 0.4 * dedo))
    feitos['recarga_um'] = construir(E, 'recarga_um', UM, um, base)

    def sair(t):
        u = 1 - suave(t / SAI); w = suave(t / (SAI - 0.04)); G = mexer(arma_na(u), dy=-0.008 * np.sin(np.pi * u), pitch=1.5 * np.sin(np.pi * u))
        return dict(G=G, pega={'r': pega['r']}, livre={'l': entre(G @ solta, G @ pega['l'], w)}, dedos={'r': dedos_r, 'l': misturar_dedos(dedos_soltos, dedos_l, w)},
                    pecas={'Magazine': guardado if t < SAI - 1e-6 else da_arma(np.eye(4))}, cam=(1.0 * np.sin(np.pi * (1 - u)), 0.8 * u, -2.0 * u))
    feitos['recarga_sai'] = construir(E, 'recarga_sai', SAI, sair, base)
    return feitos


def recarga_peso(t_jogo):
    """Na recarga do AR-15 (2,3 s), quanto a mão esquerda está no guarda-mão (1) ou no carregador (0)."""
    tau = recarga.relogio(float(t_jogo))
    return max(1 - suave((tau - recarga.SAIDA[0]) / (recarga.SAIDA[1] - recarga.SAIDA[0])),
               suave((tau - recarga.VOLTA[0]) / (recarga.VOLTA[1] - recarga.VOLTA[0])))


def boca(E, ponto):
    """A boca do cano (dada no espaço da arma) no espaço do olho, com a arma parada."""
    G = E.arma_de(E.pose_do_clipe('parado', 0.0))
    p = E.R2O @ G @ ARMA @ np.append(np.asarray(ponto, float), 1.0)
    return [round(float(x), 4) for x in p[:3]]


# ---------------------------------------------------------------- o que as três armas curtas têm em comum
ESPELHO = np.diag([-1.0, 1, 1, 1])        # o plano da arma, no espaço do osso dela
PONTO = np.diag([-1.0, -1, -1, 1])        # no manequim, a mão de um lado é a do outro com os eixos trocados de sinal


def da_arma(m):
    """Uma 4×4 dada no espaço da arma (m) como 4×4 no osso da arma (cm)."""
    return ARMA @ m @ np.linalg.inv(ARMA)


class Maos:
    """As poses de mão tiradas do AR-15: a direita no punho, a esquerda no guarda-mão, a
    esquerda segurando um carregador e a mão aberta."""
    def __init__(self, AR):
        self.AR = AR; P = AR.parado
        self.punho = AR.mao_na_arma(P, 'r')                               # a mão direita no punho (osso da arma)
        self.dedos_punho = AR.dedos_de(P, 'r')
        self.dedos_apoio = AR.dedos_de(P, 'l')
        segura = AR.pose_do_clipe('recarga', 1.25)                        # a esquerda trazendo o carregador novo
        self.dedos_carregador = AR.dedos_de(segura, 'l')
        self.mao_no_carregador = np.linalg.inv(AR.mundo(segura, 'Magazine')) @ AR.mundo(segura, AR.mao['l'])
        aberta = AR.pose_do_clipe('recarga', 0.09)                        # a esquerda saindo do guarda-mão, aberta
        self.dedos_aberta = AR.dedos_de(aberta, 'l')

    def fechada(self, lado, aperto=1.0, indicador=1.0):
        """A mão fechada num cabo: a do punho, com o indicador dobrado como os outros;
        ``aperto`` > 1 fecha mais (cabo fino), < 1 abre (objeto grosso)."""
        AR = self.AR; pose = dict(AR.parado); AR.fechar_indicador(pose, 'r', indicador)
        d = AR.dedos_de(pose, 'r'); aberta = AR.espelhar_dedos(self.dedos_aberta, 'r')
        d = {i: (T, slerp(aberta[i][1], Q, aperto)) for i, (T, Q) in d.items()}
        return d if lado == 'r' else AR.espelhar_dedos(d, 'l')

    def aberta(self, lado): return self.dedos_aberta if lado == 'l' else self.AR.espelhar_dedos(self.dedos_aberta, 'r')

    def no_gatilho(self, dedos, gatilho, punho=None):
        """Leva o indicador direito ao gatilho (ponto no espaço da arma, m): o dedo é resolvido como um
        braço de dois ossos, do nó da mão ao começo da última falange — que é o que encosta no gatilho
        no AR-15. ``punho``: a mão direita no osso da arma (por omissão, a do AR-15). Devolve (dedos,
        distância que sobrou em mm)."""
        AR = self.AR; pose = dict(AR.parado); AR.por_dedos(pose, dedos)
        if punho is not None: AR.prender(pose, AR.arma_de(pose), {'r': punho}, AR.parado)
        G = AR.arma_de(pose); alvo = (G @ ARMA @ np.append(np.asarray(gatilho, float), 1.0))[:3]
        i1, i2, i3 = (AR.N(f'index_{k}_r') for k in ('01', '02', '03'))
        toque = np.append(pose[i3][0] / np.linalg.norm(pose[i3][0]) * 0.7, 1.0)       # 7 mm depois da última junta
        W1, W2, W3 = (AR.mundo(pose, i) for i in (i1, i2, i3)); pai = AR.mundo(pose, AR.c.parent[i1])
        A, B0, C0 = W1[:3, 3], W2[:3, 3], (W3 @ toque)[:3]
        L1, L2 = np.linalg.norm(B0 - A), np.linalg.norm(C0 - B0)
        T = alvo.copy(); d = np.linalg.norm(T - A)
        d2 = min(max(d, abs(L1 - L2) * 1.02), (L1 + L2) * 0.995); T = A + (T - A) / d * d2
        eixo = (T - A) / d2; a = (L1 ** 2 - L2 ** 2 + d2 * d2) / (2 * d2); h = np.sqrt(max(L1 ** 2 - a * a, 0.0))
        polo = B0 - A; polo = polo - np.dot(polo, eixo) * eixo; polo /= np.linalg.norm(polo)
        B = A + eixo * a + polo * h
        R1 = arco(B0 - A, B - A) @ rot(W1); R2 = arco(C0 - B0, T - B) @ rot(W2)
        out = dict(dedos)
        out[i1] = (dedos[i1][0], matq(rot(pai).T @ R1)); out[i2] = (dedos[i2][0], matq(R1.T @ R2))
        AR.por_dedos(pose, out); fica = (AR.mundo(pose, i3) @ toque)[:3]
        return out, float(np.linalg.norm(fica - alvo)) * 10


    def espelhada(self, ajuste=np.eye(4)):
        """A mão esquerda como espelho da direita no punho (o apoio da pistola), com um ajuste no espaço do osso da arma."""
        return ajuste @ ESPELHO @ self.punho @ PONTO


def misturar_dedos(a, b, u): return {i: (a[i][0], slerp(a[i][1], b[i][1], u)) for i in a}


def camadas(mov, Gp, nome, t, k, forca):
    """A arma parada mais o que a referência faz com ela neste clipe."""
    return Gp @ mov.arma(nome, t * k, forca)


def comuns(E, mov, Gp, pose, base, tempos, forcas, cam=1.0):
    """parado, andar, sacar e guardar de uma arma curta: os da referência, no lugar e no tempo dela."""
    feitos = {}
    for nome in ('parado', 'andar', 'sacar', 'guardar'):
        if nome not in tempos: continue
        k = mov.duracao(nome) / tempos[nome]; f = forcas.get(nome, 1.0)
        feitos[nome] = construir(E, nome, tempos[nome], lambda t, nome=nome, k=k, f=f: dict(G=camadas(mov, Gp, nome, t, k, f), cam=mov.camera(nome, t * k, cam), **pose), base)
    return feitos


# ---------------------------------------------------------------- a pistola
class RefPistola:
    """
    As animações de pistola que o Jhon trouxe (19/11, "referência pistola": "pistol-43-tactical-fps-animations",
    ``Glock_Anim.fbx``), assadas por ``tools/armas/blender/glock.py`` em ``dados/glock.npz``: quadro a quadro (60 por
    segundo), a câmera, a pistola (``Wpn_body``), o carregador, o ferrolho, os pulsos e a base dos dedos.

    Daqui sai o movimento, não o lugar: a pistola da referência é segurada com uma mão só e em outro ponto da tela; a
    nossa fica onde o Jhon a acertou, e recebe o que a da referência faz a partir do primeiro quadro do tiro. Também o
    carregador e o ferrolho (em relação à arma), a mão esquerda (em relação à arma) e o giro da câmera.
    """
    FPS = 60.0
    UNIDADE = 0.186 / 8.57          # metros por unidade do arquivo: a Glock tem 18,6 cm e 8,57 unidades

    def __init__(self, AR, punho):
        d = np.load(os.path.join(reais.DADOS, 'glock.npz')); self.d = d; self.o = [str(x) for x in d['ossos']]
        def rig(m):
            m = m.astype(float).copy(); m[:3, :3] /= np.linalg.norm(m[:3, :3], axis=0, keepdims=True); return m
        self.rig = rig
        ref = d['Shot_ossos'][0]; self.Wref = rig(ref[self.o.index('Wpn_body')]); self.Cref = rig(d['Shot_cam'][0])
        # da arma da referência (unidades, osso Wpn_body: x à esquerda de quem olha, y para cima, z para a frente) para a
        # nossa (m: x direita, y cima, z trás), com a origem posta de modo que o pulso direito caia na nossa mão
        B = np.diag([-1.0, 1.0, -1.0, 1.0]); S = np.diag([self.UNIDADE] * 3 + [1.0])
        pulso = (np.linalg.inv(self.Wref) @ rig(ref[self.o.index('r_wrist')]))[:3, 3]
        nossa = (np.linalg.inv(ARMA) @ punho)[:3, 3]
        self.A = mover(*(nossa - (B @ S @ np.append(pulso, 1.0))[:3])) @ B @ S; self.Ai = np.linalg.inv(self.A)
        self.rel_ref = {n: np.linalg.inv(self.Wref) @ rig(ref[self.o.index(n)]) for n in ('Magazine', 'Slide')}

    def duracao(self, acao): return (len(self.d[acao + '_cam']) - 1) / self.FPS

    def _q(self, acao, t):
        C, O = self.d[acao + '_cam'], self.d[acao + '_ossos']; x = min(max(t * self.FPS, 0.0), len(C) - 1.001); k = int(x); u = x - k
        return [entre(self.rig(C[k]), self.rig(C[k + 1]), u)], [entre(self.rig(O[k][i]), self.rig(O[k + 1][i]), u) for i in range(len(self.o))]

    def arma(self, acao, t, forca=1.0):
        """O movimento da arma (espaço da nossa arma, m) desde o primeiro quadro do tiro, visto da câmera, vezes ``forca``."""
        (C,), O = self._q(acao, t)
        Wc = np.linalg.inv(C) @ O[self.o.index('Wpn_body')]; Wc0 = np.linalg.inv(self.Cref) @ self.Wref
        return parte(self.A @ np.linalg.inv(Wc0) @ Wc @ self.Ai, forca)

    def peca(self, acao, nome, t, forca=1.0):
        """O movimento de uma peça (Magazine, Slide) em relação à arma, no espaço da nossa arma (m)."""
        _, O = self._q(acao, t); W = O[self.o.index('Wpn_body')]
        rel = np.linalg.inv(W) @ O[self.o.index(nome)]
        return parte(self.A @ rel @ np.linalg.inv(self.rel_ref[nome]) @ self.Ai, forca)

    def camera(self, acao, t, forca=1.0):
        """(pitch, yaw, roll) da câmera em graus, desde o primeiro quadro do tiro."""
        (C,), _ = self._q(acao, t); R = rot(self.Cref).T @ rot(C)
        return np.degrees([np.arcsin(np.clip(-R[1, 2], -1, 1)), np.arctan2(R[0, 2], R[2, 2]), np.arctan2(R[1, 0], R[1, 1])]) * forca

    def esquerda(self, acao, t):
        """O referencial da base dos dedos da mão esquerda (origem no pulso) no espaço da nossa arma (m)."""
        _, O = self._q(acao, t); Wi = np.linalg.inv(O[self.o.index('Wpn_body')])
        p = [(self.A @ Wi @ O[self.o.index(n)])[:3, 3] for n in ('l_wrist', 'l_middle_low', 'l_index_low', 'l_pinky_low')]
        return p


class RefP9:
    """
    As animações da P9 que o Jhon trouxe em 23/11 (``assets/p9_manny_fps_animations.glb``: "para você ter ideia de como
    fazer a mão segurando, a recarga da pistola e o draw; faça no primeiro e terceira pessoa"; "Fire e Walk não precisa,
    somente draw, idle, reload"), assadas por ``tools/armas/blender/p9.py`` em ``dados/p9.npz``: quadro a quadro (24 por
    segundo), no espaço da armadura (cm), a pistola (``Grip_Bone``), o carregador (``Clip_Bone``), as mãos e a pose local
    de cada dedo.

    O esqueleto é o nosso (o Manny do UE5: mesmos ossos, mesmo repouso, mesmo tamanho de mão), então a pegada passa
    inteira: as duas mãos em relação à arma e os dedos, junta por junta. E as armas também batem: o carregador da P9 e o
    da Desert Eagle têm 11 cm e ficam no mesmo lugar em relação ao punho (1 cm de diferença). ``A`` leva do espaço do
    ``Grip_Bone`` da P9 (x à esquerda, y para baixo, z para trás, cm) para o do osso da nossa arma (cm), com os eixos
    trocados e o alto do carregador de lá no do daqui.
    """
    def __init__(self, AR, id_='deagle', maos_de=None, mao=(0.0, 0.0, 0.0)):
        # ``id_``: a pistola (o carregador dela); ``maos_de``: a pistola em cujo punho as mãos já foram acertadas (a UCP
        # fica com o espigão onde fica o da Desert Eagle: as mãos vão para o mesmo lugar, mais ``mao``, em metros)
        d = np.load(os.path.join(reais.DADOS, 'p9.npz')); self.d = d; self.fps = float(d['fps'])
        self.o = [str(x) for x in d['ossos']]; self.n_dedos = [str(x) for x in d['dedos']]; self.AR = AR
        eixos = np.diag([-0.01, -0.01, 0.01, 1.0])                         # P9 (cm) -> nossa arma (m), sem o lugar
        mag_p9 = (np.c_[d['p220_mag_no_punho'], np.ones(len(d['p220_mag_no_punho']))] @ eixos.T)[:, :3]
        mag_de = lambda i: np.vstack([m['pos'].reshape(-1, 3) for _, no, m in reais.arma(i)['pecas'] if no == 'Magazine'])
        topo = lambda q: np.array([0.0, q[:, 1].max(), (q[:, 2].min() + q[:, 2].max()) / 2])
        mag = mag_de(id_)
        self.deslocar = topo(mag_de(maos_de or id_)) - topo(mag_p9) + np.asarray(mao, float)       # o alto do carregador de lá no do daqui (onde entra no poço)
        self.deslocar_mag = topo(mag) - topo(mag_p9)                        # o mesmo, para o caminho do carregador desta arma
        self.A = ARMA @ mover(*self.deslocar) @ eixos; self.Ai = np.linalg.inv(self.A)
        self.base_mag_p9 = float(mag_p9[:, 1].min() + self.deslocar[1]); self.base_mag = float(mag[:, 1].min())

    def duracao(self, acao): return (len(self.d[acao + '_mundo']) - 1) / self.fps

    def _k(self, acao, t):
        n = len(self.d[acao + '_mundo']); x = min(max(t * self.fps, 0.0), n - 1.001); k = int(x); return k, x - k

    def osso(self, acao, nome, t):
        """O osso no espaço da armadura (cm), entre dois quadros."""
        k, u = self._k(acao, t); W = self.d[acao + '_mundo']; i = self.o.index(nome)
        return entre(W[k, i].astype(float), W[k + 1, i].astype(float), u)

    def na_arma(self, acao, nome, t):
        """Um osso (a mão, o carregador) no espaço do osso da nossa arma (cm)."""
        return self.A @ np.linalg.inv(self.osso(acao, 'Grip_Bone', t)) @ self.osso(acao, nome, t)

    def arma(self, acao, t, t0, forca=1.0):
        """O movimento da pistola (no espaço do osso da nossa arma, cm) desde o instante ``t0`` da ação, vezes ``forca``."""
        D = rigida(self.A @ np.linalg.inv(self.osso(acao, 'Grip_Bone', t0)) @ self.osso(acao, 'Grip_Bone', t) @ self.Ai)
        return D if forca == 1.0 else parte(D, forca)

    def antebraco(self, acao, t, lado):
        """A direção do antebraço (do cotovelo para o pulso) no espaço do osso da nossa arma."""
        C, H = self.na_arma(acao, f'lowerarm_{lado}', t)[:3, 3], self.na_arma(acao, f'hand_{lado}', t)[:3, 3]
        return (H - C) / np.linalg.norm(H - C)

    def dedos(self, acao, t, lado):
        """A pose dos dedos de uma mão (``{nó: (T, Q)}``, com a translação do repouso)."""
        k, u = self._k(acao, t); L = self.d[acao + '_dedos']; AR = self.AR; out = {}
        for i, n in enumerate(self.n_dedos):
            if not n.endswith('_' + lado): continue
            j = AR.N(n); out[j] = (AR.parado[j][0], slerp(matq(rot(L[k, i].astype(float))), matq(rot(L[k + 1, i].astype(float))), u))
        return out


def referencial(o, m, i, p):
    """Um referencial da mão: x do pulso à base do dedo médio, y do mindinho ao indicador."""
    x = (m - o) / np.linalg.norm(m - o); y = i - p; z = np.cross(x, y); z /= np.linalg.norm(z); y = np.cross(z, x)
    F = np.eye(4); F[:3, :3] = np.c_[x, y, z]; F[:3, 3] = o; return F


def solido_pistola(id_):
    """A pistola como sólido para os dedos encostarem: o ferrolho e a armação em fatias ao longo do cano, o punho em
    fatias na altura (em corte ele é quase convexo; ao longo do cano, a fatia juntava o punho com o ferrolho e o vão do
    polegar ficava cheio) e o guarda-mato à parte."""
    import pegada
    tri = np.vstack([m['pos'] for _, _, m in reais.arma(id_)['pecas']]); pts = pegada.amostrar(tri, 0.003); partes = []
    cima = pts[pts[:, 1] >= -0.03]
    for z in np.arange(cima[:, 2].min(), cima[:, 2].max(), 0.02):
        k = cima[(cima[:, 2] >= z - 0.002) & (cima[:, 2] <= z + 0.022)]
        if len(k) > 8 and np.ptp(k, axis=0).min() > 1e-4: partes.append(k)
    punho = pts[(pts[:, 1] < -0.03) & (pts[:, 2] > 0.015)]
    for y in np.arange(punho[:, 1].min(), -0.03, 0.01):
        k = punho[(punho[:, 1] >= y - 0.001) & (punho[:, 1] <= y + 0.011)]
        if len(k) > 8 and np.ptp(k, axis=0).min() > 1e-4: partes.append(k)
    guarda = pts[(pts[:, 1] < -0.03) & (pts[:, 2] <= 0.015)]
    if len(guarda) > 8: partes.append(guarda)
    return pegada.Solido(*partes)


def abracar(AR, M, base, apoio, id_, punho=None, reta=(-1.0, 0.0, 0.0), aberta=None, solido_arma=None):
    """A mão esquerda abraçando a direita no punho da pistola, **sem uma passar por dentro da outra** (Jhon, 19/11): a
    direita (com os dedos já no punho e no gatilho) e o punho da arma viram um sólido; a esquerda encosta a palma nele
    pelo lado e fecha dedo por dedo até a pele tocar (``pegada.pegar``). Devolve (o apoio novo, os dedos, as medidas)."""
    import pegada
    punho = M.punho if punho is None else punho
    pele = pegada.Pele(); G0 = AR.arma_de(AR.parado); prova = dict(base); AR.prender(prova, G0, {'r': punho, 'l': apoio}, base)
    Q = pele.em(AR, prova, np.linalg.inv(G0 @ ARMA)); de = lambda *nomes: np.array([n.endswith('_r') and n.startswith(nomes) for n in pele.dono])
    dedos_r, palma_r = Q[de('index', 'middle', 'ring', 'pinky')], Q[de('hand', 'thumb')]
    tri = np.vstack([m['pos'] for _, _, m in reais.arma(id_)['pecas']])
    arma = solido_arma if solido_arma is not None else pegada.Solido.de_malha(tri, dedos_r[:, 2].min() - 0.03, palma_r[:, 2].max())
    solido = pegada.Solido(dedos_r, palma_r).mais(arma)
    # cada dedo dobra inteiro, da mão aberta para a fechada, e para quando encosta: o abraço de quem segura com as duas mãos
    onde, dedos, medidas = pegada.pegar(AR, prova, 'l', solido, np.eye(4), M.aberta('l') if aberta is None else aberta, M.fechada('l', 1.0), reta=reta, pele=pele, junto=True, faixa=(-0.45, 1.1))
    return na_arma(*(-onde[:3, 3])) @ apoio, dedos, medidas


def polegar_a_frente(AR, M, base, apoio, dedos, id_, alvo=(0.0, -0.30, -1.0), folga=0.0006, punho=None, solido_arma=None):
    """O polegar da mão de apoio deitado para a frente, ao longo da armação, embaixo do da direita (Jhon, 23/11: "dedão
    da mão base da pistola está para cima, as mãos precisam estar uma apertando a outra"). O apoio é o espelho da mão
    do punho, e o polegar dele ficava em pé ao lado do ferrolho. Procura, girando a primeira junta do polegar em volta
    de dois eixos dela (e dobrando as outras duas um pouco), a pose que aponta mais para ``alvo`` (no espaço da arma:
    z para trás, y para cima) sem atravessar a mão direita nem a arma, e encostada nelas. Devolve (dedos, medidas)."""
    import pegada
    pele = pegada.Pele(); G0 = AR.arma_de(AR.parado)
    prova = dict(base); AR.por_dedos(prova, dedos); AR.prender(prova, G0, {'r': M.punho if punho is None else punho, 'l': apoio}, base)
    A = np.linalg.inv(G0 @ ARMA)
    Q = pele.em(AR, prova, A); de = lambda *nomes: np.array([n.endswith('_r') and n.startswith(nomes) for n in pele.dono])
    dedos_r, palma_r = Q[de('index', 'middle', 'ring', 'pinky')], Q[de('hand', 'thumb')]
    tri = np.vstack([m['pos'] for _, _, m in reais.arma(id_)['pecas']])
    arma = solido_arma if solido_arma is not None else pegada.Solido.de_malha(tri, dedos_r[:, 2].min() - 0.03, palma_r[:, 2].max())
    solido = pegada.Solido(dedos_r, palma_r).mais(arma)
    polegar = np.array([n.startswith('thumb') and n.endswith('_l') for n in pele.dono])
    j1, j2, j3 = (AR.N(f'thumb_0{k}_l') for k in (1, 2, 3))
    quer = np.asarray(alvo, float); quer /= np.linalg.norm(quer)
    aberta = M.aberta('l'); R_A = rot(A)
    def direcao(p):
        W1, W3 = AR.mundo(p, j1), AR.mundo(p, j3)
        ponta = (W3 @ np.append(p[j3][0] / np.linalg.norm(p[j3][0]) * 2.0, 1.0))[:3]
        d = R_A @ (ponta - W1[:3, 3]); return d / np.linalg.norm(d)
    def pose_de(a, b, dobra):
        p = dict(prova); T1, q1 = prova[j1]
        p[j1] = (T1, qmul(qmul(q1, eixo_angulo((1.0, 0.0, 0.0), a)), eixo_angulo((0.0, 0.0, 1.0), b)))
        for j in (j2, j3): p[j] = (prova[j][0], slerp(aberta[j][1], prova[j][1], dobra))
        return p
    def custo(a, b, dobra):
        p = pose_de(a, b, dobra); d = pele.em(AR, p, A, polegar); f = solido.fora(d)
        perto = float(f.min())
        if perto < folga: return None, perto
        angulo = np.degrees(np.arccos(np.clip(direcao(p) @ quer, -1, 1)))
        return angulo + 4000.0 * max(0.0, perto - 0.002), perto                   # (graus; e 4° por mm de folga além de 2 mm)
    melhor = None
    for a in range(-90, 91, 10):
        for b in range(-90, 91, 10):
            for dobra in (0.0, 0.3, 0.6):
                c, perto = custo(a, b, dobra)
                if c is not None and (melhor is None or c < melhor[0]): melhor = (c, a, b, dobra, perto)
    if melhor is None: return dedos, dict(mm=None)
    _, a0, b0, d0, _ = melhor
    for a in np.arange(a0 - 8, a0 + 8.1, 2.0):
        for b in np.arange(b0 - 8, b0 + 8.1, 2.0):
            c, perto = custo(a, b, d0)
            if c is not None and c < melhor[0]: melhor = (c, a, b, d0, perto)
    _, a, b, dobra, perto = melhor; p = pose_de(a, b, dobra)
    out = dict(dedos)
    for j in (j1, j2, j3): out[j] = p[j]
    angulo = float(np.degrees(np.arccos(np.clip(direcao(p) @ quer, -1, 1))))
    return out, dict(mm=round(perto * 1000, 1), graus=round(angulo, 0), giro=(float(a), float(b)), dobra=dobra)


# As pistolas. ``lugar``: o punho no olho (m). O poço do carregador, medido na malha de cada uma: ``eixo`` (para baixo,
# por onde ele sai e entra reto), ``curso`` (quanto anda até soltar do punho), ``meio`` e ``topo`` do carregador;
# ``pega``: onde a mão esquerda o segura (o terço de baixo). ``tiro``: quanto tempo e quanto do coice da referência.
# ``recarga``: (com bala na câmara, vazia) em segundos — sem isto, os tempos da referência da Glock (1,67 e 2,17).
# ``aberto``: o ferrolho fica aberto, travado atrás, enquanto o pente está vazio (a ficha leva a medida para o jogo).
PISTOLAS = dict(
    # Desert Eagle: o poço tem 8° de inclinação. Jhon, 19/11: "suba ela um pouco e coloque um pouco para frente"
    deagle=dict(lugar=(0.075, -0.068, -0.295), eixo=(0.0, -0.9897, 0.1435), curso=0.118, meio=(0.0, -0.060, 0.036), topo=(0.0, -0.0028, 0.036),
                pega=(0.0, -0.080, 0.037), tiro=dict(dur=0.30, forca=0.40, cam=0.10)),
    # HK UCP (28/11): o punho fica onde fica o da Desert Eagle (``reais.ARMAS``: o espigão e o alto do carregador), e as
    # mãos vão para o mesmo lugar (``maos_de``). O poço tem 15° (medido na frente e nas costas do carregador) e o
    # carregador de 20 é comprido: 10,5 cm até soltar. O tiro: 38% do coice da referência (a Desert Eagle tem 40%), mais
    # curto que o dela (0,22 s: a 420 tiros/min o próximo vem em 0,14 s). Era 28% em 0,26 s (Jhon, 28/11: "ucp precisa de
    # mais recoil também ao atirar"). A
    # recarga é a de pistola de serviço (docs/ARSENAL.md): 1,8 s com bala na câmara; vazia, 2,15 s, com o ferrolho
    # (aberto desde o último tiro) solto no fim.
    ucp=dict(lugar=(0.075, -0.066, -0.300), maos_de='deagle', eixo=(0.0, -0.9659, 0.2588), curso=0.110, meio=(0.0, -0.066, 0.047), topo=(0.0, -0.0137, 0.0365),
             pega=(0.0, -0.086, 0.054), tiro=dict(dur=0.22, forca=0.38, cam=0.11), recarga=(1.8, 2.15), aberto=True),
    # A pistola d'água (11/12): o punho está onde está o da Desert Eagle (``reais.ARMAS``), então as mãos da P9 fecham nele
    # (``maos_de``). O "carregador" é o tanque, em cima e atrás (``eixo``, ``meio``, ``curso``, ``topo`` e ``pega`` ficam para a
    # ficha da recarga da P9, que ela não usa). A recarga é a bomba, um jato por bombada, como a escopeta cartucho a cartucho
    # (``bombeada``: ``recarga_bomba``; 12/12, 4ª rodada). O tiro quase não tem coice (é água: 12% do da referência, 0,22 s)
    # e não mexe na alça da bomba (``bomba`` 0: até a 4ª rodada ela ia 5 cm para trás a cada esguicho, para dentro do corpo,
    # e agora bombear é recarregar). Bem mais baixa e mais à direita na tela que a UCP, um tiro de quadril: com o punho onde
    # fica o da UCP o tanque (12,5 cm acima do punho, a 20–45 cm do olho) tapava o centro da tela; com o punho 14,5 cm abaixo
    # do olho ele passa 1 cm abaixo da linha do olho. Os clipes de mira só valem vistos de fora (``mira_so_de_fora``):
    # mirando pelo alto do tanque, ele ficava a 20 cm do olho e tapava a tela. ``torcao``: os ossos de torção dos antebraços
    # seguem as mãos (``torcer_antebracos``).
    agua=dict(lugar=(0.09, -0.145, -0.32), maos_de='deagle', eixo=(0.0, 0.1495, -0.9888), curso=0.28, meio=(0.0, 0.0865, -0.040), topo=(0.0, 0.125, -0.040),
              pega=(0.0, 0.062, -0.040), tiro=dict(dur=0.22, forca=0.12, cam=0.04), bomba=0.0, mira_so_de_fora=True, bombeada=True, torcao=True),
)


def pistola(id_, mov, ficha=None):
    S = dict(PISTOLAS[id_], id=id_); E, AR = abrir(id_); M = Maos(AR)
    E.torcer = bool(S.get('torcao'))
    L = reais.arma(id_); LUGAR = S['lugar']; Gp = arma_no_olho(E, *LUGAR, pitch=0.0, yaw=5.0, roll=2.0)
    # A pegada é a da P9 (Jhon, 23/11: "joguei a P9 para você ter ideia de como fazer a mão segurando"): as duas mãos
    # altas no punho, os pulsos dobrados e os antebraços vindo de baixo, a esquerda na frente da direita. A direita vai
    # inteira (o lugar no punho e os dedos; o indicador vai ao gatilho desta arma). A esquerda sai do lugar dela na P9,
    # mas as nossas mãos são mais grossas que as do Manny de lá: com a pose de lá os dedos de uma entravam 2 a 3 cm na
    # outra. Ela se afasta na direção de onde vem até a palma encostar, e cada dedo fecha a partir da pose de lá até
    # encostar (``abracar``); o polegar deita para a frente (``polegar_a_frente``).
    P9 = RefP9(AR, id_, S.get('maos_de'), S.get('mao', (0.0, 0.0, 0.0))); sol = solido_pistola(id_)
    punho = P9.na_arma('idle', 'hand_r', 0.0); apoio = P9.na_arma('idle', 'hand_l', 0.0)
    base = dict(AR.parado)
    dedos_r, sobra = M.no_gatilho(P9.dedos('idle', 0.0, 'r'), reais.arma(id_)['gatilho'], punho=punho)
    print(f"  {id_}: o indicador fica a {sobra:.1f} mm do gatilho")
    AR.por_dedos(base, dedos_r)
    vem = (np.linalg.inv(ARMA) @ apoio)[:3, 3] - (np.linalg.inv(ARMA) @ punho)[:3, 3]; vem /= np.linalg.norm(vem)        # a arma (e a direita) vão na direção da esquerda até a palma encostar
    apoio, dedos_l, medidas = abracar(AR, M, base, apoio, id_, punho=punho, reta=tuple(vem), aberta=P9.dedos('idle', 0.0, 'l'), solido_arma=sol)
    dedos_l, pol = polegar_a_frente(AR, M, base, apoio, dedos_l, id_, punho=punho, solido_arma=sol); AR.por_dedos(base, dedos_l)
    print(f"  {id_}: a mão esquerda abraçando a direita — a pele fica a {medidas['mm']} mm dela e da arma (negativo = atravessa)")
    print(f"  {id_}: o polegar esquerdo para a frente — {pol}")
    # os antebraços vêm de baixo, dobrados no pulso, como os da P9 (alinhados com a mão, ficavam deitados para trás)
    pose = dict(pega={'r': punho, 'l': apoio}, antebraco={l: P9.antebraco('idle', 0.0, l) for l in 'rl'})
    feitos = comuns(E, mov, Gp, pose, base, dict(parado=2.0, andar=0.72, guardar=0.3), dict(parado=1.4, andar=1.9), cam=0.7)
    # Com a torção (a pistola d'água), o sacar, a inspeção e a coronhada da referência levam a mão esquerda aonde um
    # antebraço não vai (na inspeção, o giro de −212 a +67 e o desvio a 89°; na coronhada ela solta e desce torta, fora da
    # tela): seguindo a mão, o antebraço virava de uma vez (117° num quadro). Nesses três a torção fica a do parado — como
    # nas outras pistolas, que não torcem — e a emenda com o parado não pula.
    fixa = None
    if E.torcer:
        P0, _ = posar(E, dict(G=Gp, **pose), base); fixa = {lado: giro_do_antebraco(E, P0, lado) for lado in 'rl'}

    # ---- o que vem da referência da Glock (``RefPistola``): o tiro, a corrida, o inspecionar (o saque e as recargas vêm da P9, embaixo)
    ref = RefPistola(AR, punho)
    Wb = lambda n: E.mundo(base, E.N(n))
    Fm = referencial(Wb('hand_l')[:3, 3], Wb('middle_01_l')[:3, 3], Wb('index_01_l')[:3, 3], Wb('pinky_01_l')[:3, 3])
    Hl0 = Wb('hand_l'); Rm = np.eye(4); Rm[:3, :3] = rot(Hl0); Rm[:3, 3] = Hl0[:3, 3]; Ql = np.linalg.inv(Fm) @ Rm
    def esquerda_da_ref(G, acao, t):
        Fw = referencial(*ref.esquerda(acao, t)); X = G @ ARMA; F = np.eye(4)
        F[:3, :3] = rot(X) @ Fw[:3, :3]; F[:3, 3] = (X @ np.append(Fw[:3, 3], 1.0))[:3]; return F @ Ql
    dedos_mag = M.fechada('l', 0.85)
    def da_ref(acao, nome, dur, forca=1.0, cam=0.1, ferrolho=1.0, carregador=False, solta=None, ergue=None):
        k = ref.duracao(acao) / dur
        def arma_em(u):
            G = Gp @ da_arma(ref.arma(acao, u, forca))
            return G if ergue is None else rigida(E.O2R @ mover(*ergue(u)) @ E.R2O) @ G
        def q(t):
            u = t * k; D = ref.arma(acao, u, forca); G = arma_em(u); R = D[:3, :3]
            # a câmera da referência não se mexe (o arquivo põe todo o movimento nas mãos): a cabeça acompanha a arma, um pouco
            olhar = np.degrees([np.arcsin(np.clip(-R[1, 2], -1, 1)), np.arctan2(R[0, 2], R[2, 2]), np.arctan2(R[1, 0], R[1, 1])]) * cam
            out = dict(G=G, pega={'r': punho}, cam=olhar,
                                                                              pecas={'Bolt': da_arma(ref.peca(acao, 'Slide', u, ferrolho))})
            if callable(carregador):                                      # a recarga: o carregador reto pelo punho, a mão esquerda presa nele
                Dm, Dmao, w = carregador(u, arma_em)
                out['pecas']['Magazine'] = da_arma(Dm); out['livre'] = {'l': entre(G @ apoio, G @ da_arma(Dmao) @ pega_mag, w)}
                out['dedos'] = {'l': misturar_dedos(dedos_l, M.dedos_carregador, w)}; out['braco'] = ('l',)
                return out
            if carregador: out['pecas']['Magazine'] = da_arma(ref.peca(acao, 'Magazine', u))
            if solta is None: out['pega']['l'] = apoio; out['antebraco'] = pose['antebraco']        # os antebraços da pegada (da P9), como no parado
            else:                                                         # a esquerda larga o apoio, faz o que a da referência faz e volta
                w = solta(t); out['livre'] = {'l': entre(G @ apoio, esquerda_da_ref(G, acao, u), w)}
                out['dedos'] = {'l': misturar_dedos(dedos_l, dedos_mag, w)}
            return out
        feitos[nome] = construir(E, nome, dur, q, base)
    # o tiro da referência: o cano sobe 28°, mais que o dobro do de antes (Jhon, 19/11: "o tiro do revólver precisa dar mais coice")
    # (19/11, depois de jogar: "pistola pode mexer bem menos quando atira" — o coice inteiro da referência subia o cano 28°; fica 40% dele)
    da_ref('Shot', 'tiro', S['tiro']['dur'], forca=S['tiro']['forca'], cam=S['tiro']['cam'], ferrolho=S.get('bomba', 1.0))

    # ---- o carregador nas recargas (Jhon, 19/11: "ficou estranha na saída do cartucho", "cartuchos em posição estranha e
    # incorreta"): ele sai e entra **reto, pelo eixo do punho** (o poço do carregador, medido na malha: 8° de inclinação);
    # só fora do punho a mão o leva embora. A mão esquerda vai presa nele (a pegada do carregador do AR-15).
    EIXO = np.array(S['eixo']); CURSO = S['curso']                       # para baixo, pelo poço; quanto anda até soltar do punho (m)
    MEIO = np.array(S['meio'])                                           # o meio do carregador
    BOCA = mover(*(EIXO * CURSO))
    # onde a mão esquerda segura o carregador: a pegada do AR-15, levada ao terço de baixo do carregador da pistola
    pega_mag = da_arma(mover(*(np.array(S['pega']) - np.array([0.007, -0.115, -0.114])))) @ trs(*base[E.N('Magazine')]) @ M.mao_no_carregador
    # A pistola fica com o punho na borda de baixo da tela: sem subir, a troca do carregador acontecia toda fora dela.
    # Durante a troca a arma sobe 6 cm (e vem um pouco para o meio): dá para ver o carregador sair e o novo entrar.
    def erguer(de, ate, v=(-0.018, 0.060, 0.0)): return lambda u: np.array(v) * suave((u - de) / 0.20) * (1 - suave((u - ate) / 0.30))

    # ---- o saque e as recargas da P9 (Jhon, 23/11: "joguei a P9 para você ter ideia de como fazer a recarga da pistola e
    # o draw"). Da P9 vem o gesto da arma (em relação à câmera), o caminho da mão esquerda (em relação à arma), os dedos
    # dela, a direção dos antebraços e os tempos; o caminho do carregador também, levado ao poço desta arma (o da P9 é
    # 2,4° mais inclinado: girado em volta do alto do carregador, ele sai e entra reto pelo nosso ``EIXO``). Na pegada a
    # mão esquerda ficou afastada da de lá (``abracar``: as nossas mãos são mais grossas); ``corr`` leva o caminho de lá
    # para perto da nossa pegada, e os dedos levam a mesma diferença.
    corr = apoio @ np.linalg.inv(P9.na_arma('idle', 'hand_l', 0.0))
    dedos_p9 = P9.dedos('idle', 0.0, 'l'); dif = {j: qmul(qinv(dedos_p9[j][1]), dedos_l[j][1]) for j in dedos_l}
    def dedos_da_p9(acao, tp): return {j: (T, qmul(Q, dif[j])) for j, (T, Q) in P9.dedos(acao, tp, 'l').items()}
    def olhar_de(D, cam):
        R = rot(D); return np.degrees([np.arcsin(np.clip(-R[1, 2], -1, 1)), np.arctan2(R[0, 2], R[2, 2]), np.arctan2(R[1, 0], R[1, 1])]) * cam
    eixos_p9 = mover(*P9.deslocar_mag) @ np.diag([-0.01, -0.01, 0.01, 1.0])  # P9 (cm) -> nossa arma (m), no carregador desta
    def clip_rel(acao, tp): return np.linalg.inv(P9.osso(acao, 'Grip_Bone', tp)) @ P9.osso(acao, 'Clip_Bone', tp)
    sai = (eixos_p9 @ clip_rel('reload', 16 / P9.fps))[:3, 3] - (eixos_p9 @ clip_rel('reload', 0.0))[:3, 3]; sai /= np.linalg.norm(sai)
    TOPO = np.array(S['topo'])                                           # o alto do carregador (onde ele entra no poço)
    POCO = em_torno(TOPO, trs(np.zeros(3), matq(arco(sai, EIXO))))
    print(f"  {id_}: o poço da P9 fica a {np.degrees(np.arccos(np.clip(sai @ EIXO, -1, 1))):.1f}° do daqui")
    def carregador_p9(acao, tp):
        """O movimento do carregador no espaço da arma (m), o da P9 levado ao poço daqui."""
        D = clip_rel(acao, tp) @ np.linalg.inv(clip_rel(acao, 0.0))
        return rigida(POCO @ eixos_p9 @ D @ np.linalg.inv(eixos_p9) @ np.linalg.inv(POCO))
    def instantes(acao):
        """Da mão esquerda e do carregador da P9 (s): a mão larga o punho, chega ao carregador, o carregador sai, ele assenta,
        a mão volta ao punho."""
        n = len(P9.d[acao + '_mundo']); f = P9.fps
        mao = [np.linalg.norm(P9.na_arma(acao, 'hand_l', k / f)[:3, 3] - P9.na_arma(acao, 'hand_l', 0.0)[:3, 3]) for k in range(n)]
        mag = [np.linalg.norm(carregador_p9(acao, k / f)[:3, 3]) for k in range(n)]
        larga = next(k for k in range(n) if mao[k] > 0.3); chega = next(k for k in range(larga, n) if abs(mao[k + 1] - mao[k]) < 0.05)
        sai_ = next(k for k in range(n) if mag[k] > 0.002); assenta = max(k for k in range(n) if mag[k] > 0.002) + 1
        volta = next(k for k in range(assenta, n) if mao[k] < 0.2)
        return dict(larga=larga / f, chega=chega / f, sai=sai_ / f, assenta=assenta / f, volta=volta / f, longe=int(np.argmax(mag)) / f)
    def da_p9(acao, nome, dur, t0, carregador=None, ferrolho=None, cam=0.12, ergue=None, forca=1.0, gira=None):
        k = P9.duracao(acao) / dur
        def arma_em(t):
            G = Gp @ P9.arma(acao, t * k, t0, forca)
            if gira is not None:                                          # um giro a mais, em volta do punho, no olho
                p = (E.R2O @ G)[:3, 3]; G = rigida(E.O2R @ mover(*p) @ giro(*gira(t)) @ mover(*(-p)) @ E.R2O) @ G
            return G if ergue is None else rigida(E.O2R @ mover(*ergue(t)) @ E.R2O) @ G
        def q(t):
            tp = t * k; D = P9.arma(acao, tp, t0, forca); G = arma_em(t)
            mao = G @ corr @ P9.na_arma(acao, 'hand_l', tp)
            out = dict(G=G, pega={'r': punho}, livre={'l': mao}, dedos={'l': dedos_da_p9(acao, tp)}, cam=olhar_de(D, cam),
                       antebraco={l: P9.antebraco(acao, tp, l) for l in 'rl'}, pecas={})
            if carregador is not None:
                Dm, Dmao, w = carregador(t, arma_em)                      # w: quanto a mão está no carregador (0 a 1)
                out['pecas']['Magazine'] = da_arma(Dm)
                if w > 0:
                    out['livre']['l'] = entre(mao, G @ da_arma(Dmao) @ pega_mag, w)
                    out['dedos']['l'] = misturar_dedos(out['dedos']['l'], M.dedos_carregador, w)
            if ferrolho is not None: out['pecas']['Bolt'] = da_arma(ferrolho(t))
            return out
        feitos[nome] = construir(E, nome, dur, q, base)
    # o saque: a pistola sobe do coldre (embaixo, à direita) e a mão esquerda vem encontrá-la
    E.torcao_fixa = fixa; da_p9('draw', 'sacar', 0.36, P9.duracao('draw'), cam=0.08); E.torcao_fixa = None
    # a recarga com bala na câmara (1,67 s, a P9 tem 2,67): a esquerda desce ao pé do carregador, puxa-o para fora da
    # tela, volta com ele (o "novo") e empurra até assentar
    T = instantes('reload'); print(f"  {id_}: na P9 — {', '.join(f'{a} {b:.2f} s' for a, b in T.items())}")
    def tatica_p9(dur):
        k = P9.duracao('reload') / dur
        def c(t, arma_em):
            tp = t * k; Dm = carregador_p9('reload', tp)
            w = suave((tp - T['larga']) / max(T['chega'] - T['larga'], 1e-3)) * (1 - suave((tp - T['assenta']) / max(T['volta'] - T['assenta'], 1e-3)))
            return Dm, Dm, w
        return c
    # a pistola fica com o punho na borda de baixo da tela: durante a troca ela sobe 4 cm e vem 2 cm para perto, para
    # dar para ver o carregador sair e o novo entrar, e gira o cano para dentro e tomba (``RECARGA_GIRO_P9``: pitch,
    # yaw, roll), como a da Glock fazia. Sem o giro, de fora (a terceira pessoa copia esta) o cotovelo direito da Eve
    # abria para o lado (100° do para baixo; agora 32°, era 26° com a Glock); trazer a arma mais para o meio e para
    # perto enfiava o antebraço 7 cm no peito. Medido com ``MEDIR_COTOVELO`` e ``MEDIR_BRACO`` no ``mao_manny_anim.py``.
    def ergue_p9(dur):
        k = P9.duracao('reload') / dur; return erguer(T['larga'] / k, T['assenta'] / k, RECARGA_PERTO_P9)
    def gira_p9(dur):
        k = P9.duracao('reload') / dur; return erguer(T['larga'] / k, T['assenta'] / k, RECARGA_GIRO_P9)
    # 60% do gesto da arma, como era com a Glock: o da P9 levanta o cano 30°, e de fora (a terceira pessoa copia este)
    # a Eve levava a pistola ao rosto com o cotovelo para cima
    RECARGA_FORCA = float(os.environ.get('RECARGA_FORCA', 0.6))
    RECARGA_PERTO_P9 = tuple(float(x) for x in os.environ.get('RECARGA_PERTO_P9', '-0.018,0.04,0.02').split(','))
    RECARGA_GIRO_P9 = tuple(float(x) for x in os.environ.get('RECARGA_GIRO_P9', '0,20,-25').split(','))
    dur_t, dur_v = S.get('recarga', (ref.duracao('Reloat_t'), ref.duracao('Reloat_f')))
    if S.get('bombeada'):
        # a pistola d'água (12/12, 4ª rodada): a recarga é a bomba, um jato por bombada (``recarga_bomba``)
        feitos.update(recarga_bomba(E, M, Gp, punho, apoio, dedos_l, pose['antebraco'], base)); dur_v = None
    else: da_p9('reload', 'recarga', dur_t, 0.0, carregador=tatica_p9(dur_t), cam=0.15, ergue=ergue_p9(dur_t), forca=RECARGA_FORCA, gira=gira_p9(dur_t))
    # a recarga vazia (2,17 s): o carregador velho cai sozinho, a mão desce, volta com o novo e empurra; o ferrolho, que
    # estava travado atrás, solta no fim (o da referência da Glock, que solta aos 1,8 s)
    def vazia_p9(dur):
        k = P9.duracao('reload') / dur; t_cai = T['sai'] / k; troca = (T['longe'] + 0.25 * (T['assenta'] - T['longe'])) / k
        GRAV = 8.0; te = np.sqrt(2 * CURSO / GRAV); baixo = rot(E.O2R) @ np.array([0.0, -1.0, 0.0]); baixo /= np.linalg.norm(baixo)
        def c(t, arma_em):
            tp = t * k; novo = carregador_p9('reload', tp)
            if t >= troca: Dm = novo
            else:                                                         # o velho: solto, escorrega pelo poço e cai no mundo, girando
                tau = t - t_cai
                if tau <= te: Dm = mover(*(EIXO * 0.5 * GRAV * max(tau, 0.0) ** 2))
                else:
                    Ge = arma_em(t_cai + te) @ ARMA; dt = tau - te; v = rot(Ge) @ EIXO * (GRAV * te * 100)
                    queda = mover(*(v * dt + baixo * (490.0 * dt * dt)))
                    Dm = np.linalg.inv(arma_em(t) @ ARMA) @ queda @ Ge @ BOCA @ em_torno(MEIO, giro(pitch=-160 * dt, roll=60 * dt))
            w = suave((t - troca) / 0.05) * (1 - suave((tp - T['assenta']) / max(T['volta'] - T['assenta'], 1e-3)))
            return Dm, novo, w
        return c
    if dur_v is not None:
        kf = ref.duracao('Reloat_f') / dur_v                             # o ferrolho solta no mesmo ponto do gesto, no tempo desta arma
        da_p9('reload', 'recarga_vazia', dur_v, 0.0, carregador=vazia_p9(dur_v), ferrolho=lambda t: ref.peca('Reloat_f', 'Slide', t * kf), cam=0.15, ergue=ergue_p9(dur_v), forca=RECARGA_FORCA, gira=gira_p9(dur_v))
    # O andar é **o do AR-15**, igual ao da M4A4: mesmo passo (0,8 s), mesma força, mesma câmera (Jhon, 19/11: "ao andar
    # não precisa mexer muito para os lados, faça igual à animação da AR-15"). O da referência da pistola, mesmo a um
    # terço, levava a arma 15 mm de um lado ao outro e a girava 6°; o do AR-15 são 5 mm e meio grau.
    ka = mov.duracao('andar') / 0.8
    feitos['andar'] = construir(E, 'andar', 0.8, lambda t: dict(G=camadas(mov, Gp, 'andar', t, ka, 1.0), cam=mov.camera('andar', t * ka), **pose), base)
    da_ref('Run', 'correr', ref.duracao('Run'), cam=0.12)
    E.torcao_fixa = fixa
    da_ref('Inspect', 'inspecionar', ref.duracao('Inspect'), forca=0.7, cam=0.08, carregador=True, solta=lambda t, d=ref.duracao('Inspect'): suave(t / 0.25) * (1 - suave((t - (d - 0.35)) / 0.35)))
    E.torcao_fixa = None
    feitos['parado_mira'] = construir(E, 'parado_mira', 2.0, lambda t: dict(G=camadas(mov, Gp, 'parado', t, mov.duracao('parado') / 2.0, 0.25), **pose), base)
    feitos['andar_mira'] = construir(E, 'andar_mira', 0.72, lambda t: dict(G=camadas(mov, Gp, 'andar', t, mov.duracao('andar') / 0.72, 0.3), **pose), base)
    # ---- a coronhada (0,40 s; pedido do Jhon, 19/11): só a mão da arma. Recolhe um instante, vira a pistola de lado e bate
    # com a lateral dela, da direita para a esquerda; a outra mão solta e volta.
    bate = Chaves((0, np.zeros(6)), (0.045, np.array((0.035, 0.02, 0.05, 4, -16, -25.0))), (0.09, np.array((-0.10, 0.035, -0.11, -4, 58, -72.0))),
                  (0.15, np.array((-0.125, 0.03, -0.14, -4, 62, -76.0))), (0.24, np.array((-0.09, 0.02, -0.08, -2, 40, -50.0))), (0.40, np.zeros(6)))
    larga = Chaves((0, 0.0), (0.06, 1.0), (0.26, 1.0), (0.40, 0.0))
    embaixo = no_olho(E, -0.10, -0.30, -0.12, pitch=-20, yaw=20, roll=30)
    def coronhada(t):
        v = bate(t); G = arma_no_olho(E, LUGAR[0] + v[0], LUGAR[1] + v[1], LUGAR[2] + v[2], pitch=v[3], yaw=5.0 + v[4], roll=2.0 + v[5])
        return dict(G=G, pega={'r': punho}, livre={'l': entre(G @ apoio, embaixo, larga(t))}, pulso=('r',),
                    cam=(0.8 * mola(t - 0.09, 5, 0.5), -1.8 * mola(t - 0.085, 4.5, 0.55), -0.9 * mola(t - 0.085, 4.5, 0.55)))
    E.torcao_fixa = fixa; feitos['coronhada'] = construir(E, 'coronhada', 0.40, coronhada, base); E.torcao_fixa = None
    for nome, falta in feitos.items(): print(f"  {id_}.{nome}: {E.duracao(nome):.2f} s, alcance que faltou {falta * 10:.1f} mm")
    entrada = dict(chave=id_, armas=[id_], arquivo=f'res://src/assets/armas/fp/{id_}.glb', ajuste=[0.0, 0.0, 0.0], fiel=True, fov=63.09, sacar=True,
                   animacoes=clipes_da_ficha(E, feitos), cano=boca(E, L['cano']))
    if S.get('aberto'):
        # O ferrolho fica aberto depois do último tiro (``ViewModel``: a ficha diz quanto, em metros) — o mesmo tanto em
        # que a recarga vazia começa, para a emenda não pular.
        entrada['aberto'] = round(float(np.linalg.norm(ref.peca('Reloat_f', 'Slide', 0.0)[:3, 3])), 4)
    if S.get('mira_so_de_fora'): entrada['mira_so_de_fora'] = True               # a primeira pessoa não usa os clipes de mira (``ViewModel.HasSights``)
    fechar(E, ficha, entrada)
    return E.path


# ---------------------------------------------------------------- a recarga da pistola d'água
# A recarga é a bomba (Jhon, 12/12, 4ª rodada: "a animação de recarga da pistola será agora a bombeada, sem precisar tirar
# o recipiente. cada bombeada, 1 tiro, mesma ideia da escopeta"; "corrija o posicionamento da mão na alavanca de bombear
# corretamente, perfeitamente"; "pulso torto, cuidado"). Cartucho a cartucho, como a MP-153 (``ShellByShell`` no
# ``agua.tres``; o ``ViewModel`` toca os clipes): ``recarga_entra`` leva a esquerda do apoio à alça e a arma ao gesto de
# bombear, ``recarga_um`` é uma bombada (um jato a mais; repete enquanto a recarga dura) e ``recarga_sai`` volta. Os tempos
# são os do ``agua.tres``: ``ShellEnter`` = ``entra``, ``ShellTime`` = a soma de ``tempos``.
#
# A alça é a barra canelada embaixo do cano (um "8" em corte: em cima a luva, em volta do cano; embaixo a caixa da haste).
# A mão fecha nela como a esquerda do AR-15 no guarda-mão, que é a pegada de telha aprovada: a barra deitada na palma, os
# quatro dedos subindo pelo lado direito, o polegar ao longo do esquerdo — levada com o meio do guarda-mão para o meio da
# barra, girada ``rolo`` em volta dela e assentada dedo a dedo (``pegada.pegar``, como a telha da MP-153; sonda de 12/12: a
# palma a 0,5 mm, as pontas dos dedos a 0,6–1,0 mm, nada entra na barra). Até a 4ª rodada a mão fechava de pé, de lado, na
# ponta da peça. Parada, a alça fica recolhida, encostada no corpo da arma; bombear é levá-la **para a frente** (puxa
# água) e trazê-la de volta até bater (pressuriza) — até a 4ª rodada a bombada a puxava para trás, para dentro do corpo.
# Ida e volta lineares, com as pontas macias (``linear_macio``), e a arma sente as batidas no fim do curso. O ombro
# esquerdo vem para a frente e desce enquanto bombeia (o tronco gira): com o do parado o braço ia esticado e o cotovelo
# ficava na altura da mão; assim o cotovelo fica 4–10 cm abaixo do pulso e o pulso dobra 12–20°.
GUARDA_MAO_AR15 = (-0.004, 0.030, -0.200)       # o meio do guarda-mão do AR-15 em volta da mão esquerda dele (arma, m; medido na malha)
BOMBA = dict(
    meio=(0.0, -0.006, -0.110), rolo=15.0,      # o meio da caixa da alça (arma, m) e o giro da mão em volta da barra (graus)
    barra=(-0.168, -0.052),                     # o trecho da alça em z (arma, m) em que os dedos fecham, sem a tampa da frente e a haste
    # a arma enquanto bombeia (olho, m; graus): sobe um nada, vem para perto e tomba para a direita (a alça à vista); o ombro
    # esquerdo (olho, m) e para onde o braço aponta, a partir dele, para o cotovelo dobrar para baixo
    gesto=(-0.01, 0.03, 0.05), giro=(4.0, -4.0, -10.0), ombro=(-0.20, -0.12, 0.06), cotovelo=(0.05, -0.40, -0.10),
    # quanto a alça vai para a frente (m), e os trechos de uma bombada (s): segura, vai, bate na frente, volta, bate atrás
    curso=0.07, tempos=(0.03, 0.14, 0.03, 0.14, 0.04),
    entra=0.30, sai=0.30,                       # (s) do apoio à alça e de volta
    cam=(-0.8, 0.0, -0.4))                      # a câmera enquanto bombeia (pitch, yaw, roll; graus)


def linear_macio(u, ponta=0.15):
    """0..1 em velocidade constante, acelerando e freando só nas pontas (``ponta`` de cada lado): o vaivém de uma bomba."""
    u = min(max(float(u), 0.0), 1.0)
    if u < ponta: return 0.5 * u * u / ponta / (1 - ponta)
    if u > 1 - ponta: return 1 - 0.5 * (1 - u) ** 2 / ponta / (1 - ponta)
    return (u - ponta / 2) / (1 - ponta)


def recarga_bomba(E, M, Gp, punho, apoio, dedos_l, antebraco, base):
    """A recarga da pistola d'água (veja ``BOMBA``): os clipes ``recarga_entra``, ``recarga_um`` e ``recarga_sai``.
    Devolve {nome: o alcance que faltou}."""
    import pegada
    K = BOMBA; AR = M.AR; meio = np.array(K['meio'])
    # a mão: a esquerda do AR-15 no guarda-mão, com o meio dele no meio da barra, girada em volta dela; os dedos fecham na barra
    H0 = da_arma(em_torno(meio, giro(roll=K['rolo']))) @ na_arma(*(meio - np.array(GUARDA_MAO_AR15))) @ AR.mao_na_arma(AR.parado, 'l')
    dedos_ar = AR.dedos_de(AR.parado, 'l')
    tri = np.vstack([m['pos'] for _, no, m in reais.arma('agua')['pecas'] if no == 'Ferrolho']); pts = pegada.amostrar(tri, 0.002)
    barra = pegada.Solido(pts[(pts[:, 2] > K['barra'][0]) & (pts[:, 2] < K['barra'][1])])
    def arma_em(w, s=0.0, bate=0.0):
        """A arma: ``w`` do parado ao gesto de bombear; com a alça ``s`` na frente ela vai um nada junto (e abaixa o bico) e
        ``bate`` a leva para trás (m): a alça batendo no fim do curso."""
        d = np.array(K['gesto']) * w + np.array([0.0, -0.002 * s, -0.004 * s + bate]); g = np.array(K['giro']) * w + np.array([-1.0 * s, 0.0, 0.0])
        return rigida(E.O2R @ mover(*d) @ E.R2O) @ Gp @ da_arma(em_torno(MEIO_DO_PUNHO, giro(*g)))
    G_b = arma_em(1.0)
    prova = dict(base); AR.por_dedos(prova, dedos_ar); AR.prender(prova, G_b, {'r': punho, 'l': H0}, base)
    onde, d_bomba, med = pegada.pegar(AR, prova, 'l', barra, np.eye(4), dedos_ar, M.fechada('l', 1.0), reta=(0.0, -1.0, 0.0), pele=pegada.Pele(), junto=True, macio=0.002)
    H_b = na_arma(*(-onde[:3, 3])) @ H0
    print(f"  agua: a mão esquerda na alça da bomba — a pele a {med['mm']} mm dela (negativo = atravessa)")
    d_aberta = M.aberta('l')
    # o corpo: o ombro esquerdo vai para a frente e desce, e o braço aponta para baixo dali (é para lá que o cotovelo dobra)
    ombro0 = (E.R2O @ E.mundo(base, E.N('upperarm_l')))[:3, 3]
    def corpo_em(w):
        c = dict(base); o = ombro0 + (np.array(K['ombro']) - ombro0) * w; por_ombro(E, c, 'l', *o)
        E.braco(c, 'l', no_olho(E, *(o + np.array(K['cotovelo']))), c); return c
    def por_baixo(G): return G @ na_arma(-0.03, -0.06, 0.04) @ H_b                  # o caminho da mão passa por baixo da alça, à esquerda
    def curva(A, B, C_, u): return entre(entre(A, B, u), entre(B, C_, u), u)
    cam_b = np.array(K['cam'])
    def quadro(G, L, dd, w, s=0.0, cam=None):
        Dp = da_arma(mover(0.0, 0.0, -K['curso'] * s))
        return dict(G=G, pega={'r': punho}, livre={'l': L}, dedos={'l': dd}, antebraco={'r': antebraco['r']}, braco=('l',), braco_max=30.0,
                    pecas={'Bolt': Dp}, cam=tuple(cam_b * w if cam is None else cam), corpo=corpo_em(w))
    feitos = {}
    # entra: a arma vai ao gesto; a mão larga o apoio, abre, passa por baixo e fecha na alça
    def entra(t):
        w = suave(t / (K['entra'] - 0.04)); u = suave((t - 0.02) / (K['entra'] - 0.05)); G = arma_em(w)
        dd = misturar_dedos(dedos_l, d_aberta, suave(u / 0.5)) if u < 0.5 else misturar_dedos(d_aberta, d_bomba, suave((u - 0.5) / 0.5))
        return quadro(G, curva(G @ apoio, por_baixo(G), G @ H_b, u), dd, w)
    feitos['recarga_entra'] = construir(E, 'recarga_entra', K['entra'], entra, base)
    # uma bombada: segura, leva a alça para a frente, bate, traz de volta, bate; a arma sente as duas batidas
    T = np.cumsum((0.0,) + tuple(K['tempos']))
    def bombada(t):
        if t < T[1]: s = 0.0
        elif t < T[2]: s = linear_macio((t - T[1]) / (T[2] - T[1]))
        elif t < T[3]: s = 1.0
        elif t < T[4]: s = 1.0 - linear_macio((t - T[3]) / (T[4] - T[3]))
        else: s = 0.0
        frente = np.sin(np.pi * min(max((t - T[2]) / (T[3] - T[2]), 0.0), 1.0)); atras = np.sin(np.pi * min(max((t - T[4]) / (T[5] - T[4]), 0.0), 1.0))
        G = arma_em(1.0, s, bate=-0.003 * frente + 0.005 * atras); Dp = da_arma(mover(0.0, 0.0, -K['curso'] * s))
        cam = cam_b + np.array([-0.4 * s - 0.25 * frente + 0.45 * atras, 0.0, 0.15 * atras])
        return quadro(G, G @ Dp @ H_b, d_bomba, 1.0, s, cam)
    feitos['recarga_um'] = construir(E, 'recarga_um', float(T[-1]), bombada, base)
    # sai: o contrário da entrada
    def sai(t):
        w = 1.0 - suave((t - 0.02) / (K['sai'] - 0.04)); u = suave(t / (K['sai'] - 0.05)); G = arma_em(w)
        dd = misturar_dedos(d_bomba, d_aberta, suave(u / 0.5)) if u < 0.5 else misturar_dedos(d_aberta, dedos_l, suave((u - 0.5) / 0.5))
        return quadro(G, curva(G @ H_b, por_baixo(G), G @ apoio, u), dd, w)
    feitos['recarga_sai'] = construir(E, 'recarga_sai', K['sai'], sai, base)
    print(f"  agua: a bombeada — entra {K['entra']:.2f} s, cada bombada {T[-1]:.2f} s (ShellEnter e ShellTime do agua.tres), sai {K['sai']:.2f} s")
    return feitos


# ---------------------------------------------------------------- a faca
SOBE = np.array([0.0, 0.958, -0.287])       # o eixo do punho, para cima (o punho do AR-15 é inclinado 17°)


def no_punho(eixo_y, eixo_z, de, para):
    """A 4×4 que põe uma peça na mão: o eixo y e o z dela vão para as direções dadas (no espaço da
    arma) e o ponto ``de`` dela vai para ``para``."""
    y = np.asarray(eixo_y, float); z = np.asarray(eixo_z, float); M = np.eye(4)
    M[:3, 0] = np.cross(y, z); M[:3, 1] = y; M[:3, 2] = z; M[:3, 3] = np.asarray(para, float) - M[:3, :3] @ np.asarray(de, float)
    return M


def faca(mov, ficha=None): return lamina('faca', mov, ficha)


# ---------------------------------------------------------------- o machado
# O machado (12/12; Jhon, 11/12: "encaixar ele direito, animação dele é uma machadada, não recarrega, ele tá muito grande";
# "encaixes perfeitos, animações fluidas e naturais"; 12/12: "suba um pouco o machado na primeira pessoa, o ataque deve ser
# atacando de trás para frente na diagonal apenas", "o ataque secundário ele vai pegar o machado com as duas mãos e bater
# com força, porém é um ataque mais lento"). Até 11/12 era a faca com outra malha. É uma machadinha (``reais.MACHADO``: 44 cm,
# o punho no fim do cabo), presa ao punho como a faca: o cabo dentro do punho fechado, a cabeça saindo pelo alto dele.
#
# **O braço manda** (12/12, rodada 4; Jhon: "pulsos tortos em todas as animações"). Até aqui cada chave dava a arma no olho
# e o braço se ajeitava a ela (``antebraco_pela_mao``): a mão ia aonde o gesto pedia e o pulso pagava — dobrava até 70°, e o
# antebraço girava até 150° além do que um antebraço gira (medido com ``pulso_anatomico``: na forte, −202° e −236°, quando
# o natural vai de −160 a 0). Agora cada chave dá o braço — o pulso direito no olho (m), o giro do antebraço e a dobra do
# pulso em dois eixos (``mao_pelo_pulso``) — e para onde o cotovelo aponta (``com_cotovelo``); a mão sai do braço e o
# machado vai nela. As chaves foram achadas por uma sonda que procura, para cada instante do golpe, a cabeça do machado
# onde ela deve passar com o fio para a frente do golpe, com o braço dentro do que o do animador do AR-15 faz (o giro de
# −160 a −12; a flexão de −16 a +38; o desvio de −29 a +38) e perto da chave anterior (o mesmo jeito de dobrar); entre as
# chaves, ``Curva`` passa pelos números do braço, não pelos da arma — um quadro do meio também é um braço possível.
#
# - parado: o braço da faca (Jhon: "o braço deve ficar na posição com cotovelo para baixo, machado para cima. posição do
#   braço na mesma da faca"): o pulso onde a faca o põe, o cotovelo para baixo e para fora, e a mão girada 55° em volta do
#   antebraço em relação à da faca — o cabo de pé, a cabeça à direita da cruz, no alto (era a machadinha deitada para a
#   esquerda, com o cotovelo para cima e para fora). A esquerda em guarda, embaixo à esquerda.
# - golpe (0,60 s, dentro dos 0,8 s entre dois golpes; o dano em 0,07 s, ``Arsenal.KnifeStats``; Jhon, 13/12: "a resposta dos
#   ataques do machado devem ser mais rapidas" — era 0,085 s, e 0,12 até a 4ª rodada de 12/12): de trás para a frente na
#   diagonal — a arma sai pelo alto, à direita (0,035), desce (0,052) e a cabeça cruza a mira com o fio para baixo e para a
#   esquerda (0,07); segue até sair por baixo e volta subindo pela direita. A esquerda abre caminho embaixo.
# - estocada (botão direito; 0,90 s, o dano em 0,32 s; era 0,98 e 0,44 até 13/12, e 1,20 e 0,55 antes — "acelere um pouco o
#   movimento secundario"): a machadada de duas mãos — a esquerda fecha no cabo acima da direita, as duas sobem pelo meio
#   até o alto da tela, seguram um instante e descem pelo meio. Os cotovelos para fora e para baixo, um de cada lado (Jhon:
#   "cotovelos ficaram muito juntos, afaste mais um pouco"; antes o esquerdo vinha até o meio da tela).
#   Em 13/12 só os tempos mudaram (as poses são as da 4ª rodada, aprovadas): a armada e a descida mais curtas.
# - sacar (0,33 s): sobe de baixo, à direita; inspecionar (1,3 s): o pulso dobra para um lado e para o outro — a face da
#   lâmina de frente para o olho, depois o fio.
#   Não tem recarga (o espaço da faca não tem).
MACHADO_PARADO = ((0.2071, -0.1738, -0.3485, -60.1, -5.0, -26.4), (0.61, -0.77, -0.18))     # (pulso x, y, z no olho (m); giro, flexão, desvio (graus)), para onde o cotovelo aponta
MACHADO_GUARDA = ((-0.222, -0.222, -0.269, -60.0, 7.0, -20.0), (-0.30, -0.95, 0.0))         # a esquerda em guarda (o desvio era 34°, quase o máximo: o punho torcido para o mindinho)
MACHADO_CONTATO = 0.07                                           # s: a cabeça na mira, na machadada (= KnifeStats.HitDelay)
MACHADO_CONTATO_FORTE = 0.32                                     # s: na forte (= Weapon.KnifeStabHitDelay × KnifeStats.StabDelay)
MACHADO_GOLPE_DUR, MACHADO_FORTE_DUR = 0.60, 0.90                # s (o jogo ocupa a arma 0,8 s na machadada e 1,6 s na forte: KnifeStats.Cooldown)
# As chaves: (t, braço, polo do cotovelo). O braço da machadada (a direita):
MACHADO_GOLPE = (
    (0.000, MACHADO_PARADO[0], MACHADO_PARADO[1]),
    (0.035, (0.432, 0.072, -0.158, -60.7, -8.0, -19.1), (0.75, 0.60, -0.25)),        # armada: a arma sai pelo alto, à direita; o cotovelo sobe
    (0.052, (0.347, 0.007, -0.325, -87.9, 12.3, -28.1), (0.90, 0.35, -0.20)),        # descendo: a cabeça entra pelo alto
    (MACHADO_CONTATO, (0.164, -0.258, -0.410, -85.8, 15.5, -29.9), (0.85, -0.45, -0.25)),   # o contato: a cabeça na mira, o fio para baixo e para a esquerda
    (0.095, (0.106, -0.435, -0.332, -75.1, 12.3, -30.5), (0.70, -0.70, -0.15)),      # segue, saindo por baixo
    (0.135, (0.172, -0.538, -0.212, -62.8, 1.2, -30.5), (0.60, -0.80, -0.10)),
    (0.180, (0.187, -0.517, -0.229, -58.6, -1.5, -28.5), (0.60, -0.80, -0.10)),      # a sobra
    (0.270, (0.276, -0.443, -0.220, -57.3, -1.2, -24.1), (0.60, -0.78, -0.15)),      # volta subindo pela direita
    (MACHADO_GOLPE_DUR, MACHADO_PARADO[0], MACHADO_PARADO[1]))
# a esquerda abre caminho: sobe um nada na armada (o tronco gira), desce e vai para fora enquanto a cabeça passa embaixo
MACHADO_GOLPE_ESQ = (
    (0.000, MACHADO_GUARDA[0], MACHADO_GUARDA[1]),
    (0.035, (-0.19, -0.19, -0.30, -55.0, 3.0, -22.0), MACHADO_GUARDA[1]),
    (0.090, (-0.29, -0.29, -0.22, -68.0, 20.0, -22.0), MACHADO_GUARDA[1]),
    (0.220, (-0.26, -0.26, -0.24, -60.0, 15.0, -22.0), MACHADO_GUARDA[1]),
    (MACHADO_GOLPE_DUR, MACHADO_GUARDA[0], MACHADO_GUARDA[1]))
# os ombros (olho, m, em relação ao descanso): o direito sobe e recua na armada e mergulha para a frente no golpe; o esquerdo
# faz o contrário, pouco
MACHADO_GOLPE_OMBROS = (((0.00, (0.0, 0.0, 0.0)), (0.035, (0.01, 0.02, 0.03)), (0.09, (-0.02, -0.04, -0.06)), (0.17, (-0.015, -0.03, -0.045)), (0.50, (0.0, 0.0, 0.0))),
                        ((0.00, (0.0, 0.0, 0.0)), (0.035, (-0.01, 0.0, -0.02)), (0.09, (0.01, -0.01, 0.02)), (0.40, (0.0, 0.0, 0.0))))
# A forte, de duas mãos: o braço direito (a esquerda vai no cabo, ``MACHADO_CABO``), e os dois ombros. O cotovelo direito
# para fora e para baixo, o esquerdo no espelho (``polo_esq``).
POLO_FORTE = (0.55, -0.83, 0.0)                 # o cotovelo direito para fora e para baixo; o esquerdo no espelho (``MACHADO_CABO['polo_esq']``)
MACHADO_FORTE = (
    (0.000, MACHADO_PARADO[0], MACHADO_PARADO[1]),
    (0.100, (0.072, -0.225, -0.344, -56.3, -26.5, -23.1), POLO_FORTE),      # a esquerda fechou no cabo, acima da direita; a arma de pé no meio
    (0.175, (0.062, 0.067, -0.318, -58.5, -25.7, -21.2), POLO_FORTE),       # subindo pelo meio: os punhos no alto da tela, o cabo saindo por cima
    (0.220, (0.064, 0.039, -0.279, -49.2, -25.2, -12.8), POLO_FORTE),       # lá em cima, a cabeça para trás; os antebraços num "Λ", a mira livre
    (0.270, (0.061, 0.050, -0.275, -44.0, -25.1, -5.8), POLO_FORTE),        # segura, armando mais um nada
    (0.300, (0.063, 0.070, -0.358, -51.4, -24.2, -7.6), POLO_FORTE),        # a descida: a cabeça passa por cima das mãos
    (MACHADO_CONTATO_FORTE, (0.072, -0.290, -0.398, -58.3, -25.7, -30.2), POLO_FORTE),    # o contato: a cabeça na mira, o fio para baixo
    (0.355, (0.099, -0.483, -0.338, -65.0, -25.9, -31.9), POLO_FORTE),      # segue e sai por baixo
    (0.420, (0.107, -0.573, -0.271, -75.8, -25.9, -32.7), POLO_FORTE),
    (0.500, (0.106, -0.548, -0.281, -72.1, -26.6, -32.1), POLO_FORTE),
    (0.600, (0.154, -0.460, -0.277, -59.8, -26.2, -30.8), POLO_FORTE),      # a esquerda solta; a direita volta subindo
    (MACHADO_FORTE_DUR, MACHADO_PARADO[0], MACHADO_PARADO[1]))
# os dois ombros (olho, m): sobem com a arma lá em cima e mergulham no contato (um golpe de cima para baixo com o corpo inteiro)
MACHADO_FORTE_OMBROS = ((0.00, (0.0, 0.0, 0.0)), (0.10, (0.0, 0.0, 0.0)), (0.175, (0.0, 0.03, 0.0)), (0.22, (0.0, 0.04, 0.0)), (0.27, (0.0, 0.045, 0.01)),
                        (0.30, (0.0, 0.01, -0.01)), (MACHADO_CONTATO_FORTE, (0.0, -0.03, -0.03)), (0.355, (0.0, -0.03, -0.03)), (0.42, (0.0, -0.02, -0.02)),
                        (0.50, (0.0, -0.02, -0.02)), (0.60, (0.0, -0.01, -0.01)), (MACHADO_FORTE_DUR, (0.0, 0.0, 0.0)))
# A esquerda no cabo: quando fecha nele e quando solta (s); quanto acima da direita (m, ao longo do cabo: as duas mãos
# encostadas, como num bastão); o giro dela em volta do cabo (graus: com 40°, os dois pulsos ficam no que um pulso faz em
# todo o golpe — com 0°, a esquerda chegava a 46° de desvio); quanto o ombro esquerdo vem para a direita, para cima e para
# a frente (olho, m) com as duas mãos no cabo (era 6 cm para a direita: trazia o cotovelo esquerdo para o meio da tela) e
# para onde o cotovelo esquerdo aponta.
MACHADO_CABO = dict(pega=0.10, solta=0.60, acima=0.085, rolo=40.0, ombro=(0.0, 0.02, -0.03), polo_esq=(-POLO_FORTE[0], POLO_FORTE[1], POLO_FORTE[2]))
MACHADO_SACAR = (
    (0.00, (0.379, -0.515, -0.074, -51.8, -5.3, 2.4), (0.60, -0.78, -0.15)),        # embaixo, à direita, fora da tela
    (0.20, (0.243, -0.316, -0.315, -57.8, -6.2, -19.4), (0.60, -0.78, -0.15)),      # subindo, a cabeça já na tela
    (0.33, MACHADO_PARADO[0], MACHADO_PARADO[1]))
MACHADO_SACAR_ESQ = ((0.00, (-0.26, -0.48, -0.20, -60.0, 7.0, -20.0), MACHADO_GUARDA[1]), (0.33, MACHADO_GUARDA[0], MACHADO_GUARDA[1]))
# inspecionar: o pulso dobra para um lado e para o outro (a flexão gira o machado em volta do cabo, de pé): primeiro a face
# da lâmina de frente para o olho, no meio da tela; depois o fio, apontando para longe
MACHADO_OLHAR = (
    (0.00, MACHADO_PARADO[0], MACHADO_PARADO[1]),
    (0.30, (0.110, -0.230, -0.400, -55.0, 34.0, -18.0), MACHADO_PARADO[1]),
    (0.55, (0.115, -0.225, -0.395, -53.0, 32.0, -19.0), MACHADO_PARADO[1]),
    (0.80, (0.150, -0.200, -0.400, -72.0, -28.0, -14.0), MACHADO_PARADO[1]),
    (1.00, (0.160, -0.190, -0.380, -70.0, -24.0, -18.0), MACHADO_PARADO[1]),
    (1.30, MACHADO_PARADO[0], MACHADO_PARADO[1]))


def machado(mov, ficha=None):
    """O machado: a pegada da faca, os gestos dele pelo braço (veja ``MACHADO_*``)."""
    id_ = 'machado'
    # o cabo dentro do punho fechado, ao longo do eixo do punho (a pegada da faca: ``lamina``); preso ao osso Bolt, parado nele
    FRENTE = np.array([0.0, -0.287, -0.958])
    na_mao = no_punho(FRENTE, -SOBE, (0.0, 0.0, -0.052), (0.0, -0.025, 0.038)) @ giro(roll=180)
    E, AR = abrir(id_, 'faca', na_mao=na_mao, osso='Bolt')
    E.torcer = True                                                       # o cotovelo só dobra e o antebraço gira com a mão (``posar``)
    M = Maos(AR); base = dict(AR.parado)
    # os dois ombros abaixo e atrás da câmera (o esquerdo também: o do rig fica em cima dela)
    OMBRO_D, OMBRO_E = np.array((0.22, -0.26, 0.06)), np.array((-0.22, -0.26, 0.06))
    por_ombro(E, base, 'r', *OMBRO_D); por_ombro(E, base, 'l', *OMBRO_E)
    dedos_r = M.fechada('r', 1.0); dedos_l = M.fechada('l', 0.55, indicador=0.45)
    AR.por_dedos(base, dedos_r); AR.por_dedos(base, dedos_l)
    for lado in 'rl': eixos_da_mao(E, lado, base)                        # a palma de cada mão, lida com os dedos fechados
    K = MACHADO_CABO
    H_cabo = mao_no_bastao(M, 'l', MEIO_DO_PUNHO + SOBE * K['acima'], -SOBE, rolo=K['rolo'])
    dedos_cabo = M.fechada('l', 1.0); Pi = np.linalg.inv(M.punho)
    CABECA = np.array([0.0, -0.025, 0.038]) + SOBE * reais.MACHADO['pega_abaixo']        # o olho da cabeça, no espaço da arma
    def corpo_com(dd=(0.0, 0.0, 0.0), de=(0.0, 0.0, 0.0), polo_d=MACHADO_PARADO[1], polo_e=MACHADO_GUARDA[1]):
        """A pose de base com os ombros deslocados (olho, m) e os cotovelos apontando para os polos."""
        c = dict(base); por_ombro(E, c, 'r', *(OMBRO_D + np.asarray(dd))); por_ombro(E, c, 'l', *(OMBRO_E + np.asarray(de)))
        return com_cotovelo(E, com_cotovelo(E, c, 'r', polo_d), 'l', polo_e)
    def braco(chaves):
        """As chaves (t, braço, polo) -> t -> (braço, polo), passando por elas sem parar (``Curva``)."""
        cb = Curva(*[(t, tuple(b)) for t, b, _ in chaves]); cp = Curva(*[(t, tuple(p)) for t, _, p in chaves])
        def f(t): p = cp(t); return cb(t), p / np.linalg.norm(p)
        return f
    def arma(corpo, b): return mao_pelo_pulso(E, corpo, 'r', b[:3], *b[3:]) @ Pi
    def esquerda(corpo, b): return mao_pelo_pulso(E, corpo, 'l', b[:3], *b[3:])
    def quadro(G, L, corpo, cam=(0.0, 0.0, 0.0), dedos_esq=None):
        # sem ``braco``: o braço já vem certo da chave (``antebraco_pela_mao`` só o tiraria do lugar)
        return dict(G=G, pega={'r': M.punho}, livre={'l': L}, dedos={'r': dedos_r, 'l': dedos_l if dedos_esq is None else dedos_esq}, cam=tuple(cam), corpo=corpo)
    def cabeca(G): return (E.R2O @ G @ ARMA @ np.append(CABECA, 1.0))[:3]
    corpo0 = corpo_com(); G0 = arma(corpo0, MACHADO_PARADO[0]); L0 = esquerda(corpo0, MACHADO_GUARDA[0])
    feitos = {}
    # parado e andar: a pose parada com a respiração e o passo do AR-15 (no espaço da arma), nas duas mãos juntas
    def laco(nome, dur, forca, cam):
        k = mov.duracao(nome) / dur
        def q(t):
            D = G0 @ mov.arma(nome, t * k, forca) @ np.linalg.inv(G0)
            return quadro(D @ G0, D @ L0, corpo0, mov.camera(nome, t * k, cam))
        feitos[nome] = construir(E, nome, dur, q, base)
    laco('parado', 2.3, 1.1, 0.6); laco('andar', 0.72, 2.0, 0.6)
    def gesto(nome, dur, direita, esquerda_, cam, ombros=None):
        cd, ce = braco(direita), braco(esquerda_); od, oe = (Curva(*c) for c in ombros) if ombros else (lambda t: (0.0, 0.0, 0.0),) * 2
        def q(t):
            bd, pd = cd(t); be, pe = ce(t); corpo = corpo_com(od(t), oe(t), pd, pe)
            return quadro(arma(corpo, bd), esquerda(corpo, be), corpo, cam(t))
        feitos[nome] = construir(E, nome, dur, q, base)
        for t, _, _ in direita:
            bd, pd = cd(t); print(f"  {id_}.{nome} {t:.3f} s: a cabeça em {tuple(round(float(v), 3) for v in cabeca(arma(corpo_com(polo_d=pd), bd)))} (olho, m)")
    # a machadada: a câmera encolhe um nada na armada (o corpo se arma) e leva um tranco no contato, para baixo e para o
    # lado do golpe; os ombros vão com o golpe
    def cam_golpe(t):
        arma_ = suave(t / 0.03) * (1 - suave((t - 0.035) / 0.03)); k = mola(t - MACHADO_CONTATO, 5.0, 0.45)
        return (1.0 * arma_ - 2.2 * k, 1.4 * k, 1.1 * k - 0.6 * arma_)
    gesto('golpe', MACHADO_GOLPE_DUR, MACHADO_GOLPE, MACHADO_GOLPE_ESQ, cam_golpe, MACHADO_GOLPE_OMBROS)
    # a forte, de duas mãos: a esquerda vai da guarda ao cabo, fica nele e volta; o ombro esquerdo vem junto; a câmera sobe
    # na armada, treme um nada segurando a arma lá em cima e leva o tranco maior no contato
    cd = braco(MACHADO_FORTE); co = Curva(*MACHADO_FORTE_OMBROS); fim_solta = MACHADO_FORTE_DUR - 0.12
    def forte(t):
        if t < K['pega']: u = suave(t / K['pega'])
        elif t < K['solta']: u = 1.0
        else: u = 1.0 - suave((t - K['solta']) / (fim_solta - K['solta']))
        bd, pd = cd(t); pe = np.asarray(MACHADO_GUARDA[1]) * (1 - u) + np.asarray(K['polo_esq']) * u; o = np.asarray(co(t))
        corpo = corpo_com(o, o + np.asarray(K['ombro']) * u, pd, pe / np.linalg.norm(pe))
        G = arma(corpo, bd); no_cabo = G @ H_cabo; guarda = esquerda(corpo, MACHADO_GUARDA[0])
        L = no_cabo if u >= 1.0 else (guarda if u <= 0.0 else entre(guarda, no_cabo, u))
        sobe = suave((t - 0.13) / 0.14) * (1 - suave((t - 0.275) / 0.04)); treme = 0.3 * np.sin(2 * np.pi * 18 * t) * (0.255 <= t <= 0.285)
        k = mola(t - MACHADO_CONTATO_FORTE, 4.5, 0.45)
        cam = (2.0 * sobe + treme - 2.0 * k, 0.5 * k, 0.6 * k - 0.3 * sobe)
        return quadro(G, L, corpo, cam, misturar_dedos(dedos_l, dedos_cabo, u))
    feitos['estocada'] = construir(E, 'estocada', MACHADO_FORTE_DUR, forte, base)
    for t, _, _ in MACHADO_FORTE:
        bd, pd = cd(t); print(f"  {id_}.estocada {t:.3f} s: a cabeça em {tuple(round(float(v), 3) for v in cabeca(arma(corpo_com(polo_d=pd), bd)))} (olho, m)")
    ks = mov.duracao('sacar') / 0.33
    gesto('sacar', 0.33, MACHADO_SACAR, MACHADO_SACAR_ESQ, lambda t: mov.camera('sacar', t * ks, 0.6))
    gesto('inspecionar', 1.30, MACHADO_OLHAR, ((0.0, MACHADO_GUARDA[0], MACHADO_GUARDA[1]), (1.30, MACHADO_GUARDA[0], MACHADO_GUARDA[1])), lambda t: (0.0, 0.0, 0.0))
    for nome, falta in feitos.items(): print(f"  {id_}.{nome}: {E.duracao(nome):.2f} s, alcance que faltou {falta * 10:.1f} mm")
    anim = clipes_da_ficha(E, feitos)
    anim['golpe']['contato'] = MACHADO_CONTATO
    anim['estocada']['contato'] = MACHADO_CONTATO_FORTE
    anim['estocada']['cabo'] = [K['pega'], K['solta']]        # a terceira pessoa põe a esquerda no cabo neste trecho (mao_manny_anim)
    # o "cano" da ficha é a cabeça do machado na pose parada (olho, m): é por ele que a terceira pessoa sabe para onde o cabo
    # aponta (``eixos_arma``) e põe a cabeça para cima na guarda
    entrada = dict(chave=id_, armas=[id_], arquivo=f'res://src/assets/armas/fp/{id_}.glb', ajuste=[0.0, 0.0, 0.0], fiel=True, fov=63.09, animacoes=anim,
                   cano=[round(float(v), 4) for v in cabeca(G0)])
    fechar(E, ficha, entrada)
    return E.path


def lamina(id_, mov, ficha=None):
    """
    A faca: todo o movimento da animação de faca que o Jhon trouxe ("knife animated", DJMaesen; 19/11: "pode colocar
    as outras animações da faca como referência, todos os movimentos"). ``dados/faca_movimento.npz`` guarda, quadro a
    quadro e no espaço do olho, a faca, os pulsos, os cotovelos e a base dos dedos dos dois braços do arquivo.

    - a mão direita segue o pulso direito do arquivo; a faca segue a faca do arquivo, presa à mão no osso ``Bolt``
      (no giro de inspecionar ela anda na mão, como no arquivo);
    - a mão esquerda segue o pulso esquerdo do arquivo (a orientação vem da base dos dedos: o eixo dos dedos e a
      linha do indicador ao mindinho);
    - o braço é recalculado e se ajeita à mão: o pulso não quebra (``antebraco_pela_mao``).

    Clipes, da linha do tempo do arquivo (30 quadros/s): parado (quadros 1–40, vai e volta), golpe (a estocada, 42–62),
    golpe2 (o corte de lado, 62–82), inspecionar (o giro da faca, 83–121) e sacar (126–136). Os golpes tocam 1,6 vez
    mais rápido ("o ataque de faca deve ser animação rápida"). O andar é o parado com o passo da referência do AR-15.
    """
    # a lâmina sai do punho fechado; a faca presa ao osso Bolt (filho do Grip), que a deixa andar na mão
    FRENTE = np.array([0.0, -0.287, -0.958])
    na_mao = no_punho(FRENTE, -SOBE, (0.0, 0.0, -0.052), (0.0, -0.025, 0.038)) @ giro(roll=180)
    E, AR = abrir(id_, 'faca', na_mao=na_mao, osso='Bolt')
    M = Maos(AR); base = dict(AR.parado); por_ombro(E, base, 'r', 0.22, -0.26, 0.06)
    dedos_r = M.fechada('r', 1.0); dedos_l = M.fechada('l', 0.55, indicador=0.45)
    AR.por_dedos(base, dedos_r); AR.por_dedos(base, dedos_l)

    mv = np.load(os.path.join(reais.DADOS, 'faca_movimento.npz'))
    LARGO, PERTO = 1.30, 0.68            # a câmera deste conjunto é mais aberta (63° contra 50,5°); a faca é 68% da do arquivo
    def no_tempo(nome, t):
        """A 4×4 de um nó do arquivo no instante t, no olho do jogo: rotação pura, posição levada à nossa câmera."""
        W = mv[nome].astype(float); x = min(max(t * 60.0, 0.0), len(W) - 1.001); k = int(x); w = W[k] * (1 - (x - k)) + W[k + 1] * (x - k)
        U, _, Vt = np.linalg.svd(w[:3, :3]); m = np.eye(4); m[:3, :3] = U @ Vt
        m[:3, 3] = (w[0, 3] * LARGO * PERTO, (w[1, 3] + 0.04) * LARGO * PERTO, w[2, 3] * PERTO); return m
    def ponto(nome, t): return no_tempo(nome, t)[:3, 3]
    CM = np.diag([0.01, 0.01, 0.01, 1.0])
    def na_raiz(F): return E.O2R @ F @ CM                                  # uma pose do olho (m) para a raiz (cm)

    # a faca do arquivo -> o osso da arma que a põe lá (a malha da faca do jogo, 68% do tamanho)
    K = np.eye(4); K[:3, :3] = np.array([[0, -1, 0], [1, 0, 0], [0, 0, 1.0]]) * 0.0068; K[:3, 3] = (0.0, 0.0, -0.0112)
    AKi = np.linalg.inv(ARMA @ na_mao @ K)
    def arma_da_faca(t):
        T = no_tempo('faca', t).copy(); T[:3, :3] = T[:3, :3] * 0.0068; return E.O2R @ T @ AKi
    # a mão direita: o pulso do arquivo, com a pegada que põe a faca exatamente onde ela está no primeiro quadro
    Qr = np.linalg.inv(na_raiz(no_tempo('R_wrist', 0.0))) @ arma_da_faca(0.0) @ M.punho
    # a mão esquerda: o referencial da base dos dedos, no arquivo e no manequim
    def referencial(o, m, i, p):
        x = (m - o) / np.linalg.norm(m - o); y = i - p; z = np.cross(x, y); z /= np.linalg.norm(z); y = np.cross(z, x)
        F = np.eye(4); F[:3, :3] = np.c_[x, y, z]; F[:3, 3] = o; return F
    Wb = lambda n: E.mundo(base, E.N(n))
    Fm = referencial(Wb('hand_l')[:3, 3], Wb('middle_01_l')[:3, 3], Wb('index_01_l')[:3, 3], Wb('pinky_01_l')[:3, 3])
    Hl0 = Wb('hand_l'); Rm = np.eye(4); Rm[:3, :3] = rot(Hl0); Rm[:3, 3] = Hl0[:3, 3]
    Ql = np.linalg.inv(Fm) @ Rm
    def mao_esquerda(t):
        Fs = referencial(*(ponto(f'L_{n}', t) for n in ('wrist', 'middle1', 'point1', 'pink1')))
        F = na_raiz(Fs); F[:3, :3] = rot(F); return F @ Ql
    Grip = trs(*base[E.N('Grip')]); Gi = np.linalg.inv(Grip)
    def quadro(t, cam=(0.0, 0.0, 0.0), D=None, so_direita=False):
        G = na_raiz(no_tempo('R_wrist', t)) @ Qr @ np.linalg.inv(M.punho)
        L = mao_esquerda(t)
        if D is not None: G, L = D @ G, (L if so_direita else D @ L)
        faca_d = Gi @ np.linalg.inv(G) @ (arma_da_faca(t) if D is None else D @ arma_da_faca(t)) @ Grip
        return dict(G=G, pega={'r': M.punho}, livre={'l': L}, braco=('r', 'l'), dedos={'r': dedos_r, 'l': dedos_l}, pecas={'Bolt': faca_d}, cam=cam)

    feitos = {}
    def trecho(nome, de, ate, ritmo=1.0, cam=None, vai_e_volta=False):
        dur = (ate - de) / ritmo * (2 if vai_e_volta else 1)
        def q(t):
            u = t * ritmo
            if vai_e_volta and u > ate - de: u = 2 * (ate - de) - u
            return quadro(de + u, cam(t) if cam else (0.0, 0.0, 0.0))
        feitos[nome] = construir(E, nome, dur, q, base)
    q = lambda f: (f - 1) / 30.0                                          # quadro do arquivo -> segundos
    trecho('parado', q(1), q(40), vai_e_volta=True)
    RITMO = 1.8                                                           # 19/11, jogando: "um pouco mais rápido" (era 1,6)
    trecho('golpe', q(42), q(62), RITMO, lambda t: (1.4 * mola(t - 0.125, 5.5, 0.5), -0.6 * mola(t - 0.12, 5, 0.5), -0.4 * mola(t - 0.12, 5, 0.5)))
    trecho('golpe2', q(62), q(82), RITMO, lambda t: (-1.0 * mola(t - 0.105, 5, 0.5), 2.2 * mola(t - 0.1, 4.5, 0.55), 1.3 * mola(t - 0.1, 4.5, 0.55)))
    # O arquivo só tem esses dois golpes; o Jhon quer quatro, passando um a um (19/11). Os outros dois são os mesmos com a
    # mão direita (e a faca) girada em torno de um eixo do olho, em sino — começam e acabam na pose parada, como os
    # originais: golpe3, o corte deitado (quase na horizontal); golpe4, a estocada alta, com a lâmina de lado.
    def girado(nome, de, ate, cam, graus, centro=(0.06, -0.10, -0.30)):
        dur = (ate - de) / RITMO
        def q_(t):
            w = suave(t / (0.22 * dur)) * (1 - suave((t - 0.62 * dur) / (0.38 * dur)))
            D = rigida(E.O2R @ em_torno(np.array(centro), giro(pitch=graus[0] * w, yaw=graus[1] * w, roll=graus[2] * w)) @ E.R2O)
            return quadro(de + t * RITMO, cam(t), D, so_direita=True)
        feitos[nome] = construir(E, nome, dur, q_, base)
    G3, G4 = (0.0, 0.0, 28.0), (10.0, -6.0, -28.0)                     # pitch, yaw, roll (graus) de cada variante
    girado('golpe3', q(62), q(82), lambda t: (-0.4 * mola(t - 0.1, 5, 0.5), 2.4 * mola(t - 0.09, 4.5, 0.55), 0.6 * mola(t - 0.09, 4.5, 0.55)), G3)
    girado('golpe4', q(42), q(62), lambda t: (1.8 * mola(t - 0.11, 5.5, 0.5), -0.3 * mola(t - 0.11, 5, 0.5), -0.8 * mola(t - 0.11, 5, 0.5)), G4)
    trecho('inspecionar', q(83), q(121))
    trecho('sacar', q(126), q(136), cam=lambda t: mov.camera('sacar', t * mov.duracao('sacar') / (q(136) - q(126)), 0.6))
    # o andar: a pose parada com o passo da referência (as duas mãos vão juntas com a arma)
    ka = mov.duracao('andar') / 0.72; G0 = quadro(0.0)['G']
    feitos['andar'] = construir(E, 'andar', 0.72, lambda t: quadro(0.0, mov.camera('andar', t * ka, 0.6), G0 @ mov.arma('andar', t * ka, 2.2) @ np.linalg.inv(G0)), base)

    for nome, falta in feitos.items(): print(f"  {id_}.{nome}: {E.duracao(nome):.2f} s, alcance que faltou {falta * 10:.1f} mm")
    anim = clipes_da_ficha(E, feitos); anim['golpe']['contato'] = round(q(48) - q(42), 4) / RITMO; anim['golpe2']['contato'] = round((q(67) - q(62)) / RITMO, 4)
    anim['golpe']['contato'] = round(anim['golpe']['contato'], 4); anim['golpe3']['contato'] = anim['golpe2']['contato']; anim['golpe4']['contato'] = anim['golpe']['contato']
    # A estocada (o ataque secundário da faca, botão direito; Jhon, 24/11: "vamos pegar somente o primeiro trecho da
    # animação [do inspecionar], que é a empunhalada para frente, sem a outra parte do giro da faca"): os quadros 83–102
    # do arquivo, a mão sobe, crava para a frente e volta à pose parada (no quadro 102 ela é a do 83). O dano sai no
    # quadro 89 (0,2 s), quando a lâmina chega à frente.
    anim['estocada'] = dict(clipe=anim['inspecionar']['clipe'], de=anim['inspecionar']['de'],
                            ate=round(anim['inspecionar']['de'] + (q(102) - q(83)), 4), contato=round(q(89) - q(83), 4))
    entrada = dict(chave=id_, armas=[id_], arquivo=f'res://src/assets/armas/fp/{id_}.glb', ajuste=[0.0, 0.0, 0.0], fiel=True, fov=63.09, animacoes=anim, cano=boca(E, (0.0, 0.2, -0.05)))
    fechar(E, ficha, entrada)
    return E.path


# ---------------------------------------------------------------- a granada
# o tamanho: 1 = o real, bola de 6 cm; era 1,18 (Jhon, 23/11: "granada está muito pequena, pode aumentar mais um pouco")
GRANADA = dict(centro=(-0.015, -0.070, 0.050), tamanho=float(os.environ.get('GRANADA_TAM', 1.40)))          # onde a bola fica na mão antes de encostar (arma, m); o tamanho
GRANADA_LUGAR = (0.105, -0.090, -0.30, 10.0, 55.0, 5.0)               # a mão parada: x, y, z do punho no olho (m); pitch, yaw, roll (graus)
GRANADA_PRES = (0.045, -0.035, -0.33, 55.0, 60.0, 70.0)               # a granada apresentada à mão esquerda: deitada na mão, a argola virada para a esquerda e para baixo
# o braço do arremesso, pelo pulso (``mao_pelo_braco``): x, y, z do pulso no olho (m); o giro da mão em torno do antebraço (2 valores somados) e a dobra do pulso para a palma (graus)
# armado: a mão ao lado da cabeça, alta e para trás (Jhon, 20/11: "a mão da granada deve ir mais alta e mais para trás da
# câmera"); era (0,21, −0,03, −0,215): o pulso 3 cm abaixo do olho e a 21 cm à frente. Agora 3,5 cm acima e a 16,5 cm:
# a granada fica no canto de cima da tela, metade para fora. Em 23/11 mais (Jhon: "pode ir mais para trás da câmera
# ao armar, quase não mostrando nada, e um pouco para cima"): o pulso 5 cm acima do olho e a 11 cm à frente — fora da
# tela; da granada aparece só um pedaço no canto.
GRANADA_ATRAS = (0.215, 0.05, -0.11, 0.0, -18.0, 0.0)
# Com 'meio', x, y, z são do **meio da granada** (não do pulso): é ele que tem de passar pela linha da cruz.
# A granada sai **do meio da mão, na linha da cruz, indo para ela** (Jhon, 19/11, jogando: "a granada tem que ser lançada
# no meio da linha da mão, na direção exata do crosshair"). Antes a mão soltava 11 cm à direita da cruz, cortando a tela
# em diagonal (22° para o lado), e a granada de verdade convergia para a cruz no voo: parecia sair de lado, por cima da
# mão. Agora a mão vem de trás, entra na linha da cruz **antes** de soltar, solta com a granada em cima dela (um pouco
# acima da cruz, para não a tapar) e ainda acompanha o lance para a frente antes de cair.
GRANADA_ARCO = ((0.045, (0.22, 0.085, -0.05, 0.0, -26.0, -8.0)),      # recua um nada, o pulso arma para trás
                (0.085, (0.010, 0.066, -0.39, 0.0, -6.0, 0.0), 'meio'),      # já na linha da cruz, indo para a frente
                (0.11, (0.0, 0.072, -0.55, 0.0, 6.0, 4.0), 'meio'),   # solta aqui (SOLTA): em cima da linha da cruz
                (0.145, (-0.002, 0.060, -0.615, 0.0, 20.0, 22.0), 'meio'),   # a mão acompanha o lance
                # o pulso termina o chicote dobrando para a frente, de leve (Jhon, 20/11: "um leve movimento do pulso dobrando para
                # frente ao arremessar, no final da animação") — eram 20° e 28°, e voltava a 12° e 16° logo depois
                (0.22, (-0.012, -0.045, -0.59, 0.0, 27.0, 33.0), 'meio'),    # o pulso termina o chicote e a mão cai
                (0.36, (0.03, -0.26, -0.40, 0.0, 22.0, 27.0)),
                (0.55, (0.10, -0.50, -0.22, 0.0, 4.0, 8.0)))
GRANADA_SOLTA = 0.11


def choque(mov, ficha=None):
    """
    A granada (V40). A peça, como veio (``reais.por_osso``): a bola com a espoleta em cima; a **alavanca**, que passa
    por cima da espoleta e desce por um lado da bola; o **pino**, que atravessa a espoleta; e a **argola** (a alça do
    pino, um aro de 6 cm), pendurada na cabeça do pino, do lado oposto ao da alavanca.

    Na mão direita (Jhon, 19/11: "o gatilho dela tá entrando dentro da mão"; "nada pode atravessar os armamentos, mas
    deve encostar sempre"): em pé, a alavanca para trás — na forquilha entre o polegar e o indicador, que é onde a mão
    a aperta —, a argola para a esquerda, à mão para a outra mão. A mão não é a do punho de arma: fecha em volta da
    bola, dedo por dedo, até encostar (``pegada.pegar``). Tudo o que encosta é medido na pele das mãos do jogo, e o
    que sai aqui impresso é essa medida.
    """
    import pegada, pickle
    id_ = 'choque'; TAM = GRANADA['tamanho']; MEIO = np.array([-0.005, -0.010, 0.0])       # o meio da bola, na peça
    def esc(p): return MEIO + (np.asarray(p, float) - MEIO) * TAM          # a peça é maior que a real na primeira pessoa ("ficou meio pequena")
    O = {n: esc(t) for n, t in reais.por_osso(id_).items()}; al = O['handle'].reshape(-1, 3)
    # a argola encolhida em volta do olhal, como a da malha nova (formas_mao.ARGOLA): é por ela que o dedo puxa
    import formas_mao; OLHAL_F = esc(formas_mao.OLHAL); PIN0 = O['pinmove']
    def encolher(p): return OLHAL_F + (np.asarray(p, float) - OLHAL_F) * formas_mao.ARGOLA
    O['pinmove'] = encolher(PIN0)
    solido = pegada.Solido(O['grenade'], al[al[:, 1] > esc((0, 0.034, 0))[1]], al[al[:, 1] <= esc((0, 0.036, 0))[1]])      # a bola e a espoleta; a alavanca: o topo e a descida
    OLHAL = esc((0.011, 0.030, 0.015)); EZ = np.array([0.0, 0.0, 1.0])    # a cabeça do pino, onde a argola gira; o eixo do pino
    AR0 = Esqueleto(FONTE); M0 = Maos(AR0); pele = pegada.Pele()
    memo = os.environ.get('GR_MEMO')                                       # (para afinar o gesto sem refazer a pegada a cada vez)
    if memo and os.path.exists(memo) and pickle.load(open(memo, 'rb'))[0] == GRANADA: _, na_mao, dedos_bola, medidas = pickle.load(open(memo, 'rb'))
    else:
        # (a faixa dos dedos abre mais que a padrão: com a bola de 1,40 o polegar fechado no mínimo de antes a atravessava)
        na_mao, dedos_bola, medidas = pegada.pegar(AR0, dict(AR0.parado), 'r', solido, no_punho(SOBE, (-1.0, 0.0, 0.0), MEIO, GRANADA['centro']), M0.aberta('r'), M0.fechada('r', 1.0), pele=pele, faixa=(-1.0, 1.2))
        if memo: pickle.dump((GRANADA, na_mao, dedos_bola, medidas), open(memo, 'wb'))
    print(f"  {id_}: a mão direita na granada — a pele fica a {medidas['mm']} mm dela (0 = encostada; negativo = atravessando)")
    na_mao_i = np.linalg.inv(na_mao)
    def Mg(G): return G @ ARMA @ na_mao                                    # da peça (m) para a raiz (cm)
    def pontos(tri):                                                      # os vértices e os meios das arestas
        t = tri.reshape(-1, 3, 3); return np.vstack([t.reshape(-1, 3), (t[:, 0] + t[:, 1]) / 2, (t[:, 1] + t[:, 2]) / 2, (t[:, 2] + t[:, 0]) / 2])
    lado_de = lambda l: np.array([n.endswith('_' + l) and n.startswith(('hand',) + pegada.FALANGES) for n in pele.dono])
    mao_r, mao_l = lado_de('r'), lado_de('l'); braco_de = lambda l: np.array([n.endswith('_' + l) for n in pele.dono]); todo_r, todo_l = braco_de('r'), braco_de('l')
    def fora_de(pts, tri):                                                # como ``fora_da_malha``, mas longe da pele o sinal não vale (a malha é aberta no ombro)
        d = pegada.fora_da_malha(pts, tri); return np.where(d < -0.012, -d, d)
    def pele_na_peca(esq, pose): return pele.em(esq, pose, np.linalg.inv(Mg(esq.arma_de(pose))))        # toda a pele, no espaço da peça (m)

    # a argola: gira na cabeça do pino. Como veio, cola na bola (ficaria dentro dos dedos); abre até pousar por fora deles
    segura = dict(AR0.parado); AR0.por_dedos(segura, dedos_bola); Pr = pele_na_peca(AR0, segura); tri_r = pele.triangulos(Pr, todo_r); aro = pontos(O['pinmove'])
    def folga_aro(graus):
        q = aro @ giro(pitch=graus)[:3, :3].T; q = q + OLHAL - giro(pitch=graus)[:3, :3] @ OLHAL
        return min(solido.fora(q).min(), fora_de(q, tri_r).min())
    ABRE_G = next((-g for g in np.arange(10.0, 91.0, 2.0) if folga_aro(-g) > 0.0008), -90.0); ABRE = em_torno(OLHAL, giro(pitch=ABRE_G))
    print(f"  {id_}: a argola abre {-ABRE_G:.0f}° e pousa a {folga_aro(ABRE_G) * 1000:.1f} mm dos dedos")
    def separar(pecas):                                                   # o tamanho; e o pino e a argola são peças (e ossos) diferentes
        out = []
        for a, no, m in pecas:
            m = dict(m, pos=esc(m['pos']))
            if no != 'Pino': out.append((a, no, m)); continue
            e_argola = np.array([np.abs(PIN0.reshape(-1, 9) - x.reshape(9)).sum(1).min() < 1e-6 for x in m['pos']])
            out.append((a, 'Pino', {k: v[~e_argola] for k, v in m.items()}))
            arg = {k: v[e_argola] for k, v in m.items()}; arg['pos'] = encolher(arg['pos'])
            out.append((a, 'Argola', levar(arg, ABRE)))
        return out
    E, AR = abrir(id_, 'granada', na_mao=na_mao, osso={'': 'Bolt', 'Pino': 'Trigger', 'Argola': 'Magazine'}, antes=separar)   # o corpo voa pelo osso Bolt; o pino sai pelo Trigger; a argola balança no Magazine
    # Onde a malha nova (formas_mao, no espaço da peça, tamanho real) vai em cada osso (peles._forma_nova): a conta que
    # leva a peça daqui ao conjunto — o tamanho, a mão e, na argola, a abertura. Era um número medido uma vez
    # (dados/na_mao.json) e ficava velho quando o tamanho ou a pegada mudavam.
    Bg, _ = E.ligacao('ik_hand_gun'); Mm = Bg @ ARMA; S = np.eye(4); S[:3, :3] *= TAM; S[:3, 3] = MEIO * (1 - TAM)
    caminho_nm = os.path.join(AQUI, 'dados', 'na_mao.json'); nm = json.load(open(caminho_nm, encoding='utf-8'))
    def m34(X): return [[round(float(x), 6) for x in linha] for linha in X[:3]]
    nm['choque']['ossos'] = [dict(osso='Bolt', matriz=m34(Mm @ na_mao @ S)), dict(osso='Trigger', matriz=m34(Mm @ na_mao @ S)),
                             dict(osso='Magazine', matriz=m34(Mm @ na_mao @ ABRE @ S))]
    json.dump(nm, open(caminho_nm, 'w', encoding='utf-8'), indent=1, ensure_ascii=False); open(caminho_nm, 'a', encoding='utf-8').write('\n')
    M = Maos(AR); base = dict(AR.parado); fechada = dedos_bola; aberta = M.aberta('r'); AR.por_dedos(base, fechada); por_ombro(E, base, 'r', 0.22, -0.26, 0.06)

    # parada: a mão virada para dentro, para a granada, a alavanca e a argola aparecerem (antes só se via o dorso da mão)
    LUGAR = np.array(GRANADA_LUGAR, float)
    def lugar(v): return arma_no_olho(E, *v)
    so_r = {'r': M.punho}; Gp = com_pulso(E, lugar(LUGAR), so_r, base)
    escondida = no_olho(E, -0.24, -0.44, 0.0, pitch=-30)
    pose = dict(pega=so_r, livre={'l': escondida}, pulso=('r',))
    feitos = comuns(E, mov, Gp, pose, base, dict(parado=2.2, andar=0.72, sacar=0.36), dict(parado=1.6, andar=2.2), cam=0.6)
    def peca(X): return da_arma(na_mao @ X @ na_mao_i)                     # um movimento dado na peça (m) -> no osso da arma
    LONGE_DAQUI = peca(mover(0.0, -30.0, 0.0)); sem = {'Trigger': LONGE_DAQUI, 'Magazine': LONGE_DAQUI}        # o pino e a argola depois de arrancados: fora da tela

    # ---- o braço do arremesso: a mão sai do braço, em linha com o antebraço (Jhon, 19/11: "punho de lançamento torto")
    def braco_r(v):
        """v = (x, y, z do pulso no olho; giro da mão em torno do antebraço; dobra do pulso, 2 eixos) -> a arma (raiz)."""
        return mao_pelo_braco(E, base, 'r', v[:3], rolo=v[3], dobra=(v[4], v[5])) @ np.linalg.inv(M.punho)
    ATRAS = np.array(GRANADA_ATRAS, float); G_ATRAS = braco_r(ATRAS)

    # ---- a argola e o pino (Jhon, 19/11: "ele deve puxar o gatilho da granada com os dedos, ele tem uma alça")
    # A argola gira no olhal do pino e o pino corre no furo da espoleta (o eixo z da peça). O indicador esquerdo entra
    # na argola e puxa: primeiro a argola vira para o dedo (a folga), depois arrasta o pino pelo furo — é a conta de
    # uma biela: o olhal fica no eixo do pino, a LEFF do dedo — e, quando o pino sai (CURSO_PINO), os dois vão embora
    # pendurados no dedo.
    Pa = O['pinmove'].reshape(-1, 3) @ ABRE[:3, :3].T + ABRE[:3, 3]; aro_aberto = pontos(Pa)
    ponta = Pa[np.argsort(np.linalg.norm(Pa - OLHAL, axis=1))[-12:]].mean(0); LR = np.linalg.norm(ponta - OLHAL); r0 = (ponta - OLHAL) / LR
    CURSO_PINO = 0.030 * TAM; EX = np.array([1.0, 0.0, 0.0])
    def normal(r): n = np.cross(EX, r); return n / np.linalg.norm(n)       # a normal do aro: por onde o dedo passa
    PUXAO = np.array([0.0, -0.30, 1.0]); PUXAO /= np.linalg.norm(PUXAO)   # para onde o dedo puxa (na peça): pelo eixo do pino, um pouco para baixo
    def X_pino(s): return mover(0.0, 0.0, s)
    def X_argola(s, d):
        R = np.eye(4); R[:3, :3] = arco(r0, d); return mover(0.0, 0.0, s) @ em_torno(OLHAL, R)

    # A mão esquerda: fechada, o indicador esticado. Ele entra no aro de ponta, pelo eixo do aro, até a dobra da ponta; do
    # punho para trás nada chega ao plano do aro. (Em gancho, com o punho ao lado, o polegar e o médio cruzavam o arame.)
    dedos_gancho = M.fechada('l', 1.0, indicador=0.0); solta_ = M.aberta('l'); RETO = 0.45
    for i in dedos_gancho:
        if 'index' in E.nome[i]: dedos_gancho[i] = (dedos_gancho[i][0], slerp(solta_[i][1], dedos_gancho[i][1], RETO))
    prova = dict(base); AR.por_dedos(prova, dedos_gancho); Whi = np.linalg.inv(E.mundo(prova, E.N('hand_l')))
    j2, j3 = ((Whi @ E.mundo(prova, E.N(f'index_0{k}_l')))[:3, 3] for k in (2, 3)); f_h = (j3 - j2) / np.linalg.norm(j3 - j2); k_h = j3
    def eixos(a, b):
        e1 = a / np.linalg.norm(a); e2 = b - (b @ e1) * e1; e2 /= np.linalg.norm(e2); return np.c_[e1, e2, np.cross(e1, e2)]
    Fh = eixos(f_h, -k_h)
    def gancho(K, n, r):
        """A mão esquerda (raiz) com a ponta do indicador em K, a falange ao longo de n e a palma para o lado r (o do puxão)."""
        R = eixos(n, r) @ Fh.T; H = np.eye(4); H[:3, :3] = R; H[:3, 3] = K - R @ k_h; return H

    # ---- armar (Jhon, 19/11: "foque na granada para deixar ela mais fluida combinando movimentos")
    # Um gesto só, sem paradas (``Curva``): enquanto a direita traz a granada para o meio e vira a argola para a
    # esquerda, a esquerda já vem subindo; o dedo levanta a argola e entra nela, as duas mãos se afastam — a esquerda
    # puxa, a direita empurra e, no estalo do pino, dá um tranco — e a direita continua o mesmo arco até lá atrás, ao
    # lado da cabeça, enquanto a esquerda sai por baixo com o pino pendurado no dedo.
    DUR, T_GANCHO, T_PUXA = 0.64, 0.19, 0.205
    T_EIXO = T_GANCHO - 0.09                                              # daqui até entrar, o dedo já está alinhado com o aro e só avança pelo eixo dele
    PRES = np.array(GRANADA_PRES, float); SAIDA = no_olho(E, -0.36, -0.48, -0.26, pitch=-30)
    puxa = Curva((0, 0.0), (T_PUXA, 0.0), (T_PUXA + 0.03, 0.010), (T_PUXA + 0.09, 0.070), (T_PUXA + 0.20, 0.17))
    def gesto(levanta, leff):
        """O armar com a argola levantada ``levanta`` graus pelo dedo e a ponta do dedo a ``leff`` do olhal."""
        r1 = giro(pitch=-levanta)[:3, :3] @ r0; K1 = OLHAL + r1 * leff
        def biela(K):
            v = K - OLHAL; b = float(v @ EZ); c = float(v @ v) - leff ** 2
            s = 0.0 if c <= 1e-12 else max(0.0, b - np.sqrt(max(b * b - c, 0.0)))
            d = v - s * EZ; return s, d / np.linalg.norm(d)
        def aro_em(t):                                                    # (quanto o pino saiu, para onde a argola aponta, onde está a ponta do dedo, quanto falta o dedo girar): na peça
            if t < T_GANCHO:
                # o dedo vem de ponta pelo eixo do aro, 3 mm para dentro do arame; no fim corre para fora e o arame assenta nele
                # (a argola levanta a partir de 0,08 s antes: com a bola de 1,40 e a argola menor, levantando só nos últimos
                # 0,05 s a mão esquerda chegava antes dela e encostava na direita)
                w = suave((t - (T_GANCHO - 0.08)) / 0.08); r = giro(pitch=-levanta * w)[:3, :3] @ r0
                return 0.0, r, OLHAL + r * (leff - 0.003 * (1 - suave((t - (T_GANCHO - 0.03)) / 0.03))) - normal(r) * 0.075 * (1 - suave((t - T_EIXO) / (T_GANCHO - 0.02 - T_EIXO))), 0.0
            K = K1 + PUXAO * puxa(t); s, d = biela(K); return s, d, K, 0.0
        T_FORA = next(k / 240 for k in range(int(DUR * 240)) if aro_em(k / 240)[0] >= CURSO_PINO)
        tranco = lambda t: mola(t - T_FORA, 5.0, 0.45)
        vai_r = Curva((0, LUGAR), (T_EIXO + 0.03, PRES), (T_FORA, PRES + np.array((0.012, 0.004, 0.004, 1, -3, 2.0))), (DUR, PRES + np.array((0.03, 0.03, 0.02, 4, -8, 4.0))))
        sobe = Curva((0, 0.0), (T_FORA - 0.01, 0.0), (DUR - 0.09, 0.93), (DUR, 1.0)); memo_g = {}
        def G_de(t):                                                      # onde a arma fica de verdade (o pulso da direita não quebra)
            k = round(t * 960)
            if k not in memo_g:
                w = sobe(t); G = entre(lugar(vai_r(t) + np.array((0.010, 0.004, 0.0, 1.5, -2.0, 0.0)) * tranco(t)), G_ATRAS, w)
                G = rigida(E.O2R @ mover(0.03 * np.sin(np.pi * w), 0.05 * np.sin(np.pi * w), 0.0) @ E.R2O) @ G       # o caminho é um arco, não uma reta
                memo_g[k] = com_pulso(E, G, so_r, base)
            return memo_g[k]
        def esquerda(t):
            tf = min(t, T_FORA); M_ = Mg(G_de(tf)); s, d, K, falta_girar = aro_em(tf)
            if t > T_FORA: K = K1 + PUXAO * puxa(t)
            H = gancho((M_ @ np.append(K, 1.0))[:3], rot(M_) @ normal(d), rot(M_) @ d)
            H = entre(escondida, H, suave(t / T_EIXO)); w = suave((t - T_FORA - 0.04) / 0.26)
            H[:3, 3] = H[:3, 3] * (1 - w) + SAIDA[:3, 3] * w; return H        # sai por baixo sem virar a mão: o braço não cruza a frente do rosto
        fora = dict(L=esquerda(T_FORA), M=Mg(G_de(T_FORA)), a=aro_em(T_FORA))
        def pecas_em(t, G, L):                                            # o pino e a argola (na peça)
            if t <= T_FORA:
                s, d, _, _ = aro_em(t); return X_pino(s), X_argola(s, d)
            s, d, K, _ = fora['a']; leva = np.linalg.inv(Mg(G)) @ L @ np.linalg.inv(fora['L']) @ fora['M']      # arrancados: vão na mão esquerda
            return leva @ X_pino(s), leva @ X_argola(s, d)
        def armar(t):
            G = G_de(t); L = esquerda(t); Xp, Xa = pecas_em(t, G, L)
            return dict(G=G, pega=so_r, livre={'l': L}, dedos={'l': dedos_gancho}, braco=('l',), pecas={'Trigger': peca(Xp), 'Magazine': peca(Xa)},
                        cam=(-0.5 * suave(t / 0.15) + 1.5 * suave((t - T_FORA) / (DUR - T_FORA)), -0.5 * suave(t / 0.15) + 0.8 * suave((t - T_FORA) / (DUR - T_FORA)) + 0.5 * tranco(t), 0.0))
        def medir(t):
            """No instante t: (a que distância o aro fica do dedo, a que distância a mão esquerda fica da direita e da granada), m."""
            q = armar(t); p, _ = posar(E, q, base); P = pele_na_peca(E, p); Xp, Xa = pecas_em(t, q['G'], q['livre']['l'])
            aro_t = aro_aberto @ Xa[:3, :3].T + Xa[:3, 3]; e = P[mao_l]
            return float(fora_de(aro_t, pele.triangulos(P, todo_l)).min()), float(min(solido.fora(e).min(), fora_de(e, pele.triangulos(P, todo_r)).min()))
        def culpados(t):
            q = armar(t); p, _ = posar(E, q, base); P = pele_na_peca(E, p); Xp, Xa = pecas_em(t, q['G'], q['livre']['l']); aro_t = aro_aberto @ Xa[:3, :3].T + Xa[:3, 3]
            import collections; from scipy.spatial import cKDTree
            d = fora_de(aro_t, pele.triangulos(P, todo_l)); ruins = aro_t[d < 0]; _, i = cKDTree(P[todo_l]).query(ruins); return collections.Counter(pele.dono[todo_l][i]).most_common(4), round(float(d.min()) * 1000, 1)
        return dict(armar=armar, medir=medir, T_FORA=T_FORA, culpados=culpados)
    # Quanto o dedo levanta a argola: o menor que deixa a mão esquerda inteira fora da direita e da granada. E a ponta
    # do dedo o mais longe do olhal que o aro deixa: o arame assenta no dedo, sem cortar.
    LEFF = LR - 0.016; levanta = 0.0
    for levanta in np.arange(0.0, 76.0, 5.0):
        g_ = gesto(levanta, LEFF)['medir']
        if min(g_(t)[1] for t in np.arange(T_EIXO, T_GANCHO + 1e-6, 0.01)) > 0.0015: break      # folga em toda a entrada, não só no fim
    a, b = LR - 0.030, LR - 0.002                                         # a: o dedo solto dentro do aro; b: o arame dentro do dedo
    for _ in range(12):
        m = (a + b) / 2
        if gesto(levanta, m)['medir'](T_PUXA)[0] > 0.0004: a = m
        else: b = m
    LEFF = a; g = gesto(levanta, LEFF); T_FORA = g['T_FORA']
    if os.environ.get('GR_DEBUG'):
        for t in (0.12, 0.14, 0.15, 0.16, 0.17): print('        culpados', t, g['culpados'](t))
    feitos['armar'] = construir(E, 'armar', DUR, g['armar'], base)
    print(f"  {id_}: armar — o dedo levanta a argola {levanta:.0f}° e entra nela aos {T_GANCHO:.2f} s; o pino sai aos {T_FORA:.2f} s")
    for rotulo, ts in (('entrando', np.arange(T_EIXO, T_GANCHO, 0.01)), ('puxando', np.arange(T_GANCHO, T_FORA, 0.01)), ('levando', np.arange(T_FORA, T_FORA + 0.12, 0.02))):
        ms = np.array([g['medir'](t) for t in ts]) * 1000
        if os.environ.get('GR_DEBUG'): print('        ', rotulo, [(round(float(t), 2), round(float(a_), 1), round(float(b_), 1)) for t, (a_, b_) in zip(ts, ms)])
        print(f"      {rotulo}: o aro fica a {ms[:, 0].min():.1f} mm do dedo (no mínimo); a mão esquerda, a {ms[:, 1].min():.1f} mm da direita e da granada")

    # armado (o botão segurado): a mão lá atrás não congela — respira, pesando a granada
    solta_l = dict(pega=so_r, livre={'l': escondida})
    feitos['armado'] = construir(E, 'armado', 1.8, lambda t: dict(G=braco_r(ATRAS + np.array((0.004, 0.006, 0.0, 0.0, 1.5, 0.0)) * np.sin(2 * np.pi * t / 1.8) + np.array((0.0, 0.0, 0.004, 1.2, 0.0, 0.0)) * np.sin(4 * np.pi * t / 1.8)),
                                                                   pecas=sem, **solta_l), base)
    # arremesso: vem lá de trás num arco só, solta na frente (``soltar``), o pulso termina o chicote e a mão sai por baixo
    SOLTA = GRANADA_SOLTA; D_ARR = GRANADA_ARCO[-1][0]
    CENTRO = na_mao[:3, :3] @ MEIO + na_mao[:3, 3]
    def chave(t, v, onde=None):
        v = np.array(v, float)
        if onde == 'meio':                                                # dado o meio da granada: acha o pulso que o põe lá
            alvo = v[:3].copy()
            for _ in range(10): v[:3] += alvo - (E.R2O @ braco_r(v) @ ARMA @ np.append(CENTRO, 1.0))[:3]
        return t, v
    vai = Curva((0, ATRAS), *(chave(*k) for k in GRANADA_ARCO))
    abre = Curva((0, 0.0), (SOLTA - 0.03, 0.0), (SOLTA + 0.07, 0.45), (0.34, 0.30), (D_ARR, 0.18))      # solta e relaxa: dedos meio curvos, não a mão espalmada
    G_solta = braco_r(vai(SOLTA))
    def meio_no_olho(t): return (E.R2O @ braco_r(vai(t)) @ ARMA @ np.append(CENTRO, 1.0))[:3]
    if os.environ.get('GR_DEBUG'):
        for t in np.arange(0.0, 0.26, 0.01): print('        arremesso', round(float(t), 2), 'meio da granada no olho (mm):', (meio_no_olho(t) * 1000).round(0))
    c0 = meio_no_olho(SOLTA); c1 = meio_no_olho(SOLTA + 0.02); c_1 = meio_no_olho(SOLTA - 0.02)
    print(f"  {id_}.arremesso: ao soltar, o meio da granada está a {c0[0] * 1000:+.0f} mm da linha da cruz para o lado e {np.degrees(np.arctan2(c0[1], -c0[2])):+.1f}° acima dela, a {np.linalg.norm(c0) * 100:.0f} cm do olho; "
          f"a mão vai a {np.linalg.norm(c1 - c_1) / 0.04:.1f} m/s, {np.degrees(np.arctan2((c1 - c_1)[0], -(c1 - c_1)[2])):+.0f}° para o lado e {np.degrees(np.arctan2((c1 - c_1)[1], -(c1 - c_1)[2])):+.0f}° para cima")
    def arremessar(t):
        q = max(0.0, t - SOLTA); G = braco_r(vai(t))                      # solta: a granada segue pelo mundo, para a frente e para cima, girando
        voa = np.eye(4) if q <= 0 else np.linalg.inv(G) @ rigida(E.O2R @ mover(-0.45 * q, 2.2 * q - 4.9 * q * q, -8.0 * q) @ E.R2O) @ G_solta @ da_arma(em_torno(CENTRO, giro(pitch=-520 * q)))
        c = (1.0 - 2.0 * suave(t / 0.16) + 1.0 * suave((t - 0.16) / 0.39), 0.3 * (1 - suave(t / 0.25)), 0.3 * mola(t - 0.09, 3, 0.5))
        return dict(G=G, dedos={'r': misturar_dedos(fechada, aberta, abre(t))}, pecas={'Bolt': voa, **sem}, cam=c, **solta_l)
    feitos['arremesso'] = construir(E, 'arremesso', D_ARR, arremessar, base)
    for nome, falta in feitos.items():
        dobra = max(dobra_do_pulso(E, E.pose_do_clipe(nome, t), 'r') for t in np.arange(0.0, E.duracao(nome) + 1e-6, 1 / 30))
        print(f"  {id_}.{nome}: {E.duracao(nome):.2f} s, alcance que faltou {falta * 10:.1f} mm, o pulso direito dobra no máximo {dobra:.0f}°")
    anim = clipes_da_ficha(E, feitos); anim['arremesso']['soltar'] = SOLTA
    entrada = dict(chave='granada', armas=[id_], arquivo=f'res://src/assets/armas/fp/{id_}.glb', ajuste=[0.0, 0.0, 0.0], fiel=True, fov=63.09, animacoes=anim, cano=boca(E, (0.0, 0.0, -0.1)))
    # o meio da granada no osso que a leva (Bolt): é de onde a granada de verdade nasce quando a mão solta (ViewModel.HandPoint)
    p0 = E.pose_do_clipe('parado', 0.0); c = np.linalg.inv(E.mundo(p0, E.N('Bolt'))) @ E.arma_de(p0) @ ARMA @ na_mao @ np.append(MEIO, 1.0)
    entrada['centro'] = [round(float(x), 3) for x in c[:3]]
    fechar(E, ficha, entrada)
    return E.path


CURTAS = dict(deagle=lambda mov, ficha=None: pistola('deagle', mov, ficha), ucp=lambda mov, ficha=None: pistola('ucp', mov, ficha), faca=faca, choque=choque,
              agua=lambda mov, ficha=None: pistola('agua', mov, ficha), machado=machado)


# ---------------------------------------------------------------- a mira e a coronhada
# a que distância do olho fica a mira de trás (m).
# AK-74: a 21 cm a tampa da caixa da culatra ficava aquém do plano de corte da câmera, dentro da tela, e via-se a arma por
# dentro (Jhon, 19/11: "AK47 escopada tá dando para ver por dentro dela"); de 27 cm em diante nada dela é cortado na tela
# (conferido ponto a ponto na malha); fica a 28.
# M4A4: a 7–8,5 cm o bloco da alça tapava o meio da tela (Jhon, 19/11, jogando: "tá tampando e ficando ruim de enxergar o
# oponente"). A 14 cm ele fica com metade do tamanho, e a linha de mira passa por cima dele, na ponta do pino da massa
# (``reais.ONDE``): o centro da tela e tudo acima dele ficam livres.
# As de 27/11: a SKS e o Timberwolf miram pela luneta, como a SVD; a MP-153, pela fita em cima do cano (a "alça" é um
# ponto da fita a 23 cm do punho, a 30 cm do olho). **Na MP-153 os clipes de mira só valem vistos de fora**
# (``mira_so_de_fora`` na ficha, 07/12): sem punho de pistola a mão direita fica alta, no pescoço da coronha, e com a
# fita no eixo do olho o braço direito cruzava a câmera (via-se a manga por dentro; mais longe do olho, pior). Na
# primeira pessoa o botão direito dela é o zoom leve com a mira circular do jogo, como nas escopetas do Counter-Strike;
# o corpo visto pelos outros leva a arma ao ombro com estes clipes.
MIRAS = dict(m4a4=0.14, ak74=0.28, scar=0.07, svd=0.075, deagle=0.118, ucp=0.118, sks=0.075, timberwolf=0.075, mp153=0.30,
             agua=0.20)      # (só vistos de fora: ``mira_so_de_fora``)
# quanto a linha de mira fica abaixo do centro da tela (m, na mira de trás): a pistola mira mais baixa e mais perto
# (Jhon, 19/11: "na mira da pistola, desça ela mais e aproxima mais")
BAIXO = dict(deagle=0.011, ucp=0.011, agua=0.011)
# quanto do coice do tiro fica na mira (o padrão de ``mira.py`` é 0,55): a M4A4 atira mirada quase sem sair do lugar
# (Jhon, 19/11: "precisão da M4A1 mirada precisa ser mais estável")
# A UCP mirada coiceia um pouco mais que a Desert Eagle (28% de um tiro de 38%, contra 25% de 40%): o mais do recuo
# dela (28/11) vale também na mira.
COICE_NA_MIRA = dict(m4a4=0.26, deagle=0.25, ucp=0.28, sks=0.40, agua=0.10)


def mirar(id_, ficha=None):
    """Os clipes de mira (``mira.py``, o mesmo do AR-15) com a linha de mira desta arma: a alça e a
    massa dela — no Falcão, o eixo da luneta, da lente de trás à da frente."""
    import mira
    L = reais.arma(id_); path = os.path.join(FP, f'{id_}.glb')
    if 'luneta' in L: a, m = L['luneta']['tras'], L['luneta']['frente']
    else: a, m = L['mira']['alca'], L['mira']['massa']
    def medir(c, clip):
        G = c.world(clip, c.gun, 0.0) @ ARMA; sobe = np.array([0.0, BAIXO.get(id_, 0.0), 0.0])      # mede acima da mira: a arma fica abaixo
        return (G @ np.append(a + sobe, 1.0))[:3], (G @ np.append(m + sobe, 1.0))[:3], None, 0.0, 0.0
    # Na mira a arma quase não mexe (Jhon, 19/11: "precisa de precisão, igual a AR-15"): os clipes de mira saem das bases
    # quietas (``parado_mira``, ``andar_mira``), que tomam o lugar do parado e do andar só enquanto ``mira.py`` roda.
    from glb import Glb
    def renomear(pares, tirar=()):
        g = Glb(path); g.json['animations'] = [a for a in g.json['animations'] if a['name'] not in tirar]
        for a in g.json['animations']: a['name'] = pares.get(a['name'], a['name'])
        recarga.compactar(g); g.save(path)
    renomear({'parado': '_parado', 'andar': '_andar', 'parado_mira': 'parado', 'andar_mira': 'andar'})
    antes = mira.medir, mira.abrir_alca, mira.OLHO, mira.RECUA
    mira.medir, mira.abrir_alca, mira.OLHO, mira.RECUA = medir, (lambda c, parado: False), MIRAS[id_], COICE_NA_MIRA.get(id_, mira.RECUA)
    try: mira.fazer(path, ficha)
    finally:
        mira.medir, mira.abrir_alca, mira.OLHO, mira.RECUA = antes
        renomear({'_parado': 'parado', '_andar': 'andar'}, tirar=('parado', 'andar'))
    if ficha:
        d = json.load(open(ficha, encoding='utf-8'))
        for e in d.values():
            if e.get('arquivo', '').endswith(f'/{id_}.glb'): e['animacoes'].pop('parado_mira', None); e['animacoes'].pop('andar_mira', None)
        json.dump(d, open(ficha, 'w', encoding='utf-8'), indent=1, ensure_ascii=False, sort_keys=True); open(ficha, 'a', encoding='utf-8').write('\n')


if __name__ == '__main__':
    args = sys.argv[1:]; ficha = None
    if '--ficha' in args:
        k = args.index('--ficha'); ficha = args[k + 1]; del args[k:k + 2]
    mov = Movimento(Esqueleto(FONTE))
    for id_ in args or list(LONGAS) + list(CURTAS):
        print(longa(id_, mov, ficha) if id_ in LONGAS else CURTAS[id_](mov, ficha))
        if id_ in MIRAS: mirar(id_, ficha)
        if id_ in LONGAS:
            import coronhada; coronhada.fazer(os.path.join(FP, f'{id_}.glb'), ficha)
    # O conjunto refeito sai com a malha e a paleta de antes: o acabamento de tools/armas/peles.py (a forma nova da faca
    # e da granada, o UV e o material das texturas) volta aqui, para a arma e para as peles dela — que assim também
    # recebem as animações novas. Não redesenha textura (segundos). SEM_PELES=1 pula.
    if not os.environ.get('SEM_PELES'):
        import peles; peles.reaplicar(set(args or list(LONGAS) + list(CURTAS)))
