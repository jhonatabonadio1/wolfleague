# Arsenal — Especificação Completa

Referência de balanceamento. Todos os valores são ponto de partida para
teste, não números finais.

**Onde os números moram:** cada arma de fogo tem o seu
`src/resources/weapons/<id>.tres`, editado à mão (os geradores
`gerar_arsenal.py` e `gerar_armas.py` saíram em 24/11). Mudou um número
lá, mude a ficha dele aqui e a linha no `docs/AJUSTES.md`. O modelo e a
primeira pessoa de cada arma saem de `src/tools/armas/reais.py`,
`conjuntos.py` e `peles.py` (as skins).

> **Nome na tela:** o WP deste documento aparece no jogo como **KP**
> (kill points), desde 24/11. As Presas viraram **Cash** e o Sangue,
> **IPs** (Inipoints). No código e no servidor os nomes antigos
> continuam (`WpCost`, `Currency.Presas`).

## Premissas do sistema

| | |
|---|---|
| Vida do humano | 100 HP na conta deste documento, sem armadura. No jogo são 200, e o dano das armas de fogo é multiplicado por `CombatRules.FirearmDamageScale`. Era 2 (tiros para matar e TTK iguais aos do documento); **desde 25/11 é 1,38** (Jhon: "as armas estão muito apelonas"): no jogo, a conta das fichas abaixo vale como se a vida fosse 145 neste documento. Os tiros para matar de agora estão na tabela "No jogo, desde 25/11", logo abaixo |
| Vida do lobo | a mesma do humano, mais o escudo da classe (`docs/AJUSTES.md`, seção 2) |
| Dispersão | graus de meio-ângulo do cone |
| Recoil | graus por tiro, aplicados à rotação da câmera (a bala sai onde a cruz está; o lado tem padrão fixo por arma, como o spray do Counter-Strike — `docs/CALIBRAGEM.md`, seção 8) |
| Intervalo entre tiros | `60 / RPM` |
| Falloff | dano cheio até a 1ª distância, decaindo linearmente até a 2ª |
| Ruído | raio do evento de audição emitido para a IA |
| Mult. movimento | multiplicador de dispersão enquanto anda |
| Mult. velocidade | velocidade de caminhada com a arma na mão (1.0 = base) |

Convenção de estrelas: **escala 0–5, estrela alta = melhor para o jogador**,
inclusive em recuo (5 = quase sem coice). Nunca misturar a convenção.

**O arsenal de hoje** (desde 19/11): AR-15, M4A4, AK-74, SCAR-H, SVD,
Desert Eagle, a faca e a granada, cada uma com as suas skins (épicas e
lendárias: a mesma arma, outra pintura, um pouco mais forte). O conjunto
padrão leva a **M4A4**, a **HK UCP** (a pistola que vem com a conta desde 28/11;
a Desert Eagle passou a ser rara, de comprar), a faca e a granada.

---

# FUZIS DE ASSALTO

## No jogo, desde 25/11: tiros para matar

