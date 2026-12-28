# T007 — Fluxos aleatórios exportáveis

28/12/2026; base `7c8715e`; Unity **6000.4.3f1**. Escopo: somente T007.
Referências: [T006](test-report-t006.md), [modelo](data-model.md),
[C6](contracts/gameplay-contracts.md) e [inventário](state-inventory.md).

## Implementação e formato

[RandomStreamState.cs](../../Assets/QuackQuack/Core/Shared/RandomStreamState.cs)
contém DTO destacado, gerador e conjunto dos cinco fluxos da sessão. Código
Core sem dependência Unity, relógio, estado global ou reflexão de System.Random.

Formato inicial: AlgorithmId **`qq-xorshift32`**, AlgorithmVersion **1**,
StreamId, DrawCount (Int64 não negativo) e **4 bytes little endian** contendo
todo o estado não nulo UInt32. Getter e construtor do DTO copiam os bytes.
Exportar não avança a sequência. FromState valida algoritmo/versão/fluxo,
comprimento e estado não zero e instancia diretamente o estado consumido,
sem passar pelo construtor de seed nem sortear novamente. Versões futuras
precisam de leitor explícito; não há fallback silencioso para seed.

Versão 1 fixa xorshift32 com operações UInt32, nesta ordem: XOR com deslocamento
à esquerda 13, à direita 17 e à esquerda 5. Inicialização: bits UInt32 da seed
XOR salt abaixo; resultado zero usa `0x9E3779B9`. São sequências funcionais de
simulação, sem alegação de qualidade estatística ou uso de segurança.

| StreamId | Salt UInt32 | Propriedade/consumo atual |
|---|---|---|
| terrain | `0x54455252` | Reservado; geração de mundo continua nas tasks próprias |
| spawn | `0x53504157` | SpawnDirector; MvpArena usa o alias legado GameBootstrap.Random |
| drops | `0x44524F50` | RunDirector mantém a instância e entrega NextDouble ao RewardLedger |
| offers | `0x4F464652` | LakeBuildProgression/UpgradeSystem, inclusive embaralhamento e rerrolagem |
| auto-choice | `0x4155544F` | Reservado; não implementa autoescolha nesta task |

Cada NextUInt32 consome uma palavra e incrementa DrawCount. NextDouble usa
uma palavra multiplicada por 2^-32, com resultado em [0,1). NextInt(max) exige
max positivo; transforma a palavra não zero em palavra−1 e rejeita valores
a partir de `UInt32.MaxValue − (UInt32.MaxValue % max)` antes do módulo. Cada
tentativa conta; o limite inteiro inválido e o esgotamento do contador não
alteram o estado. Spawn preserva a conversão float por 24 bits superiores.

SimulationRandomStreams possui as cinco instâncias. ExportStates devolve os
cinco snapshots; FromStates exige todos, sem repetidos ou desconhecidos,
aceita ordem diferente e só publica o conjunto validado. A composição normal
injeta suas instâncias nos produtores; os construtores por seed continuam
disponíveis para composições isoladas. Overloads aceitam instâncias importadas
e rejeitam fluxo de outro domínio. Produtores expõem seu estado real por
ExportRandomState/ExportDropRandomState, sem acessar internals do runtime.

**Compatibilidade:** a mesma seed anterior passa a gerar outra trajetória de
posições, drops e cartas, pois a derivação e a amostragem foram versionadas.
Chance de cura comum 10%, XP por inimigo elegível, cura comum 15%, cura de
miniboss 50%, ausência de XP do chefe e regras de elegibilidade permanecem.
Não existe migração de sessão antiga por seed. O estado RNG é necessário,
mas ainda não suficiente para restaurar uma batalha: filas, atores, ofertas
abertas, clocks e barreira de captura continuam nos gates T008–T012 e seguintes.

PerformanceBenchmark conserva seu gerador diagnóstico e seed 71 para não
modificar a fixture de referência. Geradores de arte/setup do Editor e
System.Random usado como fonte injetada em testes de regras não são fontes
da sessão. PolishPerformanceCapture continua reaproveitando o delegate do
ledger; não extrai estado privado de System.Random.

## Validação

