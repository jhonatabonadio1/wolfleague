#!/usr/bin/env python3
"""
Confere as articulações de um conjunto de primeira pessoa, quadro a quadro, contra as armas que já estão no jogo
(Jhon, 28/11: "extremo cuidado com articulações, dedos tortos, movimentos estranhos; atualmente todas as armas estão
num padrão aceitável, devem ser todas neste padrão, em todas as animações").

    python3 src/tools/armas/juntas.py ucp [sks ...] [--ref m4a4,ak74,scar,svd,deagle] [--clipes recarga,tiro] [--tudo]

A régua não é um número inventado: é **o que as armas aprovadas fazem**. De cada conjunto de referência sai, por junta,
a faixa em que ela trabalha (em todos os clipes dele); o conjunto conferido é medido do mesmo jeito e o que sai da
faixa aparece, com o clipe e o instante do pior quadro. Por clipe:

- **dedos**: cada junta dos dedos (15 por mão) em relação à mão aberta, separada em *dobra* (em volta do eixo em que a
  junta fecha, da mão aberta para o punho fechado; negativa = dobrando para trás) e *fora do eixo* (de lado ou torcida);
- **pulso**: a dobra da mão em relação ao antebraço e a torção em volta dele ("papel de bala");
- **cotovelo**: o ângulo entre o braço e o antebraço (0 = esticado);
- **estalo**: a maior velocidade angular (°/s) do braço, do antebraço e da mão e o maior salto dela de um quadro para o
  outro (°/s por quadro), a 60 quadros por segundo — um pico isolado é um osso que pulou;
- **emenda**: quanto as mãos e a arma estão longe do parado no primeiro e no último quadro (mm e graus), nos clipes
  que saem dele ou voltam para ele;
- **pele × arma**: quanto a pele de cada mão entra na malha da arma e do carregador no pior quadro (mm de fundo, e em
  quantos pontos da pele). Nas armas aprovadas a pele entra até ~1 cm no guarda-mão sem que se veja
  (docs/ANIMACAO_ARMAS.md): o que conta é passar disso.

Sem ``--tudo`` só aparecem as linhas fora da régua (mais a folga) e um resumo por clipe.
"""
import os, pickle, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from esqueleto import *
import conjuntos, pegada

FP = conjuntos.FP
REFS = ('m4a4', 'ak74', 'scar', 'svd', 'deagle')
FOLGA = dict(dobra=10.0, fora=10.0, pulso=8.0, torcao=10.0, cotovelo=8.0, veloc=1.35, salto=1.5, pele=2.0)       # graus, vezes (velocidades) e mm
# os clipes que começam e/ou acabam no parado (ou na mira): onde a emenda é conferida
EMENDA = dict(tiro=('parado', 'parado'), recarga=('parado', 'parado'), recarga_vazia=('parado', 'parado'), coronhada=('parado', 'parado'),
              inspecionar=('parado', 'parado'), sacar=(None, 'parado'), guardar=('parado', None), mirar=('parado', 'mira'), desmirar=('mira', 'parado'),
              mira_tiro=('mira', 'mira'), recarga_entra=('parado', None), recarga_sai=(None, 'parado'))
BRACO = ('upperarm', 'lowerarm', 'hand')


def qrot(q): return rot(trs(np.zeros(3), q))


def torcer(q, eixo):
    """(o giro de q em volta de ``eixo``, com sinal; o que sobra fora dele), em graus."""
    v = np.asarray(q[:3], float); w = float(q[3]); p = np.dot(v, eixo)
    tw = 2 * np.degrees(np.arctan2(p, w)); tw = (tw + 180.0) % 360.0 - 180.0
    fora = 2 * np.degrees(np.arccos(np.clip(np.sqrt(w * w + p * p), 0.0, 1.0)))
    return tw, fora


