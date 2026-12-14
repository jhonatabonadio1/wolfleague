"""
Dois sons do lobo de gelo feitos de gravações que o Jhon trouxe (12/12), no lugar dos sintetizados de ``sons.py``:

    python3 src/tools/lobo/gelo/gravacoes.py        (numpy; grava em src/assets/audio/)

- ``gelo_uivo``, o fundo do rugido da Eve Winter (Jhon: "esse é o som de fundo do rugido da eve winter, troque o atual
  por ele e encaixe para ficar bom"), de ``fontes/uivo_powerful_and_intense.wav`` (6 s: sobe em 0,4 s, fica cheio até
  2,6 s e morre devagar até o fim). O ``WolfFx`` toca este som no instante em que o rugido começa (o ``lobo_rugido``, de
  2,0 s) e, no fim, com o escudo cheio, o ``gelo_uivo_fim`` por cima. Aqui: o começo e o cheio da gravação pelos 2,0 s
  do rugido, e logo depois a morte natural dela (a de 2,55 s em diante), emendada com 0,25 s de cruzamento — o fundo
  some debaixo do escudo surgindo, sem cortar seco. No volume do de antes (RMS −18,5 dB no tempo do rugido, o do
  ``lobo_uivo_energia`` dos outros lobos).
- ``gelo_disparo``, a bola de gelo saindo das mãos (Jhon: "coloquei um efeito para vc colocar no tiro com bola de gelo;
  corte a área que faz sentido"), de ``fontes/disparo_futuristic_magical.wav`` (4 s: um zumbido baixo até 1,3 s, a
  rajada em 1,31–1,56 s com dois golpes, em 1,42 e 1,54 s, e o brilho que se desfaz até uns 2,4 s). Aqui: a rajada
  inteira, de 1,305 s (o primeiro estalo dela: o tiro soa no clique, sem espera) a 2,45 s, com o brilho sumindo a
  partir de 2,05 s. No volume do de antes (RMS −22,5 dB nos primeiros 0,7 s).

Estéreo, 48 kHz, como vieram (a gravação do uivo é larga: os dois canais quase não se parecem).
"""
import os
import wave

import numpy as np

AQUI = os.path.dirname(os.path.abspath(__file__))
FONTES = os.path.join(AQUI, 'fontes')
AUDIO = os.path.join(AQUI, '..', '..', '..', 'assets', 'audio')

UIVO = dict(fonte='uivo_powerful_and_intense.wav', cheio=(0.10, 2.10), morre=(2.55, 3.90), cruza=0.25, entra=0.03,
            rms_db=-18.5, rms_ate=2.0, pico_db=-3.0)
DISPARO = dict(fonte='disparo_futuristic_magical.wav', de=1.305, ate=2.45, some=2.05, entra=0.003,
               rms_db=-22.5, rms_ate=0.7, pico_db=-3.0)


def ler(nome):
    with wave.open(os.path.join(FONTES, nome)) as w:
        sr, ch = w.getframerate(), w.getnchannels()
        a = np.frombuffer(w.readframes(w.getnframes()), np.int16).reshape(-1, ch) / 32768.0
    return a, sr


def gravar(nome, a, sr):
    caminho = os.path.normpath(os.path.join(AUDIO, nome + '.wav'))
    with wave.open(caminho, 'wb') as w:
        w.setnchannels(a.shape[1]); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(a, -1, 1) * 32767).astype('<i2').tobytes())
    m = a.mean(1)
    print(f'{nome}.wav  {len(a) / sr:.2f} s  pico {20 * np.log10(np.abs(a).max()):.1f} dB  rms {20 * np.log10(np.sqrt((m ** 2).mean())):.1f} dB')


def nivel(a, sr, rms_db, rms_ate, pico_db):
    """O RMS dos primeiros ``rms_ate`` s em ``rms_db``; o pico apertado macio abaixo de ``pico_db``."""
    m = a[:int(rms_ate * sr)].mean(1); a = a * (10 ** (rms_db / 20) / (np.sqrt((m ** 2).mean()) + 1e-12))
    teto = 10 ** (pico_db / 20)
    return np.tanh(a / teto) * teto


def rampa(n, sobe=True):
    """Meio cosseno de ``n`` amostras (de 0 a 1, ou de 1 a 0)."""
    r = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, n))
    return (r if sobe else 1 - r)[:, None]


def uivo():
    a, sr = ler(UIVO['fonte']); s = lambda t: int(t * sr)
    cheio = a[s(UIVO['cheio'][0]):s(UIVO['cheio'][1])].copy(); morre = a[s(UIVO['morre'][0]):s(UIVO['morre'][1])].copy()
    k = s(UIVO['cruza'])
    # o cruzamento em potência igual (as duas partes não são a mesma onda: somar em linha daria um buraco no meio)
    r = np.linspace(0, np.pi / 2, k)[:, None]
    meio = cheio[-k:] * np.cos(r) + morre[:k] * np.sin(r)
    x = np.concatenate([cheio[:-k], meio, morre[k:]])
    x[:s(UIVO['entra'])] *= rampa(s(UIVO['entra']))
    f = s(0.15); x[-f:] *= rampa(f, False)
    gravar('gelo_uivo', nivel(x, sr, UIVO['rms_db'], UIVO['rms_ate'], UIVO['pico_db']), sr)


def disparo():
    a, sr = ler(DISPARO['fonte']); s = lambda t: int(t * sr)
    x = a[s(DISPARO['de']):s(DISPARO['ate'])].copy()
    x[:s(DISPARO['entra'])] *= rampa(s(DISPARO['entra']))
    k = s(DISPARO['ate'] - DISPARO['some']); x[-k:] *= rampa(k, False)
    gravar('gelo_disparo', nivel(x, sr, DISPARO['rms_db'], DISPARO['rms_ate'], DISPARO['pico_db']), sr)


if __name__ == '__main__':
    uivo()
    disparo()
