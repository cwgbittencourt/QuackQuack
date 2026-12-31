# T030 — Captura e restauração de inimigos, contato e efeitos

Base: `e1f0b33` (T029). Implementação exclusiva do adapter de produtores da US2.
Não é a entrega do serviço completo de arquivo, menu de continuar ou carga de
todo o mundo; esses incrementos continuam nas tasks de persistência/composição.

## Implementação e contrato de composição

`EnemyEffectsSnapshotAdapter` participa do protocolo T012, na etapa
`EffectsAndRewards`, depois de criar o jogador na etapa Actors. Exporta os
inimigos ativos do SpawnDirector, slots do scheduler e efeitos associados.
A restauração cria pools e um grafo privado inativo, religa atores/avisos/áreas
por EntityId e valida antes de PausedReady. Uma falha desfaz esse grafo sem
adotar ou alterar os objetos da partida original.

O chamador fornece catálogo/settings, jogador privado já restaurado, fábrica
de SpawnDirector corretamente dimensionado e consumidor de recompensas. A
fábrica pertence à composição de mundo/agenda; o adapter apenas religa os slots
ativos, sem reconstruir fila de spawn por novos sorteios. Não há fábrica de
ator arbitrária: os inimigos usam os prefabs autorados e pools do contexto.
`RestoredScheduler.AutomaticTick` começa false para não criar outro dono do
clock; a composição que retoma a sessão define quem avança o produtor.
`Activate()` só é permitido após PausedReady e retomada do RunState.

Na captura, o resolvedor `(instanceId, lease) → EntityId` precisa ser somente
leitura e conhecer autores históricos, inclusive a dona morta de uma teia.
Não se exporta lease como identidade persistente nem se consulta somente a
instância, que pode representar outro inimigo após reuso. O descritor durável
da dona permanece mesmo sem corpo vivo. No restore, autorias válidas recebem
as leases novas; autoria histórica não é atribuída à nova vida do objeto.
O vínculo canônico de combate usa QuackTarget quando presente, permitindo ao
adapter T021 religar seu histórico de acertos ao alvo correto.

| Produtor | Estado preservado |
| --- | --- |
| Inimigo | definição, EntityId/alvo, slot do diretor, vida/máximo, posição física e posição lógica, escala, orientação canônica, velocidade/rotação, tipo/constraints/layer/simulação/sono do corpo, habilitação, supressão de contatos, empurrão/interrupção, escala de encontro, valores de recompensa e ordinal local de dano |
| Scheduler | habilitação, clock, tick, correlação, cursor/budget efetivo por configuração, ordem/índices dos slots, heading, ponto travado, NextAttack/NextContact, WarningUntil, ChargeFrom/ChargeUntil e vínculo do aviso |
| Teia/área | EntityId/autoria, definição, índice no array de efeitos, aviso/ativa, idade/duração/restante, raio máximo, slow, origem de voo e destino fixo; raio efetivo/pose derivados da política T029 |
| Áudio do aviso | estado de reprodução e amostra; fica silencioso durante a carga e continua da amostra salva na ativação, sem emitir novo evento de lançamento |

Os DTOs novos são concretos em `RunSessionSnapshot`: EnemyScheduler,
SessionEnemySlot, EnemyRuntime e EnemyField. Teias permanecem em SpiderWebs;
outros efeitos do scheduler usam Areas. Campos opcionais não substituem os
produtores já existentes. A validação recusa metadados concretos ausentes,
IDs/slots duplicados ou inválidos, vínculos de aviso quebrados, desacordo de
clocks/raio/política, não finitos e excesso dos pools autorados.

O scheduler legado usa EntityId da área e sua correlação própria, não possuía
ordinal de ataque por teia. Para esses registros concretos, AttackOrdinal
permanece 0, sem inventar um número a partir da lease. Ataques de outros
produtores continuam exigindo o ordinal; uma onda do principal não pode se
declarar campo de inimigo para dispensá-lo. Os ordinais globais do envelope
continuam sendo responsabilidade do compositor/registry de identidades.