class Regua:
    """O que se mede num esqueleto (todos os conjuntos têm o do AR-15): as juntas dos dedos, os pulsos, os cotovelos."""
    def __init__(self, E):
        M = conjuntos.Maos(E); self.eixo = {}; self.aberta = {}
        for lado in 'rl':
            a, f = M.aberta(lado), M.fechada(lado, 1.0)
            for i in a:
                d = qmul(qinv(a[i][1]), f[i][1]); v = d[:3] * (1 if d[3] >= 0 else -1); n = np.linalg.norm(v)
                self.eixo[E.nome[i]] = v / n if n > 1e-6 else np.array([0.0, 0.0, 1.0]); self.aberta[E.nome[i]] = a[i][1]
        self.torce = {}
        for lado in 'rl':                                                # o eixo do antebraço, no osso dele; a mão em relação a ele, na costura
            Bh, _ = E.ligacao(f'hand_{lado}'); Bl, _ = E.ligacao(f'lowerarm_{lado}')
            Rl = rot(Bl); Rl = Rl / np.linalg.norm(Rl, axis=0, keepdims=True); Rh = rot(Bh); Rh = Rh / np.linalg.norm(Rh, axis=0, keepdims=True)
            d = Rl.T @ (Bh[:3, 3] - Bl[:3, 3]); self.torce[lado] = (d / np.linalg.norm(d), Rl.T @ Rh)

    def quadro(self, E, pose):
        """As medidas de um quadro: {nome: valor}."""
        out = {}
        for nome, eixo in self.eixo.items():
            q = pose[E.N(nome)][1]; d = qmul(qinv(self.aberta[nome]), q); tw, fora = torcer(d, eixo)
            out[('dobra', nome)] = tw; out[('fora', nome)] = fora
        for lado in 'rl':
            ua, la, hd = (E.mundo(pose, E.N(f'{o}_{lado}')) for o in BRACO)
            S, C, H = ua[:3, 3], la[:3, 3], hd[:3, 3]
            out[('cotovelo', lado)] = float(np.degrees(np.arccos(np.clip(np.dot(C - S, H - C) / (np.linalg.norm(C - S) * np.linalg.norm(H - C)), -1, 1))))
            out[('pulso', lado)] = conjuntos.dobra_do_pulso(E, pose, lado)
            eixo, costura = self.torce[lado]; Rl = rot(la); Rl = Rl / np.linalg.norm(Rl, axis=0, keepdims=True); Rh = rot(hd); Rh = Rh / np.linalg.norm(Rh, axis=0, keepdims=True)
            tw, _ = torcer(matq(Rl.T @ Rh @ costura.T), eixo); out[('torcao', lado)] = tw
        return out


def _ang(Ra, Rb): return float(np.degrees(np.arccos(np.clip((np.trace(Ra.T @ Rb) - 1) / 2, -1, 1))))


