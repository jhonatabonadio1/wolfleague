"""Os sons do poder de gelo (07/12), sintetizados: vento filtrado, estalos e parciais de vidro.
Uso: python3 src/tools/lobo/gelo/sons.py src/assets/audio"""
import numpy as np, sys, wave
from scipy import signal
SR = 44100
rng = np.random.default_rng(712)

def t(seg): return np.arange(int(SR * seg)) / SR
def env(n, ataque, queda):
    x = np.arange(n) / SR
    return np.minimum(x / max(ataque, 1e-4), 1.0) * np.exp(-np.maximum(x - ataque, 0) / queda)
def faixa(x, baixo, alto):
    sos = signal.butter(2, [baixo, alto], btype='band', fs=SR, output='sos'); return signal.sosfilt(sos, x)
def passa_baixa(x, corte):
    return signal.sosfilt(signal.butter(2, corte, btype='low', fs=SR, output='sos'), x)
def vento(seg, de, ate, largura=0.6):
    """Ruído numa faixa que desliza de 'de' a 'ate' Hz."""
    n = int(SR * seg); r = rng.standard_normal(n); out = np.zeros(n); blocos = 24
    for k in range(blocos):
        a, b = k * n // blocos, min((k + 2) * n // blocos, n); f = de * (ate / de) ** (k / (blocos - 1))
        out[a:b] += faixa(r, f * (1 - largura / 2), min(f * (1 + largura / 2), SR * 0.45))[a:b] * np.hanning(b - a)
    return out
def vidro(seg, n_parciais, f_min, f_max, espalha, queda=0.25):
    """Parciais agudas com começos espalhados: gelo quebrando/tinindo."""
    n = int(SR * seg); out = np.zeros(n); x = t(seg)
    for _ in range(n_parciais):
        f = rng.uniform(f_min, f_max); ini = int(rng.uniform(0, espalha) * SR); d = rng.uniform(0.3, 1.0) * queda
        m = n - ini; out[ini:] += np.sin(2 * np.pi * f * x[:m] + rng.uniform(0, 6.28)) * np.exp(-x[:m] / d) * rng.uniform(0.3, 1.0)
    return out
def estalos(seg, quantos, forca=1.0):
    n = int(SR * seg); out = np.zeros(n)
    for _ in range(quantos):
        i = int(rng.uniform(0, seg * 0.9) * SR); L = int(rng.uniform(0.002, 0.012) * SR)
        out[i:i + L] += rng.standard_normal(min(L, n - i)) * np.exp(-np.arange(min(L, n - i)) / (L * 0.3)) * rng.uniform(0.3, 1) * forca
    return faixa(out, 1500, 12000)
def grave(seg, f0, f1, queda):
    x = t(seg); f = f1 + (f0 - f1) * np.exp(-x / 0.08); return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-x / queda)
