# Pendências

O que ainda falta no Alcateia, num lugar só. Defeito relatado vem
primeiro; depois o que foi pedido e ainda não existe; por fim as
pendências técnicas que já se conhecem.

Resolveu um item? Tire daqui e escreva no `CHANGELOG.md`. Achou um novo?
Ponha aqui, com o que se sabe dele.

## Barut Darkness, o lobo de fogo (11/12)

- **Ninguém jogou com ele**: o poder de fogo foi visto em fotos (cada efeito parado no tempo, `fotos_fogo.tscn`) e a
  terceira pessoa na vitrine. Falta: o dano do fogo numa partida (offline e online autoritativa), se 230 dentro do
  chão e 170 nas labaredas estão no ponto, os sons de ouvido (`fogo_*`, sintetizados) e as chamas com o lobo correndo.
- **O vestir do humano é medido, não esculpido**: as juntas do modelo do Meshy foram medidas em fotos; de perto o
  punho da luva do Barut cobre o vão até a manga, mas sobra um ponto de pele visto de baixo.
- **O lobo de fogo é o modelo de lava do Jhon no esqueleto dos lobos** (12/12): visto em fotos, parado e nas poses
  do jogo, ao lado dos outros. O que pede olho, jogando: a malha dobrando em movimento (os pesos vêm do lobo da Eve
  Winter, pelo ponto mais perto), o rabo (é o dela, pintado de carvão com ponta vermelha: o modelo não tem), a força
  da lava acesa (`FireChargedGlow` 1,0) e o lugar das labaredas nos braços (`FireArms`, acertado no corpo anterior).
- **Efeitos de fogo só em foto parada**: o rastro das labaredas correndo e na garrada, a cor de inimigo (carmim) nos
  braços e na bola, mapas escuros e a bola saindo das mãos numa partida não foram vistos.
- **Rastro da bola, dor do lobo e rumo da bola (12/12, à noite) sem olho nem ouvido**: o rastro novo (`FireTrail`) foi
  visto numa foto de lado, não de trás (como quem atira vê) nem em movimento; os `lobo_dor_1..6` novos foram medidos
  (duração, volume, altura da voz), não ouvidos; o limite de 10° do rumo da bola (`IceAimMaxTurn`) foi medido contra
  muros, não jogado — conferir se o desvio que o Jhon via sumiu, e se de perto a bola passar ao lado do ponto mirado
  não incomoda.
- **As chamas simuladas (12/12) pedem olho em movimento**: são folhas de 64 quadros tocadas a 30 por segundo
  (`fogo_folha_chama.png` em laço, `fogo_folha_estouro.png` uma vez), vistas só em fotos paradas. Conferir jogando: a
  emenda do laço da chama (os 14 últimos quadros se misturam com os primeiros), o rastro da bola a 60 m/s (três bocas
  em fila para não sair em tufos), a borda da ultimate vista de dentro num mapa fechado (80 cartões de até 4 m, meio
  transparentes) e o custo dela numa máquina fraca. A fumaça e o miolo da bola continuam desenhados no shader.
- **O .zip do lobo de lava do Meshy e o `Unknown.png` (a thumb) continuam na raiz** do repositório (o que entrou no jogo está em
  `src/assets/personagens/barut_darkness/`; as fichas do vestir apontam para uma pasta de rascunho fora dele).

## Sons das armas e do lobo de gelo (11/12)

- **Ninguém ouviu os sons novos no jogo**: os tiros da SKS, do Timberwolf, da MP-153, da AK-74, da SVD e da SCAR-H
  (de gravação) e os sons do poder de gelo refeitos foram conferidos por medida (volume, timbre,
  instantes do ferrolho). O que decidir de ouvido: o volume do ferrolho do Timberwolf (hoje 14 a 17 dB abaixo do
  tiro, no seu; 25 no dos outros), se a SKS com silenciador ficou abafada demais ou de menos. Os sons do uivo e da
  bola de gelo foram refeitos de novo em 12/12, à noite (o rugido normal, e por cima neve, cristais brilhantes e o
  escudo surgindo: `gelo_uivo`, `gelo_uivo_fim`, `gelo_carga`, `gelo_disparo`), medidos e não ouvidos: falta ouvir se
  os cristais soam a brilho (e não a sininho de música) e se o uivo está no volume certo contra o rugido. O `gelo_uivo` e
  o `gelo_disparo` viraram gravação na mesma noite (`src/tools/lobo/gelo/gravacoes.py`): falta ouvir se o fundo do
  uivo está no volume certo contra o rugido e se o corte do disparo começa no ponto certo (hoje no primeiro estalo
  da rajada; `DISPARO['de']`).
- **O AR-15, o M4A4 e a Desert Eagle** continuam com os sons de antes (o AR-15 é gravação de outro pacote; o M4A4 é ele
  um nada mais agudo). A biblioteca tem AR-15 e Walther PPQ de perto se um dia forem refeitos no mesmo caminho.

## Vitória, derrota e caixas: o impacto (pedidos do Jhon, 11/12)

- **A foto da caixa de recompensa está escura e sem impacto** (`src/assets/ui/armas/caixa.png`, `caixa_brinde.png`,
  feitas por `src/tools/caixa/`): falta o "nossa, eu quero". Mais luz, brilho e cor na caixa.
- **Vitória, derrota e empate entram em ordem**: primeiro o efeito de fundo e o som, depois a palavra ("Victory"…) junto
  com a fala da narradora. A palavra aparece direto na tela, **sem o fundo desfocado** atrás dela (`ResultScreen`,
  `VerdictBanner`).
- **As letras de vitória e derrota têm um gradiente pobre**, "sem qualidade" — e provavelmente as do nome da raridade na
  caixa também (a mesma vinheta, `VerdictBanner`). Pedido: letras mais bonitas, com borda, brilho e acabamento.

## Corrida em parede e efeitos de tiro (11/12)

- **Ninguém jogou** a corrida em parede nova (só parede de 2 m ou mais, em linha reta, sem poste nem placa) nem os
  efeitos novos (impacto da bala por material, clarão e luz do tiro, cápsula que quica, pingos e poça de sangue). Os
  efeitos foram vistos em fotos de uma vitrine; o clarão novo, só as formas paradas, não pela arma na mão.
- **O tonel grande e a barreira de gelo** ainda seguram o lobo, que dá a volta neles (`WallRunsBigRound`). Se "só em
  linha reta" vale para eles também, é desligar.
- **Outdoor grande e fino segura o lobo**: a grossura não pode decidir, porque as fachadas dos mapas de kit são chapas
  de 1,7 cm (medido no Neon).
- **No escuro o sangue no ar fica vermelho vivo demais** (o material dele não recebe luz). Já era assim.
- **16 testes da bancada reprovam igual com e sem estas mudanças** (conferido numa cópia em 11/12), quase todos do
  especial do lobo (Q): `CargaDoSalto`, `CtrlCliqueNoMac`, `DanoDeQueda`, `EfeitosDoLobo`, `EspecialArmado`,
  `EspecialEmArea`, `EspecialNaCidade`, `EspecialOnline`, `EspecialPreciso`, `GolpeNoCenario`, `TravaAtrasDoPoste`,
  `LoboCanhaoDeVidro`, `MovimentosOnline`, `CorpoPrecisoNoTiro`, `MaosPadrao`, `PeNoChaoEve`. A causa não foi
  procurada. E a etapa de código repetido reprova por `IceAimPose.cs` (419–424 e 503–508).

## Mapas: o acabamento novo (11/12)

- **`TiroDeCimaCidade` reprova com a Cidade nova** (4 tiros parados em caixa invisível). A colisão do mapa é igual à de
  antes; o teste sorteia os "telhados" contando também a copa das árvores (que não colide), e com as copas novas o
  sorteio cai em quatro raios que já paravam em parede invisível na cena de antes (medido: `Barreira67`, `Barreira7`,
  `Barreira11` e a barra de tronco `pb27`). Fazendo o sorteio contar só o que colide, o teste acha outros casos
  parecidos na Cidade e reprova também o Deserto por dispersão (28 de 34): é decisão do Jhon mexer no teste ou nas
  barreiras da beira.
- **`EspecialNaCidade` já reprovava** na pasta com a cena de antes (11/12; não é do mapa).
- **Obra, Neon e Armazém novos não foram jogados**, e a luz rebatida (SDFGI) do Neon, o maior mapa, não foi medida em
  máquina fraca. Se pesar, a Qualidade Baixa pode desligá-la só ali (hoje `Settings.ApplyQuality` mantém o que o mapa pede).
- **A Cidade nova não foi jogada**, nem medida em máquina fraca: a luz rebatida (SDFGI) é o que mais pesa.
- **Os tambores da Cidade ficaram apagados** (12/12): a lâmpada cor de fogo deles saiu porque tingia a rua de laranja sem
  chama nenhuma à vista. Para acendê-los de novo é preciso a chama (o `chamas.py` do lobo de fogo faz uma folha de
  quadros) e a luz com sombra, só no tambor que se vê.

## Caixas de recompensa (28/11)

- **Ninguém ouviu os sons** (`caixa_*.wav`): foram sintetizados e ajustados por medida (pico, volume, grave, brilho).
  O ouvido é o do Jhon; o que cada camada faz e onde mexer está no cabeçalho de `src/tools/sons/caixa.py`.
- **A abertura foi vista em fotos** da vitrine (`vitrine_caixa.tscn`: comum, épico e lendário), não jogada com conta:
  falta abrir uma caixa de verdade pelo inventário, e ver o aviso de caixa nova e o número da aba Inventário ao subir de nível.
- **A página Caixas do painel** passou na checagem de tipos e foi desenhada com dados de mentira; não foi aberta num
  navegador contra o servidor.
- **O sorteio automático não tem item comum**: hoje todo item comum do catálogo vem com a conta, então quem tira
  "comum" leva 60 de Cash. Entrando item comum à venda, ele entra sozinho.
- **Nível comum não tem tela**: a comemoração só aparece em nível marcante; nos outros, a caixa chega com o aviso do
  topo e o número na aba Inventário. Se for pouco, a tela de promoção pode ganhar um "Abrir caixa".
