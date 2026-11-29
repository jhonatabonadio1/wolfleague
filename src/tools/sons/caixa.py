#!/usr/bin/env python3
"""
Os sons da caixa de recompensa (a lootbox), feitos por código (pedido do Jhon,
28/11: "lootbox padrão AAA+", com som que dá vontade de abrir outra).

    python3 src/tools/sons/caixa.py        # grava em src/assets/audio/
    SAIDA=/tmp/caixa python3 src/tools/sons/caixa.py   # grava em outra pasta

Pede numpy e scipy (um venv fora do repositório serve).

A abertura, na ordem em que toca:

- caixa_chegar     0,70 s  a caixa de metal cai no chão: baque grave, estalo do ferro e o resto
                           da ressonância (com um segundo baque menor, a caixa assentando)
- caixa_tremer     1,60 s  (exatos) a caixa treme e carrega: tom que sobe duas oitavas (Ré 3 a
                           Ré 5) acelerando, chacoalhar de ferro de 8 a 28 pulsos por segundo,
                           sopro com o filtro abrindo e o volume crescendo; acaba no auge, seco
                           (o caixa_abrir entra em cima)
- caixa_abrir      1,80 s  a explosão: boom grave (90 Hz caindo a 35), estalo, o silvo da pressão
                           saindo, o brilho subindo em estéreo e a cauda de reverberação
- caixa_comum, caixa_incomum, caixa_raro, caixa_epico, caixa_lendario
                           a assinatura da raridade, quando o prêmio aparece. Uma família só —
                           o mesmo sino de cristal e o mesmo coro, em Ré maior — e cada uma
                           maior que a anterior: uma nota (0,7 s), duas (0,9 s), a tríade
                           (1,3 s), golpe + arpejo + acorde com sétima maior e nona (2,0 s),
                           boom + arpejo de duas oitavas + acorde com coro e cintilar (3,2 s)
- caixa_item       0,45 s  o cartão do prêmio sobe e trava: sopro curto subindo e um clique de ferro
- caixa_moeda_1..3 0,09 s  o tique do número contando (Cash, XP): duas parciais agudas fora de
                           tom que somem em milésimos; três tons vizinhos, sorteados pelo Sfx

E os que tocam em volta (28/11, segundo pedido):

- caixa_zumbido    4,00 s  LAÇO: a caixa parada, esperando. Ré 2 e Ré 3 em duas vozes um nada
                           desafinadas (batem devagar), respirando a cada 2 s, com um fio de ar
- caixa_aura       4,00 s  LAÇO: a aura depois de um prêmio épico ou lendário. O coro parado no
                           acorde final (Ré maior com sétima maior e nona), o brilho agudo
                           tremulando e brilhos soltos esparsos pelo estéreo
- caixa_titulo     0,60 s  o nome da raridade bate na tela: soco grave seco (120 Hz caindo a 50),
                           estalo de ferro e um anel metálico curto em Ré
- caixa_pulso      0,90 s  o segundo pulso de luz, junto do acorde do épico e do lendário: uma
                           onda grave que sobe (Ré 1 a Ré 2) e abre, sem ataque

Os dois laços emendam sem costura: tudo neles dá um número inteiro de voltas em 4 s (toda
frequência é múltipla de 0,25 Hz, o ruído nasce periódico, e o que tem memória — filtro, sala —
roda em regime), e não há fade nas pontas. Tocar com o laço do arquivo inteiro (176 400 amostras).

São da interface (`Sfx.Ui`): estéreo, 44,1 kHz, 16 bits, secos (a reverberação que têm é a do
próprio arquivo). Tudo senoide e ruído filtrado, sem gravação nenhuma. Cada som tem a sua
semente: rodar de novo dá os mesmos arquivos.

O volume segue os sons de interface aprovados (ui_recompensa, ui_patente: pico perto de -3 dB,
os 0,3 s mais fortes entre -13 e -15 dB); a explosão, o épico e o lendário ficam uns 2 a 3 dB
acima. Quem escreveu não ouve: está ajustado por medida. Para mexer, os ganhos de cada camada
estão na soma no fim de cada função, e o volume final no `acabar` dela.
"""
import os, wave
import numpy as np
from scipy import signal
from scipy.ndimage import maximum_filter1d

SR = 44100
SAIDA = os.environ.get("SAIDA") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "audio")

# As parciais de uma chapa de ferro batida: fora de tom, é o que faz soar metal e não nota.
CHAPA = (1.0, 1.59, 2.14, 2.83, 3.47, 4.31, 5.43, 6.79, 8.21)
# As do sino de cristal: as três primeiras afinadas (o acorde soa limpo), as de cima um nada
# fora (o vidro). Razão, peso, quanto dura em relação à primeira, e se é das "de brilho".
SINO = ((1.0, 1.00, 1.00, 0), (2.0, 0.40, 0.55, 0), (3.0, 0.15, 0.36, 0),
        (4.16, 0.10, 0.24, 1), (5.43, 0.07, 0.16, 1), (6.79, 0.045, 0.11, 1), (8.21, 0.03, 0.08, 1))


# ------------------------------------------------------------------ as peças

def amostras(s):
    return int(round(s * SR))


def tempo(n):
    return np.arange(n) / SR


def nota(nome):
    """"D5", "F#4"... em Hz (Lá 4 = 440)."""
    semitons = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}
    return 440.0 * 2 ** ((semitons[nome[:-1]] + 12 * (int(nome[-1]) + 1) - 69) / 12)


def notas(*nomes):
    return [nota(n) for n in nomes]


def fase(f):
    return 2 * np.pi * np.cumsum(f) / SR


def faixa(x, lo, hi, ordem=2):
    sos = signal.butter(ordem, [lo / (SR / 2), min(hi, SR / 2 - 300) / (SR / 2)], "band", output="sos")
    return signal.sosfilt(sos, x, axis=0)


def baixo(x, f, ordem=2):
    return signal.sosfilt(signal.butter(ordem, f / (SR / 2), "low", output="sos"), x, axis=0)


def alto(x, f, ordem=2):
    return signal.sosfilt(signal.butter(ordem, f / (SR / 2), "high", output="sos"), x, axis=0)


def lado(x, p):
    """Um som mono posto no estéreo: p de -1 (esquerda) a 1 (direita), com a mesma potência."""
    a = (np.clip(p, -1, 1) + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], axis=1)