def salva(pasta, nome, x, pico_db=-4.0, sumir=0.03):
    x = x.copy(); k = int(SR * sumir); x[-k:] *= np.linspace(1, 0, k); x[:64] *= np.linspace(0, 1, 64)
    x = x / np.abs(x).max() * 10 ** (pico_db / 20)
    with wave.open(f'{pasta}/{nome}.wav', 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(f'{nome}.wav  {len(x) / SR:.2f} s')

def soma(*partes):
    n = max(len(p) for p in partes); out = np.zeros(n)
    for p in partes: out[:len(p)] += p
    return out

pasta = sys.argv[1]
# a bola sai: um sopro que sobe e um tinido de cristal
n = int(SR * 0.75)
salva(pasta, 'gelo_disparo', soma(vento(0.6, 500, 5200) * env(int(SR * 0.6), 0.05, 0.18) * 0.9, vidro(0.75, 9, 2600, 7200, 0.06, 0.22) * 0.5, grave(0.3, 240, 110, 0.07) * 0.6))
# a bola estoura: estalo, vidro quebrando, um baque
salva(pasta, 'gelo_estouro', soma(estalos(0.35, 26, 1.4), vidro(1.2, 34, 1800, 9000, 0.18, 0.3) * 0.55, grave(0.6, 160, 55, 0.16) * 1.1, vento(0.5, 4000, 900) * env(int(SR * 0.5), 0.005, 0.12) * 0.7))
# o aviso da área: o frio chegando, subindo por 2 s
x = t(2.0); sobe = (x / 2.0) ** 1.6
salva(pasta, 'gelo_area_aviso', soma(vento(2.0, 300, 3800, 0.8) * sobe * (0.8 + 0.2 * np.sin(2 * np.pi * 7 * x)), vidro(2.0, 26, 2200, 6500, 1.9, 0.35) * 0.35 * sobe, np.sin(2 * np.pi * np.cumsum(90 + 160 * sobe) / SR) * sobe * 0.35), sumir=0.06)
# a área congela: baque fundo, o gelo fechando, a cauda de cristal
salva(pasta, 'gelo_area_congela', soma(grave(1.0, 190, 42, 0.3) * 1.3, estalos(0.6, 60, 1.5), vidro(1.9, 60, 1500, 9500, 0.45, 0.42) * 0.6, vento(1.4, 5000, 500) * env(int(SR * 1.4), 0.01, 0.4) * 0.8), pico_db=-3.0)
# fui pego: a geada estalando perto do ouvido
salva(pasta, 'gelo_pego', soma(estalos(0.6, 34, 1.0), vento(0.6, 3000, 6500) * env(int(SR * 0.6), 0.02, 0.2) * 0.5, vidro(0.6, 10, 3000, 8000, 0.25, 0.15) * 0.4), pico_db=-7.0)
# o uivo de gelo (por baixo do rugido): vento frio que cresce e cristais
x = t(1.7); cresce = np.minimum(x / 1.2, 1.0) ** 1.3 * np.minimum((1.7 - x) / 0.25, 1.0)
# (o uivo antigo: a conta fica só para a sequência de sorteios dos sons seguintes não mudar; o som novo está no fim)
_ = soma(vento(1.7, 600, 2600, 0.9) * cresce * (0.85 + 0.15 * np.sin(2 * np.pi * 5 * x)), vidro(1.7, 30, 2400, 7000, 1.5, 0.3) * 0.4 * cresce)
# a bola se formando nas mãos: um zumbido de cristal que sobe e fica
x = t(1.3); sobe = np.minimum(x / 0.5, 1.0) ** 1.4
salva(pasta, 'gelo_carga', soma(np.sin(2 * np.pi * np.cumsum(180 + 240 * sobe) / SR) * sobe * 0.3, vento(1.3, 900, 4200, 0.7) * sobe * 0.6, vidro(1.3, 22, 2600, 7600, 1.0, 0.28) * 0.45 * sobe), pico_db=-6.0, sumir=0.25)

# o uivo de gelo (por baixo do rugido). Jhon, 07/12: "quero um som mais
# impactante de fundo" — era só vento e cristais, sem peso. Agora: um baque
# fundo na largada, um ronco grave que cresce, a nevasca abrindo, e a subida
# no fim que entrega para o estouro (gelo_uivo_fim).
def ronco(seg, notas, corte_de, corte_ate):
    """Dentes de serra graves, desafinados, com o filtro abrindo."""
    x = t(seg); out = np.zeros(len(x))
    for f in notas:
        for d in (-0.006, 0.0, 0.007):
            out += signal.sawtooth(2 * np.pi * f * (1 + d) * x + rng.uniform(0, 6.28))
    n = len(x); blocos = 16; filtrado = np.zeros(n)
    for k in range(blocos):
        i, j = k * n // blocos, min((k + 2) * n // blocos, n); c = corte_de * (corte_ate / corte_de) ** (k / (blocos - 1))
        filtrado[i:j] += passa_baixa(out, c)[i:j] * np.hanning(j - i)
    return filtrado / 6.0
x = t(1.7); cresce = np.minimum(x / 1.3, 1.0) ** 1.4
largada = soma(grave(0.9, 150, 38, 0.32) * 1.5, estalos(0.12, 10, 1.0) * 0.8, passa_baixa(rng.standard_normal(int(SR * 0.5)), 220) * env(int(SR * 0.5), 0.004, 0.14) * 1.2)
subida = vento(0.7, 500, 6500, 0.7) * (t(0.7) / 0.7) ** 2.2
salva(pasta, 'gelo_uivo', soma(
    largada,
    ronco(1.7, (41.2, 61.7, 82.4), 140, 900) * (0.35 + 0.65 * cresce) * (0.82 + 0.18 * np.sin(2 * np.pi * 9 * x)) * 1.1,
    vento(1.7, 220, 1900, 1.1) * cresce * (0.8 + 0.2 * np.sin(2 * np.pi * 5 * x)) * 1.5,
    vento(1.7, 1800, 5200, 0.8) * cresce ** 2 * 0.5,
    vidro(1.7, 34, 2400, 7600, 1.5, 0.3) * 0.3 * cresce,
    np.concatenate([np.zeros(int(SR * 1.0)), subida * 0.9])), pico_db=-2.5, sumir=0.08)
# o uivo chegou ao fim (o escudo encheu): o estouro de gelo, grave e com cauda de cristal
salva(pasta, 'gelo_uivo_fim', soma(
    grave(1.3, 180, 34, 0.38) * 1.7,
    passa_baixa(rng.standard_normal(int(SR * 0.7)), 260) * env(int(SR * 0.7), 0.003, 0.2) * 1.5,
    estalos(0.3, 40, 1.6),
    vento(1.2, 5200, 600) * env(int(SR * 1.2), 0.008, 0.3) * 0.9,
    vidro(1.9, 54, 1700, 9500, 0.35, 0.45) * 0.5), pico_db=-2.0)
# as garras cravam no chão (a ultimate): o golpe mais pesado de todos — pancada
# seca, o chão rachando, o tremor que fica, e o gelo fechando por cima
tremor = passa_baixa(rng.standard_normal(int(SR * 1.4)), 110) * env(int(SR * 1.4), 0.01, 0.42) * 2.2
pancada = np.tanh(soma(grave(1.4, 150, 30, 0.45) * 2.0, grave(0.25, 420, 90, 0.05) * 1.0) * 1.6)
salva(pasta, 'gelo_golpe', soma(
    pancada * 1.6, tremor,
    estalos(0.5, 70, 1.8),
    np.concatenate([np.zeros(int(SR * 0.05)), estalos(0.8, 40, 1.0)]),
    vento(1.1, 6000, 400) * env(int(SR * 1.1), 0.005, 0.28) * 0.9,
    vidro(2.0, 60, 1500, 9000, 0.5, 0.45) * 0.45), pico_db=-1.5)

# ---- 08/12, à tarde -------------------------------------------------------
# Sorteios próprios daqui para baixo: mexer nestes não muda os de cima.
rng = np.random.default_rng(812)
# a bola estoura (Jhon: "a explosão dele no inimigo precisa ser mais impactante"):
# a pancada grave na frente, o estalo seco, o gelo quebrando em volta e a cauda de vidro
pancada = np.tanh(soma(grave(0.9, 210, 40, 0.24) * 1.8, grave(0.18, 520, 120, 0.035) * 1.1) * 1.5)
salva(pasta, 'gelo_estouro', soma(
    pancada * 1.5,
    passa_baixa(rng.standard_normal(int(SR * 0.5)), 240) * env(int(SR * 0.5), 0.003, 0.13) * 1.4,
    estalos(0.4, 50, 1.9),
    vento(0.7, 5500, 700) * env(int(SR * 0.7), 0.004, 0.17) * 1.0,
    vidro(1.4, 48, 1700, 9500, 0.2, 0.34) * 0.55), pico_db=-1.5)
# o aviso da área, agora curto (a ultimate congela 0,4 s depois de apertar):
# o ar sendo puxado, subindo depressa, para o golpe fechar em cima
x = t(0.45); sobe = (x / 0.45) ** 1.8
salva(pasta, 'gelo_area_aviso', soma(
    vento(0.45, 350, 4800, 0.9) * sobe * 1.2,
    vidro(0.45, 14, 2400, 7000, 0.4, 0.2) * 0.3 * sobe,
    np.sin(2 * np.pi * np.cumsum(80 + 240 * sobe) / SR) * sobe * 0.5), pico_db=-5.0, sumir=0.02)

# ---- 11/12 ------------------------------------------------------------------
# Jhon: "melhore os sons da eve winter, o poder, uivar (mais marcante) e etc." — e, ouvindo a primeira versão (um uivo
# sintetizado como voz, por formantes): "não ficou, esse uivinho fininho de fantasma; troque por mais barulho de gelo,
# o mesmo para os outros sons; coloque gelo congelado". Então, sem voz nenhuma: o lobo de gelo uiva com o rugido de
# sempre e o GELO em volta. Os sons de cima continuam no arquivo como registro; o que o jogo toca é o que está aqui:
# - ``estalo_gelo``: o estalo passado por ressonadores (os modos de uma placa de gelo) no lugar das senoides;
# - ``rachadura``: as rachaduras que correm (estalos espalhados, que se juntam no fim);
# - ``congelar``: o gelo se formando — estalos miúdos cada vez mais densos e o chiado dos cristais subindo;
# - ``gemido``: o gemido grave da placa de gelo (o lago congelado rangendo), com os estalos fundos dela;
# - ``gelo_rugido``: o rugido do lobo de gelo, que o WorldAudio toca no lugar do ``lobo_rugido``: o rugido de sempre
#   com o gelo rachando no estouro dele e congelando enquanto ele sustenta.
rng = np.random.default_rng(1112)


def ressoa(x, modos):
    """``x`` por ressonadores em paralelo: ``modos`` = [(Hz, Q, ganho)]. O que faz um estalo soar como o material."""
    out = np.zeros(len(x))
    for f, q, g in modos:
        if f >= SR * 0.45: continue
        b, a = signal.iirpeak(f, q, fs=SR); out += signal.lfilter(b, a, x) * g
    return out


MODOS_GELO = [(1180, 28, 1.0), (2060, 40, 0.8), (3370, 55, 0.7), (5240, 70, 0.5), (7900, 80, 0.3), (11200, 60, 0.15)]


def estalo_gelo(forca=1.0, escala=1.0, surdo=0.5, dura=0.22):
    """Um estalo de gelo: o impulso com um sopro curto, pelos modos da placa (``escala`` muda o tamanho dela: menor
    que 1, placa maior, mais grave) e um baque surdo por baixo."""
    n = int(SR * dura); x = np.zeros(n); x[0] = 1.0
    x[:int(SR * 0.004)] += rng.standard_normal(int(SR * 0.004)) * np.linspace(1, 0, int(SR * 0.004)) * 0.6
    y = ressoa(x, [(f * escala * rng.uniform(0.97, 1.03), q, g) for f, q, g in MODOS_GELO])
    y += ressoa(x, [(130 * escala, 9, 1.0)]) * surdo * 2.5
    return y / (np.abs(y).max() + 1e-9) * forca * rng.uniform(0.6, 1.0)


def rachadura(seg, quantos, de=0.0, ate=None, escala=(0.8, 1.3), acelera=1.0, forca=1.0):
    """Rachaduras correndo pelo gelo: estalos espalhados entre ``de`` e ``ate`` s (``acelera`` < 1 junta-os no fim)."""
    n = int(SR * seg); out = np.zeros(n); ate = seg if ate is None else ate
    for _ in range(quantos):
        q = rng.random() ** acelera; i = int((de + (ate - de) * q) * SR); e = estalo_gelo(forca, rng.uniform(*escala), rng.uniform(0.2, 0.7))
        m = min(len(e), n - i)
        if m > 0: out[i:i + m] += e[:m]
    return out


def congelar(seg, de=0.0, ate=None, densidade=(20, 160), forca=1.0, chiado=0.5):
    """O gelo se formando: estalos miúdos e agudos (placas pequenas) cada vez mais densos, de ``densidade[0]`` a
    ``densidade[1]`` por segundo, e o chiado dos cristais, que sobe junto."""
    n = int(SR * seg); out = np.zeros(n); ate = seg if ate is None else ate; x = t(seg)
    i = int(de * SR)
    while i < int(ate * SR):
        u = (i / SR - de) / max(ate - de, 1e-3); taxa = densidade[0] + (densidade[1] - densidade[0]) * u
        e = estalo_gelo(forca * rng.uniform(0.3, 0.8), rng.uniform(1.6, 2.8), 0.08, 0.06); m = min(len(e), n - i)
        if m > 0: out[i:i + m] += e[:m]
        i += int(SR * rng.exponential(1.0 / taxa))
    sobe = np.clip((x - de) / max(ate - de, 1e-3), 0, 1)
    out += faixa(rng.standard_normal(n), 3000, 11000) * sobe ** 1.5 * chiado * forca * 0.25
    return out


def gemido(seg, notas=(52.0, 78.0, 117.0), ganho=1.0, cai=0.5, fundos=6):
    """O gemido da placa de gelo: senoides graves escorregando devagar, com tremor, por ressonadores — e os estalos
    fundos de uma placa grande (escala 0,35) espalhados por cima."""
    x = t(seg); n = len(x); out = np.zeros(n)
    for f in notas:
        desl = 1 + 0.06 * np.sin(2 * np.pi * rng.uniform(0.3, 0.8) * x + rng.uniform(0, 6)) + 0.02 * passa_baixa(rng.standard_normal(n), 6) * 30
        out += np.sin(2 * np.pi * np.cumsum(f * desl) / SR) * (0.7 + 0.3 * np.sin(2 * np.pi * rng.uniform(4, 9) * x))
    out = ressoa(out / len(notas), [(f, 12, 1.0) for f in notas] + [(210, 10, 0.5)])
    out = out / (np.abs(out).max() + 1e-9) * np.minimum(x / 0.08, 1.0) * np.exp(-np.maximum(x - seg * 0.55, 0) / cai)
    for _ in range(fundos):
        i = int(rng.uniform(0.0, seg * 0.8) * SR); e = estalo_gelo(rng.uniform(0.5, 1.0), rng.uniform(0.3, 0.45), 1.2, 0.35); m = min(len(e), n - i)
        if m > 0: out[i:i + m] += e[:m] * 0.9
    return out * ganho


def ler_wav(caminho):
    with wave.open(caminho) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float) / 32768
        return a.reshape(-1, w.getnchannels()).mean(1), w.getframerate()


