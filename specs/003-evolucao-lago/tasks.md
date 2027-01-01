# Tasks: Evolução do Lago

**Input**: [spec](spec.md), [plan](plan.md), [decisões](decisions.md), [pesquisa](research.md), [modelo](data-model.md), [contratos C1–C9](contracts/gameplay-contracts.md), [quickstart](quickstart.md).
**Status**: T001–T033 concluídas no escopo de cada task. T033 adiciona 39 contratos EditMode em red esperado por APIs T034/T035 ausentes; regressão completa: 1.248 aprovados, 39 red, zero ignorados/falhas inesperadas. Evidências em [T033](test-report-t033.md). T032 consolida parâmetros/documentação em [world-budget.md](world-budget.md), sem runtime ou novo aceite de desempenho. T031 validada fisicamente no Windows/Xbox disponível, incluindo contato, teia revisada e clareza com 150 atores; 1.248/1.248 EditMode e 1.058/1.058 PlayMode aprovados. Android, teclado e outros controles pendentes. Evidências atuais em [validação US2](validation-us2.md). Os números seguintes são históricos da T030. T030 implementa o adapter de inimigos/contato/efeitos: religações por EntityId, novos ciclos do pool, clocks e teia em voo/expansão, sem dano/recompensa na carga. 56/56 testes de teias, 24/24 de contato e 170/170 de legibilidade verdes. Suítes completas: 1.246/1.246 EditMode e 1.055/1.055 PlayMode, sem falhas/ignorados. T029 integra a arte/lançamento conforme revisão do usuário; T027 concluiu investigação sem reproduzir dano único ou alterar combate. T022 validada no Windows/Xbox Series; teclado, outros controles e Android permanecem pendentes, sem aceite inferido. Reteste do ajuste exclusivo do laboratório T022 dispensado pelo usuário. T034–T107 pendentes. Evidências em [T030](test-report-t030.md), [T029](test-report-t029.md), [manifesto](art-audio-manifest.md) e [validação US1](validation-us1.md); sem alegar save completo, carga em novo processo, novo aceite físico/Android ou feature concluída.
**Base**: `42117fb`; IDs locais da feature **003**. Não substituir tasks da 001/002.
**Tests**: obrigatórios pela spec/constituição; regras, integração, player, save em novo processo, entrada física, gameplay e desempenho são evidências distintas.
**Execution**: uma task por solicitação ou intervalo explícito; validar, registrar limitações, atualizar somente checkbox executado e fazer commit lógico. Não executar esta lista inteira automaticamente.

## Format: `[ID] [P?] [Story?] Description`

- `[P]` indica arquivos distintos e trabalho independente **após os pré-requisitos da fase**; não autoriza pular dependências nem usar agentes automaticamente.
- `[USn]` corresponde à história da spec, obrigatório nas fases por história. Setup/fundação/polish não usam story label.
- Caminhos novos são nomes de implementação propostos; conferir assemblies existentes antes de criar, sem duplicar responsabilidade. Todos são relativos à raiz.
- `.meta` preservados; cenas/prefabs/assets/importações gerados via Unity. Não versionar caches, builds, logs ou resultados regeneráveis. Fonte Desktop Melhorias2.md permanece fora do Git.
- Testes de defeitos devem demonstrar a falha real antes da correção; falha de compilação da fixture não comprova causa. Tasks de testes novas podem permanecer com casos falhando até implementação correspondente, sem remover invariantes.
- Cláusulas entre aspas reproduzem restrições do modelo; o estado completo de cada entidade, também seus campos sem limites numéricos, é obrigatório nos capturadores/restauradores associados.

## Phase 1: Setup e evidência inicial

**Objetivo:** baseline identificada e inventário de efeitos/estados antes de modificar o produto.

- [x] T001 Registrar baseline003 em `specs/003-evolucao-lago/baseline.md`, com revisão/conteúdo/seed, suítes e produto normal Windows/Android quando disponível, desempenho comparável 200/400/900s, disponibilidade de aparelhos e limites; usar cópia nova e não transferir aceites históricos.
- [x] T002 Inventariar efeitos do Quack/passivas/relíquias/evolução e todos os produtores de estado em `specs/003-evolucao-lago/state-inventory.md`: propriedade/clock/RNG/IDs, campos para snapshot e ordem Update/FixedUpdate; reproduzir composição inicial e coletar caso de contato da Formiga sem presumir defeito por inspeção.
- [x] T003 Especificar limites técnicos verificáveis e cenários de referência em `specs/003-evolucao-lago/validation-matrix.md`: budgets de streaming/atores/ledger/filas/save, tolerâncias físicas, fixture de continuação de comandos e campos de comparação exata; valores de orçamento sustentados pela T001, não suprimir recompensas para cumprir meta.

**Checkpoint:** baseline, inventário e critérios suficientes para alterar identidades/ticks sem perder estado.

## Phase 2: Fundação compartilhada

**Bloqueio:** concluir T001–T012 antes das histórias. Não criar mundo/ataques com estado impossível de exportar.

- [x] T004 [P] Criar `Assets/QuackQuack/Tests/EditMode/SimulationIdentityTests.cs` cobrindo SessionId, EntityId crescente, NextEntityId, relações e ordinais; rejeitar duplicação/restauração de IDs e distinguir identidade durável de lease/instanceId.
- [x] T005 Implementar identidades lógicas e registry em `Assets/QuackQuack/Core/Run/SimulationIdentity.cs`, com restrição "EntityId crescente não reutilizado na sessão"; preservar proteções de lease dos pools e comprovar T004.
- [x] T006 [P] Criar `Assets/QuackQuack/Tests/EditMode/RandomStreamStateTests.cs` para exportação/importação e próximo sorteio de cada fluxo, versões inválidas e independência de terreno/spawn/drops/ofertas/autoescolha.
- [x] T007 Implementar gerador/adapter de estado exportável em `Assets/QuackQuack/Core/Shared/RandomStreamState.cs`, registrando algoritmo/versão/estado completo, e integrar nos produtores inventariados; "Seed sozinha não é estado de uma sequência já consumida", sem reflexão de System.Random ou novos sorteios no restore.
- [x] T008 [P] Criar `Assets/QuackQuack/Tests/EditMode/RunSessionSchemaTests.cs` para campos/IDs/vínculos, finitude, quantidades/tamanho e incompatibilidade SchemaVersion/ContentRevision/GeneratorVersion; validar defaults sem iniciar entidades.
- [x] T009 Definir DTOs puros do envelope/snapshot em `Assets/QuackQuack/Core/Run/RunSessionSnapshot.cs`, incluindo todos os estados do modelo, clocks/acumuladores e agenda, com schema e limites da T003; preservar "nenhum botão segurado ou submit pendente é reativado".
- [x] T010 Criar `Assets/QuackQuack/Tests/PlayMode/StableCaptureBoundaryTests.cs` para corrida Update/FixedUpdate, fila de comandos, RNG/eventos/claims e pausa durante tick; capturar sem avançar simulação nem resolver oferta e sem mistura de frames.
- [x] T011 Implementar barreira de captura estável em `Assets/QuackQuack/Systems/Run/SimulationCaptureCoordinator.cs`, coordenada com RunDirector/PlayerController: concluir produtores/etapa física corrente, congelar domínio e exportar clocks/acumuladores; regressões físicas anteriores continuam válidas, sem trocar solver/engine silenciosamente.
- [x] T012 Implementar protocolo/registry de participantes em `Assets/QuackQuack/Systems/Save/SessionSnapshotRegistry.cs`, com exportação sem eventos de domínio, validação prévia e modo Restore no bootstrap; ensaio de produtor fake pela T010 garante uma captura consistente e rollback antes de publicar sessão.