- **O brinde e a compra não foram jogados**: o servidor foi conferido (compra, brinde diário e por campanha), mas a
  tela do brinde abrindo sozinha ao entrar no lobby e a caixa na loja não foram vistas com conta de verdade. A aba
  do brinde no painel passou na checagem de tipos, sem navegador.
- **Os dois laços** (`caixa_zumbido`, `caixa_aura`) foram feitos para emendar sem corte, mas a emenda não foi
  medida nem ouvida (o ajudante que os fez parou antes de relatar).
- **A pintura da caixa é de shader, sem textura desenhada**: se ainda parecer lisa, o passo seguinte é abrir o
  mapa de textura (UV) e assar cor, aspereza e relevo em imagem, ou pintar à mão por cima.
- **Testes sugeridos** (decisão 0020; nenhum foi escrito, esperam o Jhon aceitar):
  - `caixa: abrir gasta uma, o pedido repetido devolve o mesmo prêmio, sem caixa recusa, a conta fecha` (servidor) —
    sem ele, uma caixa aberta duas vezes ou um prêmio sem extrato passam em silêncio — 1 teste, ~1 s.
  - `caixa: a garantia, o repetido que vira Cash e o item acima da patente` (servidor, com os números do sorteio
    dados pelo teste) — é a conta de borda que não se vê jogando — 1 teste, ~1 s.
  - `brinde: um por dia ou por campanha, sorteia só o escolhido, e a caixa nunca custa IPs` (servidor) — sem ele,
    um brinde entregue duas vezes passa em silêncio — 1 teste, ~1 s.
  - crescer o `TelasDoLobby` (regressão) para abrir a `LootboxOverlay` com o prêmio da vitrine — pega erro no Output
    da abertura (shader, material, nó) — nenhum processo a mais.

## Mapas da cena de demonstração e resposta do lobo (27/11)

- **Ninguém jogou uma partida** na Cidade, no Deserto, na Estação nem na Obra novos (a cena de demonstração de cada
  kit; `docs/MAPAS.md`). Os testes de mapa passam com bots, mas o ritmo e os pontos de vantagem são do papel.
- **Os quatro não são simétricos** (decisão do Jhon: no tamanho da cena): medir se um lado leva vantagem e, se levar,
  mexer onde cada time nasce (`BASES`, no módulo do mapa).
- **A Obra tem 40 × 40 m**: para 6 contra 6 é apertada, e hoje está marcada só mata-mata em `Maps.cs` (como antes).
- **Custo em máquina fraca não medido**: o céu calculado refaz o mapa de luz ambiente todo quadro (`Sky` em tempo
  real), e os quatro mapas usam colisão de malha em quase tudo (prédios e objetos).
- **Os bots não passam pelas portas de 1 m** (`NavBaker.AgentRadius` 0,5): na Obra saíram 7 módulos de parede por isso;
  na Estação e na Cidade há salas a que só o jogador chega.
- **O golpe de corpo do outro jogador espera o atraso do desenho** (`Bot.RemoteAttackLag`, agora o medido na hora; o
  tiro de arma de fogo toca quando chega): os testes passam, falta o Jhon ver numa partida de verdade.
- **O "Low Poly Sci-Fi City" (Distrito Neon) entrou no crédito genérico da JustCreate** a pedido ("em todos os mapas");
  o autor desse pacote não está anotado no repositório (`docs/PACOTES.md` só diz Unity Asset Store): conferir.

## Agachado tático (28/11)

- **Andar agachado de lado**: o ciclo novo (28/11) é só para a frente (de costas toca ao contrário); andando de lado agachado os pés deslizam de lado. Um passo lateral próprio resolveria.
- **O passo do andar agachado é o do parado** (60 cm, de 32 à frente a 28 atrás): no fim do apoio a perna de trás fica esticada, quase ajoelhada, e o pé volta rápido (0,36 s no ar). Encurtar quebra a regra de a metade do ciclo ser o parado; ao parar, o ciclo termina o meio passo com o corpo já parado (os pés deslizam um pouco).
- **Não visto jogando**: a pose do meio da troca parado ↔ andando, e o agachado tático com as outras armas (pistola, faca, granada).

## Chat (27/11): o que ficou por fazer

O chat da partida, o da sala e as conversas com os amigos entraram
(CHANGELOG, "Chat na partida, na sala e entre amigos"). Falta:

- **Jogar** com duas pessoas: abrir o chat na partida (Enter e T), digitar
  sem andar, o Esc fechar sem abrir o menu, as linhas sumindo; a conversa no
  painel social (bolhas, rolagem, "mensagens anteriores", o aviso).
- **Moderação**: sem filtro de palavrão, sem bloquear/silenciar alguém e sem
  denúncia; o painel não vê as conversas.
- **Compatibilidade**: com o servidor antigo (antes do deploy), o chat do
  time vai para a sala inteira (o servidor antigo ignora `team`). Subir o
  servidor junto com o jogo.
- Chat no modo offline (contra bots, sem servidor) não existe: Enter não faz
  nada.
- Testes propostos, não escritos (ADR 0020): a conversa entre amigos e o
  chat do time no servidor; o chat na partida no `testar_online.sh` (os
  rascunhos usados para conferir estão no relatório da sessão).

## Online: o que ainda falta fechar (decisão 0019)

- **A espera do carregamento com dois jogos de verdade (7/12).** A partida começa com metade dos jogadores e a tela de carregamento espera por isso (CHANGELOG). Falta rodar `src/tools/testar_online.sh` (pede `docker compose stop partida`) e ver jogando com alguém de internet lenta: a tela de quem já carregou, a marca de quem chegou, e o lento entrando com a partida valendo.

