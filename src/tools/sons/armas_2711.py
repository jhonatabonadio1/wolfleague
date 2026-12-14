#!/usr/bin/env python3
"""
Os sons das armas de 27/11 (HK UCP, SKS, Timberwolf, MP-153), de **gravações de verdade** (CC0) da Free Firearm
Sound Library — desde 11/12 as quatro (Jhon: "revise o som de cada arma nova e coloque barulhos mais realistas em
tudo"; até então a SKS, o Timberwolf e a MP-153 eram o tiro do AR-15 com outro tom, e soavam a cópia).

    python3 src/tools/sons/armas_2711.py [ucp|sks|timberwolf|mp153]
    python3 src/tools/sons/armas_2711.py --preparar "<FreeFirearmsSFXLibrary>/Prepared SFX"   # refaz fontes/ffsl_*.wav

De onde vem cada arma (``RECORTES``; a biblioteca grava cada arma de perto, com dois microfones ao lado do atirador, e
de meia distância, à frente — e nas tomadas de meia distância o atirador aciona a arma logo depois do tiro, o que dá
o ferrolho e a bomba de verdade):
- **SKS**: a própria Norinco SKS (7,62×39). A do jogo tem silenciador: o estampido sai e fica o baque abafado, com o
  estalo do ferrolho a gás por cima (``sks``).
- **Timberwolf** (.338, ferrolho): a Tikka T3 (.30-06) e a Savage 10, com um peso de subgrave a mais e a cauda da tomada
  de longe por baixo; o ciclo da culatra, nos instantes do clipe, é o ferrolho da Mossberg 190 (uma escopeta de
  ferrolho) um pouco mais agudo (``timberwolf``).
- **MP-153** (calibre 12, semiautomática): três escopetas calibre 12 (Benelli Nova, Mossberg 190, Winchester Model 12),
  uma por variação, com o grave delas reforçado, a ação ciclando e o estrondo rolando pelo lugar (``mp153_tiros``).
- **HK UCP**: como em 28/11 (abaixo).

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
# (arquivo, instante em segundos, nome do recorte, quanto dura, quanto pega antes). Os instantes foram medidos no
# envelope de cada gravação (o pico de cada tiro; o ferrolho e a bomba, o primeiro estalo depois dele).
RECORTES = [('Ruger Mark III/R_35P.wav', 0.480, 'ffsl_ruger_perto_1'), ('Ruger Mark III/R_35P.wav', 4.482, 'ffsl_ruger_perto_2'),
            ('Bersa/F_47P.wav', 0.333, 'ffsl_bersa_perto_1'), ('Bersa/F_47P.wav', 4.409, 'ffsl_bersa_perto_2'),
            ('Ruger Mark III/R_30P.wav', 0.456, 'ffsl_ruger_meia_1'), ('Bersa/F_41P.wav', 0.438, 'ffsl_bersa_meia_1'),
            # 11/12: a SKS, os fuzis de ferrolho e as escopetas calibre 12
            ('SKS/U_14P.wav', 3.58, 'ffsl_sks_perto_1', 1.0), ('SKS/U_14P.wav', 6.75, 'ffsl_sks_perto_2', 1.0), ('SKS/U_14P.wav', 10.21, 'ffsl_sks_perto_3', 1.0),
            ('SKS/U_19P.wav', 2.62, 'ffsl_sks_meia_1', 1.3), ('SKS/U_19P.wav', 8.02, 'ffsl_sks_meia_2', 1.3),
            ('Tikka/W_29P.wav', 0.57, 'ffsl_tikka_perto_1', 1.6), ('Tikka/W_29P.wav', 5.67, 'ffsl_tikka_perto_2', 1.6),
            ('Tikka/W_24P.wav', 0.76, 'ffsl_tikka_meia_1', 2.2), ('Tikka/W_24P.wav', 5.38, 'ffsl_tikka_meia_2', 2.2),
            ('Savage 10 .300 Blackout/T_27P.wav', 0.95, 'ffsl_savage_perto_1', 1.4),
            ('Nova/O_21P.wav', 0.43, 'ffsl_nova_perto_1', 1.2), ('Nova/O_21P.wav', 3.46, 'ffsl_nova_perto_2', 1.2),
            ('Nova/O_17P.wav', 0.95, 'ffsl_nova_bomba_1', 0.45, 0.01), ('Nova/O_17P.wav', 3.97, 'ffsl_nova_bomba_2', 0.45, 0.01),
            ('Mossberg/N_30P.wav', 1.70, 'ffsl_mossberg_perto_1', 1.2), ('Mossberg/N_30P.wav', 4.96, 'ffsl_mossberg_perto_2', 1.2),
            ('Mossberg/N_26P.wav', 1.02, 'ffsl_mossberg_ferrolho_1', 0.6, 0.01), ('Mossberg/N_26P.wav', 4.80, 'ffsl_mossberg_ferrolho_2', 0.6, 0.01),
            ('Mossberg/N_26P.wav', 8.18, 'ffsl_mossberg_ferrolho_3', 0.6, 0.01),
            ('Model 12/K_22P.wav', 0.84, 'ffsl_model12_perto_1', 1.2), ('Model 12/K_22P.wav', 7.45, 'ffsl_model12_perto_2', 1.2),
            # 11/12: os fuzis de 19/11 (``fuzis_reais.py``): a AK-47 para a AK-74, a Mosin (7,62×54R, o cartucho da SVD) para
            # a SVD, a Savage (.30) para a SCAR-H
            ('AK-47/C_28P.wav', 0.61, 'ffsl_ak47_perto_1', 1.0), ('AK-47/C_28P.wav', 3.25, 'ffsl_ak47_perto_2', 1.0), ('AK-47/C_28P.wav', 6.02, 'ffsl_ak47_perto_3', 1.0),
            ('AK-47/C_31P.wav', 0.34, 'ffsl_ak47_meia_1', 1.2),
            ('Mosin Nagant/M_21P.wav', 1.03, 'ffsl_mosin_perto_1', 1.4), ('Mosin Nagant/M_21P.wav', 5.02, 'ffsl_mosin_perto_2', 1.4), ('Mosin Nagant/M_21P.wav', 9.15, 'ffsl_mosin_perto_3', 1.4),
            ('Mosin Nagant/M_26P.wav', 1.14, 'ffsl_mosin_meia_1', 2.0),
            ('Savage 10 .300 Blackout/T_27P.wav', 4.97, 'ffsl_savage_perto_2', 1.4), ('Savage 10 .300 Blackout/T_17P.wav', 0.86, 'ffsl_savage_meia_1', 1.6)]
SR = 44100


def preparar(pasta):
    """Recorta as gravações (96 kHz, 24 bits) em ``fontes/``, a 44,1 kHz: 30 ms antes do instante até ``dura`` depois.
    ``pasta`` é a "Prepared SFX" da biblioteca, ou uma pasta com os arquivos soltos."""
    from scipy.signal import resample_poly
    import wave
    for arq, t, nome, *resto in RECORTES:
        dura = resto[0] if resto else 1.0; antes = resto[1] if len(resto) > 1 else 0.03
        caminho = os.path.join(pasta, arq)
        if not os.path.exists(caminho): caminho = os.path.join(pasta, os.path.basename(arq))
        if not os.path.exists(caminho):
            # (a gravação não está na pasta: o recorte que já existe fica; sem ele, é erro)
            if os.path.exists(os.path.join(FONTES, nome + '.wav')): continue
            raise FileNotFoundError(f'{arq}: a gravação não está em {pasta}, e não há fontes/{nome}.wav')
        w = wave.open(caminho); sr = w.getframerate(); ch = w.getnchannels()
        b = np.frombuffer(w.readframes(w.getnframes()), np.uint8).reshape(-1, 3).astype(np.int32)
        a = b[:, 0] | (b[:, 1] << 8) | (b[:, 2] << 16); a = np.where(a >= 1 << 23, a - (1 << 24), a) / float(1 << 23)
        a = a.reshape(-1, ch)[int((t - antes) * sr):int((t + dura) * sr)]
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


# ---------------------------------------------------------------- SKS, Timberwolf e MP-153 (11/12: gravações de verdade)
# (07/12 a 11/12 eram o tiro do AR-15 com outro tom; os instantes dos clipes de ``src/assets/armas/fp/<id>.glb``, medidos no
# osso do carregador e do ferrolho, continuam os mesmos e estão anotados em cada arma)
def _ar15():
    """Os três ruídos da recarga do AR-15 — o carregador solta, o novo encaixa, a batida do ferrolho — como (de, até, pico)."""
    a, sr = ler('recarga_ar15')
    def peca(de, ate): x = np.abs(a[int(de * sr):int(ate * sr)]).max(1); return (de, ate, de + float(x.argmax()) / sr)
    return (a, sr), peca(0.08, 0.40), peca(0.72, 1.00), peca(1.22, 1.52)


def _corte(nome):
    return _no_inicio(ler_arquivo(os.path.join(FONTES, nome + '.wav'))[0])


def _mono(a):
    return a.mean(1, keepdims=True)


def _canais(a, n):
    return a if a.shape[1] == n else (np.repeat(a[:, :1], n, axis=1) if a.shape[1] == 1 else _mono(a))


def _sobrepor(base, peca, onde, ganho, tom=1.0, borda=0.006):
    """Soma ``peca`` a ``base`` começando em ``onde`` s (a saída cresce se precisar); ``tom`` > 1 mais agudo e curto."""
    if tom != 1.0: peca = grave(peca, tom)
    peca = _canais(peca, base.shape[1]).copy(); b = int(SR * borda)
    peca[:b] *= np.linspace(0, 1, b)[:, None]; peca[-b:] *= np.linspace(1, 0, b)[:, None]
    k = int(onde * SR); out = np.zeros((max(len(base), k + len(peca)), base.shape[1])); out[:len(base)] = base
    out[k:k + len(peca)] += peca * ganho
    return out


def _sub(dur, de, ate, cai, ganho=1.0):
    """O peso do calibre: um grave que desce de ``de`` a ``ate`` Hz e some em ``cai`` s (o que o microfone não pega)."""
    t = np.arange(int(dur * SR)) / SR; f = ate + (de - ate) * np.exp(-t / 0.05)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / cai) * np.minimum(t / 0.004, 1.0)
    return x[:, None] * ganho


def _cauda(a, hz=0.35, ecos=((0.045, 0.34), (0.11, 0.24), (0.19, 0.16), (0.29, 0.1)), ganho=1.0):
    """Ecos curtos cada vez mais abafados (a cauda do tiro de longe, como em ``reais.tiro``)."""
    out = np.zeros((len(a) + int(SR * 0.5), a.shape[1])); out[:len(a)] = a; eco = a
    for atraso, g in ecos:
        eco = passa_baixa(eco, hz); k = int(SR * atraso); out[k:k + len(eco)] += ganho * g * eco
    return out


def _ferrolho(k):
    """O ciclo do ferrolho da Mossberg 190, recortado da tomada de meia distância: (abre, fecha) — o primeiro estalo é o
    ferrolho abrindo (e o cartucho saindo), o segundo, uns 0,45 s depois, ele fechando (a terceira tomada não tem o
    segundo: o fecha dela vem da primeira). Cada peça começa 10 ms antes do pico, para cair no instante do clipe."""
    def peca(a, de, ate, dura):
        x = np.abs(a[int(de * SR):int(ate * SR)]).max(1); i = int(de * SR) + int(x.argmax()) - int(0.01 * SR)
        p = a[i:i + int(dura * SR)]; return p / (np.abs(p).max() + 1e-9)          # (pico em 1: o ganho de quem usa é em relação ao tiro)
    a = ler_arquivo(os.path.join(FONTES, f'ffsl_mossberg_ferrolho_{k}.wav'))[0]
    b = ler_arquivo(os.path.join(FONTES, f'ffsl_mossberg_ferrolho_{1 if k == 3 else k}.wav'))[0]
    return peca(a, 0.0, 0.3, 0.26), peca(b, 0.4, 0.61, 0.2)


# (pico, RMS de 300 ms) em dBFS de cada arma — o lugar dela no volume do jogo (o AR-15 de fora é −5,5/−17,7; a Desert
# Eagle −1,8/−12,3). A SKS com silenciador fica 5 dB abaixo do AR-15; o Timberwolf e a MP-153 são os mais altos.
SKS_NIVEL, SKS_NIVEL_PROPRIO, SKS_NIVEL_DISTANTE = (-8.0, -23.0), (-7.0, -21.5), (-13.5, -27.5)
TW_NIVEL, TW_NIVEL_PROPRIO, TW_NIVEL_DISTANTE = (-4.0, -13.0), (-3.0, -12.0), (-13.0, -25.0)
MP_NIVEL_DISTANTE = (-13.0, -25.0)
# a MP-153 por volume percebido (LUFS momentâneo, pico) desde 12/12: a mais alta das armas longas — o AK-74 seu é −14,8,
# a SVD −14,4, o Timberwolf −15,9; a Desert Eagle −9,2 (o seno de antes chegava a −10,9 com 99% de grave)
MP_VOLUME_PROPRIO, MP_VOLUME = (-13.0, -1.6), (-16.5, -2.0)


def sks():
    """A SKS, com silenciador. Da gravação da SKS de verdade sai o estampido: o que fica é o baque abafado do gás (o
    grave e o médio até 1,5 kHz, curto) e, por cima, o estalo do ferrolho a gás ciclando (o agudo dos primeiros 70 ms) e
    um sopro curto. O estampido dela também alcança menos os bots (NoiseRadius 45)."""
    for k in (1, 2, 3):
        a = _corte(f'ffsl_sks_perto_{k}')
        baque = _seco(_passa_baixa(_passa_alta(a, 60), 1500, ordem=3), 0.04, 0.42)
        t = np.arange(len(a)) / SR
        acao = _passa_alta(a, 2600) * np.exp(-t / 0.022)[:, None]; acao = acao[:int(0.09 * SR)]
        sopro = _passa_baixa(_passa_alta(a, 700), 3200) * np.exp(-t / 0.035)[:, None]; sopro = sopro[:int(0.16 * SR)]
        x = _sobrepor(_sobrepor(baque, acao, 0.0, 0.5), sopro, 0.0, 0.4)
        gravar(f'tiro_proprio_sks_{k}', _nivel(x, *SKS_NIVEL_PROPRIO), SR)
        gravar(f'tiro_sks_{k}', _nivel(_mono(x), *SKS_NIVEL), SR)
    a = _mono(_corte('ffsl_sks_meia_1'))
    gravar('tiro_distante_sks', _nivel(_seco(_passa_baixa(_passa_alta(a, 120), 1300), 0.08, 0.8), *SKS_NIVEL_DISTANTE), SR)
    f, solta, encaixa, ferrolho = _ar15()
    # fp/sks.glb: o carregador sai aos 0,23 s e o novo assenta a 1,73 s (2,80 s); vazia (3,46 s), o ferrolho solta a 3,16 s
    montar('recarga_sks', 2.8, [(solta, 0.23), (encaixa, 1.73)], f, tom=0.92)
    montar('recarga_vazia_sks', 3.46, [(solta, 0.23), (encaixa, 1.73)], f, tom=0.92)
    abre, fecha = _ferrolho(1)
    r, sr = ler('recarga_vazia_sks'); gravar('recarga_vazia_sks', _sobrepor(r, fecha, 3.15, 0.45, tom=1.15)[:len(r)], sr)
    a, sr = ler('recarga_fim_ar15'); gravar('recarga_fim_sks', grave(a, 0.92), sr)


def timberwolf():
    """O Timberwolf (.338, ferrolho): o estrondo mais pesado do jogo. A Tikka T3 e a Savage 10 (fuzis de ferrolho de
    verdade), com a cauda da tomada de longe por baixo e o subgrave que o microfone não pega. O seu tiro (e, mais baixo,
    o de quem está perto) traz o ciclo da culatra do clipe "tiro" (1,31 s): a alavanca sobe aos 0,37 s, o ferrolho chega
    atrás aos 0,60 s e tranca aos 0,78 s — o ferrolho da Mossberg 190, mais agudo (é um fuzil, não uma escopeta)."""
    cauda = _mono(_passa_baixa(_corte('ffsl_tikka_meia_1'), 2500))
    for k, nome in enumerate(('ffsl_tikka_perto_1', 'ffsl_tikka_perto_2', 'ffsl_savage_perto_1'), 1):
        a = _corte(nome)
        # (o microfone ao lado do atirador pega sobretudo o sopro grave: o estalo do tiro entra de novo por cima)
        x = _sobrepor(a, _passa_alta(a, 1500), 0.0, 0.7)
        x = _sobrepor(x, cauda, 0.0, 0.4)
        x = _sobrepor(x, _sub(0.4, 64, 36, 0.1), 0.0, 0.55)
        abre, fecha = _ferrolho(k)
        def ciclo(y, g):
            y = _sobrepor(y, abre, 0.36, 0.30 * g, tom=1.14)
            y = _sobrepor(y, abre, 0.59, 0.16 * g, tom=1.08)
            return _sobrepor(y, fecha, 0.77, 0.34 * g, tom=1.14)
        gravar(f'tiro_proprio_timberwolf_{k}', _nivel(ciclo(x, 1.0), *TW_NIVEL_PROPRIO), SR)
        gravar(f'tiro_timberwolf_{k}', _nivel(ciclo(_mono(x), 0.4), *TW_NIVEL), SR)
    a = _mono(_corte('ffsl_tikka_meia_2'))
    gravar('tiro_distante_timberwolf', _nivel(_passa_baixa(_passa_alta(a, 90), 2200), *TW_NIVEL_DISTANTE), SR)
    f, solta, encaixa, ferrolho = _ar15()
    # fp/timberwolf.glb: o carregador sai aos 0,32 s e o novo assenta a 1,85 s (3,00 s); vazia (4,17 s), o ciclo da
    # culatra no fim: abre aos 3,25 s, atrás aos 3,45 s, tranca aos 3,67 s
    montar('recarga_timberwolf', 3.0, [(solta, 0.32), (encaixa, 1.85)], f, tom=0.82)
    montar('recarga_vazia_timberwolf', 4.17, [(solta, 0.32), (encaixa, 1.85)], f, tom=0.82)
    abre, fecha = _ferrolho(2)
    r, sr = ler('recarga_vazia_timberwolf')
    r = _sobrepor(_sobrepor(_sobrepor(r, abre, 3.24, 0.45, tom=1.14), abre, 3.44, 0.25, tom=1.08), fecha, 3.66, 0.5, tom=1.14)
    gravar('recarga_vazia_timberwolf', r[:int(4.17 * sr)], sr)
    a, sr = ler('recarga_fim_ar15'); gravar('recarga_fim_timberwolf', grave(a, 0.82), sr)


def _momentaneo(a):
    """O volume percebido (LUFS momentâneo, ITU BS.1770): o maior de 400 ms, com a curva K — a orelha pesa o médio e o
    agudo e quase ignora o grave fundo. O pico e o RMS medem o arquivo; isto mede o que se ouve."""
    from scipy.signal import lfilter
    A_, w = 10 ** (4 / 40), 2 * np.pi * 1500 / SR; al = np.sin(w) / (2 / np.sqrt(2)); c = np.cos(w); r = np.sqrt(A_)
    b = [A_ * ((A_ + 1) + (A_ - 1) * c + 2 * r * al), -2 * A_ * ((A_ - 1) + (A_ + 1) * c), A_ * ((A_ + 1) + (A_ - 1) * c - 2 * r * al)]
    d = [(A_ + 1) - (A_ - 1) * c + 2 * r * al, 2 * ((A_ - 1) - (A_ + 1) * c), (A_ + 1) - (A_ - 1) * c - 2 * r * al]
    w2 = 2 * np.pi * 38 / SR; a2 = np.sin(w2); c2 = np.cos(w2)
    y = lfilter([(1 + c2) / 2, -(1 + c2), (1 + c2) / 2], [1 + a2, -2 * c2, 1 - a2], lfilter(b, d, a, axis=0), axis=0)
    n = int(0.4 * SR); p = np.concatenate([[0], np.cumsum((y ** 2).sum(1))])
    return -0.691 + 10 * np.log10(((p[n:] - p[:-n]) / n).max() + 1e-12)


def _lugar(n, rt, corte, semente):
    """A resposta de um lugar aberto entre prédios, para convoluir: ruído que cai 60 dB em ``rt`` s e escurece com o
    tempo (o agudo morre primeiro), começando 12 ms depois (as primeiras paredes). Semente fixa: o arquivo se repete."""
    from scipy.signal import butter, sosfilt
    t = np.arange(int(rt * SR)) / SR; x = np.random.default_rng(semente).standard_normal((len(t), n)) * np.exp(-6.9 * t / rt)[:, None]
    claro = sosfilt(butter(2, corte, 'lowpass', fs=SR, output='sos'), x, axis=0)
    escuro = sosfilt(butter(2, corte / 4, 'lowpass', fs=SR, output='sos'), x, axis=0)
    m = np.clip(t / (rt * 0.5), 0, 1)[:, None]; x = claro * (1 - m) + 1.6 * escuro * m; x[:int(0.012 * SR)] = 0
    return x / np.sqrt((x ** 2).sum(0, keepdims=True))


def _escopeta(seco, n, semente, lufs, pico, lugar=0.4, eco=0.08, dura=1.6, saturacao=4.0):
    """O tiro de escopeta: o estampido gravado, saturado de leve (``saturacao``: o ganho do tanh), e o estrondo dele
    rolando pelo lugar (``_lugar``, ``lugar`` do estampido) com o tapa de volta dos prédios longe (``eco``, a 0,21 e
    0,37 s). Vai ao volume percebido ``lufs``, e só as pontas que passam de ``pico`` são arredondadas (um joelho 3 dB
    abaixo dele) — mais saturação no estampido não serve: ela sobe o estrondo junto, e o pico da soma também."""
    from scipy.signal import fftconvolve
    seco = _canais(seco, n); seco = seco / np.abs(seco).max(); ir = _lugar(n, 1.3, 2800, semente)
    s = np.tanh(seco * saturacao) / np.tanh(saturacao)
    x = np.zeros((int(dura * SR) + int(0.6 * SR), n)); x[:len(s)] += s
    for c in range(n): m = fftconvolve(s[:, c], ir[:, c]) * lugar; x[:min(len(x), len(m)), c] += m[:len(x)]
    x = _sobrepor(x, _passa_baixa(x[:int(dura * SR)], 900), 0.21, eco)
    x = _sobrepor(x, _passa_baixa(x[:int(dura * SR)], 600), 0.37, eco * 0.6)[:int(dura * SR)]
    f = int(SR * 0.25); x[-f:] *= np.linspace(1, 0, f)[:, None] ** 2
    teto = 10 ** (pico / 20); joelho = teto * 10 ** (-3 / 20)
    for _ in range(6):
        x *= 10 ** ((lufs - _momentaneo(x)) / 20); v = np.abs(x)
        x = np.where(v > joelho, np.sign(x) * (joelho + (teto - joelho) * np.tanh((v - joelho) / (teto - joelho))), x)
    return x


def mp153():
    mp153_tiros()
    a = _mono(_corte('ffsl_mossberg_perto_2'))
    gravar('tiro_distante_mp153', _nivel(_cauda(_passa_baixa(_passa_alta(a, 100), 1500), ganho=1.2), *MP_NIVEL_DISTANTE), SR)
    f, solta, encaixa, ferrolho = _ar15()
    montar('recarga_mp153', 0.4, [(solta, 0.16)], f, tom=0.8, ganho=0.35)
    a, sr = ler('recarga_fim_ar15'); gravar('recarga_fim_mp153', grave(a, 0.8), sr)


def mp153_tiros():
    """A MP-153 (calibre 12, semiautomática): três escopetas calibre 12 de verdade, uma por variação, com o grave da
    própria gravação reforçado (+6 dB abaixo de 110 Hz), a ação ciclando 45 ms depois (o começo da bomba da Nova, só o
    agudo, baixo) e o estrondo rolando pelo lugar (``_escopeta``) — 1,6 s, caindo a −30 dB em ~0,7 s. A recarga é
    cartucho a cartucho: o jogo toca "cartucho" a cada um que entra (CombatantAudio); ``mp153`` faz só o mexer da arma
    indo para a pose de carregar e o estalo do fim.

    Até 12/12 o corpo do tiro era um seno de 72→40 Hz por baixo da gravação, cortado em 0,26 s: 99% da energia abaixo
    de 150 Hz, um "tum" sem estampido (Jhon: "coloque tiro de escopeta nela mesma, realista"). O volume era o pico e o RMS
    (``MP_NIVEL``), que o seno enchia; agora é o volume percebido (``MP_VOLUME``)."""
    from scipy.signal import butter, sosfilt
    bomba = ler_arquivo(os.path.join(FONTES, 'ffsl_nova_bomba_1.wav'))[0]
    acao = _passa_alta(bomba[:int(0.12 * SR)], 1500)
    for k, nome in enumerate(('ffsl_nova_perto_1', 'ffsl_mossberg_perto_1', 'ffsl_model12_perto_1'), 1):
        a = _corte(nome)[:int(0.45 * SR)]
        a = a + (10 ** (6 / 20) - 1) * sosfilt(butter(2, 110, 'lowpass', fs=SR, output='sos'), a, axis=0)
        a = _sobrepor(a, acao, 0.045, 0.22)
        gravar(f'tiro_proprio_mp153_{k}', _escopeta(a, 2, k, *MP_VOLUME_PROPRIO), SR)
        gravar(f'tiro_mp153_{k}', _escopeta(_passa_alta(_mono(a), 60), 1, k, *MP_VOLUME), SR)
    print('mp153', [round(_momentaneo(ler_arquivo(os.path.join(AUDIO, f'tiro{p}_mp153_{k}.wav'))[0]), 1)
                    for p in ('_proprio', '') for k in (1, 2, 3)], 'LUFS')




ARMAS = dict(ucp=ucp, sks=sks, timberwolf=timberwolf, mp153=mp153)

if __name__ == '__main__':
    if sys.argv[1:2] == ['--preparar']:
        preparar(sys.argv[2]); sys.exit()
    for id_ in sys.argv[1:] or list(ARMAS):
        ARMAS[id_](); print(id_, len([f for f in os.listdir(AUDIO) if f.endswith('.wav') and f'_{id_}' in f]), 'arquivos')