## Phase 3: US1 — Principal e build (P1)

**Goal:** um principal manual frontal com custo fixo 40 e bloqueio por esgotamento até 75%, sem limite de usos, e quatro armas no total.
**Independent test:** nova partida, alvos frente/atrás, limite/recuperação e preenchimento/evolução dos slots nas entradas suportadas.

- [x] T013 [P] [US1] Criar `Assets/QuackQuack/Tests/EditMode/PrimaryAttackStateTests.cs`: recoveryThreshold=0,75, lock só por esgotamento, fronteiras74,99/75%, saldo negativo, terceiro/quarto com reserva positiva sem bloqueio, ticks posteriores, custo negado e recomposição de capacidade sem bypass (contrato revisado pelo usuário na T017).
- [x] T014 [P] [US1] Criar `Assets/QuackQuack/Tests/EditMode/BuildSlotPolicyTests.cs` para "AdditionalWeaponCapacity=3, PassiveCapacity=6", principal reservado, Bumerangue por escolha, evolução no mesmo slot e oferta sem saída/armas maximizadas/banidas.
- [x] T015 [P] [US1] Criar `Assets/QuackQuack/Tests/PlayMode/PrimaryAttackIntegrationTests.cs` cobrindo uma onda/cobrança por borda, segurar botão, setor frente/atrás, sem Quack circular/runner paralelo, efeitos migrados e evolução manual com passivas/relíquias.
- [x] T016 [US1] Definir e autorar dados do principal em `Assets/QuackQuack/Content/Weapons/PrimaryAttackPolicyDefinition.cs` e gerador `Assets/QuackQuack/Editor/PrimaryAttackSetup.cs`: inventário T002 vira matriz efeito-origem/destino, custo/cooldown/regen editáveis; obter revisão de valores antes de integrar. Custo/limite iniciais substituídos pela correção explícita D1 na T017.
- [x] T017 [US1] Implementar estado/resolução manual em `Assets/QuackQuack/Core/Combat/PrimaryAttackState.cs` e adaptar `Assets/QuackQuack/Gameplay/Player/PlayerController.cs`/`Assets/QuackQuack/Gameplay/Weapons/WeaponRunner.cs`: uma tentativa por borda, empurrão/reflexão/interrupção elegíveis só no setor e evolução fora do agendamento automático; comprovar T013/T015. Revisão explícita do usuário: custo fixo 40, lock só por esgotamento até 75% e pulso vermelho por tentativa bloqueada.
- [x] T018 [US1] Separar políticas de slots em `Assets/QuackQuack/Core/Progression/BuildState.cs`, mantendo quatro armas/seis passivas, origem substituída por evolução e identidade de principal; comprovar T014 sem alterar todos os consumidores de SlotLimit indiscriminadamente. Política comprovada; dois casos de oferta vazia/PULAR permanecem explicitamente na T019.
- [x] T019 [US1] Integrar composição/ofertas em `Assets/QuackQuack/Gameplay/Upgrades/LakeBuildProgression.cs` e `Assets/QuackQuack/Systems/Upgrades/UpgradeSystem.cs`: principal por ID explícito, sem Bumerangue inicial; respeitar slots/banimentos/recursos e PULAR elegível sem recompensa inventada.
- [X] T020 [US1] Aplicar matriz migrada e visual em `Assets/QuackQuack/Presentation/Weapons/WeaponVisuals.cs` e geradores de conteúdo existentes: arcos sem funil, área real/efeitos uma vez, sinais de lock75% no HUD; preservar seis armas/seis passivas/três evoluções e `.meta`. O pulso vermelho por tentativa bloqueada foi solicitado e incluído isoladamente na T017; não duplicá-lo. Revisão do usuário: arcos refinados e orientação por meia-lua com ponta, visível em repouso e reduzida 25% na R3, sem mudar os comandos.
- [X] T021 [US1] Exportar/importar principal/build em `Assets/QuackQuack/Systems/Save/PrimaryBuildSnapshotAdapter.cs`, preservando contagem/lock/cooldowns, direção/onda, progressão/oferta/histórico e hit identity; estender T015 com round-trip antes de avançar. Evidências e limites em [T021](test-report-t021.md).
- [x] T022 [US1] Validar integração e principal jogável Windows/Android disponíveis em `specs/003-evolucao-lago/validation-us1.md`: teclas/controle/toque, N1/N5/evolução, terceiro/quarto, recuperação e slots; registrar hardware ausente pendente, sem aprovar por testes de regras.

**Checkpoint MVP:** T001–T022 fornecem combate/build novos verificáveis sobre a arena existente; não declaram mundo procedural, save completo ou feature concluídos.

## Phase 4: US2 — Clareza, contato e teia (P1)

**Goal:** sprites em pé, atores acima de drops, contato periódico e teia2× sem estado preso.
**Independent test:** oito direções, muitas recompensas físicas/em lote, contato sustentado e duas aranhas com teias.

- [x] T023 [P] [US2] Criar `Assets/QuackQuack/Tests/PlayMode/ActorReadabilityTests.cs`: orientação em oito direções sem alterar collider/heading, sorting de atores versus pickups físicos/batched e remoção apenas de indicadores das três espécies solicitadas.
- [x] T024 [P] [US2] Criar reprodução executável em `Assets/QuackQuack/Tests/PlayMode/AntSustainedContactTests.cs`, usando T002 e composição real, múltiplos AttackIntervals, invulnerabilidade, afastar/retornar e pooled reuse; distinguir falha de fixture de dano realmente perdido.
- [x] T025 [P] [US2] Criar `Assets/QuackQuack/Tests/PlayMode/SpiderWebOwnershipTests.cs` para autoria, entrada/saída/borda, múltiplas teias, morte/expiração/reuso/pausa e fator2 sem multiplicação4×.
- [x] T026 [US2] Corrigir visual/sorting em `Assets/QuackQuack/Gameplay/Player/CartoonActorVisual.cs`, apresentação de pickups e `Assets/QuackQuack/Editor/PolishArtSetup.cs`: desacoplar sprite da rotação física, cobrir batching e manter indicador do Besouro/avisos de perigo; comprovar T023 com geometria preservada.
- [x] T027 [US2] Corrigir somente a causa reproduzida de contato em `Assets/QuackQuack/Gameplay/Enemies/EnemyUpdateScheduler.cs`, respeitando NextContact/AttackInterval e invulnerabilidade; se relato não reproduzir, registrar condições e não inventar alteração de dano; comprovar T024.
- [x] T028 [US2] Implementar estado de teia/autoria e bônus condicional em `Assets/QuackQuack/Gameplay/Enemies/SpiderWebState.cs`, integrado ao scheduler. Regra original de autora viva/teia própria substituída por decisão explícita na T031: todas as Aranhas recebem 2× com Pato em qualquer teia ativa, inclusive após morte da autora até expirar; outras espécies não recebem e sobreposição não acumula. Preservar slow existente e procedência por identidade/lease.
- [x] T029 [US2] Produzir/integrar teia reconhecível via `Assets/QuackQuack/Editor/SpiderWebVisualSetup.cs` e `Assets/QuackQuack/Art/LakeCartoon/Combat/`, com fonte/licença/raio em `specs/003-evolucao-lago/art-audio-manifest.md`; revisar amostra antes da integração final e validar T025.
- [x] T030 [US2] Exportar autoria, contato e efeitos em `Assets/QuackQuack/Systems/Save/EnemyEffectsSnapshotAdapter.cs`, religações por EntityId, clocks/timers, não leases antigas; incluir round-trip e reset nas fixtures T024/T025.
- [x] T031 [US2] Executar roteiro de contato/teia/clareza em `specs/003-evolucao-lago/validation-us2.md` no produto Windows/Android disponível; registrar sorting sob carga e limites de evidência sem inferir dificuldade global.