- **Os bots no servidor: feito em 11/12 (decisão 0022), falta validar fora do teste.** O servidor de partida roda
  os bots da sala; nenhum jogo é dono de bot, e o dono da sala não recebe mais o lugar de todos. O que falta:
  - **Rodar com o servidor de partida de verdade**: `ALCATEIA_NETCODE=autoritativo src/tools/testar_online.sh` (e com
    `--voltar`). O script e o robô foram atualizados (na autoritativa esperam `bots_meus=0` e os bots como bonecos nos
    dois jogos), mas **não foram rodados**: o Docker estava em uso por outra sessão, e o script pede parar o servidor
    de partida dele. Tudo o que foi medido saiu do servidor de teste dentro do jogo (`TestMatchServer`).
  - **Uma partida com gente e bots**, olhando: o bot virando a esquina (o filtro de visão vale para ele agora), o tiro
    do bot em quem joga com ping alto, a morte e o renascer do bot, a arma dele no chão.
  - **O custo no Fly**: medido aqui, 8 bots custam 0,6 ms por passo (99% abaixo de 1,5 ms) e 9 MB de lixo de memória
    em 30 s. O relatório do servidor a cada 30 s ("Server step: ...") agora diz quanto do passo é dos bots. Se pesar:
    `ALCATEIA_BOTS=dono` no servidor de partida devolve os bots ao dono da sala, sem versão nova.
  - **Subir o jogo e o servidor de partida juntos.** O jogo de antes de 11/12 numa partida com os bots no servidor é
    recusado ao primeiro pacote de bot ("jogo desatualizado"); o jogo novo com o servidor antigo segue como antes.
  - **O aquecimento do servidor ficou mais longo**: monta um mundo por mapa para assar a navegação (61 ms no
    Armazém; os outros não foram medidos) e o bot. Conferir o tempo até o servidor se oferecer à frota.
  - **O caminho do dono ainda está no código** (o repasse precisa dele, e `ALCATEIA_BOTS=dono`): `BotLedger`,
    `BotProxies`, o teto do tiro de bot e o dono recebendo todos os lugares. Tirar da autoritativa depois de uma
    partida de verdade; os testes `VidaNoServidor` (a parte do bot) e `EncostaNoBotOnline` são desse caminho.
  - **No servidor o tiro acha a cápsula**, não as peças do modelo: o bot acerta um pouco mais (o vão entre o braço e
    o corpo conta) e a cabeça é a faixa de cima da cápsula. Vale para o tiro do bot em jogador e em outro bot.
  - **O rádio dos bots** ("Enemy Spotted!") não toca mais online (só tocava na máquina do dono). Se fizer falta, o
    servidor pode mandar o call pelo pacote `Radio` que já existe.
  - **Bot não tem o poder de gelo nem o de fogo** (não lança); como vítima, fica lento ou parado no servidor.
  - **O primeiro tiro, a primeira granada e o primeiro golpe de lobo** de um bot num processo novo ainda custam de 5
    a 20 ms (o C# compilando na hora). O aquecimento só monta o bot, não o faz lutar.
  - **Testes propostos (decisão 0020), esperando o sim do Jhon:**
    - `BotsNoServidor` (regressão) — o servidor roda os bots, o boneco acompanha, o tiro vale nos dois sentidos, o bot
      morre, pontua e renasce na base — sem ele, um dos quatro quebrado passa em silêncio (o jogo não tem bot de
      verdade para mostrar o defeito) — 1 processo, ~35 s. O rascunho está pronto.
    - `BotsRedeRuim` (regressão) — em nove redes, o tiro num bot andando é aceito, a vida do jogo bate com a do
      servidor e o boneco não some — pega a volta no tempo do bot quebrada, que só aparece com ping — 1 processo,
      ~3 min (entraria na lista dos lentos). O rascunho está pronto.
    - `juiz: os bots do servidor` (unidade, crescer o `RefereeTests`) — ninguém fala por um bot do servidor, ele não
      sai quando um jogador sai, e o lugar de bot que entra depois também é do servidor — ~0 s.
- **O filtro de visão não foi jogado**: os testes passam (o boneco some e reaparece sem deslizar), mas o inimigo
  aparecendo ao virar a esquina precisa ser visto numa partida de verdade. Se aparecer atrasado: `SightRules.LookAhead`
  e `HoldTicks`; para desligar, `ALCATEIA_NEBLINA=0` no servidor de partida.
- **Custo do filtro numa sala cheia não medido**: 6 raios por passo com 3 jogadores; 6 contra 6 são 72 pares.
- **Aimbot: só o tranco de mira** (o giro de 20° em 0,05 s antes do acerto). O que acompanha o alvo devagar e sem erro
  não é pego; e ninguém é punido sozinho — vira alerta no painel.
- **Pôr o Easy Anti-Cheat da Epic** (decisão do Jhon, 27/11: "anota aí para colocarmos o anti-cheat da Epic"): o
  anti-cheat no computador do jogador, que procura o programa de trapaça rodando — o que o servidor não tem como ver.
  Gratuito, pelo Epic Online Services (EOS), com SDK em C#. Antes de abrir ao público. A fazer: conta de
  desenvolvedor na Epic, o SDK do EOS no jogo (Godot .NET), o cliente protegido no instalador (Windows e Mac), o
  servidor de partida conferindo cada jogador com a Epic antes de admitir, e a linha nos créditos e nas licenças.
  Não substitui o que o servidor confere: soma.
- **Esbarrão entre dois jogadores** ainda corrige (o jogo vê o outro ~0,1 s no passado, o servidor no presente).
- **`CorpoPrecisoNoTiro` reprovou uma vez** em 27/11 (lobo de frente: 1703 cm², o teto é 1380) e passou em todas as
  rodadas seguintes: intermitente, não investigado.
- **`testar_online.sh`: as duas conferências da economia reprovam** no Docker (o robô termina com 230 Presas e o teste
  espera 3000 ou mais para comprar um item de 1500): o saldo inicial da conta mudou e o teste não. Não foi rodado de
  novo depois do filtro de visão.
- **A ponta oeste da plataforma do norte da Estação** (x = −33) encosta noutra peça: por ali não se sobe.

## Corrida do humano (Shift, 26/11)

- **Os bots não correm**, e o bot humano anda 3,0 m/s (`Bot.Speed`), mais
  que o jogador desde que o andar caiu para 2,56. Baixar o `Bot.Speed`
  baixa também o lobo do bot (a velocidade dele é esse número × a classe).
- **As poses de correr em terceira pessoa**: veja na cena
  `src/scenes/debug/vitrine_corrida.tscn`. As medidas do gerador apontam
  o cotovelo direito do Barut aberto com a pistola (81° do "para baixo").
- **A coronhada em terceira pessoa** (nova em 26/11, cena
  `src/scenes/debug/vitrine_coronhada.tscn`): com os fuzis o gerador mede
  o ombro esquerdo torcido até 72–97° e o cotovelo direito a 93–134° do
  "para baixo" (acima do ombro na AK-74, na SCAR e na SVD): a arma
  atravessada a 90° na frente do rosto. Falta olhar de perto e, se
  preciso, conter o giro só na terceira pessoa.
- **Clipe novo de primeira pessoa feito por cinemática inversa**: confira a
  linha "na troca de animação a mão sai do caminho" que o `correr.py`
  imprime. O Godot mistura animações pelo giro de cada osso a partir do
  repouso; osso perto de 180° do repouso (o braço de cima esquerdo da
  pistola, 177°) atravessa a tela na troca se o clipe novo o girar.
- **O pulo correndo do humano avança 1,9 m** (eram 2,6): conferir nos mapas
  se algum vão que o humano pulava ficou fora de alcance.
- O `sprint_fwd.fbx` tem 15 MB (veio com a pele do X Bot); dá para trocar
  por um só com o esqueleto. O `Rifle Run.fbx` e o zip do tutorial na raiz
  do projeto não são usados pelo jogo e podem sair de lá.
- De lado o humano ainda patina (só há strafe andando). Em 11/12 o quadril do passo de lado foi girado para a frente e a diagonal deixou de puxar a corrida do Shift (o corpo parecia inclinado); o pé patinando continua, e só um clipe de corrida de lado resolve.

## Para o alpha (anotado em 25/11)

Estado: rede autoritativa em produção e testada com latência real (Jhon);
testes de movimento alinhados (Jhon). O que falta antes de abrir:

- **Rodar a bateria inteira** com o Godot .NET: `src/tools/testar.sh`,
  `testar_servidor.sh` e `testar_online.sh` (no modo autoritativo). As
  mudanças de 25/11 abaixo só foram compiladas, não jogadas.
- **Conferir o conjunto de armas numa partida online** com uma conta que
  tem uma arma comprada: ela não pode ser trocada nem gerar recusa no log
  (`HostedMatch.AllowedWeapon`). Publicar o servidor central e o de partida
  juntos; um só novo não conferem nada.
- **Commit limpo**: mais de 100 arquivos sem commit (arte apagada e
  modificada, `src/crash.txt` e a pasta `erros_espeical_lobo_e_mapa_cidade`
  soltos). Proposta: ajustes, servidor, lobos, limpeza do Sketchfab, docs.
- **Créditos escondidos** (`OptionsScreen.ShowCredits = false`): o botão
  fica escondido durante o alpha. **Religar quando liberar no beta e em
  produção**: o Oculus Audio Pack (CC BY) pede crédito visível no jogo
  publicado.
- **Voz da Eve**: a dor, a morte e a respiração usam a gravação
  masculina tocada mais aguda (`FemaleVoicePitch`); o Jhon aprovou o
  resultado da respiração (25/11). Se quiser, trocar dor e morte por
  gravações próprias.
- **Mudanças de 25/11 para o Jhon ver jogando**: ícone de perfil no
  resultado e no MVP, sem "Jogar de novo", minimapa só com inimigo à vista
  de um aliado (some em 3 s), barra de vida do inimigo a qualquer
  distância (cresce até 3,2×), morte sem autor no feed, voz de
  vitória/derrota junto do texto, no máximo 3 contas salvas no login.
- **Servidor autoritativo, o que ainda é do jogo**: a forma e a arma na mão
  (o servidor só confere o acerto contra elas) e a guarda do especial do
  lobo. (Os bots são do servidor desde 11/12, e o filtro de visão vale
  para todos: decisões 0019 e 0022.)
- **Segurança do servidor autoritativo, para depois do alpha** (anotado em
  25/11; aceito no alpha aberto). Ainda vêm do jogo: a forma (humano ou
  lobo), a arma na mão (o servidor só confere o acerto contra elas) e a
  guarda do especial do lobo (os bots, não mais: decisão 0022, 11/12).
  E o servidor manda **todos os corpos para todos**: wallhack (ver
  através da parede) é possível com um jogo adulterado. Ordem sugerida:
  1. **Não mandar inimigo fora de vista** (o servidor já tem o mapa e o
     histórico de poses para decidir quem cada um vê); é o que mais
     aparece num alpha aberto.
  2. **A forma e a arma na mão decididas pelo servidor**, a partir do
     comando de troca.
  3. ~~Os bots no servidor de partida, em vez da máquina do dono.~~ Feito em 11/12 (decisão 0022).
  Enquanto isso: acompanhar no painel os alertas de acerto recusado
  (`rejectedHits`, alerta a partir de 15 numa partida) e a ficha dos
  jogadores com suspeita (`Plausibility`).
- **Texto morto**: `textos.csv` ainda traz três textos de Presas/Fangs
  marcados "(não está mais no código)" (linhas 64, 73 e 91).
- **`docs/DESIGN.md`**: a curva de XP ("250·r^1,9") e o "150 XP por jogar"
  estão desatualizados em relação ao código (100·r de custo, 30 XP).

## Defeitos relatados (13/11/2026, jogando no Mac)

| Defeito | O que se sabe |
|---|---|
| **AR-15: recarga vazia** (16/11) | A recarga do AR-15 agora é a animação do Jhon (2,7 s, esticada para 2,3 s ou 2,9 s com o pente vazio). Falta uma "recarga vazia" própria (puxando o ferrolho): quando o Jhon animar, entra no `infima.py` como `recarga_vazia` e o jogo usa sozinho. |
| **Lobo do Meshy: licença e origem** (15/11) | O lobo vem do Meshy. No plano grátis a licença é CC BY 4.0 (com crédito, que já está em `Credits.cs`); nos pagos o uso comercial é do dono. Confirmar o plano em que foi gerado, e que o prompt ou imagem de referência não era arte do WolfTeam (regra de IP). Quase todas as animações já são do próprio Jhon (`lobo_anim.glb`); só a morte e a corrida na parede ainda são do Mixamo, adaptadas por código. |
| **Lobo: garrada só da cintura para cima** (15/11 à noite) | O rugido toca de corpo inteiro (o lobo para para rugir). A garrada continua da cintura para cima (o lobo anda enquanto bate): a pisada do clipe não aparece. |
| **Rugido do inimigo sem animação, online** (25/11: "a animação do lobo rugindo inimigo não consigo ver, somente os efeitos dela") | No roteiro autoritativo (`MovimentosOnline`) o servidor ruge inteiro, a marca chega ao boneco estável e o clipe toca até o fim: não se reproduziu com o inimigo sendo **jogador**. Os efeitos e o clipe saem da mesma marca no boneco (`WolfVisual.Howling`), então se o efeito aparece a marca chegou. Falta saber se o inimigo era um bot (o rugido do bot vem pelo `BotState`, não pelo estado do servidor) e, nesse caso, olhar o boneco do bot rugindo andando (o clipe é de corpo inteiro; o andar pode estar por cima). Um vídeo curto resolve. |
| **Lobo sai da parede no servidor** (25/11: ~30 "wall server: off the wall … client on the wall: True" em 30 min) | O pátio de teste com parede reta não diverge (0 estados diferentes, `MovimentosOnline`). Dois motivos de divergência saíram (o bot sem corpo no servidor e o aliado sólido lá, decisão 0017). Falta medir nas paredes de verdade dos mapas (quinas, peças de colisão do mapa do servidor contra as do jogo). |

## Pedido e ainda não feito

### Próximos (anotado em 27/11, "fazemos isso em outro momento")

- **Rugido do lobo AAA+**: melhorar o efeito do rugido (R).
- **Loja e perfil**: ajustar a visualização das duas telas, e o ícone do perfil.
- **A pistola d'água e o machado (11/12): estão no jogo; o que falta** (CHANGELOG).
  - **Licença da pistola d'água (bloqueia lançamento público):** a Super Soaker 50 veio em `source.zip` (na raiz; cópia em
    `src/assets/pacotes/reais/origem/`), sem autor nem licença — o `.fbx` só diz que foi exportado do Blender 2.80. É do
    Jhon dizer de onde veio; sem isso não tem linha em `Credits.cs`. O machado está resolvido: "Axe" de Yury Misiyuk
    (Sketchfab, CC BY 4.0), creditado.
  - **Falta validar jogando** (12/12: o machado — tamanho, pegada, machadadas de uma mão — e a recarga da pistola d'água
    — tira pela frente, bolso, bombadas — foram refeitos pelas fotos de fora que o Jhon mandou; depois de ele jogar, a
    segunda rodada — a mão fechando no tanque, o esguicho sutil, a machadada única de trás para a frente, a forte de duas
    mãos e a textura nova — e a terceira — a concha na ponta do tanque, o tanque novo derramando no chão, as três bombadas
    lineares, a machadada com pulso e antecipação, a forte pelo meio — foram conferidas em fotos da primeira pessoa, do
    Blender e da vitrine do jogo nos três personagens, não jogando; a quarta (12/12, de noite) — a recarga bombeada, um
    jato por bombada, a mão na alça, a corrida da pistola, os braços do machado dados pelo braço, o parado com o braço da
    faca, os cotovelos da forte afastados, os dois golpes mais rápidos — só na primeira pessoa, em fotos do Blender e por
    medida; a quinta (13/12) — a vista de fora das duas e os golpes do machado pegando antes — em fotos do Blender e da
    vitrine do jogo nos quatro personagens): os números (`AJUSTES.md` §7 e §8) são a primeira proposta; ninguém ouviu os sons (sintetizados, conferidos
    por medida); os 0,07 s até a machadada pegar e os 0,32 s da forte são palpite de sensação (`Arsenal.KnifeStats`).
  - **De fora, a coronhada da pistola d'água** (a da P9, de antes) dobra o pulso direito até 45–62° e o esquerdo, que fica
    livre, até 77° (Eve) e 100° (Barut) além do da primeira pessoa (`mao_manny_anim`, a medida de cada clipe): a mão
    esquerda cai do pulso. Na faixa das outras armas (veja "Pulsos que ainda passam de 40°").
  - O jato não molha ninguém: quem leva água não fica molhado, e a parede não fica marcada. Enfeite para depois, se o
    Jhon quiser.
