# T011 — Coordenação de captura em fronteira estável

29/12/2026, base `cdde9fa`, Unity **6000.4.3f1**, escopo exclusivo T011.
Referências: [T010](test-report-t010.md), [C6](contracts/gameplay-contracts.md),
[modelo](data-model.md), [inventário](state-inventory.md) e
[S06/interleavings/tolerâncias](validation-matrix.md).

## Implementação e propriedade

[SimulationCaptureCoordinator](../../Assets/QuackQuack/Systems/Run/SimulationCaptureCoordinator.cs)
é criado por RunDirector.Initialize e vinculado ao PlayerController da mesma
composição. Não é um save service nem registry de restauradores. Toda operação
pertence à thread da simulação; não há RNG, ID lógico ou tick novo na captura.

RunDirector.Advance e PlayerController.FixedUpdate delimitam o trabalho aceito
com scopes internos por valor, sem token/boxing alocado a cada passo. O scope
público EnterMutation permite produtores cooperantes e callbacks aninhados,
com Dispose idempotente; tentativa de descarte em outra thread é recusada sem
perder o handle do dono. Fechar um scope não exporta dentro de sua pilha.

TryRequestCapture registra o pedido e bloqueia novos passos/comandos. O trabalho
já aceito mantém sua fase até terminar: não muda Run.IsSimulating a meio de
Advance/Quack, o que cortaria estágios seguintes do mesmo tick. A exportação só
ocorre quando não há mutações abertas e um hook seguro do loop foi alcançado.

Hooks adicionados ao PlayerLoop atual, conservando sistemas de terceiros:

- início de EarlyUpdate: observar o tempo de frame;
- antes de ScriptRunBehaviourFixedUpdate: impedir outro passo físico de corpos
  de uma sessão já pendente, inclusive corpos criados pela cauda do produtor;
- depois de **Physics2DFixedUpdate**: concluir solver/callbacks do passo iniciado
  antes de congelar, sem rodar Physics2D.Simulate ou chamar FixedUpdate de novo;
- depois de ScriptRunBehaviourLateUpdate: fronteira para pedidos feitos em
  Update/callbacks sem uma etapa física pendente na pilha.

Modo 2D exigido no pedido: FixedUpdate. O coordenador recusa outro modo
explicitamente; não troca simulationMode, solver, fixedDeltaTime ou timeScale
globais. Captura o restante físico observado a partir do tempo de frame do
pedido e do último passo nativo concluído, sem contar frames de espera como
tempo novo de domínio. Esse valor é dado para o futuro restaurador, não uma
implementação do scheduler de carga em outro processo.

## Congelamento, clocks e falhas

No contexto atual de uma sessão por cena física, retém Rigidbody2D da cena do
jogador, incluindo pools inativos. Mantém flags simulated, movimento angular/
linear e repouso; suspende participação física enquanto aguarda/exporta. Faz
nova varredura antes de passos pendentes e antes do export para incluir corpos
criados pelo trabalho já aceito. Não desativa componentes de gameplay nem
chama seus ciclos de despawn/derrota para pausar. Posições não são simuladas
para “estabilizar” o snapshot.

Na fronteira, preserva SourcePhase e só adquire pausa própria se a run ainda
simula. SourcePhase ChoosingUpgrade/Paused mantém o modal/dono anterior. Export
e falha mantêm o contexto congelado; TryReleaseCapture é explícito. Liberação
descarta gestos de entrada, restaura participação/movimento físico e retoma
somente a pausa que o coordenador adquiriu. PausePressed/TogglePause não escapam
da captura pendente/congelada; não perdem comandos já aceitos no produtor.

PlayerController não zera a velocidade do passo físico em curso ao limpar
gestos rejeitados; após release, bordas rejeitadas não viram Quack. A próxima
entrada aceita volta pelo fluxo normal. Campos de estado do jogador e a regra
de confinamento pós-solver permanecem na mesma ordem do incremento anterior.