## Phase 5: US3 — Mundo procedural e cronograma (P1)

**Goal:** Lago contínuo com memória limitada e partida finita 300/600/900.
**Independent test:** mesma seed em ordens de visita distintas, explorar/fronteiras/regresso, spawn/colisão e encontros pelo relógio normal.

- [x] T032 [US3] Consolidar parâmetros técnicos autoráveis do mundo em `specs/003-evolucao-lago/world-budget.md`: dimensão/resolução/raio ativo/prefetch, máximo de regiões, limites de atores/deltas/filas/ledger e budget por frame derivados T001/T003; pinning e simulação fora da view explícitos, sem descarte de estado.
- [x] T033 [P] [US3] Criar `Assets/QuackQuack/Tests/EditMode/ProceduralRegionTests.cs` para seed+GeneratorVersion+RegionKey inteira(x,y), bordas independentes da ordem de visita, conectividade inicial/água/rochas e deltas persistentes.
- [ ] T034 [US3] Criar definições e estado lógico em `Assets/QuackQuack/Content/World/WorldDefinition.cs` e `Assets/QuackQuack/Core/Run/WorldState.cs`, respeitando tetos T032 e contratos de RegionDelta/filas/pinning, sem GameObject por região histórica.
- [ ] T035 [US3] Implementar geração determinística de regiões em `Assets/QuackQuack/Core/Run/ProceduralRegionGenerator.cs` com geometria base/coordenadas e validação de caminho, sem consumir RNG de drops/ofertas; comprovar T033.
- [ ] T036 [US3] Construir arte/física/regiões por `Assets/QuackQuack/Systems/World/RegionGeometryBuilder.cs` e gerador Editor correspondente, ajustando lagoas/rochas ao footprint real; sem collider automático divergente do visual nem criação recorrente irrestrita.
- [ ] T037 [P] [US3] Criar `Assets/QuackQuack/Tests/PlayMode/RegionStreamingTests.cs` para ida/regresso, descarregar/recarregar, pin de Pato/duelo/ataques, limites e persistência de inimigos/projéteis/recompensas sem derrotas/drop novos.
- [ ] T038 [US3] Implementar streaming limitado em `Assets/QuackQuack/Systems/World/RegionStreamer.cs`, com estados lógicos/filas/budgets definidos T032 e pools de apresentação/física; nenhuma região necessária é liberada ou reiniciada para economizar memória; comprovar T037.
- [ ] T039 [P] [US3] Criar `Assets/QuackQuack/Tests/PlayMode/ProceduralContainmentSpawnTests.cs` para travessia/rocha/água, câmera móvel, fronteiras não prontas, corpo inteiro de spawn e regressões de pressão/retomada do Pato fora do retângulo antigo.
- [ ] T040 [US3] Integrar mundo, câmera, spawn e confinamento local em `Assets/QuackQuack/Systems/Run/RunDirector.cs`, `Assets/QuackQuack/Systems/Spawning/SpawnDirector.cs` e geradores de LakeRun: remover premissa de bounds globais finitos, preservar pressão/segurança e comprovar T039 sem clamp visual enganoso.
- [ ] T041 [US3] Capturar/restaurar seed/versão/regiões/deltas/filas e entidades fora da view em `Assets/QuackQuack/Systems/Save/WorldSnapshotAdapter.cs`; restaurar terreno antes de entidades, registrar origem local de coordenadas quando usada e testar ordem de visita/save/regresso.
- [ ] T042 [P] [US3] Criar `Assets/QuackQuack/Tests/EditMode/EncounterTimelineStateTests.cs` para pedidos únicos 300/600/900, pausa, clock não reiniciado, fila especial limitada/ordenada e tempo solicitado versus início efetivo.
- [ ] T043 [US3] Integrar agenda exportável em `Assets/QuackQuack/Core/Run/EncounterTimelineState.cs` e RunDirector, preservando partida finita/vitória após chefe; pedido ocupado aguarda sem duplicar, com motivo de atraso; comprovar T042 e manter interface para duelo US4.
- [ ] T044 [US3] Registrar validação jogável e perfil preliminar de exploração/pinning/memória em `specs/003-evolucao-lago/validation-us3.md`; incluir retorno em região/save, cronograma900s e hardware disponível, sem extrapolar S23 para classes ausentes.

## Phase 6: US4 — Duelo e repertório de minibosses (P1)

**Goal:** três padrões por criatura, arena temporária e repulsão por nível.
**Independent test:** dois minibosses em terrenos distintos, comuns próximos, três habilidades, N1/N4/N5/evolução e encerramentos.