- **As armas de 27/11 (UCP, SKS, Timberwolf, MP-153): estão no jogo; o que falta** (a UCP desde 28/11; as outras três
  desde 07/12 — CHANGELOG). Os arquivos de origem: `source.zip` (SKS) e `Archive 2.zip` (UCP, MP153, Timberwolf), na raiz;
  cópias em `src/assets/pacotes/reais/origem/` (fora do git).
  - **Licença (bloqueia lançamento público e commit das três):** a origem dos modelos da SKS, do Timberwolf e da MP-153
    ainda é do Jhon dizer (`PACOTES.md` §3; procurados no Sketchfab em 07/12, não achados). Sem isso não têm linha em
    `Credits.cs` nem em `audio/CREDITOS.md` — a regra do projeto é não entrar asset sem licença comercial e crédito.
  - **Falta validar jogando.** O Jhon jogou uma vez em 07/12 e pediu ajustes (feitos: CHANGELOG). Os números (`AJUSTES.md` §7) são a primeira proposta: o Timberwolf mata com um tiro
    no corpo; a MP-153 mata de perto com um disparo se sete dos oito chumbos pegam. Os testes de validação do `ARSENAL.md`
    (duelos, lobo no corredor) não foram refeitos com elas.
  - **As peles** (ouro e mais uma de cada: 6 para as três; a UCP não leva): depois das armas de base (Jhon, 28/11). O
    estilo `ouro` é do AR-15: fazer um genérico sobre `por_peca`.
  - **Polimento de animação, visto nas imagens:** a coronhada da SVD (arma de antes) passa o braço direito a 2,7 cm do
    olho, como passava nas três novas antes do `coronhada.EXTRA` (07/12): falta a linha dela, se o Jhon quiser; no ciclo do Timberwolf o pulso direito torce até 95° e
    o cotovelo fecha até 156° (`juntas.py`: a régua das armas aprovadas vai a 33° e 142°; o antebraço já vem de baixo,
    `FERROLHO_ROLO` 120°, e não por cima da coronha) — isto na primeira pessoa; visto de fora foi resolvido em 08/12 (a mão gira na bola até o antebraço vir do cotovelo natural); o polegar esquerdo da SKS encosta no guarda-mão; a
    mão no cartucho da MP-153 é uma pose desenhada (os dedos meio fechados, o polegar atrás do culote), sem ajuste
    dedo a dedo na malha; vazia, o primeiro cartucho devia ir
    pela janela de ejeção (ARSENAL.md) e hoje vai por baixo, como os outros; **na primeira pessoa da recarga da MP-153 o
    punho esquerdo dobra muito para dois lados (88° medidos de manhã em 08/12; a mão de agora tem o mesmo jeito)** (a borda da tela esconde; a causa é a barriga da arma virada para a
    esquerda: com o polegar para a frente os dedos apontam para baixo e o antebraço devia vir de cima — a terceira pessoa
    contorna girando a mão, 08/12; o conserto de verdade é outra pose de carregar); na MP-153 os três dedos de baixo da
    mão direita fecham em punho por dentro da madeira (não se vê na primeira pessoa; de fora, de perto, sim); a
    coronhada do Timberwolf vista de fora dobra o punho direito 88° (a da SVD aprovada, 82°). `juntas.py <id>` (as articulações contra as armas
    aprovadas) foi rodado na SKS e no Timberwolf (o que sai da régua é o gesto da mão direita na alavanca; os dedos da
    mão direita parada são os mesmos da M4A4, osso por osso); na MP-153 ele para por não achar o clipe `recarga`.
  - **MP-153, terceira pessoa:** o indicador direito fica estendido ao longo da caixa, fora do gatilho (11/12: com as
    juntas de um dedo ele não chega ao gatilho — o pescoço da coronha é curto para a mão com a fileira dos nós em pé;
    entra 4 mm na arma, eram 17); na recarga, o cotovelo esquerdo do Barut estala num quadro (`recarga_um`, quadro 7);
    o indicador esquerdo na telha entra até 7 mm (corrigi-lo esticava o dedo na primeira pessoa, aprovada); o cotovelo
    direito fica a 62° do "para baixo" parado e a 95° na corrida.
  - **SKS e Timberwolf, terceira pessoa (11/12):** na recarga o cotovelo esquerdo vai a 139–140° e o pulso esquerdo
    dobra até 57° (a mão indo ao carregador na cintura), e o dedo que segura o carregador sai 13,7 mm de onde a
    primeira pessoa o põe (a pose de lá não é de dedo); na coronhada o pulso direito dobra 58–65° (o do AR-15, 83°) e
    no Timberwolf o cotovelo direito sobe a 142°. **A primeira pessoa da SKS mudou** (a mão esquerda girada 30° no
    cabo): falta o Jhon ver.
  - **As armas antigas** (AK-74, AR-15, M4A4, SCAR, SVD, pistolas, faca, granada) têm os mesmos dedos de juntas
    dobradas de lado (medido: 3 a 11 juntas por arma; `juntas_dos_dedos.py <personagem>` lista) e, na Eve Winter, o
    cotovelo escolhido pelo corpo da Eve. O conserto já está na ferramenta: basta regerar (`mao_manny_anim.py`, e a
    coronhada a 60 quadros por segundo com `FPS_CLIPES=60 SO_CLIPES=coronhada JUNTAR=1`). Não foi feito: o Jhon
    pediu só as novas.
  - **Malha da MP-153:** 2,5 mil triângulos (a coronha e a caixa são facetadas); a textura de 08/12 dá o detalhe
    (zigrinado, veio, gravação), mas a silhueta de perto segue de poucos polígonos. Trocar o modelo pede outro arquivo.
  - **O braço direito da MP-153 fora da tela** foi medido clipe a clipe (nenhum ponto da pele em quadro); falta ver
    jogando, com o balanço que o jogo soma por cima (andar, pular, virar a câmera).
  - **Sons provisórios** (feitos do AR-15): sem gravação delas. A escopeta usa o "cartucho" comum a cada um que entra;
    falta o estalo do ferrolho fechando quando entra o primeiro com a arma vazia.
  - **Bots:** não escolhem as três (usam o conjunto deles); o Timberwolf sem mirar tem 5° de dispersão.
  - **Servidor:** os três itens entram na loja online só depois de um deploy (a semente grava item novo ao subir).
- **Teste proposto (decisão 0020), esperando o sim do Jhon**: no servidor, "o painel muda o nível: XP no começo do nível, auditoria, recusa sem motivo e fora de 1–3000, e o aviso `conta` chega à conexão do saguão do jogador" (crescer o `PanelTests` existente).

### Armas, lobos e site (anotado em 24/11)

| Pedido | O que se sabe |
|---|---|
| **Pistola padrão: Desert Eagle → G17** | A pistola de quem começa vira a Glock 17. A primeira pessoa da pistola já usa referências da Glock e da P9 (`src/tools/armas/conjuntos.py`, `RefPistola`); falta o modelo, a ficha (`armas.json`, `bracos.json`), a terceira pessoa (Eve e Barut) e trocar o padrão do conjunto. |
| **Polir os lobos** | **Feito em 25/11** (modelo novo do Meshy nos dois times, olhos de luz, rabo com física; veja o CHANGELOG). Falta o Jhon ver jogando. Se quiser um corpo diferente para o Barut, é gerar outro modelo no Meshy e passar pelo `src/tools/lobo`. |
| **Medidas reais das armas** | Pegar o tamanho real de cada arma e aplicar na primeira e na terceira pessoa (hoje cada uma foi ajustada no olho). |
| **Som da pistola** | Os tiros da pistola estão simples demais. |
| **Distância dos tiros, mirando e sem mirar** | Rever o alcance e a queda do dano (e a dispersão) com e sem a mira. |
| **Granadas e a 8 Bit no site** | Aparecem erradas no site; arrumar (a foto da 8 Bit foi refeita em 24/11, `src/assets/ui/armas/ar15_8bit.png`). |

