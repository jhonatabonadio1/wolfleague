"""Os sons do poder de fogo (o lobo do Barut Darkness, 11/12), sintetizados: nada de voz nem de tom — fogo de verdade
é ruído: o ronco grave da labareda (ruído marrom filtrado, respirando), o sopro que acende (ruído numa faixa que
desliza), o crepitar (estalos curtos e secos, mais densos no fogo forte) e a pancada do estouro. O rugido do lobo de
fogo é o ``lobo_rugido_1`` de sempre com a labareda acendendo por baixo, no mesmo volume médio dele.

Uso: python3 src/tools/lobo/fogo/sons.py src/assets/audio   (numpy e scipy)"""
import sys, wave
import numpy as np
from scipy import signal

SR = 44100
rng = np.random.default_rng(1112)


def t(seg):
    return np.arange(int(SR * seg)) / SR


def env(seg, ataque, queda, segura=0.0):
    x = t(seg)
    return np.minimum(x / max(ataque, 1e-4), 1.0) * np.exp(-np.maximum(x - ataque - segura, 0) / queda)


def banda(x, baixo, alto, ordem=2):
    return signal.sosfilt(signal.butter(ordem, [baixo, alto], btype='band', fs=SR, output='sos'), x)


def grave_de(x, corte):
    return signal.sosfilt(signal.butter(2, corte, btype='low', fs=SR, output='sos'), x)


def atraso(x, seg):
    return np.concatenate([np.zeros(int(SR * seg)), x])


def soma(*partes):
    n = max(len(p) for p in partes)
    out = np.zeros(n)
    for p in partes:
        out[:len(p)] += p
    return out


def labareda(seg, corte=380.0, respira=3.0, forca=1.0):
    """O ronco da labareda: ruído marrom passado por um grave que respira (a chama sobe e desce)."""
    n = int(SR * seg)
    marrom = np.cumsum(rng.standard_normal(n))
    marrom -= signal.savgol_filter(marrom, 2001 if n > 2001 else (n // 2) * 2 - 1, 2)
    marrom /= np.abs(marrom).max() + 1e-9
    x = t(seg)
    sopro = 0.75 + 0.25 * np.sin(2 * np.pi * respira * x + rng.uniform(0, 6)) * np.sin(2 * np.pi * respira * 0.37 * x + 1.0)
    corpo = grave_de(marrom, corte) * 1.6 + banda(rng.standard_normal(n), 500, 1800) * 0.25
    return corpo * sopro * forca


def sopro(seg, de, ate, largura=0.8):
    """Ruído numa faixa que desliza de ``de`` a ``ate`` Hz: o fogo acendendo (whoosh)."""
    n = int(SR * seg)
    r = rng.standard_normal(n)
    out = np.zeros(n)
    blocos = 24
    for k in range(blocos):
        a, b = k * n // blocos, min((k + 2) * n // blocos, n)
        f = de * (ate / de) ** (k / (blocos - 1))
        out[a:b] += banda(r, f * (1 - largura / 2), min(f * (1 + largura / 2), SR * 0.45))[a:b] * np.hanning(b - a)
    return out


def crepitar(seg, por_segundo, de=0.0, ate=None, forca=1.0, seco=0.6):
    """Estalos de madeira queimando: pulsos curtos, de tamanhos e alturas variados."""
    n = int(SR * seg)
    ate = seg if ate is None else ate
    out = np.zeros(n)
    k = rng.poisson(max((ate - de) * por_segundo, 1))
    for _ in range(k):
        i = int(rng.uniform(de, ate) * SR)
        L = int(rng.uniform(0.0015, 0.009) * SR)
        if i + L >= n:
            continue
        pulso = rng.standard_normal(L) * np.exp(-np.arange(L) / (L * 0.25))
        out[i:i + L] += pulso * rng.uniform(0.25, 1.0) ** 1.5 * forca
    agudo = banda(out, 1400, 9000)
    return agudo * seco + banda(out, 300, 1400) * (1 - seco) * 1.4


def pancada(seg, f0, f1, queda, forca=1.0):
    """O baque grave do estouro: a frequência cai depressa e o som se apaga."""
    x = t(seg)
    f = f1 + (f0 - f1) * np.exp(-x / 0.06)
    return np.tanh(np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-x / queda) * 1.6 * forca)


def explosao(seg, queda=0.35):
    """O ar estourando: ruído grave e cheio na frente, que se abre."""
    return grave_de(rng.standard_normal(int(SR * seg)), 700) * env(seg, 0.004, queda) * 2.2 + banda(rng.standard_normal(int(SR * seg)), 700, 5000) * env(seg, 0.002, queda * 0.4) * 0.8


def salva(pasta, nome, x, pico_db=-3.0, sumir=0.04):
    x = x.copy()
    k = int(SR * sumir)
    x[-k:] *= np.linspace(1, 0, k)
    x[:64] *= np.linspace(0, 1, 64)
    x = x / (np.abs(x).max() + 1e-9) * 10 ** (pico_db / 20)
    escreve(pasta, nome, x)


def salva_rms(pasta, nome, x, rms_db, pico_db=-1.0, sumir=0.1):
    """No volume médio ``rms_db`` (o pico apertado macio): para o som que toca no lugar de outro (o rugido)."""
    x = x.copy()
    k = int(SR * sumir)
    x[-k:] *= np.linspace(1, 0, k)
    x[:64] *= np.linspace(0, 1, 64)
    x *= 10 ** (rms_db / 20) / (np.sqrt((x ** 2).mean()) + 1e-9)
    teto = 10 ** (pico_db / 20)
    escreve(pasta, nome, np.tanh(x / teto) * teto)


def escreve(pasta, nome, x):
    with wave.open(f'{pasta}/{nome}.wav', 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())
    print(f'{nome}.wav  {len(x) / SR:.2f} s  rms {20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9):.1f} dB')


def ler(caminho):
    with wave.open(caminho) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float) / 32768
        return a.reshape(-1, w.getnchannels()).mean(1)


