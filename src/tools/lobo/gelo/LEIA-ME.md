# Poder de gelo: maquetes e sons

Ferramentas do poder de gelo do lobo da Eve Winter (07/12). Nada daqui roda no jogo.

- `maquete.gd` — desenha os efeitos (`src/scripts/visual/fx/IceFx.cs`, `IceCrust.cs`) fora do jogo, com os
  shaders de verdade (`src/assets/efeitos/gelo_*.gdshader`) e as mesmas malhas e medidas: o aviso da área,
  a área congelada com as lascas, a bola com o rastro e o estouro, a crosta de perto e a geada na tela.
  É um script de cena solta (Node3D na raiz); a cena vem na variável `CENA`
  (`aviso`, `congelado`, `neve`, `bola`, `perto`, `tela_lento`, `tela_parado`) e a foto sai em `res://shot_<cena>.png`.
- `pose.gd` — o hadouken do lobo de gelo (`IceAimPose.cs`) no `lobo_gelo.glb`, com a mesma conta: a base, a
  coluna, os braços por alcance (ombro → punho) e as mãos pela direção dos dedos e da palma. `LANCE=0` é o
  armado (a bola entre as mãos, ao lado do abdômen), `LANCE=1` o lançado (os braços à frente), e os valores
  no meio são o caminho; `BASE=0` tira as pernas (o lobo andando). As fotos saem em `res://pose_<vista>.png`,
  e o alcance de cada braço (em comprimentos de braço; acima de 1 a mão não chega) sai no terminal.
- `ult.gd` — o gesto da ultimate (`IceAimPose.Ultimate`): `P` é quanto do aviso passou (0 a 1: recolhe, sobe,
  segura no alto) e `S=1` o golpe no chão; `FX=<raio do anel>` desenha o golpe com as lanças (`IceFx.Slam`).
- `uivo.gd` — o uivo de neve (`IceFx.Flurry`, o shader `gelo_floco`), as mãos acesas e apagadas (`CENA=maos`,
  `MAOS=0..1`, com o material de verdade do lobo) e as costas do modelo (`CENA=costas`).
- `tufos.py` (com `glb.py`) — plantava tufos de pelo nas costas do `lobo_gelo.glb` (07/12). **Fora de uso**: em
  08/12 o lobo foi refeito inteiro a partir do modelo novo do Meshy (frente e costas), que já traz a juba nas
  costas; o script fica só como registro.
- `frio.py` — o som de quem foi pego (`frio_m.wav`, `frio_f.wav`), a partir da respiração que o jogo já tem:
  `python3 src/tools/lobo/gelo/frio.py src/assets/audio/respiracao_ofegante.ogg src/assets/audio`.
- `braco.gd` — os braços dos dois gestos (o hadouken e a ultimate) com a **medida da torção** (08/12): quanto
  cada osso do braço gira em torno de si em relação ao de cima — é isso que enrola a malha e deixa o braço fino.
  `MODO=mira` (`LANCE`, `BASE`) ou `MODO=ult` (`P` a fase do aviso, `S` o golpe, `AR=1` no ar); `ANIM=Walk_Left T=0.2`
  põe um clipe do `lobo_anim.glb` por baixo (o lobo andando, pulando); `VARRE=1` mede o gesto inteiro sem desenhar e
  dá o pior ângulo; `VELHO=1` usa a conta e os números de antes, para comparar; `K="nome=x,y,z;..."` troca um número.
  As fotos saem em `res://b_<vista>.png` (frente, lado, três-quartos e costas).
- `sons.py` — sintetiza os sons (`src/assets/audio/gelo_*.wav`): `python3 src/tools/lobo/gelo/sons.py src/assets/audio`.

Mudou um número no C#? Mude aqui também (e o contrário), para a maquete seguir mostrando o que o jogo faz.