def por(destino, x, quando, ganho=1.0):
    """Soma `x` em `destino` a partir de `quando` (s); o que passar do fim fica de fora."""
    i = amostras(quando)
    m = min(len(x), len(destino) - i)
    if m > 0:
        destino[i:i + m] += x[:m] * ganho


def env_ad(n, ataque, queda):
    t = tempo(n)
    return np.clip(t / max(ataque, 1e-4), 0, 1) ** 2 * np.exp(-np.maximum(t - ataque, 0) / queda)


def soltar(n, de, ate):
    """1 até `de` (s) e uma descida redonda até 0 em `ate`: o fim de um som de cauda."""
    return 0.5 + 0.5 * np.cos(np.pi * np.clip((tempo(n) - de) / (ate - de), 0, 1))


def rosa(rng, n):
    """Ruído rosa (a mesma energia por oitava): o ar saindo, menos áspero que o branco."""
    espectro = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    f[0] = f[1]
    x = np.fft.irfft(espectro / np.sqrt(f), n)
    return x / x.std()


def varredura(x, de, ate, q=0.45, curva=1.0, bloco=128):
    """`x` por um passa-faixa cujo centro anda de `de` a `ate` (Hz): o sopro que sobe."""
    n = len(x)
    out = np.zeros(n)
    zi = np.zeros((2, 2))
    for i in range(0, n, bloco):
        f = de * (ate / de) ** ((i / n) ** curva)
        sos = signal.butter(2, [max(f * (1 - q), 30) / (SR / 2), min(f * (1 + q), SR / 2 - 300) / (SR / 2)], "band", output="sos")
        out[i:i + bloco], zi = signal.sosfilt(sos, x[i:i + bloco], zi=zi)
    return out


def dois(rng, fn):
    """Um lado de cada vez, cada um com o seu ruído: o som em volta, não num ponto."""
    return np.stack([fn(np.random.default_rng(rng.integers(1 << 30))) for _ in range(2)], axis=1)


def estrondo(dur, de, ate, desce, some, aperto=0.0):
    """O golpe grave: uma senoide que cai de `de` a `ate` Hz e some; `aperto` satura o começo
    (põe harmônicos, é o que se ouve do boom numa caixinha de som sem grave)."""
    t = tempo(amostras(dur))
    x = np.sin(fase(ate + (de - ate) * np.exp(-t / desce))) * np.minimum(t / 0.002, 1) * np.exp(-t / some)
    return np.tanh(aperto * x) / np.tanh(aperto) if aperto > 0 else x


def metal(rng, base, dur, razoes=CHAPA, decai=0.12, abre=0.3):
    """Ferro batido: parciais fora de tom, as de cima somem antes; cada uma num canto do estéreo."""
    n = amostras(dur)
    t = tempo(n)
    out = np.zeros((n, 2))
    for k, r in enumerate(razoes):
        f = base * r * (1 + rng.uniform(-0.004, 0.004))
        p, f0 = rng.uniform(-abre, abre) * (k > 0), rng.uniform(0, 2 * np.pi)
        if f < 16000:
            out += lado(np.sin(2 * np.pi * f * t + f0) * np.exp(-t * (1 + 0.55 * k) / decai) / (1 + 0.45 * k), p)
    return out * np.minimum(t / 0.0008, 1)[:, None]


def sino(rng, f, dur, brilho=0.6, decai=0.45, abre=0.35):
    """O sino de cristal da família das raridades: batida macia, corpo afinado e o vidro em cima.
    A nota fica no meio, e cada lado leva por cima uma cópia um nada desafinada (uma para baixo,
    outra para cima): bate devagar e abre o estéreo, sem a nota sumir em mono."""
    n = amostras(dur)
    t = tempo(n)
    dura = decai * (nota("D5") / f) ** 0.35       # nota grave soa mais tempo
    out = np.zeros((n, 2))
    for razao, peso, quanto, de_brilho in SINO:
        if f * razao >= 16000:
            continue
        g = peso * (brilho if de_brilho else 1.0) * np.exp(-t / (dura * quanto))
        f0 = rng.uniform(0, 2 * np.pi) * de_brilho
        out += (g * np.sin(2 * np.pi * f * razao * t + f0))[:, None]
        for canal, sinal in enumerate((-1, 1)):
            out[:, canal] += abre * g * np.sin(2 * np.pi * f * razao * (1 + sinal * 0.0018) * t + f0)
    batida = faixa(rng.standard_normal(n), min(3 * f, 8000), min(9 * f, 15000)) * np.exp(-t / 0.004)
    out += (0.22 * brilho * batida)[:, None]
    return out * np.minimum(t / 0.0015, 1)[:, None]


def vogal(x, corte):
    """O filtro do coro: passa-baixas e duas faixas de vogal ("a")."""
    return baixo(x, corte) * 0.6 + faixa(x, 600, 950) * 0.5 + faixa(x, 2300, 3100) * 0.2


def coro(rng, freqs, dur, vozes=5, corte=2400, ataque=0.3, ate=None, solta=0.6, desafina=11.0, vibrato=5.2):
    """O pad "tipo coro" da família: por nota, várias vozes de dente de serra (com a senoide por
    baixo) um nada desafinadas, com vibrato lento que entra aos poucos, espalhadas no estéreo;
    passa-baixas e duas faixas de vogal ("a"). `ate` é até quando sustenta antes de soltar."""
    n = amostras(dur)
    t = tempo(n)
    out = np.zeros((n, 2))
    for f in freqs:
        peso = min((300.0 / f) ** 0.35, 1.3)
        for _ in range(vozes):
            treme = 7.0 * np.sin(2 * np.pi * (vibrato + rng.uniform(-0.7, 0.7)) * t + rng.uniform(0, 2 * np.pi)) * np.minimum(t / 0.6, 1)
            ph = fase(f * 2 ** ((rng.uniform(-desafina, desafina) + treme) / 1200)) + rng.uniform(0, 2 * np.pi)
            voz = 0.6 * np.sin(ph)
            for k in range(1, max(int(min(5500.0, corte * 2.2) / f), 1) + 1):
                voz += np.sin(k * ph) / k
            out += lado(voz * peso, rng.uniform(-0.85, 0.85)) / np.sqrt(vozes)
    out = vogal(out, corte)
    fim = dur - solta if ate is None else ate
    env = np.sin(np.pi / 2 * np.clip(t / ataque, 0, 1)) ** 2 * soltar(n, fim, min(fim + solta, dur))
    return out * env[:, None]


