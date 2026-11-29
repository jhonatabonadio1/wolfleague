#!/usr/bin/env python3
"""
Os sons das armas de 27/11 (HK UCP, SKS, Timberwolf, MP-153), feitos dos que o jogo já tinha (e, o tiro da UCP, de gravações CC0) — não há
gravação delas (como em ``reais.py``, de onde vêm as contas).

    python3 src/tools/sons/armas_2711.py [ucp]
    python3 src/tools/sons/armas_2711.py --preparar "<FreeFirearmsSFXLibrary>/Prepared SFX"   # refaz fontes/ffsl_*.wav

Cada arma tem os tiros (``tiro_<id>_1..3``, ``tiro_proprio_<id>_1..3``, ``tiro_distante_<id>``) e a recarga
com os ruídos **nos instantes do clipe da mão** (a recarga toca a 1× junto com ele, ``ViewModel.Rig``): os
instantes foram medidos no osso do carregador e do ferrolho de ``src/assets/armas/fp/<id>.glb`` e estão
anotados em cada arma. Mudou o clipe (``tools/armas/conjuntos.py``)? Meça de novo e rode este.

- **HK UCP**: o tiro é um estalo seco e agudo, não um estrondo (Jhon, 28/11: "ucp não é uma pistola muito forte,
  o tiro precisa ser menos estrondoso"). Até 28/11 era o da Desert Eagle mais agudo, e saía tão alto quanto ele.
  Agora vem de duas pistolas pequenas da Free Firearm Sound Library (CC0): a Ruger Mark III (.22, o estalo) e a
  Bersa (.380, o corpo), sem o grave, curto e 8 dB abaixo da Desert Eagle (``ucp_tiros``). Os recortes das
  gravações estão em ``fontes/ffsl_*.wav`` (``--preparar <pasta do Prepared SFX>`` os refaz). A recarga é a da
  Walther PPQ (a da Desert Eagle) com o carregador saindo e entrando e, vazia, o ferrolho solto no fim.

São provisórios de propósito: bons para jogar e fáceis de trocar por gravação (o mesmo nome em assets/audio/).
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import reais as base
from reais import AUDIO, ler, gravar, grave, passa_baixa, tiro

FONTE_PISTOLA = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fontes', 'recarga_deagle_original.wav')
# os ruídos da recarga de pistola na fonte: (de, até, o pico) em segundos (os mesmos de ``recarga_deagle.py``)
SOLTA, ENCAIXA, FERROLHO = (0.06, 0.38, 0.30), (1.08, 1.38, 1.20), (1.72, 1.86, 1.80)


def ler_arquivo(caminho):
    import wave
    w = wave.open(caminho); a = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(float) / 32768
    return a.reshape(-1, w.getnchannels()), w.getframerate()


def montar(destino, total, pecas, fonte, tom=1.0, ganho=1.0):
    """A recarga: ``pecas`` = [((de, até, pico) na fonte, onde o pico cai no clipe)], em segundos."""
    a, sr = fonte; out = np.zeros((int(total * sr), a.shape[1])); borda = int(sr * 0.008)
    for (de, ate, pico), onde in pecas:
        t = grave(a[int(de * sr):int(ate * sr)], tom); t[:borda] *= np.linspace(0, 1, borda)[:, None]; t[-borda:] *= np.linspace(1, 0, borda)[:, None]
        k = int((onde - (pico - de) / tom) * sr); i0 = max(0, -k); t = t[i0:max(i0, len(out) - k)]
        out[max(k, 0):max(k, 0) + len(t)] += t * ganho
    gravar(destino, out, sr)


FONTES = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fontes')
# Os recortes da Free Firearm Sound Library (CC0; "Prepared SFX" do espelho buddingmonkey/FreeFirearmsSFXLibrary):
# cada gravação tem dois tiros; (arquivo, instante do tiro em segundos, nome do recorte)
RECORTES = [('Ruger Mark III/R_35P.wav', 0.480, 'ffsl_ruger_perto_1'), ('Ruger Mark III/R_35P.wav', 4.482, 'ffsl_ruger_perto_2'),
            ('Bersa/F_47P.wav', 0.333, 'ffsl_bersa_perto_1'), ('Bersa/F_47P.wav', 4.409, 'ffsl_bersa_perto_2'),
            ('Ruger Mark III/R_30P.wav', 0.456, 'ffsl_ruger_meia_1'), ('Bersa/F_41P.wav', 0.438, 'ffsl_bersa_meia_1')]
SR = 44100


def preparar(pasta):
    """Recorta os tiros das gravações (96 kHz, 24 bits) em ``fontes/``: 30 ms antes do tiro até 1 s depois, 44,1 kHz."""
    from scipy.signal import resample_poly
    import wave
    for arq, t, nome in RECORTES:
        w = wave.open(os.path.join(pasta, arq)); sr = w.getframerate(); ch = w.getnchannels()
        b = np.frombuffer(w.readframes(w.getnframes()), np.uint8).reshape(-1, 3).astype(np.int32)
        a = b[:, 0] | (b[:, 1] << 8) | (b[:, 2] << 16); a = np.where(a >= 1 << 23, a - (1 << 24), a) / float(1 << 23)
        a = a.reshape(-1, ch)[int((t - 0.03) * sr):int((t + 1.0) * sr)]
        a = resample_poly(a, SR, sr, axis=0)
        w = wave.open(os.path.join(FONTES, nome + '.wav'), 'w'); w.setnchannels(ch); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(a, -1, 1) * 32767).astype(np.int16).tobytes()); w.close()


def _passa_alta(a, hz, ordem=4):
    from scipy.signal import butter, sosfilt
    return sosfilt(butter(ordem, hz, 'highpass', fs=SR, output='sos'), a, axis=0)


def _passa_baixa(a, hz, ordem=2):
    from scipy.signal import butter, sosfilt
    return sosfilt(butter(ordem, hz, 'lowpass', fs=SR, output='sos'), a, axis=0)


def _no_inicio(a):
    """Corta o silêncio antes do tiro (LEIA-ME: 50 ms de silêncio soa atrasado), deixando 1 ms."""
    i = int(np.argmax(np.abs(a).max(1) > np.abs(a).max() * 0.1)); return a[max(0, i - SR // 1000):]


def _seco(a, solta, dura):
    """Encurta a cauda: inteiro até ``solta`` s, depois cai exponencialmente e some em ``dura`` s."""
    n = len(a); t = np.arange(n) / SR; env = np.where(t < solta, 1.0, np.exp(-(t - solta) / ((dura - solta) / 5)))
    a = (a * env[:, None])[:int(dura * SR)]; f = int(SR * 0.02); a[-f:] *= np.linspace(1, 0, f)[:, None]; return a


def _mistura(estalo, corpo, ganho_corpo, tom=1.0):
    """O estalo da .22 por cima do corpo da .380, alinhados no ataque; ``tom`` > 1 deixa mais agudo e curto."""
    e = _no_inicio(ler_arquivo(os.path.join(FONTES, estalo + '.wav'))[0])
    c = _no_inicio(ler_arquivo(os.path.join(FONTES, corpo + '.wav'))[0])
    n = min(len(e), len(c)); a = e[:n] + ganho_corpo * c[:n]
    return grave(a, tom) if tom != 1.0 else a


def _rms300(a):
    """O RMS dos primeiros 300 ms (o que a orelha soma num tiro), em dBFS."""
    i = int(np.argmax(np.abs(a).max(1) > np.abs(a).max() * 0.1)); x = a[i:i + int(SR * 0.3)]
    return 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-12)


def _nivel(a, pico_db, rms_db):
    """Pico em ``pico_db`` e o corpo (RMS de 300 ms) em ``rms_db``, em dBFS: a gravação crua é só estalo (o pico
    20 dB acima do RMS) e, pelo pico, ficaria baixa demais; uma saturação suave, com o ganho achado por busca,
    aproxima os dois. A Desert Eagle: −1,8/−13,1 de fora, −1,2/−12,5 o seu, −5,3/−17,6 de longe."""
    a = a / np.abs(a).max(); baixo, alto = 0.5, 40.0
    for _ in range(40):
        g = (baixo * alto) ** 0.5; b = np.tanh(a * g) / np.tanh(g)
        baixo, alto = (g, alto) if _rms300(b) < rms_db - pico_db else (baixo, g)
    return b * 10 ** (pico_db / 20)


# Os três tiros: (estalo, corpo, quanto do corpo, tom). Variações para a cadência não soar como máquina.
UCP_TIROS = [('ffsl_ruger_perto_1', 'ffsl_bersa_perto_1', 0.55, 1.00),
             ('ffsl_ruger_perto_2', 'ffsl_bersa_perto_2', 0.50, 1.03),
             ('ffsl_ruger_perto_2', 'ffsl_bersa_perto_1', 0.65, 0.98)]
# (pico, RMS) em dBFS: 8 dB abaixo da Desert Eagle nos dois (a ~7 LU no volume percebido, K-weighted; o agudo pesa mais na orelha)
UCP_NIVEL, UCP_NIVEL_PROPRIO, UCP_NIVEL_DISTANTE = (-9.8, -21.1), (-9.2, -20.5), (-13.3, -25.6)


def ucp_tiros():
    for k, (estalo, corpo, g, tom) in enumerate(UCP_TIROS, 1):
        a = _passa_alta(_mistura(estalo, corpo, g, tom), 220)          # sem o soco grave: o 4,6 mm estala, não ribomba
        gravar(f'tiro_proprio_ucp_{k}', _nivel(_seco(a, 0.07, 0.50), *UCP_NIVEL_PROPRIO), SR)   # o seu: estéreo, a sala curta
        fora = _seco(_passa_alta(a.mean(1, keepdims=True), 300), 0.06, 0.42)                 # o dos outros: mono (som do mundo)
        gravar(f'tiro_ucp_{k}', _nivel(fora, *UCP_NIVEL), SR)
    # de longe: as gravações de meia distância, sem o agudo que o ar come
    a = _mistura('ffsl_ruger_meia_1', 'ffsl_bersa_meia_1', 0.7).mean(1, keepdims=True)
    a = _passa_baixa(_passa_alta(a, 180), 2600)
    gravar('tiro_distante_ucp', _nivel(_seco(a, 0.10, 0.75), *UCP_NIVEL_DISTANTE), SR)


def ucp():
    ucp_tiros()
    f = ler_arquivo(FONTE_PISTOLA)
    # fp/ucp.glb: com bala na câmara (1,80 s) o carregador sai aos 0,34 s e o novo assenta a 1,40 s; vazia (2,15 s),
    # sai aos 0,47 s, assenta a 1,675 s e o ferrolho solta a 1,87 s
    montar('recarga_ucp', 1.8, [(SOLTA, 0.34), (ENCAIXA, 1.40)], f, tom=1.08)
    montar('recarga_vazia_ucp', 2.15, [(SOLTA, 0.47), (ENCAIXA, 1.675), (FERROLHO, 1.87)], f, tom=1.08)
    a, sr = ler('recarga_fim_deagle'); gravar('recarga_fim_ucp', grave(a, 1.08), sr)


ARMAS = dict(ucp=ucp)

if __name__ == '__main__':
    if sys.argv[1:2] == ['--preparar']:
        preparar(sys.argv[2]); sys.exit()
    for id_ in sys.argv[1:] or list(ARMAS):
        ARMAS[id_](); print(id_, len([f for f in os.listdir(AUDIO) if f.endswith('.wav') and f'_{id_}' in f]), 'arquivos')
