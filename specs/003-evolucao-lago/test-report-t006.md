# T006 — Contratos de estado dos fluxos aleatórios

28/12/2026, referência `13cd99b`, Unity **6000.4.3f1**.
**T006 concluída como etapa de testes; implementação T007 pendente.**
Registro histórico da etapa vermelha. A execução posterior está documentada
na [T007](test-report-t007.md), sem substituir os resultados originais abaixo.
A suíte EditMode está vermelha pelos contratos novos, não por regressão dos
testes anteriores. Fontes: [modelo §3](data-model.md),
[C6](contracts/gameplay-contracts.md), [inventário](state-inventory.md) e
[comparação de RNG da T003](validation-matrix.md).

## Cobertura criada

Fixture [RandomStreamStateTests](../../Assets/QuackQuack/Tests/EditMode/RandomStreamStateTests.cs),
no assembly EditMode existente, com **65 casos descobertos**. Sem Ignore,
Explicit, Inconclusive, stub de produção ou novo gerador implementado nos testes.
`.meta` gerado pelo Unity; GUID `5463baa48e88d3544b99e1fa5d66ac63`.

| Contrato | Expectativa executável |
|---|---|
| Cinco fluxos | `terrain`, `spawn`, `drops`, `offers`, `auto-choice`: identificação estável e estado próprio; consumir outros produtores não altera a continuação do fluxo observado |
| Repetibilidade | Mesma seed/fluxo reproduz 1.024 sorteios brutos; seeds 0, −1, 42, int.MinValue e int.MaxValue fazem round-trip em todos os fluxos |
| Estado consumido | Após prefixo de 37 sorteios, exportar/importar conserva o próximo sorteio e os próximos 1.024, com algoritmo/versão/fluxo/contagem/payload exatos |
| Consumidores reais | Mistura de NextInt, NextDouble e NextUInt32 antes/depois do save; não presumir um único passo interno por chamada de alto nível |
| Domínio do fluxo | Tags diferentes participam da inicialização, com vetores diferentes no exemplo registrado; instâncias não compartilham contador/estado global |
| Exportação | Repetir export não consome sorteio; snapshot não acompanha avanços futuros do gerador; não substituir estado consumido pela seed inicial |
| Propriedade dos bytes | Getter e construtor do estado fazem cópia defensiva; reutilizar um snapshot para dois geradores não cria alias de estado mutável |
| Metadados | Algoritmo não vazio/até 128 bytes UTF-8, versão inicial 1, StreamId, DrawCount e payload completo de 1–256 bytes, conforme S02/T003 |
| Rejeição | Algoritmo desconhecido/vazio/nulo, versões 0/−1/int.MaxValue, fluxo desconhecido/inválido, contagem negativa, payload nulo/vazio/excessivo/truncado/com bytes excedentes e import nulo |
| Falha sem efeito colateral | Import recusado não muda gerador/snapshot existente; limite inteiro inválido não consome sorteios |
| Resultados dos consumidores | NextInt respeita [0,max) para 1/3/17/int.MaxValue; NextDouble é finito em [0,1) |

DrawCount é a contagem de palavras brutas de 32 bits consumidas, iniciando em
zero; cada NextUInt32 incrementa uma. NextDouble e NextInt podem consumir mais
de uma por formato/rejeição interna. Seu estado completo e contador precisam
continuar iguais após importar, sem impor uma implementação desses métodos.
São testes funcionais de simulação/replay, não avaliação estatística de qualidade.

Terreno aqui significa seu fluxo aleatório separado. Geração por coordenada,
bordas independentes da ordem de visita e integração com regiões são gates
T033–T035, não cobertura já demonstrada por um teste de RandomStream.

## Superfície mínima para T007

O planejamento não definia assinaturas. A fixture registra dois tipos em Core,
namespace `QuackQuack.Core.Shared`, sem dependência de objeto Unity:

```csharp
RandomStream(int seed, string streamId);
string StreamId { get; }
long DrawCount { get; }
uint NextUInt32();
int NextInt(int exclusiveMax);
double NextDouble();
RandomStreamState ExportState();
static RandomStream FromState(RandomStreamState state);

RandomStreamState(string algorithmId, int algorithmVersion, string streamId,
    long drawCount, byte[] stateBytes);
string AlgorithmId { get; }
int AlgorithmVersion { get; }
string StreamId { get; }
long DrawCount { get; }
byte[] StateBytes { get; } // cópia defensiva
```