def atraso(x, seg):
    return np.concatenate([np.zeros(int(SR * seg)), x])


def salva_rms(pasta, nome, x, rms_db, pico_db=-1.0, sumir=0.08):
    """Como ``salva``, mas no volume médio ``rms_db`` (o pico só não passa de ``pico_db``, apertado macio): para o som
    que substitui outro e tem de ficar no mesmo volume dele (o rugido)."""
    x = x.copy(); k = int(SR * sumir); x[-k:] *= np.linspace(1, 0, k); x[:64] *= np.linspace(0, 1, 64)
    x *= 10 ** (rms_db / 20) / (np.sqrt((x ** 2).mean()) + 1e-9); teto = 10 ** (pico_db / 20)
    x = np.tanh(x / teto) * teto
    with wave.open(f'{pasta}/{nome}.wav', 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
    print(f'{nome}.wav  {len(x) / SR:.2f} s  rms {20 * np.log10(np.sqrt((x ** 2).mean())):.1f} dB')


# o uivo de gelo, por baixo do rugido (22 m): a largada com a placa rachando e um baque fundo, o gemido do gelo
# crescendo com o rugido, o chão congelando em estalos cada vez mais juntos, o vento frio, e a subida que entrega
# para o estouro. 1,7 s como antes (o visual).
x = t(1.7); cresce = np.minimum(x / 1.3, 1.0) ** 1.3
salva(pasta, 'gelo_uivo', soma(
    grave(0.9, 130, 30, 0.3) * 1.6,
    rachadura(0.5, 14, 0.0, 0.35, (0.5, 1.0), forca=1.0),
    gemido(1.7, (49.0, 73.5, 110.0), ganho=1.1, cai=0.6, fundos=7) * (0.4 + 0.6 * cresce),
    congelar(1.7, 0.2, 1.65, (14, 150), forca=0.8, chiado=0.6),
    vento(1.7, 220, 2200, 1.1) * cresce * 0.9,
    rachadura(1.7, 16, 0.6, 1.65, (0.7, 1.3), acelera=0.6, forca=0.6),
    atraso(vento(0.7, 500, 6500, 0.7) * (t(0.7) / 0.7) ** 2.2, 1.0) * 0.8), pico_db=-2.0, sumir=0.08)

# o rugido do lobo de gelo (o que todos ouvem, 45 m): o rugido de sempre, com a placa de gelo rachando no estouro dele
# (0,22 s, quando o pé bate no chão) e o chão congelando enquanto ele sustenta; nenhuma voz por cima
rugido, _ = ler_wav(f'{pasta}/lobo_rugido_1.wav')
# (desde 12/12 o lobo de gelo ruge com o rugido de sempre: este não se grava mais, mas a conta continua aqui para os sons
# de baixo, que tiram do mesmo sorteio, saírem iguais)
descarta = lambda *a, **k: None
descarta(pasta, 'gelo_rugido', soma(
    rugido,
    atraso(rachadura(0.6, 16, 0.0, 0.4, (0.45, 0.9), acelera=1.4, forca=1.0), 0.2) * 0.55,
    atraso(estalo_gelo(1.0, 0.4, 1.3, 0.4), 0.22) * 0.6,
    gemido(2.0, (55.0, 82.0, 123.0), ganho=0.5, cai=0.5, fundos=4) * 0.6,
    congelar(2.0, 0.45, 1.9, (12, 120), forca=0.6, chiado=0.5) * 0.7,
    faixa(rugido, 1800, 7000) * 0.25), rms_db=-12.9, pico_db=-1.0, sumir=0.1)

# o uivo chegou ao fim (o escudo encheu): a placa de gelo estoura
salva(pasta, 'gelo_uivo_fim', soma(
    grave(1.3, 190, 32, 0.4) * 1.8,
    passa_baixa(rng.standard_normal(int(SR * 0.6)), 240) * env(int(SR * 0.6), 0.003, 0.18) * 1.5,
    estalo_gelo(1.6, 0.5, 1.0, 0.4) * 1.3,
    rachadura(0.7, 44, 0.0, 0.45, (0.7, 1.6), acelera=0.5, forca=1.0),
    vento(1.2, 5200, 600) * env(int(SR * 1.2), 0.008, 0.3) * 0.9,
    congelar(1.9, 0.3, 1.8, (90, 20), forca=0.6, chiado=0.3),
    vidro(1.9, 30, 1700, 9500, 0.3, 0.45) * 0.3), pico_db=-2.0)

# a bola se formando nas mãos: o gelo congelando entre as palmas, cada vez mais denso, e um zumbido de cristal que sobe
x = t(1.3); sobe = np.minimum(x / 0.5, 1.0) ** 1.4
salva(pasta, 'gelo_carga', soma(
    np.sin(2 * np.pi * np.cumsum(170 + 260 * sobe) / SR) * sobe * 0.25,
    vento(1.3, 900, 4200, 0.7) * sobe * 0.45,
    congelar(1.3, 0.05, 1.25, (16, 170), forca=0.9, chiado=0.7),
    rachadura(1.3, 10, 0.3, 1.25, (1.0, 1.6), acelera=0.6, forca=0.5)), pico_db=-6.0, sumir=0.25)

# a bola sai: um sopro que sobe e o estalo do gelo soltando das mãos
salva(pasta, 'gelo_disparo', soma(
    vento(0.6, 500, 5200) * env(int(SR * 0.6), 0.05, 0.18) * 0.9,
    estalo_gelo(1.0, 1.2, 0.4), rachadura(0.3, 8, 0.0, 0.12, (1.0, 1.6), forca=0.6),
    grave(0.3, 240, 110, 0.07) * 0.6), pico_db=-4.0)

# a bola estoura no que acertou: a pancada grave, a placa rachando em volta e o gelo fechando por cima do alvo
pancada = np.tanh(soma(grave(0.9, 210, 40, 0.24) * 1.8, grave(0.18, 520, 120, 0.035) * 1.1) * 1.5)
salva(pasta, 'gelo_estouro', soma(
    pancada * 1.5,
    passa_baixa(rng.standard_normal(int(SR * 0.5)), 240) * env(int(SR * 0.5), 0.003, 0.13) * 1.4,
    estalo_gelo(1.5, 0.7, 0.9, 0.35) * 1.1,
    rachadura(0.6, 32, 0.0, 0.4, (0.8, 1.5), acelera=0.6, forca=0.9),
    vento(0.7, 5500, 700) * env(int(SR * 0.7), 0.004, 0.17) * 0.9,
    congelar(1.4, 0.15, 1.3, (120, 25), forca=0.7, chiado=0.35),
    vidro(1.4, 24, 1700, 9500, 0.2, 0.34) * 0.3), pico_db=-1.5)

# as garras cravam no chão (a ultimate): a pancada mais pesada, o chão rachando para longe, o tremor, e o gelo
# fechando por cima de tudo
tremor = passa_baixa(rng.standard_normal(int(SR * 1.4)), 110) * env(int(SR * 1.4), 0.01, 0.42) * 2.2
pancada = np.tanh(soma(grave(1.4, 150, 28, 0.45) * 2.0, grave(0.25, 420, 90, 0.05) * 1.0) * 1.6)
salva(pasta, 'gelo_golpe', soma(
    pancada * 1.6, tremor,
    estalo_gelo(1.8, 0.4, 1.2, 0.45) * 1.3,
    rachadura(1.2, 60, 0.02, 1.0, (0.5, 1.3), acelera=0.5, forca=1.0),
    gemido(2.0, (46.0, 69.0, 104.0), ganho=0.7, cai=0.5, fundos=5) * 0.7,
    vento(1.1, 6000, 400) * env(int(SR * 1.1), 0.005, 0.28) * 0.8,
    congelar(2.0, 0.3, 1.9, (140, 30), forca=0.8, chiado=0.4),
    vidro(2.0, 30, 1500, 9000, 0.5, 0.45) * 0.3), pico_db=-1.5)

# o aviso da área (0,45 s): o ar sendo puxado e o gelo começando a estalar, subindo para o golpe
x = t(0.45); sobe = (x / 0.45) ** 1.8
salva(pasta, 'gelo_area_aviso', soma(
    vento(0.45, 350, 4800, 0.9) * sobe * 1.2,
    congelar(0.45, 0.03, 0.44, (30, 220), forca=0.7, chiado=0.6),
    np.sin(2 * np.pi * np.cumsum(80 + 240 * sobe) / SR) * sobe * 0.5), pico_db=-5.0, sumir=0.02)

# a área congela: o baque fundo, as rachaduras correndo e o gelo fechando até a borda
salva(pasta, 'gelo_area_congela', soma(
    grave(1.0, 190, 40, 0.3) * 1.3,
    estalo_gelo(1.4, 0.6, 1.0, 0.4),
    rachadura(1.1, 50, 0.0, 0.9, (0.7, 1.5), acelera=0.7, forca=0.9),
    congelar(1.9, 0.2, 1.8, (160, 30), forca=0.8, chiado=0.45),
    gemido(1.9, (58.0, 87.0, 130.0), ganho=0.5, cai=0.4, fundos=4) * 0.5,
    vento(1.4, 5000, 500) * env(int(SR * 1.4), 0.01, 0.4) * 0.6,
    vidro(1.9, 24, 1500, 9500, 0.45, 0.42) * 0.25), pico_db=-3.0)

# fui pego: a geada fechando perto do ouvido
salva(pasta, 'gelo_pego', soma(
    rachadura(0.6, 14, 0.0, 0.5, (1.1, 1.8), forca=0.7),
    congelar(0.6, 0.02, 0.58, (60, 200), forca=0.8, chiado=0.6),
    vento(0.6, 3000, 6500) * env(int(SR * 0.6), 0.02, 0.2) * 0.35), pico_db=-7.0)


# ------------------------------------------------------------------------------------------------ 12/12, à noite
# Jhon: "estou achando os sons do uivo e do lançamento de bola de gelo da eve winter sem sentido. deixe o rugido normal,
# barulho de escudo surgindo, barulho de neve e gelo, cristais brilhantes." O uivo de cima era o gelo ROMPENDO (o
# gemido grave da placa, rachaduras, baques) por baixo de um rugido também rachando; a bola, um sopro com um estalo.
# Agora: o rugido é o de sempre (WorldAudio, `lobo_rugido`), e o gelo é neve soprando, gelo miúdo tilintando e cristais
# brilhando (notas agudas de vidro, numa escala, com o batimento que faz o brilho); o fim do uivo é um escudo surgindo
# (a pancada, a casca travando e o ar empurrado do escudo do lobo comum, `tools/sons/uivo.py`, sem a eletricidade, e os
# cristais abrindo); e a bola se forma num brilho que sobe e sai num sopro com um "tim" de cristal. Estes quatro
# sobrescrevem os de cima (gelo_uivo, gelo_uivo_fim, gelo_carga, gelo_disparo), com o seu próprio sorteio.
rng = np.random.default_rng(1212)

# As notas dos cristais: mi maior pentatônico, da 6ª à 8ª oitava (de 1,3 a 6,6 kHz). Numa escala, o tilintar soa como
# brilho; em frequências soltas, como vidro quebrando.
NOTAS_CRISTAL = [f * m for m in (1, 2, 4) for f in (1318.5, 1480.0, 1661.2, 1975.5, 2217.5) if f * m < 7000]
# Os parciais de um sino de vidro pequeno (em vezes a nota) e o peso de cada um.
SINO = ((1.0, 1.0), (2.32, 0.45), (4.25, 0.2), (6.63, 0.08))


def cristal(f, dura=0.8, ganho=1.0):
    """Um cristal soando: os parciais do sino, cada um em dois tons a 0,15% um do outro (o batimento é o "brilho"), com
    o ataque macio (4 ms, sem clique) e os agudos apagando antes."""
    x = t(dura); out = np.zeros(len(x))
    for k, (r, g) in enumerate(SINO):
        fr = f * r
        if fr > SR * 0.45: continue
        q = dura / (1.0 + 1.6 * k)
        for d in (1 - 0.0015, 1 + 0.0015):
            out += np.sin(2 * np.pi * fr * d * x + rng.uniform(0, 6.28)) * g * np.exp(-x / (q * 0.45))
    return out * np.minimum(x / 0.004, 1.0) * ganho * 0.5


def cristais(seg, quantos, de=0.0, ate=None, notas=None, acelera=1.0, dura=(0.4, 1.1), ganho=1.0):
    """Cristais tilintando espalhados entre ``de`` e ``ate`` s (``acelera`` < 1 junta-os no fim), cada um uma nota da
    escala."""
    n = int(SR * seg); out = np.zeros(n); ate = seg if ate is None else ate; notas = notas or NOTAS_CRISTAL
    for _ in range(quantos):
        i = int((de + (ate - de) * rng.random() ** acelera) * SR)
        c = cristal(rng.choice(notas), rng.uniform(*dura), rng.uniform(0.35, 1.0) * ganho); m = min(len(c), n - i)
        if m > 0: out[i:i + m] += c[:m]
    return out


def acorde(seg, notas, dura=1.2, abre=0.02, ganho=1.0):
    """Um acorde de cristais, nota a nota quase juntas (``abre`` s entre a primeira e a última)."""
    n = int(SR * seg); out = np.zeros(n)
    for k, f in enumerate(notas):
        i = int(abre * k / max(len(notas) - 1, 1) * SR); c = cristal(f, dura * rng.uniform(0.85, 1.15), ganho); m = min(len(c), n - i)
        out[i:i + m] += c[:m]
    return out


def purpurina(seg, de=0.0, ate=None, densidade=(30, 200), ganho=1.0, banda=(6000, 12500)):
    """O ar brilhando: grãos miúdos de tom muito agudo (3 a 9 ms), cada vez mais (ou menos) juntos."""
    n = int(SR * seg); out = np.zeros(n); ate = seg if ate is None else ate
    i = int(de * SR)
    while i < int(ate * SR):
        u = (i / SR - de) / max(ate - de, 1e-3); taxa = densidade[0] + (densidade[1] - densidade[0]) * u
        L = int(rng.uniform(0.003, 0.009) * SR); m = min(L, n - i)
        if m > 0:
            g = np.sin(2 * np.pi * rng.uniform(*banda) * np.arange(m) / SR) * np.hanning(L)[:m]
            out[i:i + m] += g * rng.uniform(0.2, 1.0)
        i += int(SR * rng.exponential(1.0 / max(taxa, 1e-3)))
    return out * ganho * 0.5


def neve(seg, ganho=1.0, rajadas=1.0):
    """Neve soprando: o vento médio com rajadas lentas (de 0,6 a 1,4 por segundo) e o chiado fino da neve por cima."""
    x = t(seg); n = len(x)
    rajada = 0.55 + 0.45 * np.sin(2 * np.pi * rng.uniform(0.6, 1.4) * x + rng.uniform(0, 6)) * rajadas
    corpo = vento(seg, rng.uniform(500, 800), rng.uniform(1800, 2600), 0.9) * rajada
    chiado = faixa(rng.standard_normal(n), 4500, 11000) * (0.6 + 0.4 * rajada) * 0.35
    return (corpo + chiado) * ganho


# O uivo (toca junto do rugido, do começo ao fim: o lugar do `lobo_uivo_energia`): a neve sopra e cresce, o gelo miúdo
# tilinta cada vez mais junto e os cristais brilham cada vez mais, até a subida que entrega para o escudo. Nada grave:
# o grave é do rugido.
x = t(1.7); cresce = np.minimum(x / 1.4, 1.0) ** 1.2
# (desde 12/12, mais tarde, o gelo_uivo é uma gravação do Jhon, montada à parte em tools/lobo/gelo/: este não se grava)
descarta(pasta, 'gelo_uivo', soma(
    neve(1.7, 0.9) * (0.35 + 0.65 * cresce),
    congelar(1.7, 0.1, 1.65, (10, 90), forca=0.35, chiado=0.4),
    cristais(1.7, 26, 0.05, 1.6, acelera=0.7, dura=(0.35, 0.9), ganho=0.8),
    purpurina(1.7, 0.1, 1.68, (20, 260), 0.9),
    atraso(vento(0.6, 900, 7000, 0.6) * (t(0.6) / 0.6) ** 2.0, 1.1) * 0.6), rms_db=-18.5, pico_db=-3.0, sumir=0.06)

# O escudo surgindo (o rugido terminou e o escudo encheu: o lugar do `lobo_uivo_escudo`): o escudo do lobo comum sem a
# eletricidade — a pancada que desce, a casca travando, o ar empurrado — e, no lugar dos raios e do zumbido, os cristais
# abrindo num acorde, o brilho se espalhando e a neve levantada pelo ar.
x = t(1.6)
pancada = np.tanh(grave(1.0, 170, 40, 0.32) * 1.5)
trava = faixa(rng.standard_normal(int(0.16 * SR)), 140, 620) * np.exp(-t(0.16) / 0.03)
u = np.clip(x / 0.5, 0, 1); ruido = rng.standard_normal(len(x))
vum = (faixa(ruido, 500, 1500) * (1 - u) + faixa(ruido, 100, 420) * u) * np.minimum(x / 0.012, 1.0) * np.exp(-x / 0.28)
salva_rms(pasta, 'gelo_uivo_fim', soma(
    pancada * 1.1, trava * 1.4, vum * 1.5,
    acorde(1.6, (1318.5, 1975.5, 2637.0, 3322.4, 3951.1), dura=1.3, abre=0.05, ganho=1.1),
    cristais(1.6, 16, 0.04, 0.9, acelera=1.6, dura=(0.3, 0.8), ganho=0.6),
    purpurina(1.6, 0.0, 1.2, (260, 15), 1.0),
    vento(1.1, 5500, 700) * env(int(SR * 1.1), 0.006, 0.3) * 0.5,
    neve(1.6, 0.4) * np.exp(-x / 0.5)), rms_db=-14.5, pico_db=-1.5, sumir=0.3)

# A bola se formando nas mãos: a neve puxada para dentro (o vento subindo), o brilho se juntando cada vez mais rápido e
# mais agudo, e um acorde de cristal crescendo por baixo até a bola estar pronta.
x = t(1.3); sobe = np.minimum(x / 0.9, 1.0) ** 1.4
cheio = sum(np.sin(2 * np.pi * f * (1 + d) * x) for f in (1318.5, 1975.5, 2637.0) for d in (-0.002, 0.002)) / 6
salva_rms(pasta, 'gelo_carga', soma(
    vento(1.3, 700, 4200, 0.7) * sobe * 0.6,
    cristais(1.3, 22, 0.05, 1.2, notas=NOTAS_CRISTAL[3:], acelera=0.55, dura=(0.25, 0.6), ganho=0.7),
    purpurina(1.3, 0.0, 1.25, (25, 300), 0.8),
    cheio * sobe * 0.35,
    congelar(1.3, 0.1, 1.2, (8, 60), forca=0.25, chiado=0.3)), rms_db=-22.0, pico_db=-6.0, sumir=0.25)

# A bola sai: o sopro de ar frio que corre para a frente, o "tim" de cristal da bola soltando das mãos e o brilho
# ficando para trás.
x = t(0.7)
# (desde 12/12, mais tarde, o gelo_disparo é uma gravação do Jhon, montada à parte em tools/lobo/gelo/: este não se grava)
descarta(pasta, 'gelo_disparo', soma(
    vento(0.55, 600, 5600, 0.7) * env(int(SR * 0.55), 0.03, 0.14) * 1.0,
    acorde(0.7, (2637.0, 3951.1, 5274.0), dura=0.6, abre=0.012, ganho=0.9),
    purpurina(0.7, 0.0, 0.55, (220, 10), 0.8),
    estalo_gelo(0.5, 1.6, 0.2, 0.12) * 0.5,
    neve(0.7, 0.35) * env(int(SR * 0.7), 0.02, 0.2)), rms_db=-23.0, pico_db=-4.0, sumir=0.08)