def cortina(rng, n, freqs, quando, espaco=0.03, sobe=0.0, ataque=0.05, decai=0.5, tremor=(5.0, 12.0)):
    """O "shimmer": parciais agudas que entram uma depois da outra, da grave à aguda, cada uma
    tremulando no seu ritmo e mais aberta no estéreo que a anterior; `sobe` (semitons) desliza
    cada uma para cima no primeiro segundo."""
    t = tempo(n)
    out = np.zeros((n, 2))
    for k, f in enumerate(freqs):
        tt = np.maximum(t - (quando + k * espaco), 0)
        env = np.clip(tt / ataque, 0, 1) ** 2 * np.exp(-tt / decai)
        treme = 0.55 + 0.45 * np.sin(2 * np.pi * rng.uniform(*tremor) * t + rng.uniform(0, 2 * np.pi))
        x = np.sin(fase(f * 2 ** (sobe * np.minimum(tt, 1.0) / 12))) * env * treme / (1 + 0.3 * k)
        out += lado(x, (-1) ** k * min(0.25 + 0.12 * k, 0.95))
    return out


def grao(rng, freqs, decai):
    """Um brilho solto: uma nota aguda curtíssima, com um nada de vidro, num ponto do estéreo."""
    f = rng.choice(freqs) * 2 ** (rng.uniform(-6, 6) / 1200)
    d = rng.uniform(*decai)
    tt = tempo(amostras(d * 6))
    g = np.sin(2 * np.pi * f * tt)
    if f * 2.76 < 15000:
        g += 0.3 * np.sin(2 * np.pi * f * 2.76 * tt) * np.exp(-tt / (d * 0.4))
    g *= np.minimum(tt / 0.001, 1) * np.exp(-tt / d) * rng.uniform(0.35, 1.0)
    return lado(g, rng.uniform(-0.95, 0.95))


def cintilar(rng, n, quantas, de, ate, freqs, forma=1.5, decai=(0.03, 0.09)):
    """Brilhos soltos ao acaso entre `de` e `ate` (s); `forma` acima de 1 junta mais deles no
    começo."""
    out = np.zeros((n, 2))
    for _ in range(quantas):
        quando = de + (ate - de) * rng.random() ** forma
        por(out, grao(rng, freqs, decai), quando)
    return out


# A reverberação: a rede de atrasos de Schroeder/Freeverb — oito pentes em paralelo (cada um com
# um passa-baixas na volta: o agudo morre antes, como numa sala) e quatro passa-tudo em série.
# O lado direito tem os atrasos 23 amostras mais longos, e os dois lados não se repetem.
PENTES = (1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617)
PASSA_TUDO = (556, 441, 341, 225)


def _pente(x, atraso, volta, amortece):
    n = len(x)
    y = np.zeros(n)
    zi = np.zeros(1)
    for i in range(atraso, n, atraso):
        m = min(atraso, n - i)
        abafado, zi = signal.lfilter([1 - amortece], [1, -amortece], y[i - atraso:i - atraso + m], zi=zi)
        y[i:i + m] = x[i - atraso:i - atraso + m] + volta * abafado
    return y


def _passa_tudo(x, atraso, g=0.5):
    n = len(x)
    y = np.zeros(n)
    y[:atraso] = -g * x[:atraso]
    for i in range(atraso, n, atraso):
        m = min(atraso, n - i)
        y[i:i + m] = -g * x[i:i + m] + x[i - atraso:i - atraso + m] + g * y[i - atraso:i - atraso + m]
    return y


def reverb(x, rt=1.2, molhado=0.3, antes=0.012, amortece=0.3, grave=250, agudo=9000):
    """`x` (estéreo) mais a sala dele: `rt` é o tempo de cair 60 dB, `molhado` quanto de sala,
    `antes` o atraso até a primeira reflexão. A sala não leva o grave (abaixo de `grave` Hz):
    boom reverberado embola."""
    n = len(x)
    ent = alto(np.stack([0.7 * x[:, 0] + 0.3 * x[:, 1], 0.3 * x[:, 0] + 0.7 * x[:, 1]], axis=1), grave)
    ent = np.concatenate([np.zeros((amostras(antes), 2)), ent])[:n]
    sala = np.zeros((n, 2))
    for canal in range(2):
        soma = np.zeros(n)
        for atraso in PENTES:
            atraso += 23 * canal
            soma += _pente(ent[:, canal], atraso, 10 ** (-3 * atraso / (SR * rt)), amortece)
        soma /= len(PENTES)
        for atraso in PASSA_TUDO:
            soma = _passa_tudo(soma, atraso + 23 * canal)
        sala[:, canal] = soma
    return x + molhado * baixo(sala, agudo)


def limitar(x, teto):
    """Segura o pico em `teto` sem cortar: olha 4 ms à frente, baixa o ganho antes do pico e
    devolve em 80 ms. Os dois lados juntos (a imagem não anda)."""
    pico = np.abs(x).max(axis=1)
    if pico.max() <= teto:
        return x
    w = amostras(0.004)
    g = np.minimum(1.0, teto / np.maximum(maximum_filter1d(pico, 2 * w + 1, mode="constant"), 1e-9))
    volta, a, solto = np.exp(-1 / (0.08 * SR)), 1.0, np.empty(len(g))
    for i, v in enumerate(g.tolist()):
        a = min(v, 1 - (1 - a) * volta)
        solto[i] = a
    janela = np.hanning(w + 3)[1:-1]
    janela /= janela.sum()
    meio = len(janela) // 2
    g = np.convolve(np.pad(solto, (meio, len(janela) - 1 - meio), constant_values=1.0), janela, "valid")
    return x * g[:, None]