ExportSimulationClock nos dois produtores fornece IDs `run-update` e
`player-fixed`, tick, tempo local acumulado e próximo evento conhecido.
CapturedClocks devolve cópias destacadas desses registros; PhysicsAccumulator
fica congelado. Demais produtores/clocks pertencem ao registry/adaptadores T012
e seguintes; o coordenador não preenche um snapshot completo sozinho.

Callback de export retorna um DTO novo/destacado, cuja propriedade é do
capturador. LastSnapshot só é substituído ao retorno bem-sucedido; exceção ou
retorno nulo ficam em LastFailure, sem publicar o parcial nem retomar a run.
O exportador não pode modificar snapshots anteriores por alias. Validação
global/serialização/transações continuam no serviço de sessão posterior.

Dispose cancela trabalho não publicado, restaura física, solta vínculo do
jogador e remove os hooks quando sai o último owner. Não retoma uma run sendo
destruída nem restaura todo o PlayerLoop por cima de alterações alheias.

## Verificação automatizada

Cópia nova `Builds/003/T011/ValidationProject`, Assets/Packages/ProjectSettings
sem Library/helpers/saves antigos; licença acessada fora do sandbox. Meta novo
gerado pelo Unity, GUID `c90e3389af789da478cde2f8847af36e`.

- Contratos T010 originais: **28/28 PlayMode** aprovados, saída0.
- Suíte completa após retenção de movimento e descarte: **682/682 PlayMode**.
- **1.103/1.103 EditMode** aprovados, saída0, zero ignorados.
- Suíte PlayMode com caso adicional de thread: **683/683**, saída0, zero
  ignorados; inclui as regressões anteriores de física/confinamento/pressão,
  combate/pools/leases, recompensas, ofertas, menus e reinícios.
- Fixture final com corpo novo durante pendência: **32/32**, saída0. Após o
  último ajuste, reexecutou-se a fixture afetada, não outra suíte completa de
  684 casos. Não atribuir esse total a um XML inexistente.

Quatro casos novos preservam movimento/clocks em cópias, verificam descarte sem
hook/pausa residual, rejeitam Dispose fora da thread sem perder a transação e
impedem um corpo novo de começar física enquanto o produtor ainda está aberto.
Este último primeiro encontrou pose Rigidbody50/Transform0 na preparação;
o setup passou a definir/sincronizar a pose comprometida nos dois, preservando
os asserts exatos de posição e simulated=false. A execução anterior com essa
falha permanece no log; não foi relaxada tolerância nem feito teleporte na
barreira para obter passe.

Os 12 cenários nativos da fixture T010 agora executam e geram traces de deltas/
ticks reais em early/late Update/FixedUpdate, schedules60/30/misto. O pedido
late-fixed inclui o deslocamento do solver já iniciado dentro de 0,001 unidade.
Captura ociosa atende ≤2 frames; scopes artificialmente ocupados esperam o
produtor sem ticks de reconstrução. Não constitui medida de FPS/custo de save.

Comandos Unity: `-batchmode -projectPath <cópia> --burst-disable-compilation
-buildTarget StandaloneWindows64 -runTests -testPlatform EditMode/PlayMode
-testFilter <QuackQuack.Tests ou fixture> -testResults <XML> -logFile <log>`,
sem `-quit`. Conferidos processos, saídas e XML novos. Logs/resultados ignorados
em `Logs/003/T011` e `TestResults/003/T011`; builds/helpers não são versionados.

## Player e limites

Build **normal Windows x64 IL2CPP**, saída0, GUID
`391b0b354c6a4624960b12460b34f7c6`, produto `QuackQuack T011`. Usuário confirmou
movimento, Quack, pausa/retomada, Relíquias e escolha de melhoria/retomada:
“Tudo funciona corretamente”. Dispositivo de entrada não especificado;
não converter em nova matriz completa de controles. Log da sessão auditado
sem matches de exceção/assert/crash, mantendo avisos gráficos de timestamp do
Unity como avisos, não como alegação de log absolutamente limpo.

