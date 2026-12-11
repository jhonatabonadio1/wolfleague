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
