# Poder de fogo: sons e chamas

Ferramentas do poder de fogo do lobo do Barut Darkness (11/12). Nada daqui roda no jogo.

- `sons.py` — sintetiza os sons do poder em `src/assets/audio/`: `fogo_carga`, `fogo_disparo`, `fogo_estouro`,
  `fogo_pego`, `fogo_area_aviso`, `fogo_area_acende`, `fogo_golpe`, `fogo_uivo`, `fogo_uivo_fim` e o
  `fogo_rugido` (o `lobo_rugido_1` com o fogo por cima). O sopro da labareda é ruído filtrado, o crepitar são
  estalos miúdos, a pancada é grave. Créditos: `src/assets/audio/CREDITOS.md`, "Poder de fogo".

- `chamas.py` — faz as duas folhas de quadros do fogo simulado (`src/assets/efeitos/fogo_folha_chama.png`, a
  chama acesa em laço, e `fogo_folha_estouro.png`, a bola de fogo que abre e vira fumaça): o Blender simula o
  gás (Mantaflow, uns 2 a 3 minutos cada) e cada quadro da simulação, olhado de frente, vira um quadro da folha
  (R o calor, G o quanto tapa, B a fumaça; 8 × 8 quadros de 192 px). Roda sem tela:

  ```
  Blender -b --python src/tools/lobo/fogo/chamas.py -- chama   src/assets/efeitos/fogo_folha_chama.png   [cache]
  Blender -b --python src/tools/lobo/fogo/chamas.py -- estouro src/assets/efeitos/fogo_folha_estouro.png [cache]
  ```

  Com a pasta do cache já cheia ele só refaz a folha (segundos): dá para mexer no recorte, na luz e no pé da
  chama sem simular de novo. O que muda a forma do fogo (a boca, o quanto queima, o vento) está em `SIMS`, no
  topo. As folhas se importam sem compressão e com mipmaps (`.import` ao lado delas); quem as toca é o
  `fogo.gdshaderinc` (`fogo_folha`, `fogo_pintar`).

Os efeitos não têm maquete à parte: a cena `src/scenes/debug/fotos_fogo.tscn` (`FotosFogo.cs`) põe um lobo do
Barut Darkness e três inimigos no campo de treino e fotografa cada efeito do `FireFx` com o tempo parado:

```
open -g -n -W -a /Applications/Godot_mono.app --args --path <cópia> res://src/scenes/debug/fotos_fogo.tscn \
  --windowed --resolution 720x720 --position 40,40 --audio-driver Dummy -- --fotos=<pasta>
```

Sem `--fotos`, a cena fica de pé com tudo em laço, para olhar no editor. `--parte=labareda|bracos|bola|resto`
tira só uma parte das fotos, e `--elemento=gelo` põe o lobo da Eve Winter no lugar, nas mesmas câmeras, para
comparar. Os três lobos lado a lado (base, gelo e fogo, nos mesmos estados) são a cena
`src/scenes/debug/fotos_lobos.tscn -- --fotos=<pasta>`.

O modelo do personagem se faz com `src/tools/personagens/vestir/vestir.py`: o humano (ficha `humano.json`) e o
lobo (`lobo.json`: o modelo de lava do Meshy no esqueleto do lobo da Eve Winter; `docs/PERSONAGENS.md`, 3c).