def acabar(x, alvo_db, teto_db=-3.0, some=0.008, entra=0.002, janela=0.3):
    """O fim de todo som: tira o que há abaixo de 22 Hz, entra e sai sem estalo, põe os `janela`
    segundos mais fortes em `alvo_db` (RMS) e segura o pico em `teto_db`. Com `alvo_db` None, é o
    pico que vai para `teto_db` (os tiques, curtos demais para medir volume)."""
    x = alto(x, 22.0)
    m = max(amostras(entra), 8)
    x[:m] *= np.linspace(0, 1, m)[:, None]
    f = max(amostras(some), 8)
    x[-f:] *= (np.linspace(1, 0, f) ** 2)[:, None]
    teto = 10 ** (teto_db / 20)
    if alvo_db is None:
        return x * teto / np.abs(x).max()
    w = min(amostras(janela), len(x))
    forte = np.convolve((x ** 2).mean(axis=1), np.ones(w) / w, "valid").max()
    x = limitar(x * 10 ** (alvo_db / 20) / np.sqrt(forte), teto)
    return np.clip(x, -teto, teto)


# Os laços. Um som emenda sem costura quando é periódico no tamanho do arquivo: toda senoide com
# número inteiro de voltas, o ruído feito já periódico, e nada de fade nem de filtro "ligando".

def inteira(f, dur):
    """`f` (Hz) arredondada para dar um número inteiro de voltas em `dur` segundos."""
    return np.round(np.asarray(f) * dur) / dur


def ruido_em_laco(rng, n, lo, hi, borda=0.15):
    """Ruído entre `lo` e `hi` Hz que se repete a cada `n` amostras: sorteado no espectro (as
    bordas da faixa em rampa) e trazido de volta — o fim cai no começo por construção."""
    f = np.fft.rfftfreq(n, 1 / SR)
    espectro = rng.standard_normal(len(f)) + 1j * rng.standard_normal(len(f))
    ganho = np.clip((f - lo * (1 - borda)) / (lo * borda), 0, 1) * np.clip((hi * (1 + borda) - f) / (hi * borda), 0, 1)
    x = np.fft.irfft(espectro * ganho, n)
    return x / x.std()


def em_laco(fn, x, voltas=3):
    """`fn` (filtro, sala: o que tem memória) num som em laço: roda `voltas` vezes seguidas e
    fica com a última, quando a resposta já é a de regime — o rabo do fim já está no começo."""
    return fn(np.tile(x, (voltas, 1)))[-len(x):]


def cintilar_em_laco(rng, n, quantos, freqs, decai=(0.08, 0.22)):
    """Brilhos soltos num laço: os que passam do fim dão a volta e acabam no começo."""
    out = np.zeros((n, 2))
    for _ in range(quantos):
        comeca = int(rng.integers(n))
        g = grao(rng, freqs, decai)
        np.add.at(out, (comeca + np.arange(len(g))) % n, g)
    return out


def acabar_laco(x, rms_db):
    """O fim de um laço: só tira a média e põe o volume (RMS). Sem fade, sem filtro, sem
    limitador — qualquer um deles abriria a emenda."""
    x = x - x.mean(axis=0)
    return x * 10 ** (rms_db / 20) / np.sqrt((x ** 2).mean())


def gravar(nome, x):
    os.makedirs(SAIDA, exist_ok=True)
    with wave.open(os.path.join(SAIDA, nome + ".wav"), "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(np.round(x * 32767).astype("<i2").tobytes())
    meio = x.mean(axis=1)
    espectro = np.abs(np.fft.rfft(meio)) ** 2
    grave = espectro[:int(120 * len(x) / SR)].sum() / espectro.sum()
    rms = 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)
    print(f"{nome}.wav  {len(x) / SR:.3f} s  rms {rms:.1f} dB  pico {20 * np.log10(np.abs(x).max()):.1f} dB  abaixo de 120 Hz {grave * 100:.0f}%")


# ------------------------------------------------------------------ a abertura

def chegar(seed=101):
    """0,70 s: a caixa pesada cai. Três batidas — a queda, a caixa assentando (0,17 s, 40% da
    força) e um último toque (0,29 s) —, cada uma com o baque grave (68 Hz caindo a 44), o corpo
    abafado, o estalo, o ferro da chapa soando e o tinido das ferragens; por baixo, a ressonância
    da caixa oca (142 Hz)."""
    rng = np.random.default_rng(seed)
    n = amostras(0.70)
    x = np.zeros((n, 2))
    for quando, forca, tom in ((0.0, 1.0, 286.0), (0.17, 0.40, 331.0), (0.29, 0.14, 305.0)):
        m = amostras(0.35)
        tt = tempo(m)
        baque = estrondo(0.35, 68, 44, 0.035, 0.085, aperto=1.8)
        corpo = baixo(rng.standard_normal(m), 320) * np.exp(-tt / 0.03)
        estalo = faixa(rng.standard_normal(m), 1500, 9000) * np.exp(-tt / 0.006)
        ferro = metal(rng, tom, 0.35, decai=0.16, abre=0.9)
        ferragens = metal(rng, tom * 4.13, 0.35, decai=0.07, abre=0.9)     # alças e trincos: o tinido
        por(x, lado(baque * 2.0 + corpo * 1.1 + estalo * 3.2, 0.0) + ferro * 1.8 + ferragens * 0.9, quando, forca)
    por(x, metal(rng, 142.0, 0.7, razoes=(1.0, 1.63, 2.41, 3.2), decai=0.24, abre=0.4), 0.0, 0.6)
    x = reverb(x, rt=0.45, molhado=0.5, antes=0.008)
    return acabar(x * soltar(n, 0.45, 0.70)[:, None], -16.5, teto_db=-3.0, entra=0.0008)