### Retrato, moldura e fundo (anotado em 21/11)

- ~~Fotos de perfil de verdade~~ (feito 21/11: 20 ícones pintados,
  `src/assets/ui/avatares/`). Falta: 10 deles estão em 256 px (o Figma limitou
  as exportações); trocar pelos de 1024 px do arquivo "WolfLeague — ícones
  de jogador" no Figma.
- **Na partida, o retrato é o personagem** (feito em parte, 21/11: o Tab e
  o HUD mostram `src/assets/personagens/<nome>/retrato.png`, Eve ou Barut).
  Falta: o retrato do lobo na forma lobo (troca junto com a
  transformação) e, para os outros jogadores online, o personagem que
  escolheram: hoje a escalação não leva o personagem (veja "Personagem
  online" abaixo), então eles aparecem com o do time (Eve no azul, Barut
  no laranja), o mesmo modelo que se vê na partida.
- **TAB: a moldura do nível vira o cartão inteiro.** Cada jogador ganha
  uma moldura retangular, no cartão todo, de acordo com o nível; o retrato
  do centro fica só a imagem, sem a moldura hexagonal. A moldura
  retangular fica mais robusta conforme o nível (como as de perfil: metal
  e estágio), mas sem folhas nem louros. Hoje: `TabBoard`, cartões de
  204 px com o `RankBadge` (foto + borda + placa) no centro. A imagem do
  centro é o retrato do personagem, como no HUD (Jhon, 21/11).
- **Fundos do cartão, na loja.** O interior da moldura retangular pode ser
  personalizado com fundos comprados na loja. Tipo de item novo (como as
  fotos: catálogo, regra no servidor de que é dele, escolha mandada ao
  saguão e na escalação, para os outros verem).

### Nome do WP, classes de lobo, Discord e site (anotado em 21/11)

- **Revisar o servidor do Discord e o site.** O Discord sai de
  `src/tools/discord/montar.py` + `servidor.json` (cargos, canais, regras,
  "como jogar", convite): conferir textos, canais e permissões depois de
  montado, e o link de download (aponta para as Releases do GitHub; se o
  repositório for privado, os testadores não baixam).
- **Mais classes de lobo, no servidor, com thumbs.** Hoje são duas, Bruto
  e Ligeiro (`src/resources/breeds/*.tres`), já no catálogo como tipo `breed`
  (`exportar_dados.py` leva para o servidor e o painel). Criar as classes
  novas (atributos no `.tres`, item no `Catalog.cs`, preço), regenerar o
  `jogo.json` para o servidor conhecê-las, e fazer uma thumb de verdade
  para cada uma — hoje a arte da classe na loja, no inventário e no
  conjunto é desenhada em código (`WeaponArt.WolfHead`, a silhueta do
  lobo num escudo).

### Para depois (anotado em 19/11)

- **Moldura do personagem no HUD pela patente.** A moldura do retrato
  (embaixo à esquerda, ao lado da barra de vida) evolui com a patente:
  mais robusta a cada patente, com a patente escrita no centro de baixo.
- **Câmera de abate e jogada da partida — de volta.** Removidas por
  inteiro em 19/11 (`ReplayTape`, `PlayOfTheGame` e a fase de replay da
  `KillCam` saíram; a partida não é gravada). Hoje, morto: a câmera fica
  onde se morreu (27/11), com a tela de um aliado a um clique. Para voltar, fazer do jeito do Overwatch: o
  servidor guarda os últimos segundos do estado de todos e o cliente
  remonta a cena com os modelos de verdade.
- **Tradução revisada por nativo.** Inglês e espanhol estão preenchidos em
  `src/assets/i18n/textos.csv` (946 textos); falta alguém nativo passar o olho
  nos nomes (Presas = Fangs/Colmillos, Sangue = Blood/Sangre, patentes).

Lista do Jhon (13/11/2026), agrupada. "Hoje" diz o que já existe.

### Arte própria

- **Animações próprias das mãos.** Hoje: as do Sketchfab (CC BY) nas
  armas de fogo, as de código na faca e na granada.
- **Modelos próprios de armas.** Hoje: Sketchfab nas armas de fogo,
  código na faca e na granada.
- **Modelos próprios de humano e de lobo.** Hoje: Mixamo.
- **Personagem online: a escalação não leva o personagem** (conferido em
  25/11). Hoje não aparece: cada time tem um personagem só (Eve no azul,
  Barut no laranja), e o padrão do time é o que se escolhe. Quando entrar
  um terceiro personagem, ou um que sirva nos dois times, os outros vão
  ver o padrão do time no lugar dele: a escalação do servidor
  (`OnlineMatch.Seat`) não leva o personagem, e o boneco nasce com o
  modelo do time. Precisa: o personagem na sala (servidor) e o boneco
  montar com ele.
- **Preço dos personagens.** Hoje todo personagem vem com o perfil
  (`Starter`). Personagem com vida a mais seria vantagem de quem o
  escolhe; ter preço (em Presas, nunca em Sangue) é decisão de economia.
- **Logotipo do jogo.** Hoje: só o nome escrito na fonte do menu.
- **Imagens das patentes melhores.** Hoje: insígnias desenhadas por
  código (`RankBadge`).
- **Dublagem dos personagens, em inglês** (pedido em 17/11): falas de
  combate, dor, morte, transformação e uivo. Hoje: nenhuma voz de
  personagem. Decidir a origem (dublador, voz sintética) e conferir a
  licença de uso comercial e de voz antes de gravar; e ligar à
  internacionalização (a dublagem fica em inglês, o texto muda de idioma).
- **Lootbox em 3D, com animação de abrir.**

### Combate e visual

- **Mirar pela alça da arma (ADS de verdade).** Hoje o botão direito dá
  zoom com mira circular (13/11). Mirar pela arma foi tentado e ficou
  ruim: pede animação própria de mirar em cada conjunto dos braços.
  Luneta de verdade para uma arma de precisão, também.
- **Animação de quadrúpede e de ataques do lobo melhores.**
- **Sombreamento melhor nos mapas, levando em conta o personagem**
  (sombra do personagem e luz do mapa sobre ele).
- **Qualidade de textura baixa, média e alta** nas opções. Sombra,
  oclusão, reflexo e suavização já têm opção (Opções → Vídeo, 13/11);
  falta a resolução das texturas e a distância de desenho.
- **Áudios e sons de nível profissional** (17/11): armas, passos, lobo, ambiente, menu.
- **Efeitos visuais (GFX) em geral** (17/11): o que já existe está em
  `docs/EFEITOS.md`; faltam os do lobo (fumaça, ar, feixes nas garras,
  brilho) e os de tiro, sangue e impacto listados acima.
- **Sobras do salto carregado.** Com o especial no Q, a carga andando
  (`Charge_Walk`), o anel de mira no chão (`PounceAim`) e
  `PounceChargeHold` não têm mais como acontecer para o jogador. Tirar,
  ou guardar para outro golpe.
- **Bots: o que ainda falta.** Espalhar de verdade (o aliado mais próximo
  segue a uns 8 m em média: nascem juntos e convergem para a mesma
  briga), usar escada e passarela de propósito, recuar em grupo, e um
  papel por bot (atirador de longe, flanco, linha de frente) em vez de
  só gostos sorteados.
- **Falas das sequências (pedido do Jhon, 17/11) — falta gravar.** O
  feed, os ícones e as chamadas de DOUBLE/TRIPLE/… KILL, TEAM KILL e
  VINGANÇA estão prontos (`KillStory`, `KillBanner`), e o jogo já toca a
  fala se o arquivo existir: `src/assets/audio/voz_double_kill.wav`,
  `voz_triple_kill`, `voz_quadra_kill`, `voz_penta_kill`,
  `voz_hexa_kill`, `voz_hepta_kill`, `voz_octa_kill`, `voz_team_kill`,
  `voz_vinganca`. Falta a voz: gravar, comprar ou gerar (uma tentativa
  de gerar com voz sintética em 17/11 foi barrada pelo ambiente). Desde
  18/11 toda sequência toca um "multi kill" genérico (`voz_multi_kill`).
  Onde buscar as falas certas, e a **música do menu** (hoje é só um
  ambiente de floresta): `docs/AUDIO.md`.
- **HUD, fontes e menu melhores — prioridade** (Jhon pediu foco nisso em 17/11).
  Primeira passada no HUD de combate feita em 17/11 (vidro, facetado,
  números inclinados, vida em gomos — `docs/UI.md`) e nos menus (fundo do
  mapa borrado, painéis de vidro, facetado, botões inclinados). Falta
  conferir na tela e acertar tela por tela (loja, inventário, salas).

### Mapas e modos

- **Mais mapas.**
- **Colisões dos objetos do mapa Neon** (anotado em 21/11): resolver as
  colisões dos objetos do mapa. Junto, a revisão pedida em 20/11 para
  todos os mapas, que ficou parada: nenhuma colisão maior que o objeto
  que se vê (o teste que varre as caixas de colisão contra o desenho está
  pronto fora do repositório, `CollisionFitTests.cs`; na Cidade apontou
  41 caixas, a maioria grades, lixeiras e barras de poste e árvore, ainda
  a conferir em foto).
- **Campo de treinamento** (pedido em 17/11): lugar para treinar mira,
  recuo, salto do lobo e movimento sem partida valendo. Hoje: a tela
  "Treino com bots" foi removida em 17/11 e só resta a cena de treino
  interna dos testes.
- **Jogo rápido: buscar partida automaticamente** (pedido em 17/11): um
  botão que põe o jogador numa partida aberta (ou cria uma) sem passar
  pela lista de salas, equilibrando times e patente. Pede fila e
  pareamento no servidor.
