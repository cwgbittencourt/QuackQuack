# T023 — Contratos de legibilidade dos atores

31/12/2026. Base `6b43aaf`, Unity **6000.4.3f1**. Escopo exclusivo T023;
referências: FR-004, US2, C3 e V02. T024–T026 não foram implementadas.

## Entrega

[ActorReadabilityTests](../../Assets/QuackQuack/Tests/PlayMode/ActorReadabilityTests.cs)
acrescenta **162 casos PlayMode Editor**, sem alterar runtime, prefabs, cenas,
materiais, ordem de desenho ou dados de combate. O `.meta` novo foi gerado pelo
Unity na cópia de validação e preservado no projeto.

| Grupo | Casos | Aprovados | Falhas previstas T026 |
|---|---:|---:|---:|
| Sete inimigos × oito direções, sprite em pé | 56 | 7 | 49 |
| Mesma matriz: collider, corpo e heading preservados pela apresentação | 56 | 56 | 0 |
| Nova lease do mesmo objeto pooled e nova direção | 7 | 0 | 7 |
| Oito ameaças × XP comum/raro/cura físicos | 24 | 0 | 24 |
| Oito ameaças diante de XP/cura em lote | 8 | 0 | 8 |
| Pato autorado em LakeRun diante das duas apresentações | 1 | 0 | 1 |
| Remover somente direções redundantes de Formiga/Aranha/Vespa | 3 | 0 | 3 |
| Preservar escudo frontal do Besouro | 1 | 1 | 0 |
| Preservar direções existentes das demais espécies testadas | 3 | 3 | 0 |
| Preservar avisos visuais/sonoros de perigo | 3 | 3 | 0 |
| **Total novo** | **162** | **70** | **92** |

As 92 falhas são combinações parametrizadas de contratos pendentes, não 92
defeitos independentes. Permanecem falhas reais de asserção `T026_PENDING`,
sem Ignore, Inconclusive, ExpectedFailure ou inversão do resultado desejado.

## Composição e reprodução

As sete espécies são Formiga, Aranha, Vespa, Besouro, Caramujo, Libélula e Cururu.
O scheduler real estabelece cada heading por perseguição em 0/45/90/135/180/
225/270/315 graus, usando definições/prefabs autorados, SpawnDirector e pools.
A fixture chama o callback de apresentação real para isolar seus efeitos; não
reimplementa steering nem cancela a rotação do inimigo. Os testes de preservação
comparam pose, corpo, collider, bounds e headings do scheduler antes/depois.

O reuso comprova a mesma instância com lease nova, seguida de perseguição em
outra direção. A inspeção do Pato lê LakeRun em preview Editor, sem iniciar uma
segunda sessão, saves ou entrada. Isso verifica o asset autorado, não o fluxo
completo de inicialização da partida.

Sorting usa todos os sprites visíveis dos prefabs físicos, incluindo o satélite
do XP raro, e compara Sorting Layer + Order estritamente. O lote usa o
`BatchedRewardPresentation` real: 1.025 derrotas controladas de miniboss geram
2.050 obrigações independentes, com dois chunks de XP e dois de cura. A fixture
confere sua materialização e malhas, sem substituir batching por um sprite falso.
Não é medição de desempenho nem ensaio de todos os pixels/shaders sobrepostos.

Na base atual, os sprites herdam a rotação física do inimigo, inclusive após
reuso. Recompensas usam ordem 12, acima dos inimigos/chefe (10) e Pato (5).
Os indicadores `Facing` das três espécies ainda estão visíveis. Esses contratos
devem ficar verdes com a T026, preservando os testes de geometria e avisos.

## Execução e limites

Uma única cópia nova em `Builds/Validation003`, somente Assets/Packages/
ProjectSettings; sem importar caches ou helpers T022. Nenhuma build jogável foi
gerada. A comparação SHA-256 de **2.691 arquivos** dessas pastas, incluindo os
dois arquivos novos, não encontrou diferenças entre fonte e cópia ao encerrar.
SHA-256 do teste: `B85ABFBA0AB012FBAA1FEDCD0719A75CD53EFAD7CF49789892F1B8C88ADF99DA`.

Rodada final: **235 casos, 143 aprovados, 92 falhas previstas, zero ignorados**;
nenhuma falha inesperada ou erro de fixture. As regressões relacionadas passaram:

- CartoonActorVisualTests: 4/4.
- CombatArtTests: 4/4.
- EnemyUpdateSchedulerTests: 30/30.
- PickupRewardFlowTests: 35/35.

O processo retorna **2** porque os contratos novos ainda falham legitimamente.
Não é uma execução totalmente verde. A primeira tentativa não compilou por
namespace ausente na fixture, corrigido antes de executar. A primeira rodada
compilada também abriu LakeRun sem RunBootstrap: a inspeção foi corrigida para
preview, e o erro não consta da rodada final. Nenhum desses problemas de
preparação é usado como evidência de defeito no produto.

Reprodução local: Editor em lote, `-runTests -testPlatform PlayMode`, filtro
`QuackQuack.Tests.PlayMode.ActorReadabilityTests` e as quatro classes de regressão
acima separadas por ponto e vírgula. Usar a cópia isolada para preservar o Editor
principal. Logs em `Logs/003/T023/`, resultados em `TestResults/003/T023/`;
rodada final `readability-and-regressions`, fora do Git. Nenhum hook registrado.

T023 conclui a escrita/reprodução dos testes. A correção é T026 e o aceite de
clareza jogável/sorting sob carga, T031. Não houve teste físico, player IL2CPP,
Android, profiling ou aprovação gráfica nesta task. As pendências de hardware
anteriores continuam registradas, inclusive 8BitDo/S23.