def tremer(seed=202):
    """1,600 s exatos: a tensão que sobe. O tom (dente de serra, o filtro abrindo) vai de Ré 3 a
    Ré 5 acelerando no fim, com um apito duas oitavas acima; o chacoalhar bate de 8 a 28 vezes
    por segundo, um lado de cada vez (a caixa balança); o sopro abre de 250 Hz a 7 kHz; o grave
    ronca por baixo no ritmo das batidas. Acaba no auge, só com 5 ms de saída."""
    rng = np.random.default_rng(seed)
    dur = 1.6
    n = amostras(dur)
    t = tempo(n)
    u = t / dur

    f = nota("D3") * 4 ** (u ** 2.0)
    tom = np.zeros((n, 2))
    for canal, cents in enumerate((-6.0, 7.0)):
        ph = fase(f * 2 ** (cents / 1200))
        for k in range(1, 9):
            tom[:, canal] += np.sin(k * ph) / k * (1.0 if k == 1 else np.clip(u * 8 - (k - 2), 0, 1))
    apito = np.sin(fase(4 * f)) * u ** 3

    ritmo = 8 + 20 * u ** 1.3
    volta = np.cumsum(ritmo) / SR
    batidas = np.concatenate([[0], np.nonzero(np.diff(np.floor(volta)) > 0)[0] + 1])
    chacoalho = np.zeros((n, 2))
    for j, i in enumerate(batidas):
        m = amostras(0.09)
        tt = tempo(m)
        forca = (0.45 + 0.55 * u[i]) * rng.uniform(0.8, 1.0)
        chiado = faixa(rng.standard_normal(m), 1800, 8500) * np.exp(-tt / 0.009)
        baque = np.sin(2 * np.pi * 92 * tt) * np.exp(-tt / 0.022)
        ferro = metal(rng, 812 * (1 + rng.uniform(-0.03, 0.03)), 0.09, razoes=CHAPA[:6], decai=0.035, abre=0.3)
        por(chacoalho, lado(chiado * 0.8 + baque * 0.7, (-1) ** j * rng.uniform(0.25, 0.6)) + ferro * 0.5, i / SR, forca)

    sopro = dois(rng, lambda r: varredura(r.standard_normal(n), 250, 7000, q=0.6, curva=1.4)) * (0.03 + 0.97 * u ** 2.2)[:, None]
    sopro = 0.5 * sopro + 0.7 * sopro.mean(axis=1, keepdims=True)      # metade no meio: não vira só "lados"
    ronco = np.sin(fase(46 + 30 * u ** 2)) * (0.40 + 0.60 * u ** 1.5) * (0.65 + 0.35 * np.cos(2 * np.pi * volta))

    x = (tom * (0.30 + 0.70 * u ** 1.5)[:, None] * 0.7 + lado(apito * 0.16 + ronco * 0.9, 0.0)
         + sopro * 1.2 + chacoalho * 0.9)
    x *= (10 ** ((-4.0 + 4.0 * u ** 0.9) / 20))[:, None]
    return acabar(x, -15.0, teto_db=-3.0, some=0.005, entra=0.005)


def abrir(seed=303):
    """1,80 s: a explosão. (a) o boom — 90 Hz caindo a 35, saturado, com um soco mais agudo por
    cima e o baque abafado; (b) o estalo dos primeiros 30 ms e o trinco de ferro saltando; (c) o
    silvo da pressão, ruído rosa num filtro que sobe de 1,2 a 12 kHz, e a chuva de ar acima de
    7 kHz; (d) o brilho: parciais de Ré maior entrando da grave à aguda e abrindo no estéreo, com
    brilhos soltos; (e) a sala (1,8 s), que só leva o que é ar — o grave fica seco, no meio."""
    rng = np.random.default_rng(seed)
    n = amostras(1.80)

    boom = estrondo(1.0, 90, 35, 0.075, 0.24, aperto=3.0)
    boom *= soltar(len(boom), 0.45, 0.95)                 # o grave sai antes: a cauda é do brilho
    soco = estrondo(0.3, 190, 70, 0.03, 0.07, aperto=1.2)
    m = amostras(0.25)
    baque = baixo(rng.standard_normal(m), 380) * np.exp(-tempo(m) / 0.05)
    grave = np.zeros(n)
    por(grave, boom, 0.0, 1.0)
    por(grave, soco, 0.0, 0.9)
    por(grave, baque, 0.0, 1.2)

    m = amostras(0.03)
    estalo = lado(alto(rng.standard_normal(m), 2500) * np.exp(-tempo(m) / 0.007), 0.0)
    trinco = metal(rng, 523.0, 0.6, decai=0.16, abre=0.6)
    silvo = dois(rng, lambda r: varredura(rosa(r, n) + 0.5 * r.standard_normal(n), 1200, 12000, q=0.5, curva=0.55)) * env_ad(n, 0.012, 0.36)[:, None]
    chuva = dois(rng, lambda r: alto(r.standard_normal(n), 7000)) * env_ad(n, 0.02, 0.45)[:, None]
    brilho = cortina(rng, n, notas("D6", "F#6", "A6", "D7", "E7", "F#7", "A7", "D8"), 0.03, espaco=0.045, sobe=0.6, ataque=0.04, decai=0.7)
    soltos = cintilar(rng, n, 16, 0.08, 1.2, notas("D7", "E7", "F#7", "A7", "B7", "D8"), forma=1.6)

    ar = np.zeros((n, 2))
    por(ar, estalo, 0.0, 2.5)
    por(ar, trinco, 0.0, 0.5)
    ar += silvo * 2.2 + chuva * 0.12 + brilho * 0.50 + soltos * 0.25
    x = lado(grave, 0.0) * 1.0 + reverb(ar, rt=1.8, molhado=0.9, antes=0.02)
    return acabar(x * soltar(n, 1.25, 1.80)[:, None], -11.5, teto_db=-1.6, entra=0.0008)


# ------------------------------------------------------------------ as raridades

def comum(seed=401):
    """0,70 s: uma nota só (Ré 5) do sino, macia — pouco brilho, o pad de uma nota por baixo."""
    rng = np.random.default_rng(seed)
    n = amostras(0.70)
    x = np.zeros((n, 2))
    por(x, sino(rng, nota("D5"), 0.68, brilho=0.7, decai=0.26), 0.0)
    por(x, coro(rng, notas("D4"), 0.6, vozes=2, corte=1200, ataque=0.03, ate=0.15, solta=0.4), 0.0, 0.25)
    x = reverb(x, rt=0.6, molhado=0.5)
    return acabar(x * soltar(n, 0.40, 0.70)[:, None], -19.0, teto_db=-6.0, entra=0.001)


def incomum(seed=402):
    """0,90 s: duas notas subindo uma quinta (Ré 5, Lá 5), um pouco mais de brilho."""
    rng = np.random.default_rng(seed)
    n = amostras(0.90)
    x = np.zeros((n, 2))
    por(x, sino(rng, nota("D5"), 0.85, brilho=0.8, decai=0.30), 0.0, 0.85)
    por(x, sino(rng, nota("A5"), 0.75, brilho=0.9, decai=0.34), 0.12, 1.0)
    por(x, coro(rng, notas("D4", "A4"), 0.8, vozes=2, corte=1500, ataque=0.04, ate=0.3, solta=0.45), 0.0, 0.25)
    x = reverb(x, rt=0.8, molhado=0.55)
    return acabar(x * soltar(n, 0.55, 0.90)[:, None], -17.5, teto_db=-5.0, entra=0.001)


