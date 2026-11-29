#!/usr/bin/env python3
"""
A escada das raridades das armas (Jhon, 29/11: "calibre melhor as armas comuns,
incomuns, raras, épicas e lendárias; a tendência é elas serem melhores umas das
outras, mas sem ser pay-to-win. A precisão das armas e a margem de acertos são
inegociáveis").

    python3 src/tools/armas/raridades.py            # reescreve as pinturas a partir da arma de base
    python3 src/tools/armas/raridades.py --ver      # só mostra a tabela

A regra, uma só para todas as famílias:
  - A pintura é a arma de base com um degrau (épica) ou dois (lendária) de CONFORTO:
    pente, recuo para cima e cadência. Paga-se em KP na partida (+150 / +300).
  - PRECISÃO igual à da base, sempre: dispersão, o que soma andando e no ar, a mira,
    o alcance e a queda de dano com a distância.
  - DANO: o mesmo. A lendária leva +1 só quando isso não muda quantos tiros matam
    (no corpo e na cabeça, com 200 de vida): ninguém compra um tiro a menos.
Mudou a arma de base? Rode de novo: as pinturas seguem.
"""
import glob, math, os, re, sys

PASTA = os.path.join(os.path.dirname(__file__), '..', '..', 'resources', 'weapons')
VIDA, ESCALA = 200.0, 1.38      # Health.MaxHp, CombatRules.FirearmDamageScale

# degrau: pente, recuo para cima, recuo para os lados, cadência, KP a mais, dano a mais
DEGRAU = {
    1: dict(pente=1.10, sobe=0.92, lado=1.00, rpm=1.03, kp=150, dano=0),
    2: dict(pente=1.20, sobe=0.85, lado=0.85, rpm=1.05, kp=300, dano=1),
}
# a pintura e o degrau dela (1 épica, 2 lendária)
PINTURAS = dict(
    ar15_ultimate=1, ar15_8bit=1, ar15_lava=1, ar15_ouro=2, ar15_diamante=2,
    m4a4_neon=1, m4a4_dragao=2, ak74_tigre=1, ak74_imperial=2,
    scar_artico=1, scar_galaxia=2, svd_carbono=1, svd_tempestade=2,
    deagle_cobra=1, deagle_fenix=2,
)
# o que é só da pintura: o resto todo vem da base
PROPRIO = ('Id', 'DisplayName', 'Description')


def ler(caminho):
    return open(caminho, encoding='utf-8').read()


def campos(texto):
    return dict(re.findall(r'^(\w+) = ([^\n]+)$', texto, re.M))


def num(x):
    t = f'{x:.3f}'.rstrip('0')
    return t + '0' if t.endswith('.') else t


def tiros(dano, cabeca=1.0):
    return math.ceil(VIDA / (dano * ESCALA * cabeca) - 1e-9)


def gerar(pintura, degrau, escrever):
    base_id = pintura.split('_')[0]
    base_txt = ler(os.path.join(PASTA, base_id + '.tres'))
    base = campos(base_txt)
    alvo = os.path.join(PASTA, pintura + '.tres')
    proprio = campos(ler(alvo))
    d = DEGRAU[degrau]

    novo = dict(base)
    for k in PROPRIO:
        novo[k] = proprio[k]
    dano, cabeca = float(base['Damage']), float(base.get('HeadshotMultiplier', 2))
    mais = d['dano']
    if mais and (tiros(dano + mais) != tiros(dano) or tiros(dano + mais, cabeca) != tiros(dano, cabeca)):
        mais = 0
    novo['Damage'] = num(dano + mais)
    novo['Rpm'] = str(round(float(base['Rpm']) * d['rpm']))
    pente = max(round(float(base['Magazine']) * d['pente']), int(base['Magazine']) + degrau)
    novo['Reserve'] = str(round(pente * float(base['Reserve']) / float(base['Magazine'])))
    novo['Magazine'] = str(pente)
    for k in ('RecoilVertical', 'RecoilVerticalLate'):
        if k in base: novo[k] = num(float(base[k]) * d['sobe'])
    for k in ('RecoilHorizontal', 'RecoilHorizontalLate'):
        if k in base: novo[k] = num(float(base[k]) * d['lado'])
    novo['WpCost'] = str(int(base['WpCost']) + d['kp'])
    # As estrelas da ficha mostram o degrau: cadência e controle do recuo.
    for k, passo in (('StarRate', 0.25), ('StarRecoil', 0.4)):
        if k in base: novo[k] = num(min(float(base[k]) + passo * degrau, 5.0))

    # O arquivo da base com os valores da pintura, na ordem da base.
    def trocar(m):
        return f'{m.group(1)} = {novo[m.group(1)]}'
    saida = re.sub(r'^(\w+) = [^\n]+$', trocar, base_txt, flags=re.M)
    if escrever:
        open(alvo, 'w', encoding='utf-8').write(saida)
    return base, novo


def main():
    escrever = '--ver' not in sys.argv
    for pintura, degrau in PINTURAS.items():
        base, n = gerar(pintura, degrau, escrever)
        print(f"{pintura:15s} {'épica   ' if degrau == 1 else 'lendária'} KP {n['WpCost']:>4s}  dano {n['Damage']:>4s} "
              f"({tiros(float(n['Damage']))} no corpo; base {tiros(float(base['Damage']))})  rpm {n['Rpm']:>3s}  "
              f"pente {n['Magazine']:>2s}/{n['Reserve']:<3s}  sobe {n['RecoilVertical']}/{n['RecoilVerticalLate']}  lado {n.get('RecoilHorizontal')}")


if __name__ == '__main__':
    main()
