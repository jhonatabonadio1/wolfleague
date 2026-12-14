# Pacotes de arte

De onde vem a arte que não é feita por código: texturas, objetos de
cenário, céus, personagens, braços e armas. Tudo com licença que permite
uso comercial.

A matéria-prima fica em `src/assets/pacotes/`, **fora do git e fora do
Godot** (`.gdignore`): é grande e dá para baixar de novo. O que o jogo
usa de fato é copiado de lá para as pastas do jogo, essas sim no git.

```
src/assets/pacotes/
  polyhaven/texturas/<id>/   cor, normal e AO+aspereza+metal
  polyhaven/modelos/<id>/    glTF com as texturas
  polyhaven/ceus/            HDRI: o céu que ilumina o mapa
  ambientcg/<id>/            material de fotografia (cor, aspereza, normal, altura): a caixa de recompensa
  reais/                     as armas de 19/11 (os .fbx e o .blend em origem/, um .npz por arma)
  infima/                    os .uasset da recarga do AR-15
  sketchfab/                 os .glb baixados à mão
```

## 1. Poly Haven — à mão, pelo site

[Poly Haven](https://polyhaven.com) é fotografia e escaneamento de
coisa real, tudo **CC0** (sem crédito obrigatório). A página de cada
item é `https://polyhaven.com/a/<id>`.

O `baixar_pacotes.py`, que baixava tudo de uma vez (57 texturas, ~85
objetos, 6 céus), e o `mapas/texturas.py`, que copiava as texturas para
o jogo, **saíram em 24/11**: a lista deles era a da Vila e da Estação
Polar, que saíram junto (estão no histórico do git). O que já veio
continua em `src/assets/pacotes/polyhaven/`. Para trazer um item novo,
baixe pelo site e copie para a pasta do jogo com o nome que a cena usa.

## 2. Sketchfab — à mão (precisa de login)

O Sketchfab só deixa baixar logado (a conta é grátis). Em cada página:
**Download 3D Model → GLB** (se perguntar o tamanho da textura, 2K) e
salve o arquivo em `src/assets/pacotes/sketchfab/`, com o nome que vier.
Lembre: é essa pasta (fora do Godot); em `src/assets/sketchfab/` o Godot
tenta importar centenas de MB.

A maioria é **CC BY 4.0**: uso comercial liberado, **com crédito** ao
autor na tela de créditos. Licenças diferentes de CC BY/CC0
(NonCommercial, "Free Standard" restrita a certos usos) ficam de fora;
a exceção é a P9, abaixo, que é só referência de movimento.

O que se usa hoje do Sketchfab:

| O quê | Modelo | Autor | Licença |
|---|---|---|---|
| Faca | [knife animated](https://sketchfab.com/3d-models/knife-animated-e5db6b73878f4123baa48cea6d9af84c) — braços, faca e animações; trazida pelo Jhon em 13/11, pasta `src/assets/sketchfab/knife-animated/`. A faca do jogo é a dele: `src/tools/armas/dados/faca.npz` (tirada do `faca.glb` de antes), posta no esqueleto das outras armas pelo `reais.py` | DJMaesen (bumstrum) | CC BY 4.0 |
| Movimento da pistola (pegada, saque, recarga) | P9 Manny FPS Animations (trazido pelo Jhon em 23/11) — só os ossos, quadro a quadro (`src/tools/armas/dados/p9.npz`, por `src/tools/armas/blender/p9.py`); vai para a Desert Eagle por `RefP9` em `src/tools/armas/conjuntos.py`. O `.glb` fica em `src/assets/pacotes/sketchfab/p9-manny-fps-animations/` | Blend_GUY | Sketchfab Standard |

**Os braços animados do Cransh e as armas da primeira leva saíram.** Os
seis conjuntos (fuzis, AK-74m, SMG, pistola, Benelli M4, Remington) e os
modelos avulsos (M16A2, SG552, AK-47, UMP45, Benelli M3, Beretta M9, a
M84) eram das armas antigas, que deixaram o jogo; o conversor deles
(`armas/blender/bracos.py`) saiu em 24/11. Os `.glb` ainda estão em
`src/assets/pacotes/sketchfab/`, fora do jogo. Autores, para quem os
trouxer de volta: Cransh (animações), bumstrum, DJMaesen e teenjust500
(braços), doomsentinel, creationwasteland, eNse7en, raimeiyonke,
haoliu95, tris09, user77, TastyTony, Drus, Alpaca Studio, Amapsis,
emran.bayati e Coozy — todos CC BY 4.0.

## 3. As armas de 19/11 (`reais/`)

O Jhon trouxe em 19/11 (`Archive 2.zip`) cinco `.fbx` e um `.blend`:
M4A4, AK-74, FN SCAR-H, SVD Dragunov, Desert Eagle e a granada V40.
`src/tools/armas/blender/reais.py` (Blender) deixa um `.npz` por arma em
`src/assets/pacotes/reais/`; daí em diante é só Python:

    python3 src/tools/armas/reais.py       # os modelos (src/assets/armas/<id>/) e armas.json
    python3 src/tools/armas/conjuntos.py   # a primeira pessoa (src/assets/armas/fp/<id>.glb)
    python3 src/tools/armas/peles.py       # as épicas e lendárias

**A licença destes modelos ainda é do Jhon confirmar** (veja
`docs/PENDENCIAS.md`).

### As armas de 27/11 (`source.zip` e o segundo `Archive 2.zip`)

O Jhon trouxe em 27/11 mais quatro: a SKS em chassi moderno com luneta e
silenciador (`source.zip`), e a HK UCP, a Baikal MP-153 e o PGM Timberwolf
(`Archive 2.zip`, o segundo com esse nome). Os arquivos de origem ficam em
`src/assets/pacotes/reais/origem/` (fora do git) e passam pelo mesmo caminho
das de 19/11 (ids `ucp`, `sks`, `timberwolf`, `mp153`):

    blender -b -P src/tools/armas/blender/reais.py   # um .npz por arma
    python3 src/tools/armas/reais.py ucp             # o modelo (paleta) e armas.json
    SEM_PELES=1 python3 src/tools/armas/conjuntos.py ucp --ficha src/assets/armas/fp/bracos.json
    python3 src/tools/armas/peles.py ucp             # a textura de fábrica (UV, cor, ORM, relevo)

**A HK UCP está resolvida (28/11)**: é a [Low-Poly HK UCP](https://sketchfab.com/3d-models/low-poly-hk-ucp-b3dd3b06abc34f6297ad00a860c598e5)
de **TastyTony** (Sketchfab), **CC BY 4.0** — conferida triângulo a triângulo
contra o `.glb` do Sketchfab que o Jhon trouxe (3110 triângulos lá, 3118 aqui: as
mesmas faces, com a mesma cor por peça). Crédito em `Credits.cs`. O AR-15 (§4) é,
do mesmo autor, a [Low-Poly AAC Honey Badger](https://sketchfab.com/3d-models/low-poly-aac-honey-badger-cb2f959d048944c7bc5bde2f2be8bae4)
(11047 triângulos lá, 11053 aqui). A pintura das duas segue a desses modelos
(`peles.py`, `ucp_fabrica` e `ar15_fabrica`). **A origem e a licença das outras
três (SKS, Timberwolf, MP-153) ainda são do Jhon confirmar** e não vão num
lançamento público antes disso. Os sons são feitos dos que o jogo já tinha
(`src/tools/sons/armas_2711.py`; `src/assets/audio/CREDITOS.md`).

**07/12: as três entraram no jogo** (primeira e terceira pessoa, textura pelas cores do modelo de origem —
`peles.py`, `sks_fabrica`, `timberwolf_fabrica`, `mp153_fabrica` —, sons, loja), **mas continuam sem origem nem licença
confirmadas**: procuradas no Sketchfab (o autor da UCP e do AR-15, TastyTony, e os nomes dos arquivos) e não achadas.
Não têm linha nos créditos e não vão num lançamento público até o Jhon dizer de onde vieram.

**12/12: a malha da MP-153 refeita** (Jhon: "muito quadrada e low poly, meio roblox"): o `.npz` dela não sai
mais do `reais.py` do Blender, e sim de `src/tools/armas/blender/mp153_malha.py`, que lê o `Baikal MP153.fbx`
como gabarito (as medidas, as juntas das peças, os materiais e os ossos) e modela por cima uma arma nova,
arredondada (~24 mil triângulos, eram 2,1 mil). Rodar no lugar do `reais.py` e seguir o caminho de sempre:

    blender -b --factory-startup -P src/tools/armas/blender/mp153_malha.py -- "src/assets/pacotes/reais/origem/Baikal MP153.fbx" src/assets/pacotes/reais/mp153.npz
    python3 src/tools/armas/reais.py mp153
    SEM_PELES=1 python3 src/tools/armas/conjuntos.py mp153 --ficha src/assets/armas/fp/bracos.json
    python3 src/tools/armas/peles.py mp153 && python3 src/tools/armas/correr.py src/assets/armas/fp/mp153.glb --ficha src/assets/armas/fp/bracos.json

A geometria é nova, mas as proporções são as do modelo de origem: a pendência da licença dele continua.

### As cômicas de 11/12 (`source.zip` e `axe.glb`)

O Jhon trouxe em 11/12 a **pistola d'água** (`source.zip`, o terceiro com esse
nome: `Super Soaker 50.fbx`, exportado do Blender 2.80, com os ossos `body`,
`pump` e `bottle`) e o **machado** (`axe.glb`, do Sketchfab, com as texturas
embutidas). Mesmo caminho (ids `agua` e `machado`); o `blender/reais.py` agora
lê `.glb`, guarda o UV e deixa as texturas do modelo ao lado do `.npz`:

    blender -b -P src/tools/armas/blender/reais.py -- src/assets/pacotes/reais/origem src/assets/pacotes/reais agua machado
    python3 src/tools/armas/reais.py agua machado        # os modelos (a pistola na paleta; o machado com as texturas dele) e armas.json
    SEM_PELES=1 python3 src/tools/armas/conjuntos.py agua machado --ficha src/assets/armas/fp/bracos.json
    python3 src/tools/armas/peles.py agua                # o plástico de brinquedo (agua_fabrica)
    python3 src/tools/armas/correr.py src/assets/armas/fp/agua.glb src/assets/armas/fp/machado.glb --ficha src/assets/armas/fp/bracos.json

(e a terceira pessoa: `mao_manny_anim.py <personagem> agua|machado`; a foto da
loja: `foto_loja.py -- . agua,machado`.) Os scripts de Python pedem numpy, scipy
e Pillow (um venv); o `mao_manny_anim.py`, o scipy no Python do Blender.

**O machado está resolvido**: é o [Axe](https://sketchfab.com/3d-models/axe-5038f07f634345f5ac9bfa74fb821c97)
de **Yury Misiyuk (Tim0)**, **CC BY 4.0**, com as texturas dele (cor, ORM e
relevo, encolhidas para 1024 px em `src/assets/armas/machado/`). Crédito em
`Credits.cs`. **A origem e a licença da pistola d'água são do Jhon confirmar**
(`docs/PENDENCIAS.md`): o arquivo não traz autor. Os sons dos dois são
sintetizados (`src/tools/sons/agua.py`; `src/assets/audio/CREDITOS.md`).

## 4. O AR-15 (o fuzil padrão): pacote da InfimaGames

[FPS Tutorial Blender Starter Files](https://infimagames.gumroad.com/l/fps-tutorial-blender-starter-files),
da InfimaGames (David Stenfors), **CC BY 4.0** ("You're free to use these
files for both personal use AND commercial. All we ask is that you give
credit"). Traz o fuzil de **TastyTony** (com carregador, cápsula e
textura) e o rig do manequim da UE5 para primeira pessoa. As animações do
AR-15 (parado, andar, sacar, guardar, tiro) foram **feitas pelo Jhon** em
cima desse rig, em 15/11, e os braços são os dele: **o X Bot do Mixamo**
(a mesma licença dos nossos personagens) recortado e ligado aos ossos do
manequim, no lugar da malha da Epic, que não entra no jogo.

**O `ar15.glb` é a fonte desde 24/11.** O `infima.py`, que exportava a
cena do Jhon (`Animations_Assault_Rifle.blend`, `RIG_Manny.blend`,
`RIG_AssaultRifle.blend`), saiu: os `.blend` de origem não estão mais no
projeto. O que mexe no AR-15 hoje trabalha sobre o
`src/assets/armas/fp/ar15.glb` que existe — `ar15_detalhe.py` e
`ar15_ultimate.py` (Blender), e os scripts de cima (recarga, mira,
coronhada). Todas as outras armas de fogo são o `ar15.glb` com a arma
trocada (`conjuntos.py`), então ele é a base de tudo.

**A recarga** (19/11) vem da recarga de referência do projeto de Unreal
do mesmo tutorial ("UE5.3 Source Files"), que o Jhon trouxe. Dois
arquivos, em `src/assets/pacotes/infima/`:
`A_FP_AssaultRifle_Reload.uasset` (os braços) e
`A_FP_WEP_AssaultRifle_Reload.uasset` (o carregador). O `uasset.py` lê as
curvas direto do `.uasset` (não precisa do Unreal) e o `recarga.py` as
põe sobre a pose parada do Jhon, no tempo da recarga do jogo — os
detalhes estão no cabeçalho dele. Depois de mexer no `ar15.glb` (ou numa
skin), rode de novo, junto com a mira e a coronhada:

    python3 src/tools/armas/recarga.py src/assets/armas/fp/ar15*.glb --ficha src/assets/armas/fp/bracos.json

Falta confirmar que a licença CC BY do pacote de Blender vale também para
os arquivos de Unreal do tutorial (vieram da mesma página).

## 5. Os personagens: Stylized Sci-Fi Characters

Os humanos da **Eve** e do **Barut** (`src/assets/personagens/eve/` e
`barut/`, `humano.glb` e as texturas) vêm do pacote **Stylized Sci-Fi
Characters**, da Unity Asset Store, sob a **licença da Asset Store** (a
linha está na tela de créditos, `src/scripts/meta/Credits.cs`). Os FBX
"Unity" do pacote já trazem o esqueleto com os nomes do Mixamo.

O `personagens/scifi.py` e o `personagens/texturas.py`, que convertiam o
pacote, **saíram em 24/11**: refazer o `humano.glb` por eles desfaria os
ajustes de mão e braço que foram feitos depois. O `humano.glb` de cada
pasta é a fonte. Como fazer um personagem novo: `docs/PERSONAGENS.md`.

Os lobos (`eve/lobo_azul.glb`, `barut/lobo_vermelho.glb`) foram gerados
pelo Jhon no **Meshy** (termos do plano dele), e as animações do lobo
(`_comum/lobo/lobo_anim.glb`) são dele. Desde 25/11 os dois são o mesmo
modelo ("WerewolfNaturalWolf", malha e texturas do Meshy), posto no
esqueleto do lobo de 17/11 e pintado por time pelo `src/tools/lobo`
(veja o LEIA-ME de lá). O corpo base e as animações do
humano (`_comum/humano/`, o X Bot) e a morte e a corrida na parede do
lobo são do **Mixamo**.

## O que já está em uso

| Do pacote | Onde entrou | Como |
|---|---|---|
| 4 materiais do [ambientCG](https://ambientcg.com) (CC0): `PaintedMetal002` (tinta riscada), `Metal009` (aço escovado), `Metal048B` (ouro com marca de dedo), `Metal027` (preto de pintura eletrostática) | `src/assets/ui/caixa/texturas/` (cópias de 512 px: `<nome>_cor`, `_aspereza`, `_normal`) — a caixa de recompensa no palco da abertura (`LootStage`) e na foto de loja (`caixa.py`, que usa o 1K da matéria-prima) | `Blender -b -P src/tools/caixa/texturas.py` baixa o que faltar e refaz as cópias |
| Texturas do Poly Haven para o material de fotografia (16 camadas; 8 baixadas em 11/12: `asphalt_02`, `painted_plaster_wall`, `damaged_plaster`, `red_brick_03`, `roof_slates_02`, `bark_brown_02`, `concrete_pavement_02`, `brick_wall_10`) | `src/assets/mapas/detalhe/foto_c.jpg`, `foto_n.jpg`, `foto_a.jpg` — a Cidade | `python3 src/tools/mapas/foto_texturas.py --baixar` (CC0) |
| Texturas do Poly Haven (44 conjuntos copiados) | `src/assets/textures/pbr/`; os mapas de hoje usam areia, asfalto, cascalho e madeira | copiadas pelo `mapas/texturas.py` (saiu em 24/11); hoje, à mão |
| 1 céu do Poly Haven (dia claro) | `src/assets/mapas/ceus/dia_claro.hdr` — só a prévia do personagem no lobby (`CharacterPreview`); os mapas de dia têm o céu calculado desde 27/11 (`ceu_nuvens.gdshader`, `docs/MAPAS.md`) | copiado; o da Neon (`noite_neon.hdr`) é desenhado (`src/tools/mapas/kits/fundos.py`) |
| Objetos do Poly Haven | `src/assets/mapas/pecas/*.glb` (barris, caixotes, gerador...) — **nenhum mapa de hoje os usa**: eram da Vila e da Polar. O conversor (`pecas_polyhaven.py`) saiu em 24/11 | — |
| Low Poly FPS Bundle (JustCreate, Fab; o Jhon trouxe os .fbx — kits de peças, sem os mapas montados) | `src/tools/mapas/kits/*.npz` e `src/assets/mapas/kits/*.png` (as peças e a textura de cada kit: fps1, fps2, fps3, fps5, fps6); `src/assets/mapas/pecas/` `cidade.glb`, `deserto.glb`, `estacao*.glb`, `obra*.glb` — os mapas Cidade, Cidade do Deserto, Estação de Trem e Obra | `src/tools/mapas/kits/extrair.gd` + `kit_fbx.py` (uma vez por kit); os mapas foram montados por `src/tools/mapas/<mapa>.py` (veja `docs/MAPAS.md`) |
| Low Poly FPS Bundle, a versão do Unreal (JustCreate, Fab; o Jhon trouxe o `Archive.zip` em 27/11: `.uasset` e `.umap` dos seis volumes) | `src/tools/mapas/fps1_demo.json`, `fps2_demo.json`, `fps5_demo.json` e `fps6_demo.json` — **a cena de demonstração** de cada kit (onde o autor pôs cada peça), de que saem a Cidade, o Deserto, a Estação de Trem e a Obra; as peças continuam sendo as do FBX | `src/tools/mapas/kits/unreal_umap.py` lê o `.umap` (só Python); `kits/demo.py` e os módulos montam (`docs/MAPAS.md`: "Mapas da cena de demonstração"). O pacote não vai para o repositório |
| Pacote LowPolyFPS4 — o Vol.4 (Warehouse) do mesmo bundle, de JustCreate (Unity Asset Store; o Jhon trouxe o `.unitypackage`) | `src/assets/mapas/pecas/armazem_estendido.glb` — o Armazém | `src/tools/mapas/blender/armazem_estendido.py` (lê o pacote pelo `blender/armazem.py`). O `armazem.glb` do Armazém original saiu em 24/11 |
| Low Poly Sci-Fi City (Unity Asset Store; o Jhon trouxe o `.unitypackage`) | `src/assets/mapas/kits/scifi*.png`, `src/tools/mapas/kits/scifi.npz` e `src/assets/mapas/pecas/neon.glb` — o Distrito Neon | `src/tools/mapas/kits/unity_*.py` e `src/tools/mapas/neon.py` |
| As armas de 19/11 (`reais/`) | `src/assets/armas/<id>/` e `src/assets/armas/fp/<id>.glb`: M4A4, AK-74, SCAR-H, SVD, Desert Eagle, granada de choque, e as peles | `reais.py`, `conjuntos.py`, `peles.py` (seção 3) |
| O AR-15 da InfimaGames (fuzil, braços e animações do Jhon) | `src/assets/armas/fp/ar15.glb` e `src/assets/armas/ar15/` | o `.glb` é a fonte (seção 4) |
| A faca (knife animated, DJMaesen) | `src/assets/armas/faca*/` e `fp/faca*.glb` | `reais.py` + `conjuntos.py` |
| A pistola d'água (Super Soaker 50, `source.zip` de 11/12; origem a confirmar) | `src/assets/armas/agua/` e `fp/agua.glb` | `reais.py` + `conjuntos.py` + `peles.py` (seção 3) |
| O machado (Axe, Yury Misiyuk, CC BY 4.0; `axe.glb` de 11/12) | `src/assets/armas/machado/` (com as texturas dele) e `fp/machado.glb` | `reais.py` + `conjuntos.py` (seção 3) |
| P9 Manny FPS Animations — só o movimento | a Desert Eagle na primeira e na terceira pessoa | `blender/p9.py`, `RefP9` |
| Stylized Sci-Fi Characters | `src/assets/personagens/eve/` e `barut/` (`humano.glb`) | o `.glb` é a fonte (seção 5) |

## Regras

- Só CC0 ou CC BY (ou outra que permita uso comercial em jogo). Nunca
  arte extraída de outro jogo.
- Todo item CC BY entra na tela de créditos e em `src/assets/audio/CREDITOS.md`
  (sons) ou nesta página (arte).
- Nada de `src/assets/pacotes/` é referenciado direto por cena: o jogo só
  enxerga o que foi copiado para as pastas dele.
