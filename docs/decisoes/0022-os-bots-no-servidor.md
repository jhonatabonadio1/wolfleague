# 0022 — Os bots no servidor: o servidor de partida é o dono dos bots

## Contexto

Na partida online os bots rodam na máquina de um jogador, o dono da sala
(decisão 0008): ela move os bots, decide a vida deles e conta ao servidor
onde estão (`NetWire.BotState`), o que atiraram (`BotAttack`), o que
acertaram (`BotHit`) e quando morreram (`BotDied`). Isso tem três defeitos
que nenhum ajuste de rede resolve:

1. **Todo mundo vê os bots com o atraso do dono somado ao seu.** Na partida
   de 10/12 o dono tinha 254 ms de ping logo ao entrar.
2. **O dono cai e os bots trocam de dono** no meio da partida: param, pulam,
   reaparecem.
3. **O dono recebe o lugar de todos os inimigos** (`HostedMatch.Knows`:
   `_botOwners`), porque os bots dele precisam ver todo mundo. É um wallhack
   para quem é dono da sala.

Jhon, 10/12: "faça as 3 com maestria" — a terceira etapa era tirar os bots
das máquinas dos jogadores.

## Opções que foram pesadas

- **Um processo "dono dos bots" por partida no Fly.** Reaproveita tudo, mas
  abre um segundo processo do jogo (centenas de MB) por partida com bots na
  máquina de 3 GB e mantém o protocolo de dono e repasse.
- **Reescrever a inteligência dos bots para pilotar corpos de jogador**
  (`ServerBody` com comandos gerados). O mais limpo no fim, mas reescreve
  ~2.500 linhas de bot (percepção, navegação, combate, granada, cobertura,
  patrulha, lobo) e muda o comportamento deles.
- **Escolhida: o servidor de partida roda os nós `Bot` de hoje dentro do
  próprio `MatchWorld` e faz o papel do dono.** Os jogos passam a receber
  todos os bots pelo caminho que hoje já serve a quem não é dono (o estado
  repassado, interpolado). Nenhum jogador é dono de bot.

A escolhida não muda o comportamento dos bots (é o mesmo código, na mesma
física), não abre processo novo (o servidor já roda `player.tscn` inteiro
por jogador, e o bot é do mesmo tamanho) e resolve os três defeitos: o atraso
do dono some (o dono é o servidor), não existe mais troca de dono, e ninguém
mais recebe o lugar de todos.

## Como fica

O servidor (`HostedMatch`, um arquivo novo `HostedMatch.Bots.cs`):

1. **Nascer.** Com a partida montada, para cada assento de bot: instancia
   `bot.tscn` no `MatchWorld` como o `MatchSetup.AddOwnedBot` faz no jogo
   (time, nome, nível, persona, armas, `NetId`), na base do time.
2. **Navegação.** O `MatchWorld` hoje tira do mapa a malha de navegação e as
   rotas de patrulha (decisão 0019). Com bots na sala, ficam. A malha é
   assada uma vez por mapa no aquecimento do servidor (`MatchWorld.Warmup`) e
   guardada, para a partida não parar o processo assando.
3. **Estado.** A cada estado do mundo, o servidor monta para cada bot o mesmo
   pacote que o dono mandava (`bot.NetSnapshot()`) e o passa pelo mesmo
   caminho de hoje (`ReadBotState` → repasse aos que podem saber dele), sem
   peer de origem.
4. **Tiro.** Os eventos da arma do bot (`Fired`, `Thrown`, `Stabbed`,
   `Butted`, `WolfMoveStarted` — os mesmos que `NetMatch.Own` liga) viram
   `MarkLoud` + `NetWire.AttackRelay` com o lugar do bot.
5. **Acerto do bot num jogador.** A arma do bot acerta, no `MatchWorld`, o
   corpo do jogador no servidor. O `Health.Remote` desses corpos passa o
   acerto para o mesmo `Claim(byBot: true)` que hoje confere o `BotHit` (teto
   de dano, ritmo, origem, parede), e daí para o `Damage` de sempre.