- **Modo espectador pela sala** (pedido em 17/11). Morto, a câmera fica
  onde se morreu, e um clique leva à primeira pessoa de um aliado, com o
  HUD dele (`KillCam`; a vista de cima e a câmera livre saíram em 27/11:
  "tire o modo espectador flutuante... usuários não irão ver para fora do
  mapa" — o espectador da sala, se voltar a ter câmera livre, precisa
  dela presa por dentro do mapa). Mas a caixa "Espectador" da
  sala só guarda a escolha: nada no jogo nem no servidor a lê. A fazer:
  botão "Assistir" na lista de salas (o espectador não ocupa vaga nos
  times e fica numa faixa à parte na sala); na partida, sem corpo e fora
  do placar, com três câmeras — seguir um jogador (trocando com clique
  e Q/E), câmera livre e vista de cima; entrar com a partida em
  andamento; sem conversar com quem joga durante a partida (ele vê os
  dois times). No servidor: a lista de espectadores da sala, mandar a
  eles o estado de todos sem aceitar comando, e recusar ação de
  espectador.
- **Modo bomba**, com mapas feitos para ele (áreas de plantio, ataque e
  defesa, rodadas). Hoje só existe Equipe (mata-mata por time).

### Personagens, loja e economia

- **Recompensa de testador do alpha** (prometido no site do alpha, 21/11):
  quem jogou o alpha ganha armas e itens exclusivos no lançamento, que não
  vão para a loja. A fazer: criar essas armas e itens; guardar no
  servidor quem foi testador (conta que jogou partida no alpha, ou o
  cargo de testador do Discord) de um jeito que sobreviva se as contas
  do alpha forem zeradas; e entregar na conta no lançamento. O site
  também diz que o progresso do alpha pode ser zerado, mas a recompensa
  não depende disso.
- **Comprar personagens novos e jogar com eles** — loja, inventário e
  partida (primeira e terceira pessoa, e na rede).
- **Cada personagem com o seu próprio lobo — e o lobo muda a raça**
  (decidido pelo Jhon, 13/11): estatísticas e golpes de cada raça.
  Cuidado com a regra de design 1 (um eixo de troca por classe) e com a
  3 (nenhuma vantagem permanente): cada raça nova troca uma coisa por
  outra, não é melhor que as outras.
- **Lobo com poderes** (pedido em 17/11): poderes ativos de cada lobo,
  além das garras e do salto, com o brilho de poder que você pediu em
  16/11. Liga ao "cada personagem com o seu lobo". Cada poder troca uma
  coisa por outra (regra 1) e não pode ser vantagem comprada (regra 3).
- **Habilidade suprema** (pedido em 17/11): uma habilidade forte que
  carrega durante a partida (por abates, dano ou tempo) e se usa uma vez
  por vida. A definir: uma para o humano, uma para o lobo, ou uma por
  personagem; quanto carrega; o que a cancela. O servidor decide o uso
  (como o resto da Fase 2), e ela precisa de efeito e som próprios para o
  adversário ver que veio.
- **Revisar o funcionamento da loja e do inventário** (pedido em 17/11):
  conferir compra, duração e vencimento do item, equipar e desequipar,
  limite de melhorias de lobo, o que o inventário mostra para cada categoria e o
  que chega à partida (e à rede). Hoje o perfil mora no arquivo do jogador,
  que se edita à mão (ver "Perfil, inventário e moedas no servidor").
- **Armaduras em personagens e lobos, dando mais vida** (decidido pelo
  Jhon, 13/11). Entra no `docs/ARSENAL.md` e nos testes de equilíbrio.
  Proposta para não virar "paga para ganhar": a armadura se compra com
  **Presas** (moeda de jogar), nunca com Sangue; o bônus é pequeno e com
  teto (como as melhorias de lobo de hoje); e, se der vida, tira alguma outra
  coisa (velocidade, por exemplo) — regra 1.
- **Cash: dinheiro que o jogador paga** (17/11: o sistema de pagamento
  entra na lista de prioridades). Hoje o desenho já prevê o
  Sangue (moeda paga que nunca compra poder — `Catalog.cs`), mas não há
  compra. Falta: loja de Sangue, pagamento (Pix, cartão), saldo no
  servidor, recibo, estorno.
- **Lootboxes**, com animação e modelo 3D. **Atenção legal:** o ECA
  Digital (Lei 15.211/2025) proíbe caixas de recompensa em jogos voltados
  a crianças e adolescentes ou de acesso provável por eles, e o governo
  já cobra verificação de idade de quem as mantém. Antes de fazer, falar
  com advogado e decidir: classificação etária, verificação de idade, ou
  trocar por recompensa sem sorteio pago.
- **Recompensa diária definida no servidor**: armas, WP, lootboxes etc.
- **Desafios inseridos pelo servidor.** Hoje as missões existem, mas são
  fixas no jogo (`Missions.cs`): passam a vir do servidor.

### Contas e cliente

- **Sistema de contas.** Hoje: criar conta e entrar já existem, na
  primeira tela do jogo (`LoginScreen`, 20/11). Falta: e-mail,
  confirmação, recuperar senha, trocar senha, apagar conta (LGPD).
- ~~**O login fica na primeira tela do próprio jogo**~~ (decidido pelo
  Jhon, 13/11; feito em 20/11): o jogo abre no login, com as contas
  salvas para clicar (salvo não entra sozinho), entrar e criar conta. O
  "Recomeçar perfil" das opções saiu. O treino com bots segue sem conta,
  num botão discreto embaixo do login.
- ~~**Launcher externo, estilo Battle.net**~~ (pedido em 17/11; feito em
  27/11: o cliente de instalação, `cliente/`, decisão 0021). O que dele
  ficou por fazer está logo abaixo, em "Cliente de instalação".
- **Perfil, inventário e moedas no servidor** (hoje ficam no arquivo do
  jogador — dá para editar à mão).
- **Uma instância só do jogo por máquina** (anotado em 22/11, para
  definir depois). Hoje dá para abrir quantos jogos quiser (`open -n` no
  Mac, o .exe de novo no Windows), e o `-- --perfil=b` (22/11) existe
  justamente para testar o multijogador com duas janelas, cada uma com a
  sua conta. Para os jogadores, a ideia é travar em uma: o segundo jogo
  avisa que já há um aberto (e traz o primeiro para a frente) e fecha.
  Decidir: se o `--perfil=` (ou o editor) continua liberando mais de uma
  para teste, e como travar (arquivo trancado na pasta do jogador, ou
  mutex com nome no Windows e trava de arquivo no Mac).

### Alcance: idioma e acessibilidade (pedido em 17/11)

- **Internacionalização.** Hoje: os 946 textos de tela estão em
  `src/assets/i18n/textos.csv` (gerado por `src/tools/i18n/extrair.py`), com
  português, inglês e espanhol, e o idioma se escolhe nas Opções. Falta:
  revisão de nativo, conferir texto que cresce e estoura botão em inglês e
  espanhol, formato de número e data, as falas do rádio, e a tradução das
  telas em HTML (plano do `GUIA_UI_HTML_CEF.md`) quando existirem.
- **Editar controles e teclas** (pedido em 17/11). Hoje: as teclas moram
  no código (`InputSetup`) e a tabela de Opções (`ControlsTable`) só as
  mostra, não deixa mudar. A fazer: tela de Opções → Controles para
  remapear cada ação (teclado e botões do mouse), avisar de conflito,
  restaurar o padrão, guardar no arquivo de opções do jogador, e a tabela
  passar a ler as teclas de verdade em vez de uma lista escrita à mão.
  Sensibilidade e inversão do mouse entram aqui.
- **Acessibilidade.** Hoje: nenhuma opção feita para isso (o que já existe
  em Opções → Controles não foi conferido para esta lista). Candidatos:
  - **Daltonismo.** A vida do aliado verde e do inimigo vermelho (decidida
    em 17/11) é justamente o par que mais se confunde: precisa de um sinal
    além da cor (forma, ícone, marca) ou de uma paleta alternativa nas
    Opções.
  - Tamanho da fonte e da interface; contraste e cor da mira.
  - **Som como informação** (`DESIGN.md`): aviso visual de direção para
    passos, tiro e uivo, para quem não ouve bem; legendas nos sons
    importantes.
  - Reduzir tremor e balanço da câmera.
  - Alternar em vez de segurar (agachar, mirar); o remapeamento é o
    item acima.

### Jogo rápido (27/11): o que ficou por fazer

- **Jogar uma partida pela fila** com oito contas (ou com o `testar_online.sh` adaptado): a busca, a faixa, o carregamento e a volta ao início no fim foram vistos só em código e nos testes do servidor.
- **A tela da sala de quem volta de uma partida de fila** ("voltar à sala" no menu da partida) mostra os botões de trocar time e de regras, que o servidor recusa (`sala_da_fila`). Esconder na `RoomScreen` quando `LobbyLink.InQuickRoom`.
- **Procurar de novo no fim da partida**: a tela do resultado não tem o botão; hoje volta-se ao início e clica-se em JOGAR.
- **Punição por largar**: largar leva derrota na nota, e só. Fila bloqueada por alguns minutos para quem larga seguido é o comum.
- **Mostrar a nota?** Está escondida (nem o jogo nem o painel mostram). Decidir se o painel mostra (ajuda o suporte) e se vira divisão visível (Bronze, Prata…) para o jogador.
- **Região**: um servidor só, sem ping no pareamento.
- **Fila vazia**: com quase ninguém, depois de 75 s sai 1 contra 1, e com ninguém não sai nada. Completar com bots é uma opção.
- **Textos novos fora do `textos.csv`.**

### Cliente de instalação (27/11): o que ficou por fazer

O cliente está escrito e foi conferido num Mac, sem janela
(`cliente/LEIA-ME.md`, "O que foi conferido e o que não foi"). Falta:

- **Rodar no Windows.** Ninguém abriu o cliente num Windows: a janela, a
  bandeja, o "abrir junto com o Windows", a atualização do próprio cliente
  com o executável aberto (a troca de nome do `.exe`).
- **O instalador do cliente** (`instalador/cliente.nsi`) nunca foi
  compilado (não havia `makensis` na máquina): instalar, atualizar por
  cima, tirar a entrada do instalador antigo de "Aplicativos",
  desinstalar com e sem os arquivos do jogo.