pasta = sys.argv[1]

# a bola sai das mãos: o sopro que sobe, a labareda rasgando o ar e um baque curto
salva(pasta, 'fogo_disparo', soma(
    sopro(0.7, 350, 3600, 0.9) * env(0.7, 0.03, 0.22) * 1.2,
    labareda(0.7, 600, 6.0) * env(0.7, 0.01, 0.25) * 0.9,
    pancada(0.3, 220, 90, 0.08, 0.7),
    crepitar(0.7, 60, 0.05, 0.6, 0.6)), pico_db=-4.0)

# a bola estoura: a pancada e o ar estourando, a bola de fogo rugindo e se apagando, as brasas estalando
salva(pasta, 'fogo_estouro', soma(
    pancada(1.0, 190, 42, 0.26, 1.2) * 1.4,
    explosao(1.0, 0.3),
    labareda(1.4, 420, 4.0) * env(1.4, 0.02, 0.45) * 1.2,
    sopro(0.9, 2800, 400, 1.0) * env(0.9, 0.005, 0.3) * 0.8,
    crepitar(1.4, 140, 0.05, 1.35, 1.0)), pico_db=-1.5)

# o aviso do chão de fogo (0,45 s): o ar sendo puxado para dentro, subindo, e o chiado do fogo pegando
x = t(0.45)
sobe = (x / 0.45) ** 1.8
salva(pasta, 'fogo_area_aviso', soma(
    sopro(0.45, 250, 3200, 1.0) * sobe * 1.3,
    labareda(0.45, 300, 8.0) * sobe * 0.8,
    crepitar(0.45, 120, 0.1, 0.44, 0.6) * sobe), pico_db=-5.0, sumir=0.02)

# o chão acende: o "whoomph" do fogo pegando de uma vez, e a labareda forte que fica rugindo e cai devagar
salva(pasta, 'fogo_area_acende', soma(
    pancada(0.9, 150, 36, 0.3, 1.1) * 1.3,
    explosao(0.8, 0.25) * 0.9,
    sopro(1.0, 300, 2400, 1.1) * env(1.0, 0.02, 0.35) * 1.1,
    labareda(2.6, 360, 2.6) * env(2.6, 0.05, 1.4, 0.4) * 1.5,
    crepitar(2.6, 110, 0.1, 2.5, 1.0)), pico_db=-2.0, sumir=0.25)