Sonda **IL2CPP separada**, produto/saída/identidade próprios e helper somente
na cópia: solicita captura depois do produtor físico, verifica posição após
solver, cinco frames congelados sem avanço de jogador/run/RNG, release e
falha injetada sem substituir o snapshot anterior. Exporta apenas observações
diagnósticas, **não** uma sessão completa válida para restore.

A primeira execução oculta, sem schedule controlado, não concluiu o pedido na
janela de 180 frames e saiu2. Logs `probe-player-initial.*` preservados; não
foi contada como passe nem se concluiu uma causa de runtime sem contadores.
A sonda foi instrumentada e recompilada com Time.captureDeltaTime=1/60 apenas
no helper. O código de produto permaneceu idêntico entre as sondas. A execução
controlada confirmou **3 passos**, pedido aceito, pending=false, frozen=true,
exports=1, fasePaused e nenhuma falha; `T011_NATIVE_PROBE_OK`, **saída0**.
PhysicsAccumulator observado: `0.010000049603174604`. Isso comprova a função
nesse schedule nativo, não desempenho ou equivalência do timing oculto inicial.
GUID controlado `724700c8c7404a47a39ff0007b1c2d01`.

Normal e sonda usam BuildOptions.None/pipeline IL2CPP existente. O helper de
sonda só foi adicionado depois da build normal; não entra no checkout/commit.
Produtos locais em `Builds/003/T011/ValidationProject/Builds/T011/Windows` e
`Probe`. Manifesto antes dos helpers/identidades: **2.659 arquivos** de produto/
configuração idênticos entre checkout e cópia. Metadados adicionais em
`Logs/003/T011/source-manifest.json`, `hashes.json` e `player-verification.json`.
Os 12 traces da fixture estão nos elementos output do XML, não necessariamente
na saída textual do Editor.

| Evidência | SHA-256 |
|---|---|
| SimulationCaptureCoordinator.cs | `777ba53ab8dcc2bcf8bdb692e825188f7cccc4475924ce87cb282202810f62e5` |
| editmode.xml | `2a1b5d687aa187de91aa7c62020dc91723bd16b4102c10dc379480936d8ff404` |
| playmode-final.xml (683) | `834dc463927d27e9aabe2eb3a74448b46a8d45186394430f0caaf19283a4f501` |
| boundary-verified.xml (32) | `da1e354437d82a09ffc52b930fa3913aabdf7081362d0eadc9d85daa7d83e3cd` |
| GameAssembly.dll normal | `40beaafda2495625ea2b7110e22e1453379e60350412a7fe6dd2cb3c310478af` |
| GameAssembly.dll sonda controlada | `c81ee03e4df610a9f27dc5e8ded8cda4299fdb793c98f7028e5f9a7dbe41b1d3` |
| probe-player-controlled.log | `1719b63b30bf636daa84c197758a21cce08293a3546f0f0c0b10c2fd75600ae4` |

Não há UI de Salvar, arquivo de sessão, protocolo de registry, restore em novo
processo ou captura completa de atores/recompensas implementados nesta task.
Dados específicos de produtores, relações/leases novas e reidratação de física/
contatos continuam nos adaptadores. T012 e seguintes permanecem pendentes;
não declarar D3/save em batalha completo por estes testes.

Sem validação Android ou novo perfil de200/400/streaming/memória. O loop normal
não foi ampliado em população nem teve engine/pacotes/solver trocados. Os testes
não dispensam os gates de desempenho/hardware das features anteriores.

**T011 concluída.** Checklist requirements16/16 preservado, links locais e
`git diff --check` aprovados; sem hooks (extensions.yml ausente). Somente T011
marcada; T012 não iniciada. Commit local, sem publicação remota.