As fichas abaixo trazem os números do documento (vida de 100). Desde 25/11
a bala tira 31% menos (`FirearmDamageScale` 1,38; Jhon: "as armas estão
muito apelonas, os bonecos precisam ser mais resistentes"), e o tiro só
acerta o que se vê (`BodyHitbox`, docs/AJUSTES.md seção 6). Tiros para
matar e TTK (segundos do primeiro ao último tiro), antes → agora, contra o
humano (200) e contra o Bruto (200 + 200 de escudo, corpo a 60%; a cabeça
ignora a resistência):

| Arma | Distância | Humano: corpo | Humano: cabeça | Bruto: corpo | Bruto: cabeça |
|---|---|---|---|---|---|
| AR-15 | 10 e 20 m | 4 (0,28 s) → 6 (0,46 s) | 2 (0,09 s) → 3 (0,18 s) | 13 (1,11 s) → 18 (1,57 s) | 3 (0,18 s) → 5 (0,37 s) |
| AR-15 | 40 m | 4 (0,28 s) → 6 (0,46 s) | 2 (0,09 s) → 3 (0,18 s) | 14 (1,20 s) → 20 (1,75 s) | 4 (0,28 s) → 5 (0,37 s) |
| M4A4 | 10 e 20 m | 4 (0,26 s) → 6 (0,43 s) | 2 (0,09 s) → 3 (0,17 s) | 13 (1,03 s) → 19 (1,54 s) | 4 (0,26 s) → 5 (0,34 s) |
| M4A4 | 40 m | 5 (0,34 s) → 7 (0,51 s) | 2 (0,09 s) → 3 (0,17 s) | 15 (1,20 s) → 22 (1,80 s) | 4 (0,26 s) → 6 (0,43 s) |
| AK-74 | 10 e 20 m | 3 (0,24 s) → 4 (0,36 s) | 1 → 2 (0,12 s) | 8 (0,84 s) → 12 (1,32 s) | 2 (0,12 s) → 3 (0,24 s) |
| AK-74 | 40 m | 3 (0,24 s) → 4 (0,36 s) | 2 (0,12 s) → 2 (0,12 s) | 9 (0,96 s) → 13 (1,44 s) | 3 (0,24 s) → 4 (0,36 s) |
| SCAR-H | 10 a 40 m | 3 (0,30 s) → 4 (0,45 s) | 1 → 2 (0,15 s) | 7 (0,90 s) → 11 (1,50 s) | 2 (0,15 s) → 3 (0,30 s) |
| SVD | 10 a 40 m | 2 (0,50 s) → 2 (0,50 s) | 1 → 1 | 4 (1,50 s) → 6 (2,50 s) | 1 → 2 (0,50 s) |
| Desert Eagle | 10 e 20 m | 2 (0,25 s) → 3 (0,50 s) | 1 → 2 (0,25 s) | 7 (1,50 s) → 9 (2,00 s) | 2 (0,25 s) → 3 (0,50 s) |
| Desert Eagle | 40 m | 3 (0,50 s) → 4 (0,75 s) | 2 (0,25 s) → 2 (0,25 s) | 8 (1,75 s) → 12 (2,75 s) | 3 (0,50 s) → 4 (0,75 s) |

Só a SVD ainda mata com um tiro na cabeça (e com dois no corpo): é a
identidade dela. As skins seguem a arma de base com os números delas.

## M4A4 — fuzil padrão (desde 19/11)
*Carabina rápida e fácil de segurar.* Pedido do Jhon: "a arma padrão
agora é a M4A4" (`Arsenal.DefaultPrimary`). Vem com o perfil e é a única
primária que entra no conjunto padrão (só arma comum vai nele). Um pouco
mais de cadência que o AR-15, um pouco menos de alcance.

```
Custo WP                200         (no conjunto padrão, 0)
Dano                    26          Headshot ×2.5 (65)
RPM                     700         (0.086s entre tiros)
Pente / Reserva         30 / 90
Tiros para matar        4 corpo / 2 cabeça
TTK                     0.26s

Reload tática           2.30s
Reload vazia            2.30s       (2.90 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.50s / 0.50s

Dispersão base          0.16°
Dispersão por tiro      +0.09°      Máxima 1.9°
Recuperação             12.0°/s     (inicia 0.05s após o último tiro)
Mult. movimento         1.6×        Mult. agachado 0.7×
Andando / no ar         +0.30° / +3.5°  (somados; não fecham na mira)
Na mira (zoom)          dispersão ×0.15

Recoil vertical         0.85° tiros 1-4, depois 0.55°
Recoil horizontal       ±0.14° alternado; do 7º tiro, 0.20° por tiro em
                        padrão fixo, 4 para cada lado, começando à esquerda
Recuperação de recoil   7.5°/s

Falloff                 100% até 30m → 70% a 55m
Mult. velocidade        1.00
Raio de ruído           45m
Modos de tiro           automático
```
Estrelas: Dano 2.0 · Pen 2.5 · Precisão 3.5 · Cadência 3.5 · Mob 2.5 · Recuo 3.0 · Alcance 2.5

Skins: **M4A4 Neon** (épica, 350 WP: 742 RPM, pente 32) e **M4A4 Dragão**
(lendária, 500 WP: dano 29, pente 36).

## AR-15 — a referência (padrão de 15/11 a 19/11)
*Preciso no tiro a tiro, previsível na rajada. Não é o melhor em nada e
não é ruim em nada.* Modelo de TastyTony (com silenciador, mira red dot e
coronha retrátil), animações em primeira pessoa feitas pelo Jhon no
pacote da InfimaGames. Vem com o perfil, mas é incomum: não entra no
conjunto padrão (Jhon, 19/11: "somente arma comum pode").

O silenciador é só visual: o som e o raio de ruído para os bots são os
de um fuzil sem ele.

```
Custo WP                0
Dano                    27          Headshot ×2.5 (67.5)
RPM                     650         (0.092s entre tiros)
Pente / Reserva         30 / 90
Tiros para matar        4 corpo / 2 cabeça
TTK                     0.28s

Reload tática           2.30s
Reload vazia            2.30s       (2.90 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.50s / 0.50s

Dispersão base          0.15°
Dispersão por tiro      +0.09°       Máxima 1.8°
Recuperação             12.0°/s      (inicia 0.05s após o último tiro)
Mult. movimento         1.6×         Mult. agachado 0.7×
Andando / no ar         +0.30° / +3.5°   (somados; não fecham na mira)
Na mira (zoom)          dispersão ×0.2

Recoil vertical         1.00° tiros 1-4, depois 0.55°
Recoil horizontal       ±0.18° alternado; do 6º tiro, 0.25° por tiro em
                        padrão fixo, 4 para cada lado, começando à direita
Recuperação de recoil   7.0°/s

Falloff                 100% até 35m → 70% a 60m
Mult. velocidade        1.00
Raio de ruído           45m
Modos de tiro           automático
```
Estrelas: Dano 2.0 · Pen 2.5 · Precisão 3.5 · Cadência 3.0 · Mob 2.5 · Recuo 2.5 · Alcance 3.0

Guardar leva **0,5 s** (`HolsterTime`, o tempo da animação do Jhon): ao
trocar do AR-15 para outra arma, a outra só sobe depois disso e atira
0,2 s depois de subir.

*14/11 (ainda como M16A2, de quem o AR-15 herdou os números): o Jhon
achou a arma padrão difícil de usar. Ficou mais precisa, com um pouco
menos de dano (30 → 27, ainda 4 no corpo e 2 na cabeça; contra lobo, 10% a
menos) e a mira mais fechada (×0.35 → ×0.2). O recuo ficou como estava.*

## AR-15 Ultimate — o AR-15 no limite (18/11)
*O mesmo fuzil, um degrau acima.* Está à venda na loja (raridade épica, patente 3
e Cash, como as outras armas de combate: nada de IPs). É o AR-15 com a pele
roxa de flames: o mesmo modelo, o mesmo rig e as mesmas animações do Jhon (o
`ar15_ultimate.glb` só troca a malha e a textura do fuzil e do carregador). "Um
pouco mais forte que a padrão", pedido do Jhon: números de ponto de partida, para
afinar no teste.

```
Custo WP                300
Dano                    30          Headshot ×2.5 (75)
RPM                     700         (0.086s entre tiros)
Pente / Reserva         35 / 105
Tiros para matar        4 corpo / 2 cabeça
TTK                     0.26s       (o AR-15: 0.28s)

Reload tática           2.30s       (a animação do AR-15)
Reload vazia            2.30s       (2.90 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.50s / 0.50s

Dispersão base          0.13°
Dispersão por tiro      +0.08°      Máxima 1.6°
Recuperação             12.5°/s     (inicia 0.05s após o último tiro)
Mult. movimento         1.5×        Mult. agachado 0.7×
Na mira (zoom)          dispersão ×0.2

Recoil vertical         0.90° tiros 1-4, depois 0.50°
Recoil horizontal       ±0.16° alternado
Recuperação de recoil   7.5°/s

Falloff                 100% até 40m → 75% a 65m
Mult. velocidade        1.00
Raio de ruído           45m
Modos de tiro           automático
```
Estrelas: Dano 2.5 · Pen 2.5 · Precisão 3.8 · Cadência 3.3 · Mob 2.5 · Recuo 3.0 · Alcance 3.3

Contra o AR-15: +11% de dano (30, ainda 4 no corpo e 2 na cabeça), +8% de
cadência, pente 5 maior, dispersão e recuo cerca de 10% menores e alcance um
pouco maior. Não tem um eixo de troca novo: é o AR-15 melhor, e o preço está em
Cash e patente, nunca em vantagem permanente de quem pagou.

**A pele** (`src/tools/armas/blender/ar15_ultimate.py`): base roxa e índigo, flames
de lado nos dois lados da arma (silenciador, guarda-mão e caixa), quinas com
brilho e um padrão hexagonal discreto; as peças pequenas de metal claro viram
douradas. A cor está em `src/assets/armas/ar15_ultimate/T_AR15_Ultimate_D.png` e a
emissão (só as flames e as quinas) em `T_AR15_Ultimate_E.png`;
`WeaponModel.Material` liga a emissão sozinho quando acha o `_E.png` ao lado do
`_D.png`. O desenho das flames está em `FLAMES` no script: mexeu, rode de novo.

**As skins do AR-15** seguem a escada das raridades (29/11, abaixo): as três
épicas (Ultimate, 8 Bit, Lava) são iguais entre si, e as duas lendárias (Ouro,
Diamante) também; só a pintura muda. Até 28/11 cada uma tinha um jeito (dano de
29 a 35, pente de 35 a 42, o tiro mais junto), e todas matavam com um tiro a
menos que o AR-15.

## A escada das raridades (29/11)

Jhon: "calibre melhor as armas comuns, incomuns, raras, épicas e lendárias; a
tendência é elas serem melhores umas das outras, mas sem ser pay-to-win. A
precisão das armas e a margem de acertos são inegociáveis."

Uma regra só, para todas as famílias, aplicada por `src/tools/armas/raridades.py`
(a pintura é gerada da arma de base; mudou a base, rode de novo):

| | Épica (um degrau) | Lendária (dois) |
|---|---|---|
| Pente e reserva | +10% | +20% |
| Recuo para cima | −8% | −15% |
| Recuo para os lados | igual | −15% |
| Cadência | +3% | +5% |
| Dano | igual | +1, só se não mudar quantos tiros matam |
| KP na partida | +150 | +300 |
| **Precisão** (dispersão, andando, no ar, mira, alcance, queda de dano) | **igual à base** | **igual à base** |

O que nunca muda entre a base e a pintura: **onde o tiro vai** e **quantos tiros
matam** (corpo e cabeça, com 200 de vida). A vantagem é de conforto — mais balas
e a arma mais fácil de segurar — e se paga em KP dentro da partida.

| Arma | KP | Dano | RPM | Pente | Recuo ↑ |
|---|---|---|---|---|---|
| M4A4 (comum) / Neon / Dragão | 200 / 350 / 500 | 26 / 26 / 27 | 700 / 721 / 735 | 30 / 33 / 36 | 0,85 / 0,78 / 0,72 |
| AR-15 (incomum) / épicas / lendárias | 260 / 410 / 560 | 27 / 27 / 28 | 650 / 670 / 682 | 30 / 33 / 36 | 1,0 / 0,92 / 0,85 |
| AK-74 (incomum) / Tigre / Imperial | 380 / 530 / 680 | 42 / 42 / 43 | 500 / 515 / 525 | 30 / 33 / 36 | 1,8 / 1,66 / 1,53 |
| SCAR-H (épica) / Ártico / Galáxia | 450 / 600 / 750 | 48 / 48 / 48 | 400 / 412 / 420 | 20 / 22 / 24 | 2,1 / 1,93 / 1,79 |
| SVD (incomum) / Carbono / Tempestade | 600 / 750 / 900 | 85 / 85 / 86 | 120 / 124 / 126 | 10 / 11 / 12 | 3,0 / 2,76 / 2,55 |
| Desert Eagle (rara) / Cobra / Fênix | 220 / 370 / 520 | 55 / 55 / 56 | 240 / 247 / 252 | 7 / 8 / 9 | 1,6 / 1,47 / 1,36 |
| UCP (comum) | 150 | 26 | 420 | 20 | 1,05 |

**O preço das armas de base em KP subia ao contrário**: o AR-15 (incomum) e a
Desert Eagle (rara) custavam 0 num conjunto pago, e a M4A4 e a UCP (comuns), 200
e 150. Agora 260 e 220. A SCAR Galáxia não leva o +1 de dano: com 49 ela mataria
com 3 tiros em vez de 4.

**Os números de dispersão e de recuo lateral das fichas deste documento são os de
antes de 29/11**: os atuais estão no `AJUSTES.md`, seção 7.

## AK-74 — fuzil de impacto
*Melhor TTK do jogo. Feito para rajadas de 3 a 5, nunca para spray.* É a
ficha da AK-47 antiga, com o modelo novo (19/11).

```
Custo WP                380
Dano                    42          Headshot ×2.4 (100.8 → morte instantânea)
RPM                     500         (0.120s)
Pente / Reserva         30 / 90
Tiros para matar        3 corpo / 1 cabeça
TTK                     0.24s        ← o melhor do arsenal

Reload tática           2.50s
Reload vazia            2.50s        (3.30 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.55s / 0.50s

Dispersão base          0.32°        (0.45° até 27/11: o primeiro tiro do CS)
Dispersão por tiro      +0.40°       Máxima 6.5°
Recuperação             7.0°/s
Mult. movimento         3.0×         ← pune andar e atirar
Andando / no ar         +0.40° / +4.0°  (somados; não fecham na mira)
Mult. agachado          0.60×
Na mira (zoom)          dispersão ×0.3

Recoil vertical         1.80° tiros 1-5, depois 0.90°
Recoil horizontal       ±0.15° até o 6º tiro; depois 0.70° por tiro em padrão
                        fixo, 4 para cada lado, começando à direita (até
                        27/11 era sorteado: o spray agora se aprende)
Recuperação de recoil   5.5°/s

Falloff                 100% até 30m → 75% a 55m
Mult. velocidade        0.92
Raio de ruído           55m          ← denuncia mais que os outros
Modos de tiro           automático
```
Estrelas: Dano 4.0 · Pen 3.5 · Precisão 1.5 · Cadência 2.0 · Mob 2.0 · Recuo 1.0 · Alcance 2.5

Skins: **AK-74 Tigre** (épica, 530 KP) e **AK-74 Imperial** (lendária, 680 KP),
pela escada das raridades (acima).

---

# ARMA PESADA

## SCAR-H — fuzil de batalha 7,62
*Pente de 20, tiro lento e pesado. Segura um corredor de longe; de perto,
perde para qualquer fuzil.*

```
Custo WP                450
Dano                    48          Headshot ×2.3 (110 → morte instantânea)
RPM                     400         (0.150s)
Pente / Reserva         20 / 80
Tiros para matar        3 corpo / 1 cabeça
TTK                     0.30s

Reload tática           2.90s
Reload vazia            2.90s        (3.50 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.60s / 0.55s

Dispersão base          0.30°
Dispersão por tiro      +0.35°       Máxima 5.0°
Recuperação             8.0°/s
Mult. movimento         2.6×         Mult. agachado 0.60×
Andando / no ar         +0.40° / +4.0°  (somados; não fecham na mira)
Na mira (zoom)          dispersão ×0.25, recuo ×0.35

Recoil vertical         2.10° tiros 1-3, depois 1.20°
Recoil horizontal       ±0.20° alternado; do 5º tiro, 0.35° por tiro em
                        padrão fixo, 4 para cada lado, começando à esquerda
Recuperação de recoil   5.0°/s

Falloff                 100% até 40m → 80% a 70m
Mult. velocidade        0.88
Raio de ruído           60m
Modos de tiro           automático
```
Estrelas: Dano 4.5 · Pen 4.0 · Precisão 3.0 · Cadência 1.5 · Mob 1.5 · Recuo 1.5 · Alcance 3.5

Skins: **SCAR-H Ártico** (épica, 600 WP: recuo menor, pente 22) e **SCAR-H
Galáxia** (lendária, 750 WP: dano 52, 432 RPM, pente 25).

---

# SNIPER

## SVD Dragunov — fuzil de precisão
*Semiautomático com luneta. Dois no corpo ou um na cabeça; fora da mira,
a bala vai para qualquer lado.*

```
Custo WP                600
Dano                    85          Headshot ×2.4 (204 → morte instantânea)
RPM                     120         (0.50s entre tiros)
Pente / Reserva         10 / 30
Tiros para matar        2 corpo / 1 cabeça

Reload tática           3.00s
Reload vazia            3.00s        (3.50 até 27/11: o mesmo clipe, esticado)
Draw / Holster          0.60s / 0.50s

Dispersão sem mira      4.00°        ← inutilizável no quadril
Na mira                 dispersão ×0.006 (0.02°)
Dispersão por tiro      +0.50°       Máxima 6.0°
Recuperação             9.0°/s
Mult. movimento         4.0×         Mult. agachado 0.7×
Andando / no ar         +1.2° / +6.0°  (somados, também na luneta: escopado
                        andando já não acerta como parado)
Recoil vertical         3.00°
Recoil horizontal       ±0.30°
Recuperação de recoil   5.0°/s

Zoom                    abertura 18° (fora da mira, 75°)
Falloff                 nenhum
Mult. velocidade        0.86
Raio de ruído           80m
Modos de tiro           semiautomático
```
Estrelas: Dano 4.5 · Pen 4.0 · Precisão 5.0 · Cadência 1.5 · Mob 1.5 · Recuo 1.5 · Alcance 5.0

Skins: **SVD Carbono** (épica, 750 WP: 130 RPM, saque mais
rápido) e **SVD Tempestade** (lendária, 900 WP: dano 94, pente 12).

---

# SECUNDÁRIA

## Desert Eagle — pistola rara
*Sete tiros que pesam: dois no corpo resolvem, mas o coice cobra cada um.*
Foi a secundária de todo conjunto até 28/11; agora é **rara e se compra**
(nível 2, 150 a 12000 Cash). A pistola que vem com a conta é a **HK UCP**
(`Arsenal.DefaultSecondary`; Jhon, 28/11: "a desert eagle agora precisa
comprar, é rara. a ucp vira a padrão"). A pegada, o
saque e as recargas vêm da P9 (23/11; `docs/AJUSTES.md`, seção 7).
**Pendente:** a pistola padrão vai virar a Glock 17
(`docs/PENDENCIAS.md`).

```
Custo WP                0 (conjunto padrão)
Dano                    55          Headshot ×2.2 (121 → morte instantânea)
RPM                     240         Pente / Reserva  7 / 28
Reload                  1.67s tática / 2.17s vazia (com o ferrolho; eram 1.80 / 2.20)
Draw / Holster          0.40s / 0.30s
Dispersão base          0.45°       Por tiro +1.20°   Máx 6.0°   Recuperação 4.5°/s
                        (eram +0.80° e 9°/s: no ritmo máximo, 0,27 s, não
                        acumulava; agora quem esvazia o pente erra e quem
                        espera ~0,4 s volta ao primeiro tiro, como no CS)
Mult. movimento         1.5×        Mult. agachado 0.8×
Andando / no ar         +0.25° / +2.0°  (somados; não fecham na mira)
Na mira (zoom)          dispersão ×0.6
Recoil vertical         1.60°       Horizontal ±0.20°   Recuperação 5.5°/s
Falloff                 100% até 25m → 70% a 45m
Stun em lobo            0.25s
Mult. velocidade        1.08        Raio de ruído  50m
Modos de tiro           semiautomático
```
Estrelas: Dano 4.0 · Pen 3.0 · Precisão 2.5 · Cadência 1.5 · Mob 4.5 · Recuo 1.5 · Alcance 2.5

Skins: **Desert Eagle Cobra** (épica, 120 WP: 259 RPM, coice menor) e
**Desert Eagle Fênix** (lendária, 240 WP: dano 61, pente 8).

## HK UCP — pistola de pente grande (28/11)
*Vinte tiros rápidos e fáceis de segurar: cada um pesa pouco, mas sobra bala
para errar.* A segunda pistola do jogo (incomum, patente 1). O eixo dela contra
a Desert Eagle é um só: troca dano por tiro por pente e cadência. Como a arma
de verdade funciona e o roteiro da recarga estão em "As armas de 27/11", abaixo.

```
Custo WP                150
Dano                    26          Headshot ×2.3 (59.8)
RPM                     420         (0.143s entre tiros)   Pente / Reserva  20 / 60
No jogo (vida 200, dano ×1,38)      6 no corpo (0,71 s) / 3 na cabeça (0,29 s)
                                    (a Desert Eagle: 3 no corpo em 0,50 s)
Reload                  1.80s tática / 2.15s vazia (o ferrolho, aberto desde o
                        último tiro, é solto no fim)
Draw / Holster          0.40s / 0.30s
Dispersão base          0.40°       Por tiro +0.75°   Máx 4.0°   Recuperação 6.0°/s
                        (eram +0.35°, 3.5° e 7°/s: no ritmo máximo, 0,14 s, voltava
                        mais do que somava e quem esvaziava o pente não errava; agora
                        cresce acima de ~5 tiros/s e volta em ~0,3 s, como no CS)
Mult. movimento         1.4×        Mult. agachado 0.8×
Andando / no ar         +0.20° / +2.0°  (somados; não fecham na mira)
Na mira (zoom)          dispersão ×0.6
Recoil vertical         1.05° tiros 1-2, depois 1.30° (eram 0.75° e 0.60°: a
                        sequência sobe mais rápido e pune quem esvazia o pente)
Recoil horizontal       ±0.25° alternado; do 5º tiro, 0.35° por tiro em padrão
                        fixo, 4 para cada lado, começando à esquerda
Recuperação de recoil   8.0°/s (volta logo quando para)
Falloff                 100% até 20m → 65% a 40m
Stun em lobo            nenhum
Mult. velocidade        1.08        Raio de ruído  42m
Modos de tiro           semiautomático
```
Estrelas: Dano 2.0 · Pen 3.5 · Precisão 3.0 · Cadência 3.0 · Mob 4.5 · Recuo 2.5 · Alcance 2.0

**Mais coice (Jhon, 28/11: "ucp precisa de mais recoil também ao atirar")**, sem mexer
no dano (ela é mais fraca que a Desert Eagle de propósito): o recuo e a dispersão acima, e
na mão o cano sobe 9,7° por tiro (era 6,9°; a Desert Eagle 9,8°). **O tiro é um estalo**,
não um estrondo ("o tiro precisa ser menos estrondoso"): gravações de pistolas pequenas
(.22 e .380), sem o grave, 8 dB abaixo da Desert Eagle. **A pintura** é a do modelo de
origem ("a ucp não tem a cor amarela"): toda preta, cada peça no seu tom, o cano cinza.

**O ferrolho fica aberto no último tiro** (como na arma de verdade): com o
pente vazio ele trava atrás e o cano aparece na frente; a recarga vazia o
solta no fim (`ViewModel.Rig`, `"aberto"` na ficha `bracos.json`).

## Pistola d'Água — a cômica (11/12)
*Uma Super Soaker: esguicha água sem barulho nenhum, e cada jato machuca de
verdade.* Pedido do Jhon: "arminha de água deve atirar aguinha, mas dá dano
considerável. não faz barulho. e recarrega igual arminha de água. é cômica."
Rara, à venda por Cash (patente 2), no espaço da secundária. O modelo é a
Super Soaker 50 de `source.zip` (origem e licença a confirmar:
`docs/PENDENCIAS.md`). **A recarga é bombear, um jato por bombada**, como a
MP-153 põe um cartucho por vez (Jhon, 12/12, de noite: "a animação de recarga
da pistola será agora a bombeada, sem precisar tirar o recipiente. cada
bombeada, 1 tiro, mesma ideia da escopeta"): a arma sobe um nada, vem para
perto e tomba para a direita; a mão esquerda larga o apoio, passa por baixo e
fecha na alça da bomba — a barra canelada embaixo do cano, deitada na palma
como o guarda-mão do AR-15 ("corrija o posicionamento da mão na alavanca de
bombear corretamente, perfeitamente") —, leva a alça para a frente e a traz de
volta até bater, em velocidade constante, e cada bombada põe um jato no
tanque. O tiro interrompe, e o que já entrou fica. O esguicho não mexe mais na
bomba. Vista de fora (13/12), a mesma bombada: a arma vem para perto do peito,
a esquerda na alça, um jato por bombada (até ali, de fora, a troca do tanque
ainda tocava). Textura de plástico de brinquedo (`peles.agua_fabrica`). Até 12/12 de
tarde a recarga tirava o tanque pela frente em concha, o novo vinha do bolso
derramando no chão e a mão bombeava três vezes (3,1 s); até 11/12, era a da P9
com o tanque no lugar do pente.

**O eixo de troca** (regra 1): silêncio por alcance. Não entra no `NoiseBus`
(os bots não ouvem; o esguicho toca só de perto, como a facada), não tem
clarão, cápsula nem furo na parede — o que entrega a posição é o jato azulado
e o respingo. **Onde não serve** (regra 2): longe. A água cai: o dano cheio vai
até 8 m, a 18 m sobra um quarto, e o jato para a 30.

```
Custo WP                220
Dano                    40          Headshot ×2.0 (80)
RPM                     300         (0.20s entre esguichos)   Tanque / Reserva  10 / 40
No jogo (vida 200, dano ×1,38)      55 por jato: 4 no corpo (0,60 s) / 2 na cabeça (0,20 s)
                                    (a Desert Eagle: 3 no corpo em 0,50 s; a UCP: 6 em 0,71 s)
Reload                  bombada a bombada: 0.30s até a mão chegar à bomba, 0.38s por jato (do zero aos 10: 4.1s); o tiro interrompe
Draw / Holster          0.40s / 0.30s
Dispersão base          0.40°       Por jato +0.30°   Máx 2.0°   Recuperação 8°/s
Mult. movimento         1.3×        Mult. agachado 0.8×      Andando / no ar  +0.15° / +2.0°
Recoil vertical         0.25°       Horizontal ±0.05°   (é água)
Falloff                 100% até 8m → 25% a 18m         Alcance 30 m
Mult. velocidade        1.08        Raio de ruído  0 (não faz barulho)
Mira                    só vista de fora (`mira_so_de_fora`): o botão direito dá o zoom leve, sem levar o tanque ao olho
Modos de tiro           semiautomático
```
Estrelas: Dano 3.0 · Pen 1.0 · Precisão 2.5 · Cadência 3.5 · Mob 4.5 · Recuo 5.0 · Alcance 1.0

---

# CORPO A CORPO

## SKS — precisão de volume (07/12)
*Três no corpo e vinte tiros no pente: erra-se mais barato que com a SVD, mata-se
mais devagar.* A semiautomática com luneta de pouco aumento e silenciador (rara,
nível 2). O eixo dela contra a SVD é um só: troca o tiro que resolve por volume.

```
Custo WP                480
Dano                    50          Headshot ×2.3
RPM                     240         (0.25s entre tiros)    Pente / Reserva  20 / 60
No jogo (vida 200, dano ×1,38)      69 por tiro: 3 no corpo (0,50 s); cabeça + corpo (0,25 s)
                                    (a SVD: 2 no corpo em 0,50 s, 1 na cabeça)
Reload                  2.80s tática / 3.46s vazia (o ferrolho, aberto desde o último tiro, solto na alavanca)
Dispersão               2.2° da cintura, 0 na luneta (AimFov 30: aumento baixo)
Recuo                   1.7° por tiro (60% na luneta)      Alcance 250 m, queda 120–200 m → 0,85
Velocidade              ×0.88       Estampido 45 m (silenciador; a SVD: 80)
```

## Timberwolf — o tiro único de ferrolho (07/12)
*Um tiro no corpo resolve; depois de cada um, a culatra abre e fecha à mão e a
luneta sai do olho.* O fuzil mais caro do jogo (épica, nível 3). **Condição em
que não serve** (regra 2): 1,36 s entre tiros com a mira fora do olho, cinco
balas, 5° de dispersão sem a luneta e o passo mais lento do arsenal — de perto,
errar o primeiro é morrer.

```
Custo WP                800
Dano                    150         Headshot ×1.5
Modo                    Bolt        44 tiros/min (1.36s: o clipe do tiro traz o ciclo da culatra)
Pente / Reserva         5 / 15
No jogo (vida 200, dano ×1,38)      207 por tiro: 1 no corpo, a qualquer distância (sem queda)
Reload                  3.00s tática / 4.17s vazia (a troca e o ciclo da culatra)
Dispersão               5° da cintura, 0 na luneta (AimFov 12)
Recuo                   4.2° por tiro   Alcance 400 m       Velocidade ×0.82    Estampido 100 m
```

## MP-153 — a escopeta (07/12)
*Oito chumbos por tiro: de perto, um disparo; de longe, quase nada.* A primeira
escopeta do jogo (incomum, nível 1), semiautomática de tubo. Recarrega cartucho a
cartucho e o tiro interrompe: mais um cartucho ou atirar com o que tem.

```
Custo WP                350
Dano                    21 × 8 chumbos   Headshot ×1.3
RPM                     150         (0.40s entre tiros)    Tubo / Reserva   6 / 24
No jogo (vida 200, dano ×1,38)      29 por chumbo: sete dos oito, de perto, matam (os oito: 232)
Queda                   9–24 m → 0,25 (a 24 m, 7 por chumbo)   Alcance 40 m
Cone                    2.2° de meio-ângulo (a 10 m, 77 cm de roda)
Recarga                 0.35s para entrar na pose + 0.55s por cartucho; o tiro interrompe
Lobo atingido           lento por 0.25s
Velocidade              ×0.92       Estampido 70 m
```

**O modelo (12/12)**: uma escopeta de caça de verdade — coronha e telha de
nogueira boleadas, com o zigrinado no punho e na telha, a caixa de aço redonda
com a janela de ejeção, o rasgo do ferrolho e a janela de carga recortados, o
cano e o tubo torneados, a tampa com frisos, a soleira de borracha
(`src/tools/armas/blender/mp153_malha.py`; `docs/PACOTES.md`). Os números do
jogo não mudaram.

## Faca
*Silenciosa: não faz ruído para os bots.* Não tem `.tres`: os números
estão na arma (`Weapon.Knife.cs`).

```
Golpe rápido (clique esquerdo)   85 de dano, 2,2 m, um a cada 0,40s
Estocada (botão direito)         120 de frente, ×2 pelas costas (240)
                                 cone das costas 60°, dano em 0,2s, ocupa 0,8s
Mult. velocidade                 1.037 sobre o humano
Raio de ruído                    nenhum
```

A estocada (24/11) é o golpe lento que mata pelas costas: 240 derruba um
humano de vida cheia. A tecla F (olhar a faca) saiu junto. As versões
multiplicam a comum (`Arsenal.KnifeStats`): **Faca Damasco** (épica)
dano ×1,06 e golpe ×0,95; **Faca Obsidiana** (lendária) dano ×1,12, golpe
×0,9 e alcance ×1,05.

## Machado (11/12; refeito em 12/12)
*No lugar da faca: dois golpes derrubam um humano, mas cada um leva o dobro
do tempo.* Pedido do Jhon: "implemente... maxado no jogo, como itens
compráveis"; em 12/12: "encaixar ele direito, animação dele é uma machadada,
não recarrega, ele tá muito grande", "a machadada é com 1 mão só". Raro, à
venda por Cash (patente 2); vai no espaço da faca, com o modelo "Axe" de Yury
Misiyuk (Sketchfab, CC BY 4.0): **uma machadinha de 44 cm**, o punho no fim do
cabo (`reais.MACHADO`; era de 62 cm com a mão no meio), e os gestos dele, de
uma mão só (`conjuntos.machado`): parado com o braço da faca — o cotovelo
para baixo e o machado de pé, a cabeça à direita da cruz, no alto (Jhon, 12/12,
de noite: "o braço deve ficar na posição com cotovelo para baixo, machado para
cima. posição do braço na mesma da faca"; era a machadinha deitada, com o
cotovelo para cima e para fora); a **machadada** no clique esquerdo — uma só,
de trás para a frente na diagonal (Jhon, 12/12: "o ataque deve ser atacando de
trás para frente na diagonal apenas"): sai pelo alto à direita, desce, e a
cabeça passa pela mira 70 ms depois do clique, com o fio para baixo e para a
esquerda ("deve ter uma resposta mais rápida": era 0,12 s; e, em 13/12, "a
resposta dos ataques do machado devem ser mais rapidas": era 85 ms), segue até sair por
baixo e volta subindo pela direita, com os ombros indo junto; a **machadada
forte** no botão direito, **de duas mãos, pelo meio** (Jhon, 12/12: "ele vai
pegar o machado com as duas mãos e bater com força, porém é um ataque mais
lento"; "a mão vem do meio, no centro inferior"): a esquerda fecha no cabo
acima da direita com a arma de pé no centro inferior da tela, as duas sobem
pelo meio até o alto da tela, os antebraços num "Λ" e os cotovelos para fora,
um de cada lado ("cotovelos ficaram muito juntos, afaste mais um pouco"),
seguram um instante e descem reto com força — 0,90 s, e pega em 0,32 s
("acelere um pouco": eram 1,2 e 0,55; até 13/12, 0,98 e 0,44); o saque de baixo, e o inspecionar dobra
o pulso para mostrar a face da lâmina e depois o fio. **O braço manda** (Jhon,
12/12: "pulsos tortos em todas as animações"): cada gesto dá o braço — onde
está o pulso, quanto o antebraço gira e quanto o pulso dobra, dentro do que o
braço do animador do AR-15 faz — e o machado vai na mão; até ali o machado ia
aonde o gesto pedia e o pulso dobrava até 70°. Não tem recarga (a tecla R não faz nada: o espaço da faca não tem). Os
números multiplicam os da faca (`Arsenal.KnifeStats`: dano ×1,25, golpe ×2,
alcance ×1,1), e **o golpe pega quando a cabeça desce**, não no clique:

```
Machadada (clique esquerdo)      106 de dano (2 no corpo: 212), 2,42 m, um a cada 0,80s, pega 0,07s depois do clique
Machadada forte (botão direito)  de duas mãos: 150 de frente, ×2 pelas costas (300: mata), pega em 0,32s, ocupa 1,6s
```

**O eixo de troca** (regra 1): tempo por dano. Dois golpes em 0,8 s, o mesmo
tempo para matar dos três da faca — mas cada erro custa 0,8 s em vez de 0,4,
e a cabeça leva 0,07 s para chegar (a faca pega no clique). **Onde não serve**
(regra 2): contra quem recua: o segundo golpe demora, e o primeiro avisa. Em
13/12 a resposta ficou mais rápida (o golpe pega antes), não a cadência: com
0,6 s entre golpes o machado, que se compra, mataria em 0,67 s, 16% antes da
faca de todo mundo (regra 3).

**Vista de fora** (13/12): os mesmos gestos no corpo, nos tempos de lá — a
machadada com a cabeça à frente do peito no contato, a forte com as duas mãos
no cabo acima da cabeça e os antebraços num "Λ" (`mao_manny_anim.MACHADO_GOLPES`;
números no `AJUSTES.md` §7).

---

# UTILITÁRIO

## Granada
A única do jogo: a V40, com o id `choque` (de quando era de choque, em
18/11); explosiva desde 19/11 (`Grenade.Kind` = `Frag`). Os números
estão em `src/scripts/combat/Grenade.cs` e `Weapon.Grenade.cs` (tabela
no `docs/AJUSTES.md`, seção 8).

```
Custo WP        60          Quantidade  1
Dano central    300         Raio  9.0m   Dano decai linearmente do centro à borda
Fuse            1.2s, contado do primeiro toque no chão
Arremesso       cai onde a mira aponta (ThrowForce 17,5 m/s)
```

Com 300 no centro (era 420; decisão do Jhon, 26/11: "granada forte
demais"), mata quem tem 200 de vida a até 3 m (era 4,7); a 4 m tira 164
e a 6 m, 100. Parede, barreira e fresta protegem: só leva quem a
explosão enxerga (docs/DESIGN.md, "Granada"). As versões
(Carbono, Neon, Magma, Ouro) só mudam a pintura, custam o mesmo e
qualquer uma vai no conjunto padrão.

---

# AS ARMAS DE 27/11 — COMO FUNCIONAM DE VERDADE (roteiro das animações)

Pesquisa de 28/11 (pedido do Jhon: "pesquise como cada uma funciona, como é
o recarregamento dela"). É o roteiro das animações e das regras da UCP, da
SKS, do Timberwolf e da MP-153; as fichas de jogo de cada uma ficam nas
seções das classes, acima. **Fato** é o que está na fonte; **tempo de gesto**
nenhuma fonte séria dá: os segundos abaixo são estimativa para um atirador
treinado, ancorada nos poucos números medidos (citados) e nos jogos.

## HK UCP (P46) — pistola 4,6×30 mm

- **O que é** (fato): protótipo da Heckler & Koch para a Bundeswehr, a
  pistola par da MP7 (2002–2009; cancelada: a balística do 4,6×30 em cano de
  pistola foi julgada insuficiente). Recuo retardado, armação de polímero,
  gatilho modular como a USP/P2000, **carregador de 20**, 850 g, 200 mm,
  cano de 130 mm, 695 m/s. Retém do carregador e do ferrolho ambidestros; o
  retém do carregador é a **alavanca no guarda-mato** das HK (baixa-se com o
  indicador ou o polegar, não é botão). Não há manual público.
- **Recarga tática** (bala na câmara, ~1,9 s): o dedo baixa a alavanca e o
  carregador cai (0,3 s); a esquerda traz o novo (0,8 s); insere e bate com
  a palma (0,4 s); volta à empunhadura (0,4 s).
- **Recarga vazia** (~2,2 s): o ferrolho ficou aberto no último tiro (cano à
  mostra); os mesmos passos e, no fim, o polegar baixa o retém do ferrolho
  (0,15 s) e ele bate à frente. Âncora: "mais de 2 s a partir do ferrolho
  aberto é falta de treino" (Police1).
- **Para a animação**: carregador comprido e fino (mais que o de 9 mm), sai
  reto pelo punho; ferrolho aberto no vazio; o resto é pistola de duas mãos.
- **Em jogos**: o equivalente é a Five-SeveN do CS2 (20 tiros, dano 32,
  400 tiros/min, recarga 2,2 s); P250 2,17 s, Tec-9 2,42 s.
- Fontes: en.wikipedia.org/wiki/Heckler_%26_Koch_UCP ·
  modernfirearms.net (hk-ucp) · defensereview.com (prototype HK P46) ·
  police1.com (reload efficiency) · csdb.gg (five-seven, p250, tec-9).

## SKS em chassi moderno — 7,62×39 mm, luneta e silenciador

- **O que é** (fato): semiautomática a gás, pistão de curso curto, ferrolho
  basculante; 735 m/s, 35–40 tiros mirados por minuto. A **alavanca de manejo
  fica à direita, solidária ao ferrolho**: vai e volta a cada tiro. A SKS de
  fábrica tem carregador **fixo de 10**, cheio por cima com clipe de lâmina, e
  o ferrolho **fica aberto no último tiro** (o transportador do carregador
  levanta o retém); fecha-se puxando a alavanca um nada e soltando — não há
  botão. O chassi do modelo (tipo Tapco/ProMag; não achamos um da "Sage"
  para SKS) usa **carregador destacável "bico de pato"** de 20: o bico entra
  primeiro, na frente do alojamento, e a traseira gira para cima até a trava
  estalar; sai ao contrário. Os Tapco também seguram o ferrolho aberto no
  último tiro. Na SKS sem modificação o carregador só entra com o ferrolho
  aberto; com o ferrolho desbastado (como no SKS-D/M de fábrica) entra com
  ele fechado — é o que o jogo assume, para a recarga tática não perder a
  bala da câmara. Luneta sobre a caixa impede o clipe por cima (o Squad
  modela isso): com luneta, só o destacável.
- **Recarga tática** (~2,7 s): a esquerda larga a empunhadura e vai ao
  carregador, o polegar puxa a trava (0,35 s); gira o carregador para a
  frente e para baixo e tira (0,4 s); pega o novo (0,9 s); bico na frente
  (0,3 s); traseira para cima até estalar (0,35 s); volta (0,4 s).
- **Recarga vazia** (~3,3 s): os mesmos passos com o ferrolho aberto e, no
  fim, a **direita larga o punho, puxa a alavanca 2–3 cm e solta** (0,55 s):
  o ferrolho bate à frente.
- **Para a animação**: a alavanca se mexe a cada tiro; o estojo sai para a
  direita e para cima; o carregador **gira** pelo bico (não sai reto como no
  AR); a mão direita vai à alavanca por baixo da luneta.
- **Em jogos**: PUBG SKS dano 53, 0,09 s entre tiros, 10 (20) tiros, recarga
  2,25 s tática e 2,9 s vazia; CS2 SCAR-20 dano 80, 240 tiros/min, 3,07 s.
- Fontes: en.wikipedia.org/wiki/SKS · canadiangunnutz.com (Tapco SKS mags;
  bolt hold-open) · pubg.wiki.gg/wiki/SKS · csdb.gg (scar-20 vs g3sg1).

## "PGM Timberwolf" — fuzil de ferrolho .338 Lapua Magnum

- **O nome**: o modelo junta dois fuzis. A **PGM Précision** (França) faz a
  PGM 338 / Mini-Hécate (ferrolho de 3 ressaltos, coronha que dobra, 5 ou 10
  tiros); a **PGW Defence** (Canadá) faz o **C14 Timberwolf** (ferrolho de
  90°, **carregador destacável de 5** logo à frente do guarda-mato, com o
  retém atrás dele, 7,1 kg, efetivo a 1.500 m). O jogo usa o genérico:
  ferrolho .338, 5 tiros, alavanca à direita.
- **O ciclo, a cada tiro** (fato): levantar a alavanca, puxar (extrai e
  ejeta o estojo, grande, pela direita), empurrar (alimenta), baixar
  (tranca). O ferrolho recua ~10,5 cm (o cartucho tem 93 mm). Só a mão
  direita trabalha. Âncora de tempo: no tiro rápido escandinavo
  (Stangskyting, 6,5×55) a média é 1,56 s por tiro com trocas de carregador;
  em .338, com o coice, estimamos 0,9 s de ferrolho e ~1,5 s entre tiros
  mirados. Não tem retém de último tiro: o estojo fica na câmara até ciclar.
- **Recarga tática** (bala na câmara, ~2,5 s): a esquerda aperta o retém e
  tira o carregador reto para baixo (0,7 s), pega o novo (0,9 s), insere até
  estalar (0,5 s), volta (0,4 s). O ferrolho não se mexe.
- **Recarga vazia** (~3,5 s): a troca e, depois, o ciclo do ferrolho para
  pôr bala na câmara (0,9–1,0 s).
- **Em jogos**: CS2 AWP dano 115, 1,46 s entre tiros, 5 tiros, recarga
  3,67 s; SSG 08 dano 88, 1,25 s. Os dois **saem da luneta a cada tiro**
  para ciclar (as semiautomáticas ficam).
- Fontes: en.wikipedia.org/wiki/C14_Timberwolf · gunmart.net (PGW
  Timberwolf) · en.wikipedia.org/wiki/PGM_338 · pgmprecision.com
  (Mini-Hécate II) · accurateshooter.com (Stangskyting) · csdb.gg (awp vs
  ssg-08).

## Baikal MP-153 — escopeta semiautomática, calibre 12

- **O que é** (fato): semiautomática a gás (pistão anelar em volta do tubo),
  câmara 12/76 ou 12/89, 3,5 kg, ~1,28 m com cano de 750 mm. Tubo de **4 ou
  5** cartuchos (as fontes divergem; até 8–9 com extensão) mais um na câmara.
  **O ferrolho fica aberto depois do último tiro.**
- **Controles** (manual da EAA): **botão do retém do elevador** embaixo da
  caixa, à frente do guarda-mato (aperta-se para o elevador ceder na carga;
  com o ferrolho aberto, também o solta); **botão de liberar o ferrolho** do
  lado direito, na frente da caixa; alavanca de manejo à direita, no
  ferrolho; trava transversal atrás do gatilho.
- **Carga, cartucho a cartucho** (~0,55–0,8 s cada; "1 s nas melhores
  condições" em carga tática de verdade, Shooting Illustrated; o CS2 usa
  0,50–0,55): a arma inclina, a janela de carga (embaixo, à frente do
  guarda-mato) vira para a mão; o cartucho empurra o elevador e entra no tubo
  até a trava estalar. Interrompe-se quando quiser: é só atirar.
- **Vazia** (ferrolho aberto): o primeiro cartucho vai **pela janela de
  ejeção**, à direita, e o botão de liberar o ferrolho o leva à câmara
  (~1,0 s; é o gesto de combate — o manual manda fechar vazio, encher o tubo
  e ciclar a alavanca); depois o tubo, um a um.
- **Chumbo** (fato): 00 buck tem 8,4 mm; 9 bagos no cartucho de 70 mm, 12 a
  15 nos magnum. A regra de bolso "uma polegada de abertura por jarda"
  (cilindro) dá um cone de ~1,6° de abertura total; alcance prático de 25 a
  30 m.
- **Em jogos**: CS2 Nova 9 bagos × 26, 68 tiros/min, 8 cartuchos, 0,55 s por
  cartucho; XM1014 (semiautomática) 6 × 20, 171 tiros/min, 7 cartuchos,
  0,50 s; atirar interrompe a recarga. MW2019 e Insurgency põem o primeiro
  pela janela de ejeção quando vazia.
- Fontes: huntsfish.com/page10.html (manual EAA) · americanrifleman.org
  (Baikal MP153) · modernfirearms.net (mp-153) ·
  en.wikipedia.org/wiki/Baikal_MP-153 · en.wikipedia.org/wiki/Shotgun_cartridge
  · shootingillustrated.com (box-fed vs tube-fed; maximum practical range of
  buckshot) · csdb.gg (nova vs xm1014) · dignitas.gg (shotgun spread).

---

# TABELA DE CUSTOS (WP)

| Item | WP | Categoria |
|---|---|---|
| Desert Eagle | 0 | secundária, padrão |
| AR-15 | 0 | fuzil |
| M4A4 | 200 (0 no padrão) | fuzil, padrão |
| AR-15 Ultimate | 300 | fuzil |
| AK-74 | 380 | fuzil |
| SCAR-H | 450 | pesada |
| SVD | 600 | sniper |
| HK UCP | 150 | secundária |
| MP-153 | 350 | escopeta |
| SKS | 480 | sniper |
| Timberwolf | 800 | sniper |
| Pistola d'Água | 220 | secundária (11/12) |
| Machado | 0 | corpo a corpo (11/12: como a faca, não custa KP) |
| Granada | 60 | utilitário |

As skins custam mais que a arma de base (tabelas acima). A recarga é a da
arma de base em todas (27/11: a recarga toca o clipe a 1×, e o mesmo modelo
recarrega sempre no mesmo tempo). O conjunto
padrão custa sempre 0 (`LoadoutSet.TotalCost`).

## Economia

| Ação | WP |
|---|---|
| Selecionar o conjunto padrão | +50 |
| Abate | +100 |
| Abate com lobo | +70 |
| Assistência | +35 |
| Morrer | −100 |
| Teto acumulado | 10000 (era 2500; Jhon, 21/11) |

Transformar em lobo não custa (as classes básicas são de 0 WP). O
conjunto é a unidade de compra, não a arma. Até 4 conjuntos salvos; o
primeiro é gratuito e sempre disponível. O equipamento comprado some na
morte e precisa ser recomprado no respawn — o WP acumulado permanece,
menos os 100 da morte. Os números estão em `FormController` (seção 5 do
`docs/AJUSTES.md`).

---

# TESTES DE VALIDAÇÃO

Jogados em 13/11, com o arsenal de então, e aprovados (fecharam a
Fase 1):

1. **Humano × humano a 25m** — nenhuma arma deve vencer mais de 60% dos duelos.
2. **Lobo × humano em corredor** — o lobo deve vencer contra o fuzil de
   controle (a SG-552) e perder contra a escopeta (a M3).
3. **Lobo × humano em campo aberto** — o lobo deve perder contra tudo.
4. **Economia** — um jogador mediano deve acessar uma arma de ~350 WP por volta
   do terço inicial da partida, não antes.

Se o teste 3 falhar, a velocidade do lobo está alta demais.
Se o teste 2 falhar para os dois lados, o problema é o alcance da garra.
Se o teste 4 falhar para cima, o ganho por abate está alto e a partida vira
bola de neve.

---

# Histórico

Até 19/11 o arsenal era o da especificação original: M16A2, SG-552,
AK-47, UMP-45, M3, M9 (as que chegaram ao jogo), mais G36C, AUG, P90,
XM-26, Scout, M40, AWM, M500 e as granadas de luz, fumaça e
fragmentação (que só existiam no papel). Saíram todas a pedido do Jhon,
trocadas pelas armas de hoje; as fichas antigas estão no git.
