#!/usr/bin/env python3
"""
Os sons da pistola d'água e do machado (11/12; Jhon: "arminha de água... não faz barulho... recarrega igual arminha de
água. é cômica"; "maxado"), sintetizados — não há gravação de brinquedo d'água nem de machado no jogo, e o que se quer
é cômico, não realista.

    python3 src/tools/sons/agua.py

Pistola d'água (``WeaponDefinition.Water``: o tiro não passa pelo NoiseBus; o CombatantAudio toca estes de perto):
- ``tiro_agua_1..3``: o esguicho — um respingo pequeno (12/12; Jhon: "o barulho de tiro tá estranho, pode ser mais sutil,
  tipo um little splash"; até então era um "psst" de ar com o "tup" da válvula, 260 ms): o "tch" da água batendo (ruído
  entre 0,9 e 4,5 kHz, ataque de 2 ms, 45 ms de cauda, com um tremor no ataque), três gotas atrás (chirps curtos subindo,
  o "plic" de gota) e um fundo grave quase inaudível. 160 ms, e o pico 10 dB abaixo do tiro da UCP (era 6).
- A recarga é a bombeada (12/12, 4ª rodada; Jhon: "a animação de recarga da pistola será agora a bombeada, sem precisar
  tirar o recipiente. cada bombeada, 1 tiro, mesma ideia da escopeta"), cartucho a cartucho como a MP-153, nos instantes
  do clipe da mão (``conjuntos.BOMBA``) e do ``agua.tres`` (``ShellEnter`` 0,30 s, ``ShellTime`` 0,38 s):
  - ``recarga_agua`` (0,74 s), quando a recarga começa: a mão largando o apoio e fechando na alça canelada (um roçar e três
    estalinhos de plástico) e a primeira bombada, em 0,30 s;
  - ``cartucho_agua_1..3`` (0,44 s), a cada jato que entra com outro por vir (``CombatantAudio``: na MP-153 é o cartucho
    entrando; aqui, a bombada seguinte): a alça indo para a frente — o plástico deslizando e a água sendo puxada, em vagas,
    com bolhas —, o "toc" leve dela na frente, a volta — o ar e a água apertando, um "psh" que cresce — e o "tac" dela
    batendo no corpo;
  - ``recarga_fim_agua``: o "tic" da válvula quando o pente enche, baixinho.
  Até a 4ª rodada a recarga trocava o tanque (3,1 s; ``recarga_vazia_agua``, 3,4 s, com a água derramando).
- ``agua_respingo_1..3``: o jato batendo no mapa — um "splat" curto (ruído filtrado descendo de 6 para 1 kHz) com dois
  ou três pingos atrás.

Machado (no lugar dos sons da faca, pelo prefixo ``machado`` em ``CombatantAudio.Melee``):
- ``machado_1..2``: o golpe, tocado no clique — o ar cortado por uma cabeça pesada, mais grave que o ``faca_vento`` (ruído
  passa-faixa varrendo de 1000 para 260 Hz em 0,30 s), com o pico em 0,055 s, logo antes de a cabeça chegar na mira (0,07 s,
  ``conjuntos.MACHADO_CONTATO``; era 0,07 s com ela em 0,085 até 13/12, e 0,16 s quando pegava em 0,12), e o rangido do cabo
  por baixo.
- ``machado_forte``: a forte, de duas mãos (12/12), tocada no clique: o couro da luva e o cabo rangendo quando a segunda
  mão fecha nele (0,03–0,15 s), o ar da subida, baixinho, e o da descida — mais grave que o do golpe (700 → 180 Hz) e curto
  como ela —, com o pico em 0,30 s, logo antes de a cabeça chegar (0,32 s, ``MACHADO_CONTATO_FORTE``; era 0,44 até 13/12, e
  0,55 antes).
  ``CombatantAudio.OnStabbed`` prefere este ao golpe comum mais grave.
- ``machado_acerto_1..2``: a cabeça entrando no alvo — um baque surdo (110 Hz amortecido) com o estalo e o "chac" da carne.

Volumes conferidos por medida contra os arquivos vizinhos (faca_1: pico −6 dB; tiro_ucp_1: −9,8; recarga_ucp: −6,3;
impacto_1: −6). Ninguém ouviu: são provisórios de propósito, fáceis de trocar por gravação com o mesmo nome.
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from reais import gravar

SR = 44100
rng = np.random.default_rng(1112)


def t_(dur): return np.arange(int(dur * SR)) / SR


def ruido(dur): return rng.standard_normal(int(dur * SR))


def passa_faixa(a, lo, hi, ordem=2):
    from scipy.signal import butter, lfilter
    b, c = butter(ordem, [lo / (SR / 2), hi / (SR / 2)], btype='band'); return lfilter(b, c, a)


def passa_baixa(a, hz, ordem=2):
    from scipy.signal import butter, lfilter
    b, c = butter(ordem, hz / (SR / 2)); return lfilter(b, c, a)


def passa_alta(a, hz, ordem=2):
    from scipy.signal import butter, lfilter
    b, c = butter(ordem, hz / (SR / 2), btype='high'); return lfilter(b, c, a)


def varre(a, de, ate, largura=0.6):
    """Um passa-faixa cuja frequência central desliza de ``de`` a ``ate`` ao longo do sinal (por trechos de 5 ms)."""
    n = len(a); passo = int(SR * 0.005); out = np.zeros(n)
    for i in range(0, n, passo):
        f = de * (ate / de) ** (i / max(n - 1, 1)); lo, hi = f / (1 + largura), f * (1 + largura)
        trecho = a[max(0, i - passo * 4):i + passo]; out[i:i + passo] = passa_faixa(trecho, max(lo, 40), min(hi, SR / 2 - 100))[-min(passo, n - i):]
    return out


def envelope(dur, ataque, cauda, forma=1.0):
    t = t_(dur); e = np.minimum(t / max(ataque, 1e-4), 1.0) * np.exp(-np.maximum(t - ataque, 0) / cauda) ** forma
    return e


def tom(dur, hz, cauda, fase=0.0):
    t = t_(dur); return np.sin(2 * np.pi * hz * t + fase) * np.exp(-t / cauda)


def nivel(a, pico_db):
    a = a / (np.abs(a).max() + 1e-9); return a * 10 ** (pico_db / 20)


def estereo(a): return np.stack([a, a], 1)


def por(dest, a, onde, ganho=1.0):
    """Soma ``a`` em ``dest`` a partir de ``onde`` segundos."""
    k = int(onde * SR); n = min(len(a), len(dest) - k)
    if n > 0: dest[k:k + n] += a[:n] * ganho


def medir(a):
    pico = 20 * np.log10(np.abs(a).max() + 1e-9); x = a[:int(0.3 * SR)]
    return pico, 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)


# ---------------------------------------------------------------- a pistola d'água
def esguicho(semente, dur=0.20):
    """Um respingo pequeno: o "tch" da água batendo (ruído médio, ataque rápido, 45 ms de cauda, um tremor no ataque:
    água, não ar), três gotas atrás (o "plic" de gota é um tom curto subindo) e um fundo grave quase inaudível."""
    r = np.random.default_rng(semente); n = int(dur * SR); t = t_(dur)
    tch = passa_faixa(r.standard_normal(n), 900, 4500, 3) * envelope(dur, 0.002, 0.045)
    tch *= 1 - 0.3 * np.sin(2 * np.pi * 90 * t) * (t < 0.03)
    corpo = passa_faixa(r.standard_normal(n), 250, 900, 2) * envelope(dur, 0.004, 0.03) * 0.35
    out = tch + corpo
    for k in range(3):
        onde = 0.025 + 0.045 * k + 0.02 * r.random(); d = 0.018 + 0.012 * r.random(); f0 = 900 + 700 * r.random()
        tb = t_(d); gota = np.sin(2 * np.pi * (f0 * tb + 2.2 * f0 * tb * tb)) * envelope(d, 0.001, d * 0.45)
        por(out, gota, onde, 0.4 * (0.6 + 0.4 * r.random()))
    return out


def tiros():
    for k in range(3):
        a = esguicho(20 + k); a = nivel(a, -20.0); gravar(f'tiro_agua_{k + 1}', estereo(a), SR); print('tiro_agua_%d' % (k + 1), ['%.1f' % v for v in medir(a)])


# A bombeada: os instantes do clipe da mão (``conjuntos.BOMBA``) e do ``agua.tres`` — ``ShellEnter`` (a esquerda vai do
# apoio à alça) e, por bombada (``ShellTime``, a soma): segura, leva a alça para a frente (puxa água), bate, traz de volta
# (pressuriza), bate. Copiados de lá: mudou lá, muda aqui.
ENTRA, TEMPOS = 0.30, (0.03, 0.14, 0.03, 0.14, 0.04)


def bombada(semente):
    """Uma bombada (0,38 s, mais a cauda): a alça indo para a frente — o plástico deslizando e a água sendo puxada (um
    "shlp" em vagas, com bolhas subindo) —, o "toc" leve dela na frente, a volta — o ar e a água apertando, um "psh" que
    cresce — e o "tac" mais firme dela batendo no corpo."""
    r = np.random.default_rng(semente); T = np.cumsum((0.0,) + TEMPOS); out = np.zeros(int((T[-1] + 0.06) * SR))
    d = T[2] - T[1]; t = t_(d)
    desliza = passa_faixa(r.standard_normal(len(t)), 1800, 5500, 2) * envelope(d, 0.02, 0.05) * 0.35
    suga = passa_faixa(r.standard_normal(len(t)), 300, 1300, 2) * envelope(d, 0.04, 0.06, 0.8) * (0.6 + 0.4 * np.sin(2 * np.pi * 24 * t))
    for _ in range(4):
        onde = 0.02 + r.random() * (d - 0.05); f = 600 + 900 * r.random(); db = 0.025 + 0.02 * r.random()
        tb = t_(db); b = np.sin(2 * np.pi * (f * tb + 900 * tb ** 2)) * envelope(db, 0.002, db * 0.5); por(suga, b, onde, 0.3)
    por(out, desliza + suga * 0.8, T[1])
    toc = tom(0.04, 760, 0.006) * 0.5 + tom(0.04, 1900, 0.003) * 0.25 + passa_faixa(r.standard_normal(int(0.04 * SR)), 2000, 6000) * envelope(0.04, 0.001, 0.004) * 0.3
    por(out, toc, T[2] + 0.005, 0.7)
    d = T[4] - T[3]; t = t_(d)
    psh = passa_faixa(r.standard_normal(len(t)), 1200, 6000, 2) * np.linspace(0.25, 1.0, len(t)) ** 1.5 * np.minimum(t / 0.02, 1.0)
    volta = passa_faixa(r.standard_normal(len(t)), 1800, 5500, 2) * envelope(d, 0.02, 0.05) * 0.25
    por(out, psh * 0.7 + volta, T[3])
    tac = tom(0.06, 230, 0.014) + tom(0.06, 1100, 0.004) * 0.4 + passa_faixa(r.standard_normal(int(0.06 * SR)), 1500, 5000) * envelope(0.06, 0.001, 0.006) * 0.4
    por(out, tac, T[4] + 0.005, 0.9)
    return out


def recarga():
    """``recarga_agua``, tocada quando a recarga começa (``CombatantAudio``, junto do clipe ``recarga_entra``): a mão
    largando o apoio e fechando na alça canelada (um roçar e três estalinhos de plástico) e a primeira bombada, em
    ``ENTRA``. As outras bombadas são ``cartucho_agua``, uma a cada ciclo que começa."""
    r = np.random.default_rng(31); fim = ENTRA + sum(TEMPOS); out = np.zeros(int((fim + 0.06) * SR))
    por(out, passa_faixa(r.standard_normal(int(0.22 * SR)), 2500, 7000, 2) * envelope(0.22, 0.04, 0.08) * 0.12, 0.03)
    for k, onde in enumerate((ENTRA - 0.06, ENTRA - 0.045, ENTRA - 0.03)):
        estalo = tom(0.02, 1500 + 300 * k, 0.003) * 0.4 + passa_faixa(r.standard_normal(int(0.02 * SR)), 2500, 7000) * envelope(0.02, 0.001, 0.003) * 0.4
        por(out, estalo, onde, 0.5)
    por(out, bombada(41), ENTRA)
    out = nivel(out, -8.0); gravar('recarga_agua', estereo(out), SR); print('recarga_agua', ['%.1f' % v for v in medir(out)])


def cartuchos():
    for k in range(3):
        a = nivel(bombada(42 + k), -8.0); gravar(f'cartucho_agua_{k + 1}', estereo(a), SR); print('cartucho_agua_%d' % (k + 1), ['%.1f' % v for v in medir(a)])


def recarga_fim():
    # toca quando o pente enche, no fim do clipe (CombatantAudio): as bombadas já estão no clipe; aqui só o último "tic" da
    # válvula travando, baixinho
    out = np.zeros(int(0.12 * SR)); por(out, tom(0.06, 1500, 0.006) * 0.5 + tom(0.06, 420, 0.02), 0.0)
    out = nivel(out, -20.0); gravar('recarga_fim_agua', estereo(out), SR); print('recarga_fim_agua', ['%.1f' % v for v in medir(out)])


def respingos():
    for k in range(3):
        r = np.random.default_rng(50 + k); dur = 0.3
        a = varre(r.standard_normal(int(dur * SR)), 6000, 900) * envelope(dur, 0.002, 0.05)
        for _ in range(3):
            onde = 0.05 + 0.18 * r.random(); d = 0.02; p = tom(d, 2200 + 1500 * r.random(), 0.004) * envelope(d, 0.001, 0.006)
            por(a, p, onde, 0.5)
        a = nivel(a, -9.0); gravar(f'agua_respingo_{k + 1}', estereo(a), SR); print('agua_respingo_%d' % (k + 1), ['%.1f' % v for v in medir(a)])


# ---------------------------------------------------------------- o machado
def golpes():
    for k in range(2):
        r = np.random.default_rng(60 + k); dur = 0.30
        ar = varre(r.standard_normal(int(dur * SR)), 1000, 260, 0.5) * envelope(dur, 0.03, 0.08, 1.0)
        t = t_(dur); ar *= np.exp(-((t - 0.055) / 0.03) ** 2) * 1.0 + 0.15                                # o pico logo antes do contato (0,07 s)
        rangido = passa_faixa(r.standard_normal(int(dur * SR)), 300, 700, 2) * envelope(dur, 0.01, 0.06) * (0.5 + 0.5 * np.sin(2 * np.pi * 60 * t))
        a = nivel(ar + rangido * 0.25, -6.5); gravar(f'machado_{k + 1}', estereo(a), SR); print('machado_%d' % (k + 1), ['%.1f' % v for v in medir(a)])


def forte():
    """A forte do machado (12/12): as mãos fechando no cabo, o ar da subida, baixinho, e o da descida, pesado e curto, com o
    pico logo antes do contato (0,32 s no clipe: ``conjuntos.MACHADO_CONTATO_FORTE``; a segunda mão fecha no cabo até 0,10 s,
    ``MACHADO_CABO``)."""
    r = np.random.default_rng(80); dur = 0.75; out = np.zeros(int(dur * SR))
    # a segunda mão fechando no cabo: o couro da luva e a madeira rangendo, baixinho
    for onde, d, f in ((0.03, 0.07, 520), (0.07, 0.08, 380), (0.13, 0.06, 640)):
        c = passa_faixa(r.standard_normal(int(d * SR)), f * 0.7, f * 1.6, 2) * envelope(d, 0.01, d * 0.4) * (0.5 + 0.5 * np.sin(2 * np.pi * 70 * t_(d)))
        por(out, c, onde, 0.22)
    # o ar da subida (0,10–0,22 s: as duas mãos levam a arma ao alto), baixinho
    ds = 0.16; sobe = varre(r.standard_normal(int(ds * SR)), 400, 900, 0.5) * envelope(ds, 0.06, 0.05, 1.0)
    por(out, sobe, 0.09, 0.25)
    # o ar da descida: mais grave que o do golpe, varrendo para baixo, curto como ela (0,27–0,32 s), com o pico em 0,30 s
    da, de = 0.26, 0.22
    ar = varre(r.standard_normal(int(da * SR)), 700, 180, 0.5) * envelope(da, 0.05, 0.08, 1.0)
    t = t_(da); ar *= np.exp(-((t - 0.08) / 0.04) ** 2) * 1.0 + 0.12
    rangido = passa_faixa(r.standard_normal(int(da * SR)), 250, 600, 2) * envelope(da, 0.01, 0.08) * (0.5 + 0.5 * np.sin(2 * np.pi * 55 * t))
    por(out, ar + rangido * 0.25, de, 1.0)
    a = nivel(out, -5.0); gravar('machado_forte', estereo(a), SR); print('machado_forte', ['%.1f' % v for v in medir(a)])


def acertos():
    for k in range(2):
        r = np.random.default_rng(70 + k); dur = 0.5
        baque = tom(dur, 110, 0.07) + tom(dur, 62, 0.11) * 0.6
        estalo = passa_faixa(r.standard_normal(int(dur * SR)), 1200, 5000, 2) * envelope(dur, 0.001, 0.012)
        carne = passa_baixa(r.standard_normal(int(dur * SR)), 900) * envelope(dur, 0.004, 0.06) * (1 + 0.4 * np.sin(2 * np.pi * 45 * t_(dur)))
        a = nivel(baque + estalo * 0.6 + carne * 0.8, -4.0); gravar(f'machado_acerto_{k + 1}', estereo(a), SR); print('machado_acerto_%d' % (k + 1), ['%.1f' % v for v in medir(a)])


if __name__ == '__main__':
    tiros(); recarga(); cartuchos(); recarga_fim(); respingos(); golpes(); forte(); acertos()