- [ ] T045 [US4] Propor e obter revisão de três AbilityIds distintos por Libélula/Cururu em `specs/003-evolucao-lago/miniboss-design.md`, com preparação/execução/recuperação, escape, dano/intervalos autorados e baseline; exemplos de research.md não são aprovação nem VFX finais.
- [ ] T046 [P] [US4] Criar `Assets/QuackQuack/Tests/EditMode/MinibossAbilityStateTests.cs` para fases/elapsed/remaining/alvo travado/próximos eventos/hit history, cancelamento e round-trip das seis habilidades desenhadas na T045.
- [ ] T047 [US4] Implementar autômatos exportáveis em `Assets/QuackQuack/Core/Combat/MinibossAbilityState.cs` e definições autoradas em `Assets/QuackQuack/Content/Enemies/MinibossAbilityDefinition.cs`, preservando dono/IDs, tempos e três padrões reais por criatura; comprovar T046.
- [ ] T048 [US4] Integrar execução tática Libélula/Cururu em `Assets/QuackQuack/Gameplay/Enemies/MinibossAbilityController.cs` e scheduler/pools existentes: preparação/execução/recuperação sem sobreposição injusta, relógio de simulação/pausa e interfaces de snapshot.
- [ ] T049 [US4] Integrar dados aprovados e visuais/áudio de preparação por `Assets/QuackQuack/Editor/MinibossAbilitySetup.cs`, documentando `specs/003-evolucao-lago/art-audio-manifest.md`; sinal deve representar área/tempo reais, sem modificar Sapo-Rei ou gerar novos inimigos.
- [ ] T050 [P] [US4] Criar `Assets/QuackQuack/Tests/PlayMode/DuelArenaTests.cs` para preparação atômica sobre terreno irregular, barreira/spawn/invasão por investida, comuns presentes, horda externa limitada, pedidos simultâneos e vitória/morte/abandono.
- [ ] T051 [US4] Implementar `Assets/QuackQuack/Gameplay/Enemies/DuelArenaController.cs`/DuelArenaState e integração com agenda/mundo: "Preparing/Active/Finishing/Released", uma arena por vez, deslocar ou suspender comuns com identidade intacta e liberar sem contar como derrotas; comprovar T050.
- [ ] T052 [P] [US4] Criar `Assets/QuackQuack/Tests/PlayMode/MinibossRepulsionTests.cs` para N1–N4 imunes ao empurrão, N5/evolução elegíveis, dano preservado e demais efeitos migrados sem imunidade global indevida.
- [ ] T053 [US4] Aplicar regra de repulsão por nível em `Assets/QuackQuack/Gameplay/Enemies/CombatTargetBinding.cs` e resolução do principal, usando papel/identidade do miniboss e não nome do GameObject; comprovar T052 com ambos os minibosses.
- [ ] T054 [US4] Exportar/importar arena, fila, comuns suspensos, autômatos, boss/refúgios e ataques em `Assets/QuackQuack/Systems/Save/EncounterSnapshotAdapter.cs`; preservar target point/lockedDirection/hits/timers por fase e nova lease lógica, com round-trip integrado.
- [ ] T055 [US4] Validar ameaça, três padrões/escape por espécie e arenas no produto em `specs/003-evolucao-lago/validation-us4.md`; registrar parâmetros e revisões/retestes, sem aprovar dificuldade só por testes ou pelo repertório nominal.

## Phase 7: US5 — Progressão automática (P2, pré-requisito do save completo)

**Goal:** opção de acessibilidade resolve ofertas válidas sem modal e preserva manual.
**Independent test:** modos manual/automático, várias subidas, slots cheios/maximizados e ausência de candidatos.

- [ ] T056 [P] [US5] Criar `Assets/QuackQuack/Tests/EditMode/UpgradeAutoPolicyTests.cs` para ordem estável/RNG dedicado, confirmação uma vez, fila de níveis/budget, não gastar rerrolagem/banimento, PULAR válido sem recompensa nova e mudança de modo só fora de oferta.
- [ ] T057 [US5] Implementar `Assets/QuackQuack/Core/Progression/UpgradeAutoPolicy.cs` e integrar UpgradeSystem usando o mesmo contrato de candidatos/offerId do manual; modo desligado por padrão, sem modal no automático; comprovar T056.
- [ ] T058 [US5] Expor preferência persistente e feedback breve em `Assets/QuackQuack/Presentation/UI/AccessibilitySettingsView.cs`, inicialmente integrados às opções existentes para aceite independente; não automatizar ataque nem criar lógica de elegibilidade na UI.
- [ ] T059 [US5] Capturar oferta/candidatos/recursos/modo e RNG em `Assets/QuackQuack/Systems/Save/UpgradeSnapshotAdapter.cs`, preservando oferta já aberta e preferências atuais; testar round-trip de múltiplos níveis sem confirmação repetida.
- [ ] T060 [US5] Validar ambos os modos no produto em `specs/003-evolucao-lago/validation-us5.md`, incluindo fallback e retomada sem modal indevido/comando Quack, por entradas disponíveis; preparar integração de menu sem depender de US7.

## Phase 8: US6 — Sessão persistente exata (P1, depende de todos os produtores anteriores)

**Goal:** retomar exatamente o gameplay, inclusive em batalha, em novo processo.
**Independent test:** salvar em estados transitórios, encerrar app/processo e carregar pausado com continuação equivalente, sem concessões repetidas.

- [ ] T061 [US6] Conferir cobertura dos adaptadores T021/T030/T041/T054/T059 contra todos os campos do modelo em `specs/003-evolucao-lago/snapshot-coverage.md`; incluir relógios/acumuladores, RNGs, campos privados, contatos, projéteis/áreas, batching/pendências, fases/refúgios e transações antes de implementar carga final.
- [ ] T062 [P] [US6] Criar `Assets/QuackQuack/Tests/EditMode/SessionSaveCodecTests.cs` para validação/versionamento/IDs/tamanho, corrupção/truncamento/interrupção de escrita e backup, sem carregar grafo inválido como sessão válida.
- [ ] T063 [US6] Implementar armazenamento/envelope em `Assets/QuackQuack/Systems/Save/SessionSnapshotService.cs`, separado de SaveData/progressão/perfis, com slot local/temporário/backup e troca atômica verificável; "WaitingStableTick → Capturing → Validating → Writing → Committed" ou Failed; comprovar T062.
- [ ] T064 [P] [US6] Criar `Assets/QuackQuack/Tests/EditMode/SessionProgressTransactionTests.cs` para SessionId/ResultTransactionId, crash entre intenção/commit/invalidação, finalizar o mesmo save duas vezes e consulta do último resultado sem nova concessão.
- [ ] T065 [US6] Implementar reconciliação de sessão/progresso em `Assets/QuackQuack/Systems/Save/SessionProgressTransaction.cs`, reutilizando I/O validado sem supor transação conjunta de dois renames; "Sessão salva permanece até substituição confirmada ou invalidação por fim/abandono da mesma SessionId"; comprovar T064.
- [ ] T066 [P] [US6] Criar `Assets/QuackQuack/Tests/PlayMode/ActorSnapshotRestoreTests.cs` para jogador/inimigos/pools/IDs/novas leases, vida/Fôlego/lock, contato/empurrão/velocidades, efeitos e atributos recalculados uma vez, sem eventos Start normais de criação durante restore.
- [ ] T067 [US6] Implementar reidratação de atores e bootstrap Restore em `Assets/QuackQuack/Systems/Save/ActorSnapshotRestorer.cs`, religações por EntityId, sem restaurar InstanceID/leases literalmente ou consumir RNG; comprovar T066 e os adaptadores existentes.
- [ ] T068 [P] [US6] Criar `Assets/QuackQuack/Tests/PlayMode/AttackSnapshotRestoreTests.cs` para ondas/principal/aura/teias/avisos/projéteis, ida/volta e alvos já atingidos por trecho, dono reciclado e próximo tick de dano, sem limpar ataques para simplificar.
- [ ] T069 [US6] Implementar restauração de armas/ataques em `Assets/QuackQuack/Systems/Save/AttackSnapshotRestorer.cs` e exportação necessária em WeaponRunner/WeaponProjectile/áreas, preservando trajetórias/posições/velocidades/idade/destino/ordinais; comprovar T068.
- [ ] T070 [P] [US6] Criar `Assets/QuackQuack/Tests/PlayMode/RewardSnapshotRestoreTests.cs` para ledger/RewardId, Grounded/Attracted/Claimed/Discarded/pendentes e batching, captura cheia/pausa/fim e tentativa de coleta/derrota duplicada após load.
- [ ] T071 [US6] Implementar `Assets/QuackQuack/Systems/Save/RewardSnapshotRestorer.cs` com estado/valores/posição/autoria e nova associação de views/batching sem reemitir derrota ou sorteio; obrigações não dependem de slots visuais; comprovar T070.
- [ ] T072 [US6] Reidratar mundo, arena, agenda, boss/refúgios e relações em `Assets/QuackQuack/Systems/Save/WorldEncounterRestorer.cs`, usando T041/T054 e novos testes de fase cruzada: terreno antes de entidades, região pinada, comuns externos e pedidos únicos sem reset da batalha.
- [ ] T073 [P] [US6] Criar `Assets/QuackQuack/Tests/PlayMode/SessionRestoreOrchestrationTests.cs` para ordem global, falha em cada estágio/rollback, contatos recompostos sem avanço de gameplay, pausado até Continuar e input antigo eliminado; comparar campos/relacionamentos e próximos eventos segundo T003.
- [ ] T074 [US6] Integrar captura/restauração em `Assets/QuackQuack/Systems/Save/SessionRestoreCoordinator.cs`: "Reading → Validating → Terrain → PoolsAndIds → Actors → Relationships → EffectsAndRewards → TimelineAndUI → PausedReady"; só publicar sessão totalmente validada, incluir opções atuais e oferta salva; comprovar T073.
- [ ] T075 [US6] Endurecer validação/compatibilidade e interface de erro em `Assets/QuackQuack/Systems/Save/SessionSnapshotValidator.cs`, rejeitando valores não finitos, IDs duplicados/ausentes, quantidades inválidas, versões incompatíveis e arquivo excessivo antes de alugar pools; preservar último save recuperável e limpar sessão parcial.
- [ ] T076 [US6] Criar runner de teste em novo processo em `Assets/QuackQuack/Editor/SessionRoundTripValidation.cs`, com cenários portáveis de `Assets/QuackQuack/Tests/PlayMode/SessionCrossProcessTests.cs`: salvar/encerrar/reabrir mesma identidade, comparar snapshot e continuação comandada sem seed-only, tanto Windows quanto Android IL2CPP disponível; laboratório separado do produto normal.
- [ ] T077 [US6] Registrar aceite real de save em batalha em `specs/003-evolucao-lago/validation-us6.md` no produto normal, usando acesso provisório mínimo pela pausa até US7: ataque/transitórios/duelo/chefe, falha e reinícios repetidos; não substituir por checkpoint ou round-trip no mesmo objeto.