- **O primeiro lançamento pelo R2.** Os jobs `lancador`, `lancador-mac` e
  `distribuir` do `lancamento.yml` foram validados (YAML), não executados.
  No balde: ligar o acesso público (ou um domínio próprio, que é o que a
  Cloudflare recomenda para produção) e, se o site for ler o
  `latest.json` pelo navegador, a regra de CORS com o domínio do site.
- **Trocar o link do site** para
  `<endereço público do balde>/WolfLeague-Launcher-Setup.exe` (e os dois
  `.dmg`) depois do primeiro lançamento conferido. O instalador do jogo
  inteiro (`windows.nsi`) e o `.zip` continuam saindo na Release até lá;
  depois dá para tirá-los do pipeline.
- **O servidor não recusa jogo velho.** O cliente atualiza, mas quem abre
  o jogo direto (ou não deixou atualizar) entra com a versão que tiver.
  Falta a versão mínima no servidor (uma configuração do painel) e o jogo
  dizer "atualize pelo cliente".
- **Assinar o manifesto.** Hoje quem confia é o HTTPS do balde: quem
  tomar o balde troca o jogo de todo mundo. Uma chave do pipeline assina,
  e o cliente (com a chave pública dentro) confere antes de baixar.
- **Assinatura de código.** Sem certificado, o Windows avisa e o Mac
  bloqueia na primeira vez (agora uma vez só, no cliente, e não a cada
  versão do jogo). Certificado de assinatura no Windows; conta de
  desenvolvedor e notarização no Mac.
- **Mac num arquivo só.** Hoje saem dois `.dmg` do cliente (Apple Silicon
  e Intel). Um universal pede juntar os dois programas arquivo a arquivo.
- **Só em português.** O jogo tem inglês e espanhol; o cliente, não.
- **A foto de perfil no cliente.** Os amigos aparecem com a inicial do
  nome: o cliente não tem as fotos do jogo.
- ~~**Notícias no cliente.**~~ Feito em 11/12: a aba Novidades mostra as
  notícias do painel (as da tela inicial do jogo) e, embaixo, as notas da
  versão. Falta ver contra o servidor de pé (só foi fotografada com
  notícias de mentira).
- **Velocidade numa rede de verdade.** Medido só no disco e num servidor
  de teste na própria máquina; o download é um pedido por vez (trechos de
  até 32 MB). Se o R2 ficar aquém da banda do jogador, baixar dois ou três
  trechos ao mesmo tempo.
- **Uma instalação adotada guarda arquivo que saiu do jogo** (uma DLL da
  versão antiga): o cliente só apaga o que ele instalou. Não atrapalha.

### Amigos, grupo e duas etapas (27/11): o que ficou por fazer

- **Jogar em grupo de verdade.** As regras do grupo foram conferidas no
  servidor (um rascunho de teste, fora da bancada) e o painel social
  compila; ninguém formou um grupo com duas contas no jogo e entrou numa
  sala.
- **O grupo na tela da sala.** Quem é do seu grupo não tem marca na sala
  (`RoomScreen`), e o botão de trocar de time de quem não lidera só avisa
  depois do clique ("quem troca de time é o líder").
- **Com a partida em curso o grupo pode se dividir**: cada um entra por
  onde o equilíbrio dos times deixar (um time não fica com dois a mais).
  Decidir se o grupo fura essa regra ou espera a próxima partida.
- **Jogo rápido com grupo** escolhe pela lista de salas só as que têm
  lugar para todos; se o servidor recusar (não cabem do mesmo lado), a
  busca termina com o aviso em vez de tentar a próxima sala.
- **Tirar as duas etapas pelo painel**: a rota existe
  (`POST /admin/v1/players/{id}/2fa/reset`, permissão de moderação, com
  auditoria); falta o botão na ficha do jogador.
- **Códigos de reserva.** Quem perde o celular depende do suporte. O
  comum é dar dez códigos de uso único ao ligar.
- **Mostrar no perfil do jogo** se a conta tem as duas etapas
  (`twoFactor` vem no perfil) e ligar por lá; hoje só pelo cliente.
- **A tag no jogo aparece no painel social e no perfil**; na sala e no
  placar, só o nome. Adicionar alguém da sala ou do fim da partida com um
  clique (sem digitar a tag) ainda não existe.
- **Textos novos fora do `textos.csv`** (grupo, tag): em inglês e
  espanhol aparecem em português, como os do painel social.

### Menus novos (27/11): o que ficou por fazer

- **Jogar pelos menus novos.** As telas foram conferidas em foto; ninguém
  fez o caminho login → início → salas → sala → partida → volta jogando.
- **Treinamento trancado** (`PlayScreen.TrainingOpen`), a pedido. O jogo
  rápido abriu em 27/11, com fila no servidor (seção "Jogo rápido" acima).
- **Painel social contra o servidor de verdade**: só foi visto com amigos
  de mentira (`--amigos-de-mentira`); falta pedir, aceitar e convidar com
  duas contas.
- **Notícias de ponta a ponta**: publicar no painel e ver chegar no jogo
  e no cliente de instalação. Desde 11/12 há imagem própria por notícia
  (envio pelo painel, `POST /admin/v1/images`) e link; não foi testado com
  o servidor de pé, só compilado e fotografado.
- **Tela de carregamento nova** não foi fotografada (o atalho
  `--tela=carregando` entra na partida antes da foto).
- **Textos novos fora do `textos.csv`**: em inglês e espanhol aparecem em
  português. O `src/tools/i18n/extrair.py` ainda procura `assets/` e
  `scripts/` na raiz (são de antes da pasta `src/`).
- **Tela estreita (4:3)**: as abas do header encostam nas moedas; foi
  desenhado para 16:9 e 16:10.

### Social e salas (pedido em 17/11)

- **Amigos, convite para a sala, tag e grupo**: entraram em 27/11 (painel
  social na moldura do lobby; veja o `CHANGELOG.md`). Falta o teste com
  duas contas (acima).
- **Sala pública e privada.** Hoje: a sala aceita senha na criação
  (`Room.cs`), mas não há o conceito de pública ou privada: a lista mostra
  tudo. A fazer: privada fora da lista, só por convite ou código.
- **Reportar usuário** (pedido em 17/11): denunciar um jogador pelo placar,
  pelo fim da partida, pelo chat e pelo perfil, com motivo (trapaça,
  ofensa, nome impróprio, outro) e um campo de texto. O servidor guarda a
  denúncia com o contexto (sala, partida, últimas mensagens) e ela chega
  ao painel administrativo; quem denuncia recebe a resposta. Cuidar de
  denúncia falsa em massa. Liga ao chat de voz (silenciar e denunciar) e
  à moderação.

### Comunicação na partida

- **Chat dentro da partida**: para o time e para todos, com o nome e a
  cor do time, por cima do jogo sem tirar o controle. O saguão já tem
  chat (`LobbyLink`); falta na partida, pelo servidor de partida.