def medir(path, regua=None, clipes=None, pele=None, fps=60.0):
    """{clipe: dict(juntas={medida: (min, max, t_min, t_max)}, veloc={osso: (pico, t)}, salto={osso: (pico, t)}, emenda=..., pele=...)}"""
    E = Esqueleto(path); regua = regua or Regua(E); out = {}; nomes = [a['name'] for a in E.j['animations']]
    P0 = {n: E.pose_do_clipe(n, 0.0) for n in ('parado', 'mira') if n in nomes}
    def lugar(pose, cl, t):
        R = E.c.world(cl, E.raiz_no, t); return {k: R @ E.mundo(pose, E.N(k)) for k in ('hand_r', 'hand_l', 'ik_hand_gun')}
    L0 = {n: lugar(p, E.clipe(n), 0.0) for n, p in P0.items()}
    for nome in nomes:
        if clipes and nome not in clipes: continue
        if nome.startswith('_'): continue
        dur = E.duracao(nome); n = max(int(round(dur * fps)), 1); ts = [min(k / fps, dur) for k in range(n + 1)]
        poses = [E.pose_do_clipe(nome, t) for t in ts]; cl = E.clipe(nome)
        J = {}
        for t, p in zip(ts, poses):
            for k, v in regua.quadro(E, p).items():
                a = J.setdefault(k, [v, v, t, t])
                if v < a[0]: a[0], a[2] = v, t
                if v > a[1]: a[1], a[3] = v, t
        # a velocidade angular dos ossos do braço (no mundo) e o salto dela de um quadro para o outro
        V, Sa = {}, {}
        for lado in 'rl':
            for o in BRACO:
                R = [rot(E.mundo(p, E.N(f'{o}_{lado}'))) for p in poses]; R = [r / np.linalg.norm(r, axis=0, keepdims=True) for r in R]
                w = np.array([_ang(R[k], R[k + 1]) * fps for k in range(len(R) - 1)]) if len(R) > 1 else np.zeros(1)
                k = int(w.argmax()); V[f'{o}_{lado}'] = (float(w[k]), ts[k])
                d = np.abs(np.diff(w)) if len(w) > 1 else np.zeros(1); k = int(d.argmax()); Sa[f'{o}_{lado}'] = (float(d[k]), ts[min(k + 1, len(ts) - 1)])
        # os dedos: a maior velocidade de uma junta (local)
        vd = (0.0, 0.0, '')
        for nome_j in regua.eixo:
            i = E.N(nome_j); q = [p[i][1] for p in poses]
            for k in range(len(q) - 1):
                w = 2 * np.degrees(np.arccos(np.clip(abs(np.dot(q[k], q[k + 1])), 0, 1))) * fps
                if w > vd[0]: vd = (float(w), ts[k], nome_j)
        em = {}
        if nome in EMENDA:
            for ponta, ref_ in zip((0, -1), EMENDA[nome]):
                if ref_ is None or ref_ not in L0: continue
                La = lugar(poses[ponta], cl, ts[ponta]); pior = (0.0, 0.0)
                for k in La:
                    mm = float(np.linalg.norm(La[k][:3, 3] - L0[ref_][k][:3, 3])) * 1000
                    Ra, Rb = (x[:3, :3] / np.linalg.norm(x[:3, :3], axis=0, keepdims=True) for x in (La[k], L0[ref_][k]))
                    pior = (max(pior[0], mm), max(pior[1], _ang(Ra, Rb)))
                em['começo' if ponta == 0 else 'fim'] = (ref_, round(pior[0], 2), round(pior[1], 2))
        pl = {}
        if pele is not None:
            mao = {l: np.array([x.endswith('_' + l) and x.startswith(('hand',) + pegada.FALANGES) for x in pele.dono]) for l in 'rl'}
            nos = [no for no in ('fuzil', 'carregador') if any(x.get('name') == no and 'mesh' in x for x in E.j['nodes'])]
            for k in range(0, len(ts), 4):
                t = ts[k]
                if not nos: break
                tri = np.concatenate([E.c.skinned(cl, no, t).reshape(-1, 3, 3) for no in nos]); R = E.c.world(cl, E.raiz_no, t)
                for l in 'rl':
                    f = _dentro(pele.em(E, poses[k], R, mao[l]), tri); i = int(f.argmax())
                    if l not in pl or f[i] * 1000 > pl[l][0]: pl[l] = (round(float(f[i]) * 1000, 1), t, pele.dono[mao[l]][i], int((f > 0.001).sum()))
        out[nome] = dict(dur=dur, juntas={k: tuple(v) for k, v in J.items()}, veloc=V, salto=Sa, dedo=vd, emenda=em, pele=pl)
    return out