## Phase 9: US7 — Menu, pausa, configurações e inventário (P2)

**Goal:** entrada normal pelo menu, ícones separados, build por penas e abandono seguro.
**Independent test:** fluxo completo por teclado/controle/toque, inclusive substituir save, resultados e Cancel sem sessão/pausa indevida.

- [ ] T078 [P] [US7] Criar `Assets/QuackQuack/Tests/PlayMode/MainMenuFlowTests.cs` para Nova/Carregar/Último resultado/Opções/Sobre, estados indisponíveis, sem sessão duplicada e troca de foco/pausa durante carregamento/gravação.
- [ ] T079 [US7] Implementar `Assets/QuackQuack/Presentation/UI/MainMenuView.cs` e `Assets/QuackQuack/Editor/MainMenuSetup.cs`, nova cena gerada via Unity e startup no PrototypeBuildPipeline; iniciar/carregar por US6, versão real/CEMG Games, sem quebrar lista de cenas das fixtures; comprovar T078.
- [ ] T080 [US7] Separar ícones/modais em `Assets/QuackQuack/Presentation/UI/SessionMenusView.cs`, com Pausa informativa/Relíquias e engrenagem Continuar/Salvar/Opções/Abandonar, foco anterior/pilha de contexto e acesso focalizável à engrenagem por controle; Cancel não interrompe commit inválido.
- [ ] T081 [US7] Solicitar imagem de referência das penas, revisar apresentação N1–N5/evolução e registrar resposta em `specs/003-evolucao-lago/pause-inventory-design.md` antes da produção final, sem alegar fidelidade a imagem ainda não recebida.
- [ ] T082 [US7] Implementar ícones/penas e testes de nível/evolução em `Assets/QuackQuack/Presentation/UI/PauseInventoryView.cs` e `Assets/QuackQuack/Tests/PlayMode/PauseInventoryTests.cs`, usando build real, imagem aprovada e geometria responsiva sem números de nível divergentes.
- [ ] T083 [P] [US7] Criar `Assets/QuackQuack/Tests/PlayMode/SessionAbandonmentFlowTests.cs`: cancelar preserva sessão/save, confirmar invalida somente mesma SessionId e registra parcial uma vez, Nova confirma substituição e Último resultado é consulta sem ganho.
- [ ] T084 [US7] Integrar confirmação/resultado/retorno ao menu em `Assets/QuackQuack/Presentation/UI/SessionConfirmationView.cs`, usando US6 e regras de progressão vigentes; aviso identifica perda da sessão, não da carteira/perfis; comprovar T083.
- [ ] T085 [US7] Integrar Opções com perfis/controle/acessibilidade em `Assets/QuackQuack/Presentation/UI/SessionOptionsView.cs`, disponível também sem sessão no menu, preservando alterações atuais após load e propriedade da pausa; prever volume master/música/efeitos para US8 sem falsa funcionalidade sonora.
- [ ] T086 [P] [US7] Criar `Assets/QuackQuack/Tests/PlayMode/SessionMenusLayoutInputTests.cs` para grafos de foco, hotplug nos novos contextos, confirmação única sem Quack, quatro proporções/recortes e duas paisagens, com estados Save/Load/erro e inventário máximo.
- [ ] T087 [US7] Integrar layouts/bindings/Safe Area pelo `Assets/QuackQuack/Editor/SessionMenusSetup.cs` e views/entrada existentes, corrigindo falhas T086 e mantendo teclas/sul/leste/pausa/Relíquias coerentes; não declarar aceites físicos por injeção sintética.
- [ ] T088 [US7] Registrar matriz física e visual em `specs/003-evolucao-lago/validation-us7.md`, incluindo teclado/toque/modelos de controle, menu sem sessão, salvar/carregar/abandonar e quatro proporções/duas paisagens; hardware ausente pendente.

## Phase 10: US8 — Identidade e áudio (P3)

**Goal:** logos/ícones aprovados e trilha/efeitos por contexto, pausa/playhead e volumes persistentes.
**Independent test:** abertura, menus, partida, duelos/chefe e resultados, repetindo pausa/load/reinício com volumes alterados.