def raro(seed=403):
    """1,30 s: a tríade de Ré maior em arpejo (Ré 5, Fá# 5, Lá 5), com o brilho leve abrindo no
    estéreo e uns poucos brilhos soltos."""
    rng = np.random.default_rng(seed)
    n = amostras(1.30)
    x = np.zeros((n, 2))
    for k, (nome, ganho) in enumerate((("D5", 0.8), ("F#5", 0.9), ("A5", 1.0))):
        por(x, sino(rng, nota(nome), 1.1, brilho=1.2, decai=0.42), 0.09 * k, ganho)
    por(x, coro(rng, notas("D4", "F#4", "A4"), 1.15, vozes=3, corte=1800, ataque=0.06, ate=0.55, solta=0.55), 0.0, 0.22)
    x += cortina(rng, n, notas("D7", "F#7", "A7"), 0.18, decai=0.35) * 0.20
    x += cintilar(rng, n, 6, 0.2, 0.85, notas("D7", "F#7", "A7", "D8")) * 0.20
    x = reverb(x, rt=1.1, molhado=0.6)
    return acabar(x * soltar(n, 0.85, 1.30)[:, None], -16.0, teto_db=-4.0, entra=0.001)


def epico(seed=404):
    """2,00 s: golpe grave curto (em Ré), arpejo rápido de cinco notas (Ré 5, Fá# 5, Lá 5, Dó# 6,
    Mi 6) que desemboca, em 0,33 s, no acorde cheio sustentado — Ré com sétima maior e nona, nos
    sinos e no coro —, com o brilho agudo e a sala."""
    rng = np.random.default_rng(seed)
    n = amostras(2.00)
    cai = 0.33
    x = np.zeros((n, 2))
    for k, nome in enumerate(("D5", "F#5", "A5", "C#6", "E6")):
        por(x, sino(rng, nota(nome), 1.2, brilho=1.5, decai=0.40), 0.02 + 0.06 * k, 0.6 + 0.08 * k)
    for k, (nome, ganho) in enumerate((("D5", 1.0), ("A5", 0.8), ("C#6", 0.7), ("E6", 0.7), ("F#6", 0.5))):
        por(x, sino(rng, nota(nome), 1.6, brilho=1.6, decai=0.75), cai + 0.006 * k, ganho)
    por(x, coro(rng, notas("D3", "A3", "D4", "F#4", "A4", "C#5", "E5"), 1.75, vozes=4, corte=2200, ataque=0.25, ate=1.10, solta=0.65), 0.22, 0.45)
    x += cortina(rng, n, notas("D7", "F#7", "A7", "C#8", "E8"), cai, decai=0.9) * 0.45
    x += cintilar(rng, n, 14, 0.4, 1.6, notas("D7", "E7", "F#7", "A7", "C#8", "D8", "A8")) * 0.40
    x = reverb(x, rt=1.7, molhado=0.7, antes=0.018)
    golpe = estrondo(0.8, 130, nota("D2"), 0.03, 0.20, aperto=1.6)
    por(x, lado(golpe, 0.0), 0.0, 1.5)
    return acabar(x * soltar(n, 1.45, 2.00)[:, None], -13.0, teto_db=-1.6, entra=0.001)


def lendario(seed=405):
    """3,20 s: o maior. Boom grave e um sopro que sobe; arpejo de duas oitavas (Ré 4 a Ré 6, sete
    notas, acelerando e abrindo no estéreo); em 0,56 s cai o acorde — segundo golpe em Ré, os
    sinos, o coro inteiro (nove notas, cinco vozes cada) com o baixo, o prato de ruído —, uma
    linha lenta de sinos sobe por cima (Ré 6, Fá# 6, Lá 6, Ré 7), e a cauda cintila até o fim
    numa sala longa."""
    rng = np.random.default_rng(seed)
    n = amostras(3.20)
    t = tempo(n)
    cai = 0.56
    x = np.zeros((n, 2))

    quando = 0.03
    for k, nome in enumerate(("D4", "F#4", "A4", "D5", "F#5", "A5", "D6")):
        nota_k = sino(rng, nota(nome), 1.4, brilho=1.6, decai=0.42) * (0.55 + 0.07 * k)
        desvio = (-1) ** k * 0.05 * k                    # um lado e o outro, cada vez mais aberto
        por(x, nota_k * np.array([1 - desvio, 1 + desvio]), quando)
        quando += 0.085 - 0.005 * k
    for k, (nome, ganho) in enumerate((("D5", 1.0), ("F#5", 0.8), ("A5", 0.8), ("D6", 0.9), ("E6", 0.6), ("F#6", 0.6), ("A6", 0.5))):
        por(x, sino(rng, nota(nome), 2.4, brilho=2.0, decai=0.95), cai + 0.007 * k, ganho)
    for k, nome in enumerate(("D6", "F#6", "A6", "D7")):
        por(x, sino(rng, nota(nome), 1.5, brilho=1.2, decai=0.6), 1.05 + 0.27 * k, 0.32)

    vozes = coro(rng, notas("D3", "A3", "D4", "F#4", "A4", "C#5", "E5", "F#5", "A5"), 2.7, vozes=5, corte=2600, ataque=0.42, ate=1.80, solta=0.9)
    por(x, vozes, cai - 0.12, 0.60)
    sobe = dois(rng, lambda r: varredura(rosa(r, amostras(cai + 0.06)), 300, 6000, q=0.5, curva=1.5))
    ts = tempo(len(sobe))
    por(x, sobe * ((ts / cai) ** 2.5 * soltar(len(sobe), cai, cai + 0.06))[:, None], 0.0, 0.9)
    prato = dois(rng, lambda r: alto(r.standard_normal(n), 5500))
    x += prato * (np.where(t < cai, (t / cai) ** 3, np.exp(-(t - cai) / 0.7)) * 0.25)[:, None]
    x += cortina(rng, n, notas("D7", "F#7", "A7", "C#8", "E8", "A8"), cai, decai=1.2) * 0.50
    x += cintilar(rng, n, 42, 0.6, 2.9, notas("D7", "E7", "F#7", "A7", "B7", "D8", "E8", "F#8", "A8", "D9"), forma=1.3) * 0.60
    x = reverb(x, rt=2.6, molhado=0.75, antes=0.025)

    grave = np.zeros(n)
    por(grave, estrondo(1.2, 90, 36, 0.08, 0.32, aperto=2.2), 0.0, 1.5)
    por(grave, estrondo(1.6, 147, nota("D2"), 0.03, 0.45, aperto=1.5), cai, 1.4)
    tb = np.maximum(t - cai, 0)
    grave += (np.sin(2 * np.pi * nota("D2") * tb) + 0.4 * np.sin(4 * np.pi * nota("D2") * tb)) * np.clip(tb / 0.4, 0, 1) * soltar(n, 2.2, 3.1) * 0.35
    x += lado(grave, 0.0)
    return acabar(x * soltar(n, 2.55, 3.20)[:, None], -11.5, teto_db=-1.6, entra=0.001)


