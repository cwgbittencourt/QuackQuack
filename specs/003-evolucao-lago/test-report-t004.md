# T004 — Testes do contrato de identidade da simulação

28/12/2026, referência `86d4ac3`, Unity **6000.4.3f1**.
**T004 concluída como etapa de testes; implementação T005 pendente.**
O resultado global EditMode é vermelho: não é aceite de identidades em produção.

Desfecho posterior: a [T005](test-report-t005.md) implementou o contrato e executou
os 59 casos com sucesso, além de cinco novos. Os resultados abaixo descrevem a
etapa vermelha histórica da T004.

Fontes do contrato: [modelo §3](data-model.md#3-simulationidentity--randomstreamstate),
[C6](contracts/gameplay-contracts.md#c6--save-exato-e-fronteira-temporal-fr-014015),
[inventário T002](state-inventory.md) e
[comparação/limites T003](validation-matrix.md).
O `tasks.md` permite que testes novos permaneçam falhando até a implementação
correspondente, sem remover invariantes. T005 não foi antecipada para obter verde.

## Entrega e cobertura

Fixture [SimulationIdentityTests](../../Assets/QuackQuack/Tests/EditMode/SimulationIdentityTests.cs),
assembly EditMode existente. **59 casos**, sem Ignore/Explicit/Inconclusive,
sem nova dependência ou alteração de asmdef. `.meta` gerado pelo Unity na cópia
isolada e preservado no checkout; GUID `a4bca9f3ff4a3674cb923ea83830166a`.

| Área | Expectativas executáveis |
|---|---|
| Sessão | Guid não vazio e imutável pela API; contadores por sessão, isolamento mesmo com mesmo EntityId local; lookup com SessionId de outra sessão não resolve |
| Alocação | IDs positivos long, sequência crescente de 2.048 emissões, registro único, ID removido não reutilizado e falha de lookup/remoção sem consumir sequência |
| Restauração | IDs esparsos e fora de ordem, lacunas aposentadas preservadas, NextEntityId não reconstruído apenas pelo maior registro vivo, contadores independentes restaurados |
| Rejeição | SessionId vazio, IDs/counters não positivos, duplicados, NextEntityId≤maior ID declarado, arrays nulos ou comprimentos divergentes, referências negativas/ausentes |
| Relações | Dono/alvo por EntityId, forward references, atualização atômica, zero como ausência; impedir auto-posse/ciclo de donos, permitir alvo igual à própria entidade |
| Ciclo de vida | Desregistrar identidade referenciada é recusado até limpar explicitamente suas relações; evita apagar descritor do dono de ataque ainda ativo |
| Propriedade dos dados | Arrays de restauração são copiados; mutação externa não altera IDs/relações do registry |
| Ordinais | Ataques/eventos crescentes, independentes entre si e da alocação de entidades, escopados pela sessão; continuação dos valores restaurados |
| Precisão/overflow | Inteiros acima de Int32 e de 2^53 mantêm precisão; último sucesso em long.MaxValue−1; esgotamento falha com OverflowException antes de wrap/mutação |
| Separação de runtime | Estado lógico restaurado independe da lease de EnemyState e do InstanceID de duas views distintas; guard de dano com lease antiga continua recusando |

`EntityCount` abaixo significa descritores de identidade registrados, não inimigos
vivos de B01. Um descritor de origem pode permanecer enquanto ataques/relações
precisarem dele, mesmo após retirada da view. Limpeza de dono/alvo é decisão
explícita do produtor; estes testes não implementam nem validam a integração de
despawn, persistência de batalha ou reidratação de atores de T066/T067.

## Superfície de contrato para T005

O plano nomeava o arquivo/tipo, mas não assinaturas. A fixture fixa esta API
mínima em `QuackQuack.Core.Run.SimulationIdentity` para testar comportamentos.
Nomes não estabelecem um novo formato de save da T009.

```csharp
SimulationIdentity(Guid sessionId);
SimulationIdentity(Guid sessionId,
    long nextEntityId, long nextAttackOrdinal, long nextEventOrdinal,
    long[] entityIds, long[] ownerEntityIds, long[] targetEntityIds);

Guid SessionId { get; }
long NextEntityId { get; }
long NextAttackOrdinal { get; }
long NextEventOrdinal { get; }
int EntityCount { get; }

long AllocateEntityId();
long AllocateAttackOrdinal();
long AllocateEventOrdinal();
bool ContainsEntity(Guid sessionId, long entityId);
bool TryUnregisterEntity(long entityId);
bool TrySetRelations(long entityId, long ownerEntityId, long targetEntityId);
long GetOwnerEntityId(long entityId);
long GetTargetEntityId(long entityId);
```

O construtor novo começa as três sequências em 1. Na restauração, os arrays são
paralelos, inclusive referências para entradas posteriores; arrays vazios são
válidos, nulos não. Cada ID declarado é positivo e menor que NextEntityId.
Contadores restaurados são positivos; long.MaxValue representa sequência sem
próxima emissão representável. A alocação não publica eventos nem avança outra
sequência implicitamente. Não usar contador estático global que atravessa sessões.

Argumentos inválidos nos construtores exigem ArgumentException ou derivada.
Operações Try retornam false sem mutação parcial. As relações pertencem à sessão
do registry; zero em owner/target representa ausência, zero não é EntityId válido.
Cycles de target não são confundidos com ownership: alvo próprio é permitido.
IDs de ataque/evento podem ter o mesmo ordinal numérico em domínios distintos;
sua identidade semântica inclui sessão e domínio, não apenas o número isolado.

A fixture usa reflexão **somente na fronteira de chamada** porque o tipo futuro
ainda não existe: `typeof(RunState).Assembly.GetType(...)`, assinaturas exatas,
getters e chamadas, com exceções reais desembrulhadas. Não implementa allocator,
registry, snapshot ou regras em uma classe fake, não oferece fallback e não
procura um substituto no assembly de testes. Não há reflexão sobre System.Random.
T005 pode adotar essa superfície ou ajustar a fronteira por decisão documentada,
preservando todas as expectativas comportamentais e sem converter casos em skip.

O SetUp exige o tipo de produção antes de asserts que esperam ArgumentException.
Assim, a ausência da T005 não aparece como uma falsa falha de validação de
argumento. **Enquanto esse gate falhar, os corpos comportamentais dependentes
não são alcançados**: os 59 casos não demonstram 59 defeitos de gameplay nem
provam que as regras futuras já funcionam.

## Execução e resultado observado

Cópia nova `Builds/003/T004/ValidationProject`, criada de Assets/Packages/
ProjectSettings, sem Library/helpers/saves herdados. Sem Editor concorrente.
Importação e execução pelo Unity, sem criar stubs em Core. Comando, caminhos
absolutos e exit code registrados localmente; argumentos essenciais:

```text
Unity.exe -batchmode -projectPath <cópia-nova> --burst-disable-compilation
  -buildTarget StandaloneWindows64 -runTests -testPlatform EditMode
  -testFilter QuackQuack.Tests -testResults <editmode.xml> -logFile <editmode.log>
```

Não usar `-quit` junto de `-runTests`; conferir término real do processo/XML.

| Evidência final nova | Resultado |
|---|---|
| Descoberta | **784 casos, 44 fixtures** |
| Testes existentes | **725 passaram**; conjunto de fullnames idêntico aos aprovados na T001, executado novamente nesta task |
| SimulationIdentityTests | **59 falharam**, todos com `T005_PENDING`, nenhuma outra fixture falhou |
| Ignorados/inconclusivos | **0 / 0** |
| Runner | `Failed(Child)`, saída **2**, compatível com a etapa vermelha |
| Código/compilação da fixture | Fixture compilada e executável; não depende de classe inexistente em tempo de compilação |
| Implementação de produção | `Core/Run/SimulationIdentity.cs` continua ausente; T005 não executada |

Primeira rodada: mesmos 725/59; nos asserts de rejeição o NUnit reportava apenas
tipo de exceção inesperado. O ajuste de SetUp melhorou o diagnóstico, seguido de
nova suíte completa. Rodada anterior preservada em `editmode-first.xml/.log`.
A primeira importação registrou CS0246 transitórios de GUID em pacotes Editor,
como nas tasks anteriores; o Unity prosseguiu até executar os testes. Não houve
patch de pacote nem erro de compilação usado como evidência de regra ausente.
Logs também preservam avisos de licenciamento/MemoryLeaks de encerramento; não
se atribuiu vazamento de gameplay por esse marcador.

Artefatos regeneráveis, fora do commit:

- `TestResults/003/T004/editmode.xml` e `Logs/003/T004/editmode.log`;
- `Logs/003/T004/editor-exit.txt` e `verification.json`;
- fonte/meta importados na cópia e binários/cache dessa execução.

SHA-256 da fixture final:
`d8686b0a939f2bf27233736210329d29f53b7bb9968283ca893b09e1b933b85b`.
SHA-256 do XML final:
`39bac44823940e9ab0376d84ae2509910e57eb7598ddec11f04fcd0cc686923a`.

Comparação final dos 2.641 arquivos do manifesto original de produto/configuração:
idênticos no checkout e na cópia; somente fixture/meta novos acrescentados em
Assets. Nenhuma integração com combate/save foi aplicada. Sem PlayMode/player/
Android/build/profiling novos: não necessários para esta etapa de contratos e
não declarados como executados. Fonte Desktop permanece externa.

## Próximo gate

T005 implementa identidades/registry e precisa transformar estes **59 casos em
verde**, com os mesmos 725 existentes preservados, além das regressões de lease
afetadas. Este relatório não dispensa testes de pools reais, snapshot/schema,
novo processo ou hardware nas tasks correspondentes. T004 marca a criação e a
execução da etapa vermelha, não uma suíte global aprovada nem persistência pronta.