- [ ] T089 [US8] Confirmar grafia do título, referências e amostras de CEMG Games/logo/ícones em `specs/003-evolucao-lago/brand-design.md`, com resposta explícita antes da integração final; não presumir licença para substituir apresentação Unity obrigatória.
- [ ] T090 [US8] Produzir assets de marca aprovados em `Assets/QuackQuack/Art/Branding/` com fontes/licença/exportações/recortes/tamanhos e registro em `specs/003-evolucao-lago/art-audio-manifest.md`; verificar ícones pequenos PC/Android e acentos/transparência.
- [ ] T091 [US8] Integrar abertura/logo/ícones via `Assets/QuackQuack/Editor/BrandingSetup.cs`, cenas de menu e settings serializados pelo Unity; preservar .meta e validar startup/splash/versão Sobre nos dois produtos.
- [ ] T092 [US8] Definir/adquirir e aprovar repertório menu/partida/miniboss/chefe/vitória/resultados vitória e derrota mais SFX em `specs/003-evolucao-lago/audio-design.md`; registrar autoria/licença, faixas distintas ou compartilhadas, transições e importação/budgets antes de integrar arquivos finais.
- [ ] T093 [P] [US8] Criar `Assets/QuackQuack/Tests/PlayMode/MusicContextTests.cs` para prioridade "terminal > chefe > duelo > partida", menu sem sessão, pausa efetiva/playhead, fades/loops, fonte única e retorno de sistema sem duplicação.
- [ ] T094 [US8] Implementar `Assets/QuackQuack/Presentation/Audio/MusicDirector.cs` com ownership de contexto, voz musical limitada, transições/pausa real do playhead e eventos de sessão existentes; comprovar T093, sem usar volume zero como substituto de pausa.
- [ ] T095 [US8] Integrar músicas/SFX aprovados em `Assets/QuackQuack/Audio/` e roteamento/pools via `Assets/QuackQuack/Editor/AudioSetup.cs`, substituindo provisórios correspondentes com sinais de perigo preservados e limites medidos, sem criar fontes a cada cena/ataque.
- [ ] T096 [US8] Implementar preferências/UI de áudio em `Assets/QuackQuack/Systems/Save/AudioPreferencesStore.cs` e SessionOptionsView: "valores finitos normalizados", master/música/SFX separados do snapshot, disponíveis no menu/partida e preservados após carregar.
- [ ] T097 [P] [US8] Criar `Assets/QuackQuack/Tests/PlayMode/MusicSnapshotRestoreTests.cs` para contexto/clip/posição salvos, load pausado, preferência de volume atual e sucessivas cargas/transições sem faixas duplicadas.
- [ ] T098 [US8] Exportar/restaurar contexto/playhead em `Assets/QuackQuack/Systems/Save/MusicSnapshotAdapter.cs`, ligar etapa de mídia ao restore sem iniciar música indevida antes de PausedReady; comprovar T097 e repetir os casos de save em novo processo afetados.
- [ ] T099 [US8] Registrar aceite visual/sonoro de cada contexto e versão/ícones em `specs/003-evolucao-lago/validation-us8.md` nos produtos Windows/Android disponíveis, com origem dos recursos e pausa/retomada/volumes/load; não mudar volume/mute do sistema para fabricar gravação.

## Phase 11: Polish e validação transversal

**Objetivo:** fechar evidência de regras/produto/performance/experiência separadamente, mantendo pendências reais.

- [ ] T100 Comparar baseline e candidatos de chance de cura/danos/intervalos com playtests em `specs/003-evolucao-lago/balance-report.md`, registrando seed/mortes/drops/coletas/dano/duração/decisões e valores explicitamente aprovados; não exigir quota de cura em amostra pequena nem tratar 5%/novoSabão como aprovado.
- [ ] T101 Aplicar somente valores aprovados T100 pelos geradores de `Assets/QuackQuack/Editor/Balance003Setup.cs` aos ScriptableObjects correspondentes e executar regressões afetadas; preservar cura15%, miniboss50% e chefe sem XP/cura salvo revisão explícita de produto, sem números duplicados na UI.
- [ ] T102 Executar suítes completas, descoberta por classe, validador e seleção portátil em players Windows/Android IL2CPP, construir/iniciar produto normal e registrar em `specs/003-evolucao-lago/validation-report.md`; incluir novos testes/save em novo processo e lista de cenas correta, zero falhas/ignorados exigidos ou pendência explícita.
- [ ] T103 Medir antes/depois 200/400 e 900 s com streaming/regresso/duelos/água/drops/áudio/save/load, CPU/GPU/FPS/p95/p99/GC/memória/regiões/filas/latências em `specs/003-evolucao-lago/performance-report.md`; validar budgets T003/T032, não medir junto de compilador sem registrar interferência, corrigir/retestar regressões sem perder estado.
- [ ] T104 Executar matriz física completa de entradas, hotplug/touch e novas telas, quatro proporções e duas paisagens reais, registrando por modelo em `specs/003-evolucao-lago/validation-report.md`; Android intermediário/entrada e 8BitDo/S23 ausentes continuam pendentes, sem reaproveitar aceite002 como rodada003.
- [ ] T105 Realizar rodada de gameplay com pelo menos cinco participantes e cobertura de principal/armas/passivas/evoluções, três padrões por miniboss, exploração/autoescolha/save/menus, justiça e desejo de repetir em `specs/003-evolucao-lago/playtest-report.md`; identificar builds/entradas/falhas/retestes sem aprovar pela média ou resposta genérica.
- [ ] T106 Consolidar FR/SC/contratos/tasks→evidência e pendências em `specs/003-evolucao-lago/validation-report.md`, atualizar `README.md` e `specs/003-evolucao-lago/quickstart.md` com comandos/versões/campos de snapshot/hardware/resultados reais; arquivo Desktop permanece externo e gates históricos não são encerrados por inferência.
- [ ] T107 Reconciliar spec/plano/tasks/modelo/contratos/manifesto/constituição e catálogo em `specs/003-evolucao-lago/convergence-report.md`, listando lacunas/aceites e eventuais mudanças de escopo aprovadas; nenhuma implementação extra automática, .meta preservados e somente tarefas efetivamente validadas marcadas.

## Dependencies & Execution Order

```mermaid
flowchart TD
    Setup[Setup T001–003] --> Foundation[Fundação T004–012]
    Foundation --> US1[US1 T013–022: MVP]
    US1 --> US2[US2 T023–031]
    US2 --> US3[US3 T032–044]
    US3 --> US4[US4 T045–055]
    US1 --> US5[US5 T056–060]
    US4 --> US6[US6 T061–077]
    US5 --> US6
    US6 --> US7[US7 T078–088]
    US7 --> US8[US8 T089–099]
    US8 --> Polish[Polish T100–107]
```

