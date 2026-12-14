# Personagens

Uma pasta por personagem: `personagem.tres` (nome, time, vida), o humano
(`humano.glb`), o lobo, `retrato.png` e, se houver, `thumb.jpg` (16:9), a
imagem do cartão no inventário. O jogo acha as pastas sozinho e cada uma
vira um item da aba Personagem.

**`retrato.png`** (quadrado, 512×512, o rosto centrado) é a foto de quem
joga com o personagem na partida: no placar (Tab) e na insígnia do HUD,
no lugar da foto de perfil (21/11). Todo personagem novo precisa ter um;
sem ele, o jogo cai no `thumb.jpg`, que é 16:9 e fica esticado na
insígnia.

Como fazer um novo, com as proporções certas para as animações
servirem: **`docs/PERSONAGENS.md`**.

| Pasta | Nome | Time | Vida | Humano | Lobo |
|---|---|---|---|---|---|
| `eve/` | Eve | azul (Vanguarda) | ×1 (200) | `eve/humano.glb` | `eve/lobo_azul.glb` |
| `barut/` | Barut | laranja (Sindicato) | ×1 (200) | `barut/humano.glb` | `barut/lobo_vermelho.glb` |
| `eve_winter/` | Eve Winter | azul (Vanguarda) | ×1 (200) | `eve_winter/humano.glb` | `eve_winter/lobo_gelo.glb` (o lobo do time repintado: pelo azul, sem peitoral, braços de gelo) |
| `barut_darkness/` | Barut Darkness | laranja (Sindicato) | ×1 (200) | `barut_darkness/humano.glb` (o motoqueiro do Meshy no esqueleto do Barut, com as luvas dele) | `barut_darkness/lobo_fogo.glb` (o lobo de lava do Meshy no esqueleto do lobo da Eve Winter, com o rabo dela em carvão: braços de lava, tatuagens vermelhas no peito, `lobo_fogo_lobo_tatuagem.jpg`; poder de fogo) |

**`_comum/`: o que todos dividem** (24/11; era `assets/characters/`). Não é
personagem (não tem `personagem.tres`, o jogo não a lista):
- `_comum/humano/`: o X Bot (`xbot.fbx`, o corpo base das cenas do jogador
  e do bot até virar o personagem, e o esqueleto das animações) e as
  animações do Mixamo que todo humano toca (correr, atirar, recarregar...);
- `_comum/lobo/`: as animações do lobo (`lobo_anim.glb`, as do Jhon, e os
  `.fbx` de reserva), que servem para qualquer lobo.

Cada lobo mora na pasta do personagem que o usa: personagem novo traz o
dele, ou aponta para o de outro no `personagem.tres` (`WolfModel`).

**Eles são os personagens dos times** (19/11): quem não escolhe nada, e
todo bot, joga de Eve no azul e de Barut no laranja
(`CharacterAnimator.BlueModel` / `OrangeModel`). Os do Mixamo (Exo Gray e
Ely) saíram.

## De onde vêm os humanos

Do pacote **Stylized Sci-Fi Characters** (os FBX "Unity", que já trazem o
esqueleto com os nomes do Mixamo). Dois passos, os dois em `tools/personagens/`:

    python3 tools/personagens/texturas.py <pasta do pacote> /tmp/tex
    python3 tools/personagens/scifi.py -- --fbx <pacote>/SM_Sci-Fi_Male_Unity.fbx \
        --tex /tmp/tex --prefixo m \
        --partes "Body_head,Male_Hair_01,Boots,Gloves,Pants,Upper Body" \
        --saida assets/personagens/barut/humano.glb
    python3 tools/personagens/scifi.py -- --fbx <pacote>/SM_Sci-Fi_Female_Unity.fbx \
        --tex /tmp/tex --prefixo f \
        --partes "Body_head,Body_arms_upper,Body_arms_elbow,Female_Hair_04,Accessory01,Boots,Gloves,Pants,Upper Body" \
        --saida assets/personagens/eve/humano.glb

O `scifi.py` fica só com as peças da roupa e um cabelo (o pacote traz
cinco de cada; trocar é mudar `Hair_01` para `Hair_02`…), põe o alto do
crânio a 1,79 m, dá aos ossos o prefixo `mixamorig:` e cria as pontas que
o jogo procura (`HeadTop_End`, `Toe_End`).

## Como as animações servem

O esqueleto tem os nomes do Mixamo, mas outro repouso (o eixo de cada osso
é outro). Os clipes do X Bot não entram direto: o `CharacterAnimator` nota
a diferença (`AnimationKit.SameRig`) e ajusta cada clipe ao corpo
(`AnimationKit.FitToBody`: a direção de cada osso no mundo, e o quadril na
altura do corpo). O ajuste é feito uma vez por modelo e vale para todos
os corpos iguais da partida.