A correlação de dano de PooledEnemy deixou de ser contador estático do processo:
é local à entidade/ciclo, exportável e restaurável. O reset começa o ordinal da
nova entidade em zero. Assim, restaurar uma partida não rebobina um contador
global de outra partida nem depende do histórico do processo anterior.

## Testes e correções encontradas

As fixtures originais T024/T025 foram estendidas, não substituídas por um resolver
de teia/contato. O helper compartilhado apenas prepara o envelope/IDs e o jogador
restaurado; o scheduler, dano, slow, leases e pools são os concretos do jogo.
O caso de contato parte da cena de produção e captura pela barreira T011 real.
Ele compara dano elegível e vida a cada tick de continuação, incluindo a
invulnerabilidade restante e três intervalos de contato, sem reiniciar a regra.

Coberturas novas: voo, abertura e teia ativa; sobreposição de duas autoras;
dona morta com/sem instância reutilizada; pausa sem consumir idade; clocks de
aviso/rastro/investida; inimigo escalado/ferido sob empurrão; hit ledger do Quack;
metadados inválidos; rollback; movimento nativo pausado; despawn/reuso após
restaurar, sem herdar 2× e com recompensa única na derrota subsequente; recusa de
diretor de outra sessão sem descartá-lo; produtor desabilitado preservado.

Os round-trips expuseram perda de pose e de velocidade em Rigidbody2D inativo.
A pose agora é aplicada a Transform e corpo sem reler uma posição nativa ainda
indisponível; movimento/sono permanecem armazenados até ativar. A reativação
reaplica constraints e movimento após Awake. Ângulos equivalentes de −180°/180°
têm representação canônica na captura, sem truncar direções pequenas.
Os primeiros erros de descritores e captura fora da barreira eram da fixture e
foram corrigidos sem dispensar validações do produto.

Rodadas intermediárias locais: 65/65 regressões iniciais; 14/14 novos casos antes
da ampliação de cenários; 144/144 dirigidos; depois 149/150 com o caso de velocidade
inativa ainda falhando. Esse caso isolado passou após a correção. Os resultados
completos finais: **1.246/1.246 EditMode** e **1.055/1.055 PlayMode**, zero falhas
ou ignorados, ambas as execuções com saída 0. Incluem 56/56 de teias, 24/24 de
contato, 36/36 do scheduler, 12/12 de PooledEnemy, 24/24 do adapter do principal
(152/152 nesses cinco grupos) e 170/170 de legibilidade. São 28 casos novos
PlayMode em relação à T029. A última rodada está em `reviewed-editmode.xml` /
`reviewed-playmode.xml`; as rodadas intermediárias permanecem locais para rastrear
as correções.

Comparação SHA-256 final de **2.717 arquivos** de Assets/Packages/ProjectSettings
entre fonte e cópia usada nas suítes: **zero diferenças**. Sem hooks registrados
em `.specify/extensions.yml` na entrada ou na saída da implementação.

## Reprodução e limites

Unity **6000.4.3f1**, cópia única reutilizada `Builds/Validation003`. Filtro
dirigido: SpiderWebOwnershipTests, EnemyUpdateSchedulerTests,
AntSustainedContactTests, PooledEnemyTests e PrimaryBuildSnapshotTests;
filtro completo `QuackQuack.Tests`, plataformas de teste EditMode/PlayMode.
XMLs locais em `TestResults/003/T030/`; logs em `Logs/003/T030/`. Esses artefatos,
cache e builds não acompanham o commit. `.meta` dos três scripts novos gerados
pelo Unity; nenhum prefab/cena/asset de conteúdo foi reserializado nesta task.

O round-trip recria objetos e leases no mesmo processo Editor. Não é evidência
de arquivo atômico/backup, carga em processo novo, IL2CPP, Android ou desempenho.
Filas/RNG de spawn, arena/boss/refúgios, mundo, recompensas e demais produtores
continuam com T041/T054 e os gates de cobertura/composição T061/T068–T072.
Não se alegou que salvar durante batalha já está disponível no produto normal.
T031 continua responsável pelo aceite jogável US2; 8BitDo/S23 segue adiado.