- **Prioridade versus dependência:** US6 é P1, porém precisa do estado de todos os produtores anteriores, inclusive oferta/RNG da US5/P2; seguir essa exceção de integração do plano, sem reduzir sua prioridade de produto.
- Sequência padrão: ordem dos IDs, com testes antes da implementação correspondente. Marcadores `[P]` só indicam que a preparação dos testes em arquivos próprios pode ocorrer na mesma onda após setup da fase; execução compartilhada do Editor deve ser sequencial.
- Fundação: T004/T006/T008/T010 podem preparar fixtures distintas depois de T003; execução de cada teste depende dos contratos/types necessários. T005/T007/T009/T011/T012 integram sequencialmente sem concorrência nos produtores.
- US3 inicia após US2; US4 após US3. US5 pode ser desenvolvida após US1 em paralelo lógico com US2–US4, mas alterações em UpgradeSystem/build/registry exigem coordenação e integração sequencial.
- US6 integra depois de T021/T030/T041/T054/T059. Capturadores são implementados por história e não adiados integralmente até US6. T076 usa identidade de validação única entre processos, sem limpar dados para mascarar falhas.
- US7 depende de save/auto funcionais; US6 usa acesso provisório pela pausa para aceite independente. US8 integra mídia depois de fluxo estável; sua extensão de snapshot exige reexecução apenas dos testes afetados e do gate final.
- T100 prepara comparação final após US1–US8; T101 aplica decisão. T102–T105 têm gates próprios e podem preparar relatórios/casos em paralelo após código estabilizado, mas builds/capturas/aparelhos compartilhados são usados em sequência. T106/T107 consolidação sem fechar validação não executada.

## Parallel execution examples

| Fase/história | Exemplo autorizado após pré-requisitos | Limite |
|---|---|---|
| Fundação | Preparar T004/T006/T008/T010 em arquivos próprios | Registro de tipos/clocks/produtores e execução Unity integrados sequencialmente |
| US1 | T013/T014/T015: fixtures de estado, slots e integração | Implementações T017–T021 tocam produtores comuns; não rodar simultaneamente |
| US2 | T023/T024/T025: visual, contato e teia | Scheduler e gerador artístico são compartilhados; integrar um ajuste por vez |
| US3 | Casos puros T033 e preparação dos casos T037/T039/T042 | Usar contratos definidos na fase; produção/Editor/streaming dependem da geometria e limites |
| US4 | Preparar T046/T050/T052 após T045 | Arena e ataques exigem dados/identidades implementados para executar |
| US5 | Preparar T056 após US1, enquanto outro incremento produz conteúdo | AutoPolicy não pode concorrer com mudanças de elegibilidade/slots |
| US6 | T062/T064 e fixtures T066/T068/T070/T073 | Adaptadores/restauradores e bootstrap com ownership único; nenhum Editor concorrente |
| US7 | Preparar T078/T083/T086 e obter referência T081 | Cena/menu/foco e callbacks são integração sequencial |
| US8 | Aprovar marca T089 e áudio T092 em pesquisas de conteúdo independentes; preparar T093/T097 | Aquisição/geração não implica integração sem licença/aceite; música/snapshot sequenciais |

## Implementation Strategy

MVP: **T001–T022**, fundação e US1 em arena existente; parar para revisar controle
ativo, Fôlego e slots antes de ampliar o mundo. Entregas seguintes são independentes
nos roteiros indicados, mas usam os pré-requisitos explícitos; não simular independência
arquitetural onde persistência/mundo/arena compartilham estado.

Cada implementação de gameplay executa teste proporcional e roteiro jogável;
cada ampliação de carga precisa profiling/aparelho real. Documentar bloqueio sem
marcar aceite pendente, manter testes/fixtures com seus `.meta` e gerar serializados
no Unity. Sem nova engine/pacote, DOTS/ECS/Jobs/Burst, bioma, personagem ou monetização.

## Coverage Summary

| Requisito | Tasks principais | Critérios/contratos |
|---|---|---|
| FR-001 | T002,T015–017,T020–022 | SC-001/002; C1 |
| FR-002 | T013,T016–017,T021–022 | SC-002; C1 |
| FR-003 | T014,T018–019,T021–022,T056–060 | SC-001; C2 |
| FR-004 | T015,T020,T023,T026,T031 | SC-003; C1/C3 |
| FR-005 | T024,T027,T031,T100–101,T105 | SC-003/011; C3 |
| FR-006 | T025,T028–031 | SC-003; C3 |
| FR-007 | T032–041,T044,T103 | SC-004/010; C4 |
| FR-008 | T042–044,T050–051,T054–055,T072 | SC-005; C4 |
| FR-009 | T045–049,T052–055,T100–101 | SC-005/011; C5 |
| FR-010 | T050–051,T054–055,T072 | SC-005/007; C5 |
| FR-011 | T056–060,T073–074 | SC-006; C2 |
| FR-012 | T064–065,T078–079,T083–084 | SC-009; C7/C8 |
| FR-013 | T078–080,T085–088,T104 | SC-009; C8 |
| FR-014 | T002–012,T021,T030,T041,T054,T059,T061–077,T097–098 | SC-007; C6 |
| FR-015 | T008–012,T062–065,T073–077 | SC-008; C6/C7 |
| FR-016 | T064–065,T083–084,T088 | SC-008/009; C7 |
| FR-017 | T081–082,T086–088 | SC-009; C8 |
| FR-018 | T089–091,T099,T102 | SC-009; C9 |
| FR-019 | T092–099,T102–104 | SC-009/010; C9 |
| FR-020 | T001,T003,aceites por história,T102–107 | SC-001–011; C9 |