# ------------------------------------------------------------------ o cartão e a contagem

def item(seed=501):
    """0,45 s: o cartão sobe (sopro de 400 Hz a 5,2 kHz, com um tom que sobe junto) e trava em
    0,305 s: estalo, ferro e um "toc" grave que dá firmeza."""
    rng = np.random.default_rng(seed)
    n = amostras(0.45)
    trava = 0.305
    m = amostras(trava + 0.01)
    tm = tempo(m)
    sobe = (0.2 + 0.8 * tm / trava) * soltar(m, trava, trava + 0.01)
    sopro = dois(rng, lambda r: varredura(r.standard_normal(m), 400, 5200, q=0.5, curva=1.2)) * sobe[:, None]
    tom = np.sin(fase(600 * 3 ** (tm / trava))) * sobe

    k = amostras(0.14)
    tk = tempo(k)
    estalo = faixa(rng.standard_normal(k), 2000, 9000) * np.exp(-tk / 0.003)
    ferro = metal(rng, 1850.0, 0.14, razoes=(1.0, 1.6, 2.39, 3.37), decai=0.03, abre=0.25)
    toc = estrondo(0.14, 210, 150, 0.01, 0.014)

    x = np.zeros((n, 2))
    por(x, sopro, 0.0, 1.4)
    por(x, lado(tom, 0.0), 0.0, 0.14)
    por(x, lado(estalo * 0.8 + toc * 1.0, 0.0) + ferro * 0.7, trava, 3.5)
    return acabar(x, -21.0, teto_db=-3.0, some=0.01, entra=0.004)


def moeda(seed, f, onde):
    """0,09 s: o tique da contagem. Duas parciais agudas fora de tom (f e 1,83 f), a de cima some
    antes, e um nada de estalo; toca em rajada, por isso curto, limpo e mais baixo que o resto."""
    rng = np.random.default_rng(seed)
    n = amostras(0.09)
    t = tempo(n)
    x = np.sin(2 * np.pi * f * t) * np.exp(-t / 0.013) + 0.5 * np.sin(2 * np.pi * f * 1.83 * t) * np.exp(-t / 0.008)
    x += 0.12 * alto(rng.standard_normal(n), 5000) * np.exp(-t / 0.0012)
    x *= np.minimum(t / 0.0004, 1)
    return acabar(lado(x, onde), None, teto_db=-9.0, some=0.008, entra=0.0002)


# ------------------------------------------------------------------ em volta da abertura

def zumbido(seed=701):
    """4,000 s em laço: a caixa parada. Duas vozes de Ré 2 (73,25 e 73,75 Hz: batem a cada 2 s)
    e duas de Ré 3 (146,75 e 147 Hz: a cada 4 s), cada par aberto no estéreo, com os harmônicos
    de um zumbido elétrico; uma quinta (Lá 3) que vem e vai; a respiração de 2 s por cima; e o
    fio de ar entre 5 e 11 kHz, respirando junto. O laço começa no ponto mais baixo do fôlego."""
    rng = np.random.default_rng(seed)
    n = amostras(4.0)
    t = tempo(n)
    respira = 0.5 - 0.5 * np.cos(2 * np.pi * 0.5 * t)             # 0 a 1, a cada 2 s

    def voz(f, f0):
        ph = 2 * np.pi * f * t + f0
        return np.sin(ph) + 0.30 * np.sin(2 * ph) + 0.18 * np.sin(3 * ph) + 0.07 * np.sin(5 * ph)

    re2a, re2b = voz(73.25, 0.0), voz(73.75, np.pi)               # opostas em 0 s: o batimento nasce baixo
    re3a, re3b = np.sin(2 * np.pi * 146.75 * t + 1.1), np.sin(2 * np.pi * 147.0 * t + 2.3)
    quinta = np.sin(2 * np.pi * 220.0 * t) * (0.5 - 0.5 * np.cos(2 * np.pi * 0.25 * t)) ** 2
    grave = np.stack([re2a * 1.0 + re2b * 0.55 + re3a * 0.40 + re3b * 0.22,
                      re2a * 0.55 + re2b * 1.0 + re3a * 0.22 + re3b * 0.40], axis=1)
    ar = np.stack([ruido_em_laco(rng, n, 5000, 11000) for _ in range(2)], axis=1)

    x = (grave + lado(quinta * 0.10, 0.0)) * (0.60 + 0.40 * respira)[:, None] + ar * (0.012 + 0.030 * respira)[:, None]
    return acabar_laco(x, -30.0)