Cópia nova `Builds/003/T007/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library/helpers/saves anteriores. Importação pelo Unity,
sem alterações em pacotes, cenas ou assets serializados do checkout. `.meta`
novo gerado pelo Editor, GUID `53720df073295a44590a911862ffa4c5`.

- **EditMode: 878/878, zero falhas/skip**, saída 0. Inclui os 65 contratos
  vermelhos da T006 agora verdes, 24 casos adicionais (vetores fixos dos cinco
  domínios, fallback não zero, overflow, conjunto importado e ofertas reais)
  e os 789 testes anteriores.
- **PlayMode: 652/652, zero falhas/skip**, saída 0, após o ajuste descrito
  abaixo. Inclui continuação do produtor de spawn após import, mortes reais
  consumindo drops importados e propriedade das fontes na cena de produção.
  A suíte completa também cobre as regressões existentes de física, terreno,
  combate, pools/leases, passivas, recompensas, seleção, HUD e fluxo de cenas.
- **Windows x64 IL2CPP: build concluída, saída 0**, pelo pipeline normal
  PrototypeBuildPipeline. GUID `d70ceeecdcc646c1a38e3e1008b1dceb`. Helper somente
  na cópia, sem laboratório, produto `QuackQuack T007` para separar a progressão
  habitual. Usuário confirmou movimento, Quack, aproximação dos inimigos,
  coleta de XP, escolha de melhoria, retomada após escolher e pausa/retomada:
  “Tudo funciona, deixei pausado.” Entrada física não especificada nesta rodada;
  não reclassificar como matriz completa de controles. Log da sessão auditado
  após o retorno, sem registros de exceção, assert ou crash.

A primeira rodada PlayMode executou 652 casos, com 651 passes e uma falha em
`UpgradeSelectionTests.RerollBanishSkipAndRebindingDoNotDuplicateCommandsOrResources`.
O teste bania a primeira carta do embaralhamento e, após rebind, exigia escolher
Bumerangue, presumindo que ele não seria banido. A nova sequência colocou-o na
primeira posição. O teste agora registra a carta efetivamente banida, exige que
ela continue recusada após rebind e confirma uma opção elegível. As verificações
de recursos, idempotência e contagem de confirmações foram preservadas. Não houve
mudança de regra para reoferecer cartas banidas. Os outros dois ajustes de
expectativa anteriores usam o novo algoritmo explícito no bootstrap e no oracle
de drops; vetores fixos independentes na fixture RNG fixam o formato da versão 1.

Artefatos regeneráveis ficam ignorados em `Logs/003/T007` e
`TestResults/003/T007`. A primeira tentativa restrita encerrou com código 198
antes de compilar; a execução fora do sandbox reconheceu a licença existente
e executou a suíte. Mensagens transitórias de importação de pacotes permanecem
no log; resultados são os XML novos e os códigos de saída dos processos.

Comandos: `-batchmode -projectPath <cópia> --burst-disable-compilation
-buildTarget StandaloneWindows64 -runTests -testPlatform EditMode/PlayMode
-testFilter QuackQuack.Tests -testResults <XML> -logFile <log>`; sem `-quit`
nos testes. Conferidos processos encerrados, códigos 0 e XML novos. A execução
final PlayMode durou 120,31 s; EditMode, 4,95 s, sem incluir importação/compilação.

| Evidência | SHA-256 |
|---|---|
| RandomStreamState.cs testado | `9bf3b9a14d70fd46185f164b23abce9a4b27456c995a03ee6747a3204a7eefa2` |
| editmode.xml | `0712fdfd2cde6e33d386dcf821de9ab09f1b0c61937350819f5770736a06f62f` |
| playmode-final.xml | `f733326b9b39dddd04cbf778f7f8ca9f0320d390f5780d8495d8397763f4e7e8` |

Manifestos locais `source-manifest.json`/`changed-sources.json` e resumo
`test-summary.json` preservam conferência das fontes e resultados. Foram
comparados 2.649 arquivos de produto/configuração da cópia com o checkout,
sem divergências; após o ajuste do teste de seleção, os 15 arquivos de
fonte/meta adicionados ou alterados foram conferidos novamente, sem diferença.

Produto local em
`Builds/003/T007/ValidationProject/Builds/T007/Windows/QuackQuack T007.exe`;
GameAssembly.dll SHA-256
`1d9d17627b8b6b0d1a16ba9debb73d4c9b4ae32263d3198fb7fc073a3b3962cd`.
O helper, a identidade de produto da cópia, os binários e os logs não retornam
ao checkout nem ao commit. Metadados e hashes em `verification.json` local.

Sem aceite novo Android, desempenho, hardware intermediário/entrada ou save
de batalha por estes testes. Não executar T008 nesta solicitação.

**T007 concluída.** Checklist requirements 16/16, links locais válidos,
`git diff --check` aprovado. `.specify/extensions.yml` ausente: sem hooks de
antes/depois a executar. Somente T007 marcada; sem publicação remota.