T001 concluída em 22/12/2026: suítes novas 725/725 EditMode e 649/649 PlayMode,
67 assets validados, produtos normais Windows/S23 confirmados e oito capturas
consolidadas em [baseline](baseline.md). Benchmark de 400 abaixo da meta nas duas
plataformas; registro de referência não equivale a aprovação de desempenho.
T002 concluída em 28/12/2026: [inventário](state-inventory.md) de efeitos/estados,
120 fontes de runtime classificadas e 123/123 PlayMode em cópia nova.
Composição inicial reproduzida: Bumerangue N1 e Quack circular manual separado.
Contato periódico da Formiga funcionou nas oito direções do cenário controlado;
nenhuma correção presumida ou implementação de snapshot foi aplicada.
T003 concluída em 28/12/2026: [matriz de validação](validation-matrix.md),
budgets B01–B16/P01–P07/S01–S08, comparador de estado/continuação e 13 cenários
com cobertura dos 20 FR/11 SC/C1–C9; 20 verificações documentais aprovadas.
Limites novos de streaming/save são critérios de engenharia a comprovar nas
tasks próprias, sem aceite de desempenho ou execução antecipada da fundação.
T004 concluída em 28/12/2026: [contrato e execução](test-report-t004.md),
fixture com 59 casos compiláveis, meta gerado pelo Unity e suíte EditMode nova:
725 testes existentes passaram e 59 novos falharam com T005_PENDING, zero
ignorados/inconclusivos. Etapa vermelha prevista; T005 não foi antecipada.
T005 concluída em 28/12/2026: [implementação e validação](test-report-t005.md),
registro por sessão, contadores long sem reutilização/overflow silencioso e
relações/restauração validadas; 789/789 EditMode (64 de identidade, incluindo os
59 da T004) e 96/96 PlayMode de pools/leases/reuso em cópia nova, sem ignorados.
Nenhum guard de pool foi substituído nem integração futura antecipada.
T006 concluída em 28/12/2026: [contrato e execução](test-report-t006.md), 65
casos de estado/continuação/isolamento dos cinco fluxos, meta gerado pelo Unity
e suíte EditMode nova com 789 anteriores aprovados e 65 T007_PENDING, zero
ignorados/inconclusivos. Etapa vermelha prevista; produção não foi alterada.
T007 concluída em 28/12/2026: [implementação e validação](test-report-t007.md),
estado completo versionado dos cinco fluxos, import sem sorteios e integração
com spawn/drops/ofertas atuais; 878/878 EditMode (89 de RNG), 652/652 PlayMode,
build Windows IL2CPP e smoke jogável confirmado pelo usuário. Etapa vermelha
T006 encerrada; restauração completa da sessão continua nas tasks seguintes.
T008 concluída em 28/12/2026: [contrato e execução](test-report-t008.md),
197 casos de schema/versões/grafo/finitude/limites/defaults sem iniciar entidades;
fixture compilada e suíte EditMode nova com 878 anteriores aprovados e 197
T009_PENDING, zero ignorados/falhas inesperadas. Etapa vermelha prevista;
nenhum DTO/validator de produção ou save de sessão foi antecipado.
T009 concluída em 28/12/2026: [implementação e validação](test-report-t009.md),
DTOs puros e preflight de versões/limites/grafo/finitude sem efeitos de gameplay;
1.103/1.103 EditMode, incluindo 225 de schema e os 197 contratos T008. Snapshot
populado validado sem mutação e 27 corrupções recusadas; captura/save/load reais
e entrada limpa no restore continuam nos gates seguintes.
T010 concluída em 29/12/2026: [contratos e execução](test-report-t010.md),
28 casos compilados para barreira, callbacks/claims/comandos/RNG, pausa/oferta,
interleavings nativas e falha sem publicação parcial; produtor fake só nos testes.
Suíte PlayMode completa: 652 anteriores aprovados, 28 T011_PENDING; versão final
da fixture recompilada/reexecutada com os mesmos 28 esperados, zero ignorados
ou falhas inesperadas. Coordenação de produção não foi antecipada.
T011 concluída em 29/12/2026: [implementação e evidências](test-report-t011.md),
coordenador em fronteiras do PlayerLoop com scopes, física retida, clocks e
liberação por dono, sem simulação extra. 1.103/1.103 EditMode, 683/683 PlayMode
e fixture final32/32; build normal Windows IL2CPP validada pelo usuário e sonda
controlada nativa aprovada, com tentativa inicial inconclusiva preservada.
Registry/restore de sessão e save em novo processo permanecem nas tasks próprias.
T012 concluída em 29/12/2026: [protocolo e evidências](test-report-t012.md),
registry selado, preflight/rollback e bootstrap Restore sem criação de partida
normal; 1.103/1.103 EditMode, 718/718 PlayMode e build/teste Windows aprovados.
Restauradores reais e persistência completa continuam nas tasks correspondentes.
T013 concluída em 29/12/2026: [contratos e execução](test-report-t013.md), 42 casos
compiláveis de sequência/lock75%, ticks, custo/cooldown, pausa e capacidade.
EditMode: 1.103 anteriores aprovados e 42 T017_PENDING, sem ignorados ou falhas
inesperadas. Produção não foi alterada e T017 não foi antecipada.
T014 concluída em 29/12/2026: [contratos e execução](test-report-t014.md), 29 casos
de política/build/ofertas e três de catálogo independentes. EditMode final:
1.106 aprovados, 42 T017_PENDING anteriores e 29 T018_PENDING, sem falhas
inesperadas ou ignorados. T018/T019 não foram antecipadas; produção inalterada.
T015 concluída em 29/12/2026: [contratos e execução](test-report-t015.md),
comando/segurar, setor/densidade, migração de efeitos e evolução manual. Suíte
PlayMode inicial: 718 anteriores e quatro testes de apoio aprovados; fixture
final: quatro aprovados e 34 T017_PENDING, sem falhas inesperadas ou ignorados.
Nenhuma implementação de produção ou aceite físico foi antecipado.
T016 concluída em 29/12/2026: [dados e evidências](test-report-t016.md), política
editável, gerador e matriz de migração; perfil custo 50/cooldown 0,3 aprovado antes
do vínculo ao Pato. Envelope de 76.032 combinações sem neutralizar a penalidade;
44 testes novos verdes, 1.150 EditMode aprovados/71 pendências anteriores e 63/63
PlayMode após vínculo. O resolver novo e aceite jogável continuam nas tasks próprias.
T017 concluída em 29/12/2026: [estado/resolução e evidências](test-report-t017.md),
43 casos de estado verdes; 1.196 EditMode aprovados/29 T018_PENDING previstos,
761/761 PlayMode R2 e 76/76 no reteste dirigido R3. Usuário corrigiu D1 durante
playtest para custo fixo 40 e bloqueio somente por esgotamento, com saldo negativo;
regra e pulso vermelho por tentativa bloqueada aprovados no player Windows.
Slots/ofertas, arcos finais, adapters do estado e Android permanecem em T018–T022.
T018 concluída em 30/12/2026: [política de slots e evidências](test-report-t018.md),
22 testes de política aprovados (20 T014 + dois novos), sete dos nove cenários de
ofertas aprovados e três fixtures verdes. EditMode completo: 1.225 aprovados e
duas falhas previstas da T019 por oferta vazia/PULAR, sem ignorados ou falhas
inesperadas; PlayMode: 764/764. Construtor reservado 4/6 disponível, evolução
preserva identidade e quantidade; composição inicial legada até T019. Sem novo
build, aceite físico ou desempenho nesta task de política.
T019 concluída em 30/12/2026: [composição/ofertas e evidências](test-report-t019.md),
principal por política explícita, sem Bumerangue inicial, PULAR para oferta vazia,
uma resolução por nível e schema aceitando esse estado sem mutação. Duas pendências
da T018 resolvidas; 1.229/1.229 EditMode, 766/766 PlayMode e 104/104 no reteste de
integração após ajuste de schema. Build normal Windows IL2CPP e roteiro físico
aprovados pelo usuário; nenhum aceite Android/desempenho inferido. T020/T021/T022
preservadas para visual restante, adapters concretos e aceite transversal.
Próximo incremento sugerido: `/speckit-implement 003 T034`. Pendências de hardware/participantes/retorno Android
das features anteriores permanecem em suas próprias tasks.

T020 concluída em 30/12/2026: [arcos, orientação e evidências](test-report-t020.md).
Usuário confirmou o funcionamento e aprovou o desenho dos arcos. O orientador
de meia-lua com ponta foi reduzido 25% na revisão R3, preservando orientação e
geometria do ataque. Nova conferência física do tamanho final não foi inferida
dos testes dirigidos; T022 permanece responsável pelo aceite transversal.

T021 concluída em 30/12/2026: [adapter e round-trips](test-report-t021.md),
incluindo captura estável, evolução, fôlego negativo/limiar posterior, ofertas e
RNG, identidades novas, input neutro, pose/movimento pausados e rollback. A
reidratação completa de ataques ativos continua em T061/T068–T069; o adapter
recusa PausedReady quando faltam projéteis, em vez de descartá-los. Sem nova
entrada física ou aceite Android; T022 e os gates de persistência permanecem.