def aura(seed=702):
    """4,000 s em laço: a aura do prêmio épico ou lendário. O coro parado no acorde final das
    assinaturas (Ré 3, Lá 3, Ré 4, Fá# 4, Lá 4, Dó# 5, Mi 5, Fá# 5, Lá 5: Ré maior com sétima
    maior e nona), cinco vozes por nota, cada uma com o seu vibrato e inchando no seu ritmo; o
    brilho agudo tremulando devagar, aberto no estéreo; brilhos soltos esparsos (os do fim dão a
    volta); e a sala, em regime."""
    rng = np.random.default_rng(seed)
    dur = 4.0
    n = amostras(dur)
    t = tempo(n)

    pad = np.zeros((n, 2))
    for f, peso in zip(notas("D3", "A3", "D4", "F#4", "A4", "C#5", "E5", "F#5", "A5"), (1.0, 0.9, 1.0, 0.9, 0.9, 0.55, 0.8, 0.7, 0.6)):
        for _ in range(5):
            fv = inteira(f * 2 ** (rng.uniform(-11, 11) / 1200), dur)
            treme = inteira(rng.uniform(4.5, 5.9), dur)
            fundo = fv * (2 ** (7.0 / 1200) - 1) / treme           # 7 cents de vibrato, em fase
            ph = 2 * np.pi * fv * t + fundo * np.sin(2 * np.pi * treme * t + rng.uniform(0, 2 * np.pi)) + rng.uniform(0, 2 * np.pi)
            voz = 0.6 * np.sin(ph)
            for k in range(1, max(int(5500.0 / f), 1) + 1):
                voz += np.sin(k * ph) / k
            incha = 0.72 + 0.28 * np.sin(2 * np.pi * rng.choice((0.25, 0.5, 0.75)) * t + rng.uniform(0, 2 * np.pi))
            pad += lado(voz * incha * peso * min((300.0 / f) ** 0.35, 1.3), rng.uniform(-0.9, 0.9)) / np.sqrt(5)
    pad = em_laco(lambda y: vogal(y, 2600), pad, voltas=2)

    brilho = np.zeros((n, 2))
    for k, f in enumerate(notas("D7", "F#7", "A7", "C#8", "E8", "A8")):
        treme = (0.5 + 0.5 * np.sin(2 * np.pi * (0.75 + 0.5 * k) * t + rng.uniform(0, 2 * np.pi))) ** 2
        brilho += lado(np.sin(2 * np.pi * inteira(f, dur) * t + rng.uniform(0, 2 * np.pi)) * treme / (1 + 0.3 * k), (-1) ** k * min(0.35 + 0.12 * k, 0.95))
    soltos = cintilar_em_laco(rng, n, 14, notas("D7", "E7", "F#7", "A7", "B7", "D8", "E8", "F#8"))

    x = em_laco(lambda y: reverb(y, rt=2.2, molhado=0.8, antes=0.025), pad * 1.0 + brilho * 0.035 + soltos * 0.22)
    return acabar_laco(x, -26.0)


def titulo(seed=801):
    """0,60 s: o nome da raridade bate na tela. O soco (120 Hz caindo a 50, saturado) com o
    corpo abafado, o estalo e o ferro da batida; e o anel que fica: o sino da família em Ré 5
    e Ré 6, com um nada de chapa por cima para soar metal. Sala curta."""
    rng = np.random.default_rng(seed)
    n = amostras(0.60)
    m = amostras(0.30)
    tm = tempo(m)
    soco = estrondo(0.30, 120, 50, 0.03, 0.07, aperto=1.6)
    corpo = baixo(rng.standard_normal(m), 300) * np.exp(-tm / 0.025)
    estalo = faixa(rng.standard_normal(m), 2000, 9000) * np.exp(-tm / 0.004)
    ferro = metal(rng, nota("D5") * 1.19, 0.30, decai=0.05, abre=0.6)
    anel = sino(rng, nota("D5"), 0.58, brilho=1.6, decai=0.20)
    por(anel, sino(rng, nota("D6"), 0.50, brilho=1.2, decai=0.16), 0.0, 0.45)
    por(anel, metal(rng, nota("D6"), 0.50, razoes=(1.0, 2.76, 5.40), decai=0.10, abre=0.5), 0.0, 0.20)

    x = np.zeros((n, 2))
    por(x, lado(soco * 2.2 + corpo * 1.2 + estalo * 1.6, 0.0) + ferro * 0.7, 0.0)
    por(x, anel, 0.004, 0.55)
    x = reverb(x, rt=0.5, molhado=0.4, antes=0.008)
    return acabar(x * soltar(n, 0.38, 0.60)[:, None], None, teto_db=-3.0, entra=0.0008)


def pulso(seed=802):
    """0,90 s: o segundo pulso de luz, uma onda de choque passando. O sub sobe uma oitava (Ré 1
    a Ré 2, no tom do acorde) com dois harmônicos para se ouvir em caixa pequena; o sopro abre
    de 90 Hz a 1,4 kHz e se espalha no estéreo; um fio de ar no auge. Tudo num envelope redondo
    (auge em ~0,28 s), sem ataque: soma com o acorde em vez de bater nele."""
    rng = np.random.default_rng(seed)
    dur = 0.90
    n = amostras(dur)
    u = tempo(n) / dur
    env = np.sin(np.pi * u ** 0.6) ** 2
    ph = fase(nota("D1") * 2 ** np.minimum(u / 0.45, 1.0))
    sub = np.sin(ph) + 0.35 * np.sin(2 * ph) + 0.12 * np.sin(3 * ph)
    sopro = dois(rng, lambda r: varredura(r.standard_normal(n), 90, 1400, q=0.7, curva=0.7))
    sopro = sopro * (0.4 + 0.6 * u)[:, None] + sopro.mean(axis=1, keepdims=True) * (0.6 - 0.6 * u)[:, None]   # abre: do meio para os lados
    ar = dois(rng, lambda r: alto(r.standard_normal(n), 3000))

    x = (lado(sub * 1.0, 0.0) + sopro * 2.2) * env[:, None] + ar * (0.02 * env ** 2)[:, None]
    return acabar(x, None, teto_db=-6.0, some=0.02, entra=0.02)


def main():
    gravar("caixa_chegar", chegar())
    gravar("caixa_tremer", tremer())
    gravar("caixa_abrir", abrir())
    gravar("caixa_comum", comum())
    gravar("caixa_incomum", incomum())
    gravar("caixa_raro", raro())
    gravar("caixa_epico", epico())
    gravar("caixa_lendario", lendario())
    gravar("caixa_item", item())
    for i, (f, onde) in enumerate(((3050.0, -0.12), (3270.0, 0.0), (3480.0, 0.12)), 1):
        gravar(f"caixa_moeda_{i}", moeda(600 + i, f, onde))
    gravar("caixa_zumbido", zumbido())
    gravar("caixa_aura", aura())
    gravar("caixa_titulo", titulo())
    gravar("caixa_pulso", pulso())


if __name__ == "__main__":
    main()