**A arma na mão** (terceira pessoa) vem das animações da primeira pessoa,
refeitas no Blender para cada personagem e cada arma
(`animacoes/<arma>.json`, na pasta dele; 22/11). O script é
`tools/personagens/blender/animacoes_armas.py`: ele abre o humano e o
conjunto da primeira pessoa da arma (`assets/armas/fp/`), põe o conjunto no
corpo (`POSTURA`: no quadril e na mira) e, quadro a quadro de cada clipe,
leva as mãos onde as da primeira pessoa estão, escolhe o cotovelo que
deixa o punho no que ele dobra e fecha cada dedo até encostar na arma. A
faca e a granada têm o corpo inteiro coreografado (`FACA`, `GRANADA`). No
jogo (`HeldWeapon.HoldByClips`) o clipe toca junto com o do conjunto, o
peito desfaz o giro do quadril da animação de andar e inclina para a mira,
e o conjunto vai onde o clipe diz, em relação ao peito.

Sem a pasta `animacoes/`, vale a pose parada de antes (`poses_armas.json`,
`tools/personagens/blender/poses_armas.py`). Para ajustar uma pose à mão:
`poses_armas.py <pasta> --blend` grava
`tools/personagens/blender/poses/<pasta>.blend` (uma ação por tipo; a arma
de cada tipo presa na mão direita, na coleção `arma_<tipo>`). Mude a pose
da ação no Blender e rode `poses_armas.py <pasta> --do-blend` para
regravar o `.json` a partir dele. O `.blend` tem ~22 MB com as texturas e
fica fora do git (a pasta tem `.gdignore`: o Godot não tenta importá-lo).

Na vitrine do inventário o humano fica na pose de pé, sem arma
(`HeroPose`).

## Poder do lobo (`WolfPower`)

Vazio, o lobo do personagem é o de todo mundo (bote no botão direito, salto no Q).
Com `WolfPower = "gelo"` (a Eve Winter, 07/12) o lobo troca o salto pelo poder de gelo:

- **Bola de gelo**: o uivo completo (R) carrega uma. Botão direito segurado no chão abre a mira
  (a câmera vai por cima do ombro, os braços à frente como num hadouken, a bola entre as palmas);
  soltar dispara, e o clique esquerdo desiste sem gastar a bola. A bola voa reto para onde a mira
  aponta (60 m/s, até 80 m) e estoura sozinha ao passar a até 1,5 m de um inimigo — mirar no meio do
  corpo e errar por pouco ainda pega —, ou onde bate; a que chega ao fim do alcance no ar some sem
  pegar ninguém. Inimigos a 3,5 m do estouro ficam 3 s lentos (andam 40% e atiram 35% mais devagar)
  e azulados de gelo, e quem lançou ouve e vê o marcador de acerto. Mirando, o lobo anda a 30% do
  passo, sem correr. No ar, o botão direito continua sendo o bote. As mãos mostram a carga: acesas, a bola está guardada;
  escuras, é preciso uivar (`neon_level` em `lobo.gdshaderinc`).
- **Área de gelo** (Q, com a carga do especial): apertou, congelou — em 0,4 s o lobo sobe os braços
  e crava as garras no chão, e os inimigos a 6 m ficam parados de vez por 2,5 s. Uma barreira de
  lanças de gelo fecha a borda do círculo enquanto ele dura: ninguém entra, ninguém sai, tiro não
  passa (`IceWall.cs`; desliga em `IceRules.AreaWall`), e o inimigo que encosta nela congela
  (`IceRules.OnWall`, `NetWire.IceTouched`).
- **De quem é o gelo**: o do inimigo de quem joga sai avermelhado — a bola, o estouro, o chão, a
  barreira, a neve, a crosta em quem foi pego e a casca do escudo (`IceFx.IsFoe`, `IceFx.Enemy`).
  O lobo em si não muda de cor.
- **Quem é pego** fica com a crosta de gelo por cima do corpo (`IceCrust.cs`, pela `BodyOverlay`),
  ganha lascas de gelo nos pés e, de humano, treme de frio (`frio_f`, `frio_m`).
- **Voz**: `VoiceOf = "eve"` no `personagem.tres` faz a Eve Winter falar como a Eve; a voz é feminina
  para quem tem `VoicePitch` acima de 1,15.

Os números estão em `src/scripts/domain/IceRules.cs`; o gesto, em `src/scripts/combat/weapon/Weapon.Ice.cs`;
os efeitos, em `src/scripts/visual/fx/IceFx.cs`, `IceCrust.cs` e `IceAimPose.cs`, com os shaders
`src/assets/efeitos/gelo_*.gdshader` e os sons `src/assets/audio/gelo_*.wav`. As maquetes e o gerador
dos sons estão em `src/tools/lobo/gelo/`.

O personagem de cada jogador vai pela partida (`NetWire.Look`): os outros veem o corpo e o lobo dele,
e o servidor sabe do poder do lobo.