- **Rádio**: chamadas prontas para o time ("Preciso de ajuda", "Lobo
  vindo", "Recuar", "Entendido"…), num menu rápido de teclas, com a voz
  gravada e a frase no chat do time. Marca no mapa onde quem chamou está.

- **Chat de voz** (pedido em 17/11): por time e na sala, com apertar para
  falar, silenciar e denunciar jogador. Pede um serviço de voz em tempo
  real (WebRTC) e moderação; as duas coisas entram junto com a
  verificação de idade, já que há menores no público provável.

### Ranking

- **Revisar as patentes** (pedido em 17/11): nomes, quantidade e
  imagens. A curva dos ~8 anos e o XP por partida menor já entraram
  (17/11, `Ranks.cs`, `Rewards.cs`).

### Servidor e produção

- **Anti-trapaça** — hoje a vida e o acerto moram na máquina de cada
  jogador (`docs/decisoes/0008`). Passo um: vida e acerto no servidor de
  partida; depois, conferir velocidade e linha de tiro no servidor.
- **Subir em produção, na região do Brasil** (São Paulo), com domínio,
  HTTPS, banco gerenciado com backup, e servidores de partida perto dos
  jogadores.
- **Aguentar muitos jogadores ao mesmo tempo**: teste de carga (contas,
  saguão, partidas simultâneas), vários servidores de partida subindo
  sozinhos conforme a fila, saguão em mais de uma máquina (hoje as salas
  ficam na memória de um processo só), monitoramento.

- **Painel administrativo (backoffice)** (pedido em 17/11): contas,
  banimento e moderação, denúncias, salas e partidas ao vivo, saldo e
  compras, missões e recompensas diárias, versão mínima do cliente.
  Precisa de login próprio e registro de quem fez o quê.
- **Testar com 8 jogadores de verdade** (pedido em 17/11): uma partida com
  oito pessoas, não bots, com latência real. Hoje: só dois jogos sem tela
  na mesma máquina; o teste de carga está em `src/tools/testar_carga.sh`.
- **Windows: testar o iniciador com o jogo de verdade e medir os
  requisitos** (21/11). O iniciador (`instalador/iniciador.nsi`) foi testado
  no Wine e é testado no Windows do GitHub com um jogo de mentira; falta
  abrir a Release num PC com Vulkan, num só com DirectX 11 (cai na
  compatibilidade) e no Parallels. Os requisitos do instalador e do site
  (Windows 10/11 de 64 bits, 8 GB) são estimativa: medir memória, FPS e
  placa mínima de verdade, no Forward+ e na compatibilidade, e conferir
  se o visual da compatibilidade está aceitável (sem os efeitos do Forward+).
- **Links de download das releases no Discord, automático** (pedido em
  21/11): quando o CI de lançamento (`.github/workflows/lancamento.yml`,
  tag `v*`) publica a Release do GitHub, postar no canal de download do
  Discord a versão, as novidades e os links da Release
  (`WolfLeague-Setup-<versão>.exe`, o `.zip` portátil do Windows e o
  `.dmg` do Mac), por um webhook do canal guardado como segredo no GitHub.

## Pendências técnicas conhecidas

### Restos do trabalho de 27/11 (escadas, passos, pé, corpo morto, água)

- **O pé do humano na corrida comum** ainda entra 1,0 a 1,2 cm no chão por um instante, **entre dois quadros do clipe** (nos quadros a sola fica no chão; andando, de lado e na corrida do Shift sobra menos de 0,7 cm). O ajuste de perna (`AnimationKit.ReachFloor`) vale nos clipes de pé desde 27/11. Se incomodar: conferir a sola também no meio de cada par de quadros.
- **Andando de lado, o som do passo sai irregular** (0,18 a 0,9 s entre pisadas): o som agora segue o pé do corpo animado (`CharacterAnimator.Feet`), e o clipe de lado é um andar tocado com o corpo a 2,8 m/s (o pé patina ~2,3 m/s, pendência antiga). Resolve com o clipe de corrida lateral.
- **Escada sem chapa de subida**: funciona para humano e lobo, subindo e descendo, mas o corpo ainda sobe aos degraus por baixo do desenho — a câmera e o boneco alisam (o salto de um quadro caiu de 13 para 4 cm), não ficam lisos como na chapa (desvio 0). Mapa novo: pôr a chapa em toda escada (`Montagem.rampa`); a varredura que acha peça com cara de escada está no histórico de 27/11 (degraus de 8 a 45 cm em 3 níveis ou mais).
- **O lobo morto numa escada** fica uns 6 cm acima do ideal quando um ponto dele cai sobre a mureta lateral; encostado numa parede, a cabeça entra 1 a 3 cm na base dela.
- **O corpo morto foi medido, não visto**: doze situações no Deserto, sem tela. Falta olhar no jogo, e conferir online (o boneco de outro jogador que morre na parede) e os bots morrendo em escada.
- **A água do chafariz não faz som de passo nem respinga em quem entra na bacia**, e o som da fonte e o passo novo **não foram ouvidos** por quem os fez (conferidos por medida: espectro, emenda do laço, instante da pisada).
- **O recuo dos braços** (`ViewModel.ShotSeconds`) foi conferido por medida do clipe e pelos testes; falta ver na tela com cada arma.
- **A cadência real é a do quadro de física** (achado em 27/11, no recuo revisto): o tiro só sai num quadro e a espera (`Weapon._cooldown = Interval`) não guarda a sobra, então o AR-15 e a M4A4 atiram a 600 RPM (não 650 e 700), a AK a 450 (500), a SCAR a 360 (400), a Desert Eagle no máximo a 225 e a SVD a 116; as skins de 690 a 760 ficam em 600 ou 720 (o "+RPM" de algumas não vale nada). Consertar (somar o intervalo à sobra enquanto o gatilho está preso) sobe o dano por segundo de 10 a 17%: decisão do Jhon.
- **Recarga (27/11, feita às pressas para o lançamento)**: o som dos fuzis é o mesmo arquivo de antes, que já casava com o clipe a 1× (conferido por medida, não ouvido); falta ouvir na SCAR e nas outras. Polimento: os ruídos como eventos no clipe (uma marca por ruído) em vez de um arquivo inteiro; o fim (`recarga_fim`) toca quando a recarga acaba, ~0,9 s depois do encaixe nos fuzis; a escopeta (MP-153) a conferir quando entrar; um teste que prenda o `.tres` igual à duração do clipe.
- **O recuo revisto pelo do CS** (27/11: padrão fixo, volta mais rápida, andar e pular somando dispersão) foi medido sem tela; falta jogar cada arma e afinar as pernas do desvio e o `AirSpread`.
- **Jogo online não rodado** (`testar_online.sh`, `testar_servidor.sh`): o movimento mudou (degraus) e roda igual no servidor; os testes de rede da bancada passam, mas a partida de ponta a ponta não foi rodada (o servidor estava sendo mexido por outra sessão).

### Limpeza do repositório: o que ficou para decidir (levantado em 24/11)

O que tinha confiança alta saiu em 24/11 (CHANGELOG). Ficou, com confiança média (ninguém carrega hoje, mas pode servir):
- clipes reserva do lobo em `src/assets/personagens/_comum/lobo/` (`claw`, `heavy`, `howl`, `leap`, `jump`, `sprint`, ~21 MB): só entram se faltar o clipe no `lobo_anim.glb`, que tem todos;
- 36 peças do Poly Haven em `src/assets/mapas/pecas/` e 35 texturas de `src/assets/textures/pbr/` que nenhum mapa usa (~60 MB);
- o pacote cru da faca em `src/assets/sketchfab/` (41 MB, a única cópia: mover para `pacotes/`, não apagar; o crédito CC BY continua);
- os passos na neve (a neve era da Polar), o `ambiente_hangar.ogg` (matéria-prima do som do Armazém), a paleta das mãos antigas;
- o `textos.csv` guarda 93 textos que saíram do código.

Lembrete: a exportação leva tudo de `src/` (`all_resources`), então o que sobra aqui também vai no jogo exportado.



- **Braços animados não conferidos na tela.** As posições do M16 e da
  escopeta foram as mais chutadas.
- **Servidor no Docker nunca construído**: `docker compose up -d --build`
  é a primeira vez.
- **Partida online entre duas máquinas** nunca jogada (só dois jogos sem
  tela na mesma máquina).
- **Online**: compensação de lag, predição, reconexão, golpes
  especiais do lobo pela rede.
- **Bots online** (feito em 13/11) dependem da máquina do dono da sala:
  falta passar os bots para outro jogador quando o dono cai.
- **Bots** na Polar atiram metade do que atiravam (76 tiros em 40 s,
  eram 146); na Vila, 5 de 7 saem da base.

### Armas de 19/11 (M4A4, AK-74, SCAR-H, SVD, Desert Eagle, V40, faca)

- Feitas por `src/tools/armas/reais.py` (modelos) e `src/tools/armas/conjuntos.py` (primeira pessoa). Os arquivos de origem e os `.npz` ficam em `src/assets/pacotes/reais/` (fora do git); a licença dos modelos é do Jhon confirmar.
- **Não foi visto numa partida de verdade**: os testes automáticos passam e as poses foram conferidas em fotos fora do jogo.
- A faca foi refeita com a mão levada pelo braço (pulso reto, sem torcer a manga); falta o Jhon aprovar no jogo. Não achei referência utilizável de ataques de faca na internet: os golpes são desenhados à mão.
- Os sons são provisórios (`src/tools/sons/reais.py`): feitos dos do AR-15 e da pistola antiga.
- Números das armas e loja: todas entraram liberadas (`Starter`); o Desert Eagle usa a ficha "pistola pesada" do ARSENAL.md sendo a pistola padrão — rever o balanceamento.
- Guia para as próximas armas: `docs/ANIMACAO_ARMAS.md` (regras, como é montado, o que conferir). `python3 src/tools/armas/conferir.py` mede pulso, braço na frente da câmera e corte na mira.
- **Dedos nas outras armas** (feito em 19/11 para a mão esquerda): AK-74, SCAR-H e SVD repetem no guarda-mão o encosto da M4A4 (`pegada.pegar_como`); na Desert Eagle a mão esquerda abraça a direita sem atravessar (`abracar`). A mão direita nos punhos da AK-74, da SCAR-H e da SVD continua com a pose do AR-15 (só o indicador vai ao gatilho).
- Faca: o arquivo de referência só tem dois golpes; o terceiro e o quarto são derivados deles (a mão girada). Se aparecer arquivo com mais golpes, trocar.
- SCAR-H mirada: ainda mira por dentro do anel da alça, que é grande na tela (a M4A4 foi aberta em 19/11; a SCAR-H ninguém pediu).
- Pulsos que ainda passam de 40° (medidos por `conferir.py`): nos fuzis, no saque, no guardar e na coronhada (50–78°); a mão esquerda da Desert Eagle no apoio (78°).
- Granada: virou explosiva e de todo mundo (`Starter`, sem preço). A de choque continua no código (`GrenadeKind.Shock`), sem uso. O perfil foi para a versão 3: quem já tinha perfil ganha a granada no conjunto padrão uma vez.
- A granada sai da mão (19/11): nasce quando a mão solta no clipe `arremesso` (`ViewModel.HandPoint` → `Weapon.ReleaseFromHand`), e a velocidade é calculada dali até o ponto da cruz; a câmera fica parada do armar até soltar. Arco de 9° (perto) a 30° (no alcance máximo) acima da linha até o ponto. Com ponto na mira cai nele até 19 m; mirando o céu, ~18 m. Medido na bancada (`GranadaNaCruz`): o primeiro toque fica de 0,12 a 0,28 m do ponto (a bola de colisão tem 0,14 m de raio) no chão de 3 a 17 m, em parede a 9 e a 15 m e andando de lado; colado numa parede, não a atravessa. Fotografado na bancada com o jogo rodando (não numa partida): a troca da granada da mão pela que voa acontece atrás dos dedos.
- Arremesso refeito para soltar **em cima da linha da cruz** (19/11, "a granada tem que ser lançada no meio da linha da mão, na direção exata do crosshair"): medido no jogo, ela nasce a 1 cm da linha, sai a 0,04° dela e chega ao chão em cima dela; a granada da mão fica à vista até a de verdade começar a andar.
- A granada que voa é menor na tela que a da mão (a da mão é 18% maior e o conjunto é esticado para a câmera) e nasce sem a rotação da da mão. Os bots e os bonecos de rede lançam como antes, da frente da câmera; a mira do bot (`Bot.Grenade.ThrowPitch`) ainda faz a conta do arremesso antigo.
- A granada da primeira pessoa é 18% maior que a que voa.
- Versões épicas e lendárias (19/11; `src/tools/armas/peles.py`, sem Blender): atlas UV novo por arma e desenho calculado em 3D; os números estão nos .tres (e, da faca, em `Arsenal.KnifeStats`). A faca escolhida (`LoadoutSet.Melee`) não vai pela rede: os outros veem a faca comum, e o abate conta como "faca". No mundo, o metal das pinturas é a metade do desenhado (sem céu para refletir ficava preto). Conferido na bancada (`ArmasEpicasELendarias`) e por fotos; os desenhos são de programa, não de artista.
