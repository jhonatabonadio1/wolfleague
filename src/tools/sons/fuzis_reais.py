#!/usr/bin/env python3
"""
Os tiros dos fuzis de 19/11 (AK-74, SCAR-H, SVD) de gravações de verdade (11/12; Jhon: "coloque barulhos mais
realistas em tudo") — até então eram o tiro do AR-15 com outro tom (``reais.py``, que continua fazendo as recargas e
o M4A4, da família do AR-15).

    python3 src/tools/sons/fuzis_reais.py [ak74|scar|svd]

Os recortes (``armas_2711.RECORTES``, ``fontes/ffsl_*.wav``; Free Firearm Sound Library, CC0):
- **AK-74**: a AK-47 (7,62×39) de perto, com um nada mais de estalo (o 5,45 é mais seco que o 7,62);
- **SVD**: a Mosin Nagant — o mesmo cartucho da SVD (7,62×54R) —, com o peso de subgrave do fuzil longo;
- **SCAR-H** (.308): a Savage 10 e a Tikka T3 (fuzis de calibre .30), com o estalo de volta por cima e a cauda curta
  (é semiautomática: sem ciclo de ferrolho).
Os níveis são os que cada arma já tinha no jogo (medidos do arquivo de antes, na primeira vez; ``NIVEIS``).
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from reais import ler, gravar
from armas_2711 import SR, _corte, _mono, _sobrepor, _sub, _cauda, _seco, _nivel, _passa_alta, _passa_baixa

# (pico, RMS de 300 ms) em dBFS: de fora, o seu, de longe — o volume de cada fuzil no jogo (o de 19/11)
NIVEIS = dict(ak74=((-5.5, -15.8), (-4.5, -15.0), (-13.0, -26.0)),
              scar=((-5.5, -14.5), (-4.5, -13.8), (-13.0, -25.5)),
              svd=((-5.5, -13.5), (-4.5, -12.8), (-13.0, -25.0)))


def _tres(id_, fontes, presenca, sub, distante, cauda=0.0, solta=None, dura=None, teto=None):
    """``presenca``: quanto do estalo (acima de 1,5 kHz) entra de novo por cima; ``sub``: o subgrave (``_sub``);
    ``teto``: corta o agudo acima disto (Hz) — a AK-47 de perto é estridente."""
    fora, proprio, longe = NIVEIS[id_]
    for k, nome in enumerate(fontes, 1):
        a = _corte(nome)
        if teto: a = _passa_baixa(a, teto, ordem=3)
        x = _sobrepor(a, _passa_alta(a, 1500), 0.0, presenca)
        if sub: x = _sobrepor(x, _sub(*sub), 0.0, 1.0)
        if cauda: x = _cauda(x, ganho=cauda)
        if solta: x = _seco(x, solta, dura)
        gravar(f'tiro_proprio_{id_}_{k}', _nivel(x, *proprio), SR)
        gravar(f'tiro_{id_}_{k}', _nivel(_mono(x), *fora), SR)
    a = _mono(_corte(distante))
    gravar(f'tiro_distante_{id_}', _nivel(_passa_baixa(_passa_alta(a, 100), 2000), *longe), SR)


def ak74():
    _tres('ak74', ('ffsl_ak47_perto_1', 'ffsl_ak47_perto_2', 'ffsl_ak47_perto_3'), presenca=0.2, sub=(0.25, 90, 55, 0.05, 0.3), distante='ffsl_ak47_meia_1', solta=0.08, dura=1.0, teto=7000)


def scar():
    _tres('scar', ('ffsl_savage_perto_2', 'ffsl_tikka_perto_2', 'ffsl_savage_perto_1'), presenca=1.0, sub=(0.3, 70, 42, 0.07, 0.4), distante='ffsl_savage_meia_1', solta=0.1, dura=1.2)


def svd():
    _tres('svd', ('ffsl_mosin_perto_1', 'ffsl_mosin_perto_2', 'ffsl_mosin_perto_3'), presenca=1.4, sub=(0.4, 62, 36, 0.1, 0.25), distante='ffsl_mosin_meia_1', cauda=0.4)


ARMAS = dict(ak74=ak74, scar=scar, svd=svd)

if __name__ == '__main__':
    for id_ in sys.argv[1:] or list(ARMAS):
        ARMAS[id_](); print(id_, 'ok')