6. **Acerto de jogador num bot.** O `Hit` com alvo bot, que hoje vai ao dono
   como `HitBot`, é aplicado direto no `Health` do bot do servidor; a morte
   dele entra pelo `ReadDeath` como entrava o `BotDied`.
7. **O que sai:** dono de bot no `Referee` (o dono passa a ser 0), troca de
   dono, `BotLedger` (o servidor já sabe a vida), `_botOwners` no `Knows`, e
   no jogo o `NetMatch.Own` e o envio de `BotState`/`BotAttack`/`BotHit`/
   `BotDied`. Os pacotes ficam um tempo, para o jogo antigo não quebrar.
8. **Vários jogos no mesmo processo.** A percepção do bot procura alvos por
   grupo na árvore inteira (`Bot.Perception`, `GetNodesInGroup`): filtrar
   pelo mesmo `World3D`. O `BotRadio` (singleton, fala com o jogador local)
   fica desligado no servidor.

## Etapas, cada uma testada antes da próxima

1. Bots nascendo e andando no `MatchWorld` (navegação aquecida, filtro de
   mundo), sem jogador — teste de servidor: 5 bots patrulham 30 s sem cair do
   mapa, e o passo do servidor fica abaixo do orçamento (`PassoDoServidorComBots`).
2. Estado e tiro dos bots chegando aos jogos pelo repasse — teste online: o
   boneco do bot no jogo segue o bot do servidor (interpolado, sem saltos).
3. Acertos nos dois sentidos e morte/renascimento — testes online: o bot
   mata o jogador pelo caminho do `Claim`; o jogador mata o bot; o placar e o
   feed batem.
4. Tirar o dono do jogo e do juiz; `OnlineRobot` e `tools/testar_online.sh`
   de ponta a ponta.

## Consequências

- O servidor de partida gasta mais CPU por partida com bots (a inteligência e
  a física deles). Medir com `PassoDoServidorComBots` antes de subir.
- Cliente e servidor sobem juntos na versão que tirar o dono.
- O bot continua andando com a física dele, não a do jogador; a migração para
  pilotar `ServerBody` (a segunda opção) continua possível depois, já com os
  bots no servidor.

## Como ficou (11/12)

As quatro etapas entraram juntas. O que mudou em relação ao plano acima:

- **O bot dá o passo dele no passo da partida** (`Bot.HostedStep`, chamado
  por `HostedMatch.StepBots`), e não na física do Godot. No plano o bot
  rodava sozinho, como no jogo. O servidor que engasga paga vários passos
  num quadro, e o bot que andava por conta própria ficava fora do relógio
  do estado que sai para os jogos. No passo da partida ele anda no mesmo
  relógio dos corpos dos jogadores (com o servidor sobrecarregado, o boneco
  do bot solto teve 3 trancos em 6 s, os mesmos da rede limpa), e o tempo
  dele entra no orçamento do passo que o servidor já mede.
- **O que é da partida passou a ser perguntado** (`core/Arena.cs`): quem
  luta, se está valendo, o fogo amigo, onde nasce a granada. O bot, a arma
  e a granada não leem mais `Match.Current`, `RoomConfig.Rules` nem os
  grupos direto. O ruído (`NoiseBus`) e o que o time viu (`TeamIntel`)
  levam o número do mundo; as rotas de ronda são por mundo
  (`PatrolRoutes.For`). É o item "o que o bot lê de global" inteiro.
- **A navegação é guardada em números** (`MatchWorld.NavData`: vértices e
  polígonos), não como recurso do Godot: recurso montado na hora, preso
  num estático, derruba a saída do processo. Assada no aquecimento do
  servidor, um mundo por mapa.
