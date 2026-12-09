#!/usr/bin/env python3
"""
O som de quem foi pego pelo gelo (Jhon, 08/12: "quando o player foi congelado,
coloque barulho de pessoa com frio, feminino e masculino").

    python3 src/tools/lobo/gelo/frio.py src/assets/audio/respiracao_ofegante.ogg src/assets/audio

Saem `frio_m.wav` e `frio_f.wav` (~1,7 s): o ar tremendo entre os dentes. Não
há gravação de voz com frio no projeto; a base é a respiração que o jogo já
usa (`respiracao_ofegante.ogg`, do Oculus Audio Pack 1 — a mesma licença, ver
CREDITOS.md), picada por um tremor de ~11 vezes por segundo, irregular como um
arrepio, com o bater de dentes por cima. A feminina é a mesma respiração mais
aguda (1,28×), como os outros sons de voz da Eve. Quando houver uma gravação
de verdade (um "brrr" de atriz e de ator), é só trocar os dois arquivos.
"""
import subprocess, sys, wave
import numpy as np
from scipy import signal

SR = 44100
DUR = 1.7


def ler(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '1', '-ar', str(SR), '-'], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(float)


def frio(resp, tom, semente):
    rng = np.random.default_rng(semente)
    # a mesma respiração, mais aguda (e mais curta) para a voz feminina
    n = int(SR * DUR)
    fonte = np.interp(np.arange(n) * tom, np.arange(len(resp)), resp)
    t = np.arange(n) / SR
    # o tremor: a velocidade passeia entre 9 e 13 por segundo, e some um pouco no fim
    passo = 11 + 2 * np.sin(2 * np.pi * 0.9 * t + rng.uniform(0, 6)) + rng.normal(0, 0.4, n).cumsum() / SR * 30
    fase = 2 * np.pi * np.cumsum(passo) / SR
    bate = (0.5 + 0.5 * np.sin(fase)) ** 1.6
    y = fonte * (0.16 + 0.84 * bate)
    # o bater de dentes: um estalo seco em cada batida, mais forte no meio
    picos = np.where((bate[1:-1] > bate[:-2]) & (bate[1:-1] >= bate[2:]) & (bate[1:-1] > 0.9))[0] + 1
    dentes = np.zeros(n)
    for p in picos:
        if not 0.08 < p / SR < DUR - 0.35: continue
        L = int(SR * rng.uniform(0.002, 0.004)); L = min(L, n - p)
        dentes[p:p + L] += rng.standard_normal(L) * np.exp(-np.arange(L) / (L * 0.35)) * rng.uniform(0.5, 1.0)
    dentes = signal.sosfilt(signal.butter(2, [2200 * min(tom, 1.15), 6500], btype='band', fs=SR, output='sos'), dentes)
    y = signal.sosfilt(signal.butter(2, 140, btype='high', fs=SR, output='sos'), y)
    y = y / np.abs(y).max() + dentes / max(np.abs(dentes).max(), 1e-9) * 0.22
    y *= np.minimum(t / 0.03, 1) * np.minimum((DUR - t) / 0.22, 1)
    # a respiração é fraca perto do pico dela: aperta para o arrepio se ouvir no meio do tiroteio
    y = np.tanh(y / np.abs(y).max() * 2.6)
    return y / np.abs(y).max() * 10 ** (-3 / 20)


def salvar(path, y):
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((y * 32767).astype('<i2').tobytes())
    print(path, f'{len(y) / SR:.2f} s')


if __name__ == '__main__':
    resp = ler(sys.argv[1]); pasta = sys.argv[2]
    salvar(f'{pasta}/frio_m.wav', frio(resp, 1.0, 81))
    salvar(f'{pasta}/frio_f.wav', frio(resp, 1.28, 82))