Argumentos/estados não suportados exigem ArgumentException ou derivada; construtor
e/ou factory podem recusar o dado inválido antes de criar um gerador utilizável.
Payload é canônico e completo para seu algoritmo/versão: truncamento ou bytes
sobrando não são ignorados. A fixture fixa o primeiro formato em versão 1,
mas **não escolhe algoritmo, fórmula de seed ou vetor numérico de produção**.
T007 deve documentar algoritmo, codificação/ordem de bytes e derivação dos fluxos,
além de registrar mudanças deliberadas de formato. Não usar GetHashCode de string
ou detalhes privados de System.Random como contrato de persistência.

Reflexão existe apenas na fronteira da fixture para localizar esses futuros
tipos em `typeof(RunState).Assembly`, verificar assinaturas públicas e chamar
métodos, desembrulhando a exceção real. Não acessa campos internos de RNGs nem
implementa estado alternativo/fallback. O SetUp exige os dois tipos antes dos
asserts de rejeição, com mensagem explícita **T007_PENDING** se faltarem.

Enquanto esse SetUp falha, os corpos comportamentais dependentes não são
alcançados: os 65 vermelhos demonstram o contrato ainda sem implementação, não
65 defeitos de gameplay nem regras de RNG já aprovadas. T007 pode ajustar nomes
da fronteira por decisão documentada, preservando expectativas e sem skips.

## Execução observada

Cópia nova `Builds/003/T006/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library/helpers/saves herdados. Importação e metadados pelo
Unity; nenhuma alteração de pacote, cena, catálogo ou código de produção.
Comando essencial, com caminhos absolutos na execução:

```text
Unity.exe -batchmode -projectPath <cópia-nova> --burst-disable-compilation
  -buildTarget StandaloneWindows64 -runTests -testPlatform EditMode
  -testFilter QuackQuack.Tests -testResults <editmode.xml> -logFile <editmode.log>
```

| Evidência nova | Resultado |
|---|---|
| Descoberta | **854 casos, 45 fixtures** |
| Testes anteriores | **789 passaram**; fullnames coincidem exatamente com o conjunto da T005, executado novamente |
| RandomStreamStateTests | **65 falharam**, todos com `T007_PENDING`; nenhuma outra fixture falhou |
| Ignorados/inconclusivos | **0/0** |
| Resultado global / processo | `Failed(Child)`, saída **2**, esperada para esta etapa vermelha |
| Compilação da fixture | Fixture compilada e descoberta; falha não é erro de compilação por tipo futuro ausente |

Sem PlayMode/player/Android/build/profiling novos: não se alterou produção, e esta
entrega define os testes de regra. Não transfere aceite físico ou save em processo
novo. Nenhum produtor atual foi integrado ao novo contrato; T007 permanece aberta.
Avisos de importação/encerramento do Editor ficam nos logs; o resultado de teste
não foi apresentado como execução sem qualquer aviso.

Artefatos regeneráveis ignorados: `TestResults/003/T006/editmode.xml`,
`Logs/003/T006/editmode.log`, `editor-exit.txt`, `verification.json` e cópia/build
de teste. Fonte e meta do checkout coincidem com os importados. Todos os arquivos
rastreados preexistentes de Assets/Packages/ProjectSettings ficaram inalterados;
o acréscimo é a fixture/meta. Arquivo Desktop permanece externo.

SHA-256 da fixture:
`058a7f02eada9405bf91bc51d746bf84b430cddc440b6e1439b23ad7bf274073`.
SHA-256 do XML:
`b91dd5b4c7eb571eed988723d8e4f76aa1a7f0600b8fc5b898dd08b662d3e53c`.

## Próximo gate

T007 implementa o gerador/estado exportável e integra os produtores inventariados,
sem reflexão de System.Random, sem novo sorteio durante restore e com os 65 casos
em verde. Deve preservar os 789 anteriores e executar regressões dos produtores
alterados, identificando a nova revisão/algoritmo. Esta task não implementa T007,
geração procedural, automático ou persistência de batalha para encerrar testes.
