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