# as garras cravam no chão (a ultimate): a pancada mais pesada, o tremor e a erupção de fogo subindo
tremor = grave_de(rng.standard_normal(int(SR * 1.4)), 110) * env(1.4, 0.01, 0.4) * 2.2
salva(pasta, 'fogo_golpe', soma(
    pancada(1.4, 150, 28, 0.45, 1.3) * 1.5, tremor,
    explosao(1.0, 0.3),
    atraso(sopro(1.0, 250, 3000, 1.0) * env(1.0, 0.03, 0.35), 0.05) * 1.1,
    labareda(2.0, 420, 3.0) * env(2.0, 0.04, 0.6) * 1.1,
    crepitar(2.0, 120, 0.05, 1.9, 1.0)), pico_db=-1.5)

# quem foi pego: o fogo pegando na roupa, perto do ouvido
salva(pasta, 'fogo_pego', soma(
    sopro(0.7, 600, 2600, 0.8) * env(0.7, 0.02, 0.25) * 0.9,
    labareda(0.7, 700, 7.0) * env(0.7, 0.01, 0.3) * 0.6,
    crepitar(0.7, 160, 0.02, 0.65, 0.8, seco=0.8)), pico_db=-7.0)

# a bola se formando nas mãos: a labareda girando e crescendo entre as palmas, cada vez mais densa
x = t(1.3)
sobe = np.minimum(x / 0.55, 1.0) ** 1.4
salva(pasta, 'fogo_carga', soma(
    labareda(1.3, 500, 9.0) * sobe * 1.2,
    sopro(1.3, 400, 1800, 0.9) * sobe * 0.6,
    crepitar(1.3, 90, 0.1, 1.25, 0.7) * sobe), pico_db=-6.0, sumir=0.25)

# o uivo de fogo (por baixo do rugido): o fogo subindo em redemoinho em volta do lobo, crescendo até o fim
x = t(1.7)
cresce = np.minimum(x / 1.2, 1.0) ** 1.3
salva(pasta, 'fogo_uivo', soma(
    pancada(0.6, 130, 45, 0.18, 0.8) * 0.9,
    labareda(1.7, 380, 5.0) * (0.3 + 0.9 * cresce) * 1.3,
    sopro(1.7, 220, 2600, 1.1) * cresce * 0.8,
    crepitar(1.7, 120, 0.1, 1.65, 0.9) * (0.4 + 0.6 * cresce)), pico_db=-2.5, sumir=0.08)

# o uivo chegou ao fim (a bola acendeu nas mãos): o fogo estoura para fora
salva(pasta, 'fogo_uivo_fim', soma(
    pancada(1.3, 180, 34, 0.38, 1.2) * 1.5,
    explosao(1.0, 0.3),
    sopro(1.2, 3000, 350, 1.0) * env(1.2, 0.006, 0.35) * 0.9,
    labareda(1.9, 400, 3.2) * env(1.9, 0.02, 0.6) * 1.1,
    crepitar(1.9, 130, 0.05, 1.8, 1.0)), pico_db=-2.0)

# o rugido do lobo de fogo (o que todos ouvem, 45 m): o rugido de sempre, com a labareda acendendo no estouro dele
# (0,22 s, quando o pé bate no chão) e rugindo enquanto ele sustenta; nenhuma voz por cima
rugido = ler(f'{pasta}/lobo_rugido_1.wav')
salva_rms(pasta, 'fogo_rugido', soma(
    rugido,
    atraso(sopro(0.9, 280, 2600, 1.0) * env(0.9, 0.02, 0.3), 0.18) * 0.5,
    atraso(labareda(1.8, 380, 3.5) * env(1.8, 0.05, 0.8), 0.2) * 0.7,
    crepitar(2.0, 90, 0.25, 1.9, 0.6)), rms_db=-12.9, pico_db=-1.0)