- **O acerto num bot volta o bot no tempo** (`PoseHistory` por bot), como o
  de jogador em jogador — com o dono, o servidor só tinha o último lugar
  que ele contava. O jogo manda no acerto o instante em que desenhava o
  bot (o relógio do estado dele, que agora é a hora do servidor).
- **A arma do bot que morre** vai para o chão de todos pelo servidor
  (`Weapon.DropSink`, números a partir de `HostedMatch.ServerDropBase`).
- **O jogo vira boneco no Welcome** (`NetWire.WelcomeServerBots` →
  `NetMatch.GiveBotsToServer`): a escalação do saguão ainda diz que os
  bots são do mestre da sala, e o jogo os cria antes de falar com o
  servidor de partida; ao entrar, os que criou saem e viram bonecos. O
  servidor central não mudou.
- **O jogo de antes de 11/12** (que ainda move bots e fala por eles) é
  recusado ao primeiro `BotState` numa partida com os bots no servidor, com
  o recado de atualizar. Sem isso ele jogaria com bots que não existem
  para mais ninguém.
- **O caminho do dono não saiu do código.** O modo de repasse não tem mundo
  no servidor e continua com o dono; e a autoritativa volta a ele com
  `ALCATEIA_BOTS=dono` no servidor de partida, para o caso de os bots
  pesarem ou darem defeito em produção sem precisar de versão nova. O
  `BotLedger`, as cápsulas (`BotProxies`), o teto do tiro de bot e o dono
  recebendo todos os lugares só valem nesse caminho. Tirar de vez é o que
  sobra da etapa 4, depois de uma partida de verdade.

O que se perde: o rádio dos bots ("Enemy Spotted!") só tocava na máquina
do dono e não toca mais online; e no servidor o tiro acha a cápsula, não
as peças do modelo (lá não há modelo à vista).

## O que se mediu (11/12, sem tela, no servidor de teste dentro do jogo)

- **Custo.** 8 bots numa partida: passo médio de 0,6 ms, 99% abaixo de
  1,5 ms, o pior 16 ms (orçamento: 16,7). Sala cheia (6 jogadores e 6 bots,
  150 ms de ping com perda e o servidor engasgando): média 1,0 ms, 99%
  abaixo de 3,9 ms, o pior 10,5 ms.
- **Lixo de memória.** O passo com 8 bots gerava 63 MB em 30 s, e o coletor
  parava o servidor (um passo de 124 ms). Saíram: os raios do bot e do tiro
  criando consulta, lista e resposta a cada vez; a linha de visão refeita
  três ou quatro vezes por passo; o corpo sem desenho montando o cadáver e a
  arma na mão a cada morte (3 MB por morte); e as peças do modelo procuradas
  num corpo que no servidor não tem modelo à vista (135 ms no primeiro
  tiro). Ficou em 9 MB em 30 s.
- **Rede ruim** (limpa, 40, 80, 150, 300 e 500 ms de ping com oscilação e
  perda, servidor engasgando, a 30 passos por segundo e sobrecarregado):
  o tiro num bot que anda de lado a 2,8 m/s, a 8 m, é aceito em todas (36 ou
  37 de 37, nenhum recusado) — igual ao tiro num jogador no mesmo vaivém; a
  vida no jogo bate com a do servidor em todas; o boneco do bot não some
  nenhuma vez à vista, fica a 0,3 m do bot com a rede limpa e a 2,3 m com
  500 ms (é o atraso do desenho vezes o passo dele). A 4 m/s e 500 ms de
  ping, 14 de 37 tiros são recusados: passa do quanto o servidor volta no
  tempo (`NetRates.MaxRewind`, 0,3 s), o mesmo limite que vale para jogador.
- **Não medido:** o servidor de partida de verdade (o processo sem jogo, no
  Docker ou no Fly), o `testar_online.sh` com `ALCATEIA_NETCODE=autoritativo`
  e uma partida com gente.