def _dentro(pts, tri):
    """Que pontos estão dentro da malha (triângulos n×3×3), e quão fundo (m). Dentro = um raio para +x e outro para −x
    saem da malha mais vezes do que entram (a conta de voltas: serve para cascas fechadas sobrepostas, que é como as
    armas são feitas; os dois raios têm de concordar, para um buraco na malha não contar). A profundidade é a distância
    até o vértice ou o meio de aresta mais perto da malha ali em volta (erro de ~1 mm nas faces grandes)."""
    lo, hi = pts.min(0), pts.max(0)
    usa = (tri[:, :, 1].max(1) >= lo[1]) & (tri[:, :, 1].min(1) <= hi[1]) & (tri[:, :, 2].max(1) >= lo[2]) & (tri[:, :, 2].min(1) <= hi[2])
    T = tri[usa]; fundo = np.zeros(len(pts))
    if not len(T): return fundo
    a, b, c = T[:, 0], T[:, 1], T[:, 2]; n = np.cross(b - a, c - a); nx = n[:, 0]; ok = np.abs(nx) > 1e-12
    a, b, c, n, nx = a[ok], b[ok], c[ok], n[ok], nx[ok]; voltas = np.zeros((2, len(pts)), int)
    for s in range(0, len(pts), 400):
        p = pts[s:s + 400]; py, pz = p[:, None, 1], p[:, None, 2]
        def lado(u, v): return (v[:, 1] - u[:, 1])[None] * (pz - u[None, :, 2]) - (v[:, 2] - u[:, 2])[None] * (py - u[None, :, 1])
        e0, e1, e2 = lado(a, b), lado(b, c), lado(c, a)
        em = ((e0 >= 0) & (e1 >= 0) & (e2 >= 0)) | ((e0 <= 0) & (e1 <= 0) & (e2 <= 0))
        # onde o raio paralelo a x fura o plano do triângulo
        x = a[None, :, 0] - ((py - a[None, :, 1]) * n[None, :, 1] + (pz - a[None, :, 2]) * n[None, :, 2]) / nx[None]
        sai = np.sign(nx)[None]
        voltas[0, s:s + 400] = ((em & (x > p[:, None, 0])) * sai).sum(1)
        voltas[1, s:s + 400] = ((em & (x < p[:, None, 0])) * -sai).sum(1)
    den = (voltas[0] >= 1) & (voltas[1] >= 1)
    if den.any():
        from scipy.spatial import cKDTree
        q = np.concatenate([T.reshape(-1, 3), (T[:, [0, 1, 2]] + T[:, [1, 2, 0]]).reshape(-1, 3) / 2, T.mean(1)])
        fundo[den] = cKDTree(q).query(pts[den])[0]
    return fundo


def faixa(medidas):
    """A régua: por medida, o mínimo e o máximo em todos os clipes de todos os conjuntos de referência; e os picos de
    velocidade, de salto e de pele dentro da arma."""
    R = dict(juntas={}, veloc={}, salto={}, dedo=0.0, pele={})
    for conjunto in medidas:
        for nome, m in conjunto.items():
            for k, (a, b, _, _) in m['juntas'].items():
                r = R['juntas'].setdefault(k, [a, b]); r[0] = min(r[0], a); r[1] = max(r[1], b)
            for o, (v, _) in m['veloc'].items(): R['veloc'][o] = max(R['veloc'].get(o, 0.0), v)
            for o, (v, _) in m['salto'].items(): R['salto'][o] = max(R['salto'].get(o, 0.0), v)
            R['dedo'] = max(R['dedo'], m['dedo'][0])
            for l, (mm, _, _, _) in m['pele'].items(): R['pele'][l] = max(R['pele'].get(l, 0.0), mm)
    return R


def _regua_das(refs, pele):
    """A régua das referências, guardada ao lado delas (refaz se algum conjunto mudou)."""
    caminhos = [os.path.join(FP, r + '.glb') for r in refs]; marca = tuple((c, os.path.getmtime(c)) for c in caminhos)
    memo = os.path.join(os.environ.get('JUNTAS_MEMO', '/tmp'), 'juntas_' + '_'.join(refs) + '.pkl')
    if os.path.exists(memo):
        m, R = pickle.load(open(memo, 'rb'))
        if m == marca: return R
    R = faixa([medir(c, pele=pele) for c in caminhos]); pickle.dump((marca, R), open(memo, 'wb')); return R


def conferir(id_, R, pele, clipes=None, tudo=False):
    path = id_ if id_.endswith('.glb') else os.path.join(FP, id_ + '.glb'); M = medir(path, clipes=clipes, pele=pele); ruins = 0
    print(f"== {os.path.basename(path)}")
    for nome, m in M.items():
        linhas = []
        for (tipo, j), (a, b, ta, tb) in sorted(m['juntas'].items()):
            ra, rb = R['juntas'][(tipo, j)]; f = FOLGA[tipo]
            if tipo == 'dobra':
                if a < min(ra, 0.0) - f: linhas.append(f"dedo {j}: dobra para trás {-a:.0f}° aos {ta:.2f} s (a régua vai de {ra:.0f}° a {rb:.0f}°)")
                if b > rb + f: linhas.append(f"dedo {j}: dobra {b:.0f}° aos {tb:.2f} s (a régua vai de {ra:.0f}° a {rb:.0f}°)")
            elif tipo == 'torcao':
                if a < ra - f or b > rb + f: linhas.append(f"pulso {j}: torção de {a:.0f}° a {b:.0f}° (a régua: {ra:.0f}° a {rb:.0f}°), pior aos {ta if a < ra - f else tb:.2f} s")
            elif tipo == 'cotovelo':
                if a < ra - f or b > rb + f: linhas.append(f"cotovelo {j}: de {a:.0f}° a {b:.0f}° (a régua: {ra:.0f}° a {rb:.0f}°)")
            elif b > rb + f:
                linhas.append(f"{'dedo' if tipo == 'fora' else tipo} {j}: {'fora do eixo ' if tipo == 'fora' else ''}{b:.0f}° aos {tb:.2f} s (a régua: até {rb:.0f}°)")
        for o, (v, t) in m['veloc'].items():
            if v > R['veloc'][o] * FOLGA['veloc']: linhas.append(f"{o}: gira a {v:.0f}°/s aos {t:.2f} s (a régua: até {R['veloc'][o]:.0f}°/s)")
        for o, (v, t) in m['salto'].items():
            if v > R['salto'][o] * FOLGA['salto']: linhas.append(f"{o}: ESTALO, a velocidade salta {v:.0f}°/s num quadro aos {t:.2f} s (a régua: até {R['salto'][o]:.0f})")
        if m['dedo'][0] > R['dedo'] * FOLGA['veloc']: linhas.append(f"dedo {m['dedo'][2]}: gira a {m['dedo'][0]:.0f}°/s aos {m['dedo'][1]:.2f} s (a régua: até {R['dedo']:.0f}°/s)")
        for ponta, (ref_, mm, graus) in m['emenda'].items():
            if mm > 1.0 or graus > 1.0: linhas.append(f"emenda no {ponta}: a {mm:.1f} mm e {graus:.1f}° do {ref_}")
        for l, (mm, t, onde, quantos) in m['pele'].items():
            if mm > R['pele'].get(l, 0.0) + FOLGA['pele']: linhas.append(f"pele da mão {l}: entra {mm:.1f} mm na arma aos {t:.2f} s ({onde}, {quantos} pontos; a régua: até {R['pele'].get(l, 0.0):.1f} mm)")
        ruins += len(linhas)
        pulso = ' '.join(f"{l} {m['juntas'][('pulso', l)][1]:.0f}°" for l in 'rl'); cot = ' '.join(f"{l} {m['juntas'][('cotovelo', l)][0]:.0f}–{m['juntas'][('cotovelo', l)][1]:.0f}°" for l in 'rl')
        vel = max(m['veloc'].items(), key=lambda kv: kv[1][0]); sal = max(m['salto'].items(), key=lambda kv: kv[1][0])
        pl = ' '.join(f"{l} {mm:.1f}" for l, (mm, _, _, _) in m['pele'].items())
        if tudo or linhas:
            print(f"  {nome:14s} {m['dur']:5.2f} s | pulso {pulso} | cotovelo {cot} | pico {vel[1][0]:.0f}°/s ({vel[0]}) | salto {sal[1][0]:.0f} ({sal[0]}) | dedo {m['dedo'][0]:.0f}°/s | pele dentro mm {pl}"
                  + (f" | emenda {m['emenda']}" if tudo and m['emenda'] else ''))
        for x in linhas: print('      ! ' + x)
    print(f"  {'tudo dentro da régua' if not ruins else f'{ruins} medida(s) fora da régua'} ({len(M)} clipes)")
    return ruins


if __name__ == '__main__':
    a = sys.argv[1:]; refs = REFS; clipes = None; tudo = False
    if '--ref' in a: i = a.index('--ref'); refs = tuple(a[i + 1].split(',')); del a[i:i + 2]
    if '--clipes' in a: i = a.index('--clipes'); clipes = set(a[i + 1].split(',')); del a[i:i + 2]
    if '--tudo' in a: a.remove('--tudo'); tudo = True
    pele = pegada.Pele(); R = _regua_das(refs, pele)
    sys.exit(1 if sum(conferir(id_, R, pele, clipes, tudo) for id_ in a) else 0)
