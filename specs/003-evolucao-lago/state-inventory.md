# Inventário de efeitos e produtores de estado — 003 / T002

Referência: `76b8fee`, runtime herdado de `1fba7a4`, Unity **6000.4.3f1**.
Inspeção e reprodução em **28/12/2026**, Windows. Escopo exclusivo T002;
[baseline T001](baseline.md), [modelo](data-model.md),
[contratos C1–C9](contracts/gameplay-contracts.md) e [decisões](decisions.md).

Este documento descreve o produto existente e os campos que seus futuros
adaptadores precisam considerar. Não implementa principal frontal, identidades,
RNG exportável, barreira de captura, save de sessão ou correção da Formiga.
As regras futuras aprovadas não são apresentadas como comportamento já integrado.

## 1. Evidência da composição inicial

Reprodução PlayMode carregando **RunBootstrap → LakeRun**, seed **42**, save de
progressão temporário novo, sem reutilizar relíquias equipadas do usuário:

| Observação | Resultado novo |
|---|---|
| Build inicial | Uma arma: `bumerangue`, N1; zero passivas |
| Ataque automático | Um projétil emitido com alvo válido e avanço do runner |
| Ação manual | `PlayerController.ActivateQuack`, fora de `BuildState.Weapons` |
| Alvo à esquerda, runner desativado para isolar | Formiga HP 8→4, Fôlego 100→65, interrupção 1,2 s, empurrão (-4,0) |
| Build após a ação manual | Continua com uma arma, Bumerangue N1 |

O alvo lateral não testa sozinho todos os ângulos de uma onda; a geometria
circular é confirmada pelo `OverlapCircle` sem filtro angular em
[PlayerController](../../Assets/QuackQuack/Gameplay/Player/PlayerController.cs).
Não há um Quack frontal equipado por padrão nem duas armas simultâneas de build.
[LakeBuildProgression.Start](../../Assets/QuackQuack/Gameplay/Upgrades/LakeBuildProgression.cs)
adiciona `catalog.Weapons[0]`; o primeiro item do
[catálogo](../../Assets/QuackQuack/Content/Catalogs/PrototypeBuildCatalog.asset) é
Bumerangue. O Quack frontal é outra arma do catálogo, executada automaticamente
por [WeaponRunner](../../Assets/QuackQuack/Gameplay/Weapons/WeaponRunner.cs).

O primeiro ensaio privado passou contato e falhou na expectativa de emissão
imediata do Bumerangue. A sonda foi ajustada para fixar o jogador no centro,
configurar o binding do alvo e avançar o runner além do cooldown inicial.
Nenhuma dessas preparações foi aplicada ao produto. A tentativa anterior está
preservada; não foi classificada como regressão do jogo nem isolada uma causa
única para ela. O reteste dos dois casos passou.

## 2. Matriz de efeitos: origem atual e destino planejado

### Quack manual circular versus arma frontal

| Efeito | Origem/consumidor atual | Dependências e deduplicação | Destino da US1, ainda não implementado |
|---|---|---|---|
| Solicitação manual | `PlayerController.Update → ApplyCommand`, borda `QuackPressed`; OR de `requestedQuack` até FixedUpdate | Contexto de input/pausa, jogador vivo; comandos limpos ao pausar/desativar | Uma tentativa por borda para o principal frontal; não manter runner automático paralelo |
| Custo/recuperação | `BreathSystem` via `PlayerController.FixedUpdate` | Base capacidade 100, custo 35, recuperação terra/água 12/24; aceita reserva positiva insuficiente e limita a zero; cooldown 0,3 s no clock local | Conservar efeitos elegíveis, integrar política autorada e lock D1; não inventar valores nesta task |
| Dano | `QuackSystem.TryHit`, aplicado pelo controlador | Base 2; reserva cheia antes do consumo multiplica por 2; onda deduplica InstanceID | Restringir ao setor do principal; uma aplicação por alvo/onda com identidade lógica |
| Empurrão/interrupção | Controlador → `QuackTarget`/`CombatTargetBinding` → scheduler | Base 2 / 0,6 s, também multiplicados com reserva cheia; resistências do inimigo no scheduler | Migrar para o mesmo setor, sem efeito circular residual |
| Reflexão | `QuackTarget.IsProjectile`, Light + Reflectable | Velocidade radial de reflexão autorada; marca `Reflected`; projétil não recebe dano do Quack | Somente projéteis elegíveis dentro do setor; preservar estado/dono/direção |
| Colisão após empurrão | Caminho legado não vinculado de `QuackTarget` e `QuackSystem.TryCollision` | Cast contra layer 8; emissão única por alvo/onda; atores vinculados seguem seu scheduler | Inventariar e testar a elegibilidade real na migração; não emitir segundo dano por feedback |
| Eventos | `GameplayEventBus`, síncrono | Bound actors publicam dano aceito; controlador evita duplicar esse evento; crítico separado | Preservar exatamente uma resolução e identidade/correlação lógica |
| Feedback | `QuackFeedbackBridge`/`QuackFeedbackController`, pulso circular, outline e áudio | Deriva de eventos, sem reaplicar regras; idade/áudio pausados pelo contexto | Arcos do frontal no principal; apresentação não pode continuar com regra circular |
| Quack frontal de catálogo | `WeaponRunner.AreaPattern(true)` | Cooldown próprio por slot, Facing, range/cone e stats de arma; não consome Fôlego | Substituir o agendamento automático pelo comando do principal e preservar sua evolução |

Valores vêm de [Pato](../../Assets/QuackQuack/Content/Characters/Pato.asset) e
[PatoQuack](../../Assets/QuackQuack/Content/Characters/PatoQuack.asset).
O Quack manual atual não consulta bônus de dano/cadência/alcance/área de armas
para resolver `q.Damage`, `q.Cooldown`, `q.Range`, `q.Push` e `q.Interruption`.
Ele recebe indiretamente capacidade/recuperação efetivas do jogador. A onda
manual também não faz o teste de oclusão de terreno usado em várias armas.
Essas diferenças são entradas para T015–T020, não autorização de alteração agora.

### Seis armas e três evoluções

| Arma/padrão | Estado e regra relevante |
|---|---|
| Bumerangue | Projétil Returning; muda de Outbound para Inbound na meia-vida, retorna ao dono; listas de atingidos por passagem com InstanceID + lease; cast ordenado por distância, terreno bloqueia |
| Ovos | Trap imóvel; detona quando encontra alvo; área de dano e pulso de explosão; posição/idade/atingidos precisam sobreviver à captura |
| Quack frontal | AreaHit em cone ao redor do dono, orientação Facing; pulso visual; agendado automaticamente no produto atual |
| Aura de energia | Área persistente visível e dano por cooldown; atravessa oclusão de terreno por exceção explícita; não substituir por linha de visão |
| Foguetes | Homing, alvo/retarget/turn speed, direção e idade; detonação em área |
| Bolhas | Straight, tamanho/hit radius efetivo; tamanho visual acompanha acerto; velocidade de projétil não é alterada por Sabão |
| Bumerangue → Tornado de penas | Receita `evolucao-bumerangue`, Pena aerodinâmica; origem N5 e passiva possuída; substituição no mesmo slot |
| Ovos → Incubadora de combate | Receita `evolucao-ovos`, Ninho reforçado; detonação com área própria visível |
| Frontal → Quack supersônico | Receita `evolucao-quack-frontal`, Pulmão poderoso; segue runner automático hoje, futuro principal manual evoluído |

[EvolutionDefinition](../../Assets/QuackQuack/Content/Weapons/EvolutionDefinition.cs)
exige arma N5 e presença da passiva compatível, não passiva N5.
[BuildState](../../Assets/QuackQuack/Core/Progression/BuildState.cs) guarda origem,
resultado, níveis e histórico; hoje o mesmo `SlotLimit=6` limita armas e passivas.
Não confundir com o futuro limite de quatro armas, incluindo principal.

### Passivas e relíquias: abrangência efetiva

[UpgradeSystem](../../Assets/QuackQuack/Systems/Upgrades/UpgradeSystem.cs) soma os
bônus por atributo; [EffectiveAttributes](../../Assets/QuackQuack/Core/Combat/EffectiveAttributes.cs)
recalcula a partir das bases autoradas, sem acumular sobre resultado anterior.
`compatibleWeaponId` registra vínculo/receita; não restringe sozinho o bônus a
uma arma. O consumidor real precisa ser preservado ou revisado explicitamente.

| Passiva | Valor por nível/teto atual | Consumidor efetivo |
|---|---:|---|
| Pena aerodinâmica | 8% / 40% | AttackSpeed global de armas, inclusive evoluções; intervalo dividido por (1+bônus) |
| Ninho reforçado | 8% / 40% | Damage global de armas; soma no mesmo atributo de Óculos |
| Óculos de aviador | 8% / 40% | Damage global de armas; não somente Foguetes |
| Pulmão poderoso | 8% / 40% | Capacidade de Fôlego do jogador; não dano do cone |
| Amuleto do lago | 8% / 40% | Recuperação de Fôlego do jogador por terreno |
| Sabão mágico | 16% / 80% | Somente HitRadius de Bolhas; base 0,20 → N1 0,232 → N5 0,36, antes de relíquias |

Não existe passiva de movimento autorada entre essas seis, apesar de o enum e
resolver suportarem esse atributo. A sugestão antiga de dobrar novamente Sabão
e o novo balanceamento de cura continuam sujeitos às tasks/decisões próprias.

| Relíquia | Atributo/terreno atual, bônus 5% |
|---|---|
| pena-de-combate | Dano / qualquer |
| pena-leve | Movimento / qualquer |
| apito-veloz | Cadência / qualquer |
| lente-de-orvalho | Alcance / qualquer |
| anel-de-ondas | Área / qualquer |
| concha-de-folego | Recuperação / qualquer |
| pedra-da-margem | Dano / terra |
| garras-de-junco | Movimento / terra |
| perola-do-lago | Dano / água |
| botas-do-lago | Movimento / água |

[RelicLoadout](../../Assets/QuackQuack/Core/Progression/RelicLoadout.cs) limita
equipadas a três, soma relíquias por atributo/terreno e multiplica depois das
passivas: dano = base×(1+passivas)×(1+relíquias); intervalo = base/(1+passivas)/
(1+relíquias). Área de relíquia afeta AreaRadius; em Bolhas também HitRadius.
Alcance de aquisição e velocidade do projétil não aumentam com Sabão.
Recuperação/movimento efetivos do jogador também alimentam a atração; esta usa
velocidade efetiva na água, slow inimigo e multiplicador da política de pickup.
Desbloqueadas/equipadas/Version não podem ser substituídas por reaplicação cega
de bônus ao restaurar uma sessão.

## 3. Ordem real de execução, clocks e RNG

### Ownership dos callbacks

| Etapa | Cena normal LakeRun | Outras composições/limite |
|---|---|---|
| Awake/Start | GameBootstrap cria Run/Events/Pools e carrega cena; Player inicia; LakeBuildProgression cria build/runner; LakeRelics cria loadout; RunDirector aguarda ambos e injeta serviços | Inicialização tem coroutines e dependências; Start normal não é um modo Restore |
| Update do jogador | Lê input, aplica pausa/Relíquias, armazena movimento e borda de Quack | Não há ordem explícita entre este Update e RunDirector.Update |
| FixedUpdate do jogador | clock local += fixedDeltaTime, tick++, resolve terreno, capacidade/velocidade/recuperação, velocidade física e Quack pendente | Usa clock próprio para cooldown; dano recebido usa Run.ElapsedSeconds |
| Física 2D/callbacks | Simulação FixedUpdate autorada; colisões restringem deslocamento solver do jogador contra layer 8; triggers podem coletar pickups | AutoSyncTransforms desativado; sistemas chamam SyncTransforms em pontos explícitos |
| Update do diretor | Advance(deltaTime): Run.Advance → fatos/tick → agenda/ondas/pedidos → Spawns.Process → configure bindings → SyncTransforms → Scheduler.Advance → SyncTransforms → Weapons.Advance → Boss.Advance/finalização → materialização → atração física → batching → fim | Scheduler, runner e boss têm AutomaticTick=false nesta composição; não executam outro tick próprio |
| LateUpdate do diretor | Flush do batching, registro de barras, câmera limitada, Finish/Persist quando necessário | Barras especiais têm ordem 100; layout de recursos 50; não são clocks de gameplay |
| Outras apresentações | Bridges de feedback em Update; água/atores/HUD em LateUpdate; água deriva do clock Run | Não presumir uma ordem total entre scripts sem ordem explícita |
| Arena Lake/treino | GameBootstrap.Update avança Run quando ExternalClock=false; runner.Update e scheduler/boss FixedUpdate podem ser donos dos próprios ticks conforme flags | Não somar esse modo ao LakeRun; MvpArena e prática do chefe são produtores legados separados |

Não há barreira atômica de captura atual: RunDirector tem tick/clock por frame,
PlayerController tem tick/clock físico, WeaponRunner tem tick/clock local e o
scheduler tem seus deadlines. Um frame pode conter zero ou vários passos físicos.
O `Update` do input pode ocorrer antes/depois do diretor. Um snapshot entre essas
etapas pode misturar oferta nova, física anterior, contato já consumido e ataque
ainda pendente. T010–T012 precisam produzir uma fronteira estável explícita;
esta inspeção não inventa uma ordem determinística que Unity não configurou.

### Fontes aleatórias e identificadores encontrados

| Origem | Estado atual | Relações/riscos para continuação exata |
|---|---|---|
| GameBootstrap.Random | System.Random(seed), seed autoral 42 | Consumido por MvpArena; não é o RNG de ofertas nem drops do LakeRun |
| SpawnDirector | uint `random`, xorshift32, estado inicial seed e fallback não zero | Exportar estado consumido, fila e ordem; rejeições/tentativas também consomem RNG |
| UpgradeSystem | uint `random`, xorshift32; sequence/offerId, filtros e candidatos | Exportar estado atual + oferta já aberta; carregar não pode sortear cartas novas |
| RunDirector → RewardLedger | System.Random(seed XOR 0x52dce729), delegate NextDouble | Estado fica encapsulado no delegate; semente isolada não restaura a sequência; substituir por adapter exportável em T007, sem reflexão de System.Random |
| Pools/atores/efeitos | Static nextLease de PooledEnemy, EnemyAreaEffect e FrogKingController; sequência local de WeaponProjectile e pickups | Lease protege reutilização no processo; não é EntityId durável |
| Dano/eventos | PooledEnemy.combatCorrelation local à entidade/ciclo desde T030; boss.correlations, Player.wave/tick, runner.tick/correlation, scheduler.tick/correlation | Domínios separados; T030 captura/restaura ordinal local de dano do inimigo sem copiar contador estático global; composição durável completa continua nos adapters/registry |
| Recompensas | nextRewardRun estático + RewardId(RunId,SourceId,LeaseId,Kind,Ordinal); tabela rewardSources da composição | Preservar dedup/obrigações por identidade lógica após novas leases; não reemitir derrota |
| Resultado/I/O | RunDirector.RunId=Guid.NewGuid; JsonSaveService GUID no arquivo temporário; AppliedRunIds na progressão | Transação de resultado é distinta de nome temporário; retomada não cria nova identidade da sessão |
| Alvos/ordenação | InstanceID em QuackSystem, QuackTarget.registry, projéteis/AreaHit; empate Nearest por InstanceID | Mapeamento por EntityId futuro; instâncias/ordem de aquisição podem mudar e alterar próximo alvo após load |

Não há RNG autorado de mundo procedural, autoescolha, duelos ou música no produto
atual. Serão produtores novos nas respectivas tasks; não reaproveitar um único
fluxo existente para todos. `GetHashCode`/InstanceID e nomes de pool com
GetInstanceID não substituem ContentId/EntityId. O barramento de eventos é
síncrono, sem fila persistente; callbacks podem finalizar oferta, despawnar ou
reutilizar um ator antes do retorno, portanto captura não deve ocorrer no meio
dessa reentrância.

## 4. Inventário de estado e tratamento no futuro snapshot

**S**: estado lógico a preservar; **R**: referência a religar por ID ou projeção
a reconstruir; **N**: recurso de processo/cache/entrada transitória a recriar ou
descartar conscientemente. A classificação não dispensa campos sem limite
numérico nem autoriza apagar ataques. Nomes abaixo são os membros existentes;
novos DTOs e formatos pertencem às tasks seguintes.

### Sessão, jogador, build e resultados

| Dono/fonte | Campos/conjuntos e relações | Clock e tratamento |
|---|---|---|
| GameBootstrap / RunState | Seed, Phase, ResumePhase, Outcome, ElapsedSeconds; ExternalClock; serviços e RNG | S fase/tempo/fluxo; R composição e bindings; novo SessionId/NextEntityId não existem hoje |
| PlayerState / BreathSystem | MaxHealth, Health, InvulnerableUntil, Terrain, Breath.Capacity/Current e taxas base | S vida/Fôlego/terreno/invulnerabilidade; R taxas/atributos pela revisão de conteúdo; preservar corrente ao recompor máximo |
| PlayerController | simulationSeconds, nextQuack, wave, tick; State, EnemySlowMultiplier; Rigidbody posição/rotação/linearVelocity/angularVelocity; collider escala/offset/config; física physicsStart/checkedPosition | S clocks, cooldown, onda, corpo e controle aplicado; R terrain zones/relics/upgrades; physicsStart/checkedPosition recompostos na fronteira física, não reiniciados no meio de step |
| Comando/UI do jogador | move, requestedQuack, menuInputBlocked, previousPhase, Status/statusUntil, lastInputSource; input/ownedInput | N botões/submit segurados e bordas antigas devem ser limpos; R contexto/família atuais; duração visual de status é Time.time e exige política de tradução, não timestamp literal entre processos |
| QuackSystem / QuackTarget | WaveId; hits, projectiles, collisions, emittedHits/emittedCollisions; health/InterruptedUntil/Velocity/Reflected/Light/Reflectable/Interruptible/IsProjectile e binding; registro estático activeTargets | S onda e alvos já resolvidos/eventos elegíveis se ainda relevantes; R IDs de alvos e donos; N delegates/registry de instâncias; reconstruir flags sem publicar impactos outra vez |
| BuildState | weapons/passives níveis, evolutions origem→resultado, evolvedResults, history ordenada, RerollsRemaining/BanishRemaining | S tudo, incluindo histórico que invalida caches; R definições por ContentId; não adicionar arma inicial no modo Restore |
| ExperienceState / UpgradeSystem | thresholds; Experience/Level; pendingLevels; CurrentOffer; offers abertos/fechados, banished, confirmed, candidates/levelCandidates/catalogIds, random/sequence | S XP/nível, fila de níveis, oferta e idempotência, RNG e recursos; R thresholds/catálogos validados pela revisão; N disposed/delegates |
| Cache de atributos | passiveBonuses, attributeHistory; runner.historyVersion e slots derivados do histórico | R recomputar a partir de bases + build + relíquias uma vez; não somar efeitos já persistidos aos recalculados |
| RelicLoadout / LakeRelics | unlocked, equipped e sua ordem, Version; ownsPause, view visible; definições/limiares | S loadout da sessão; R referências e pause ownership/modal; não substituir sessão salva por progressão atual sem contrato explícito |
| EncounterSchedule | ids/times, cursor e Run associado | S posição da agenda e pedidos emitidos; R dados autorados; não chamar CollectDue desde zero no restore |
| RunDirector | tick/request/nextBatch/currentWave; requested/delivered/retry[2]; BossRequests; bossDefeatRecorded; rewardSources/miniRewardSources; RunId; settings/refuges, player/weapons/upgrades/relíquias | S ticks/deadlines/entregas e relações; R tabelas de conteúdo; configurações por revisão; não solicitar chefe/miniboss novamente |
| RunResultSession | coins/defeats/streak/longestStreak/bossId/bossReached/disposed; defeatsByEnemy, damageByWeapon, items, records, challenges, synergies; result imutável já produzido | S acumuladores e dedup/resultado; R fatos derivados apenas quando equivalência comprovada; não perder progresso pré-save nem conceder resultado duas vezes |
| RunDirector / ResultsBridge | ending/announced/dirty/disposed, savedVersion/factsVersion/buildVersion; LastSave, results/Result, committed/restarting; sources, knownUnlocks, encounters, recipes e caches de nomes/regras | S transação/resultado lógico nas tasks US6; R caches/serviços/receipts e atribuição de fontes por IDs; N operação de I/O em andamento não capturável; barreira precisa concluí-la ou abortá-la antes |
| SaveData / JsonSaveService | versões/envelope/checksum, relíquias, perfil e AppliedRunIds; escrita tmp/main/backup, paths e recuperação | Save atual persiste progressão, **não batalha**; R formato compatível, N handles/paths/delegates; futuras transações de sessão separadas, sem prometer atomicidade conjunta de dois arquivos |

### Spawn, inimigos, armas e chefe

| Dono/fonte | Campos/conjuntos e relações | Clock e tratamento |
|---|---|---|
| SpawnDirector | pending(Request,Remaining), pendingCount; active(Enemy,Id) por slot; activeLimit, lastRequest/lastTick, random; SpawnedCount/ExpiredCount/ReducedCount; budget/attempts/exclusionPadding, spawnRadii | S fila/ordem, limites atuais, RNG/ordinais; R atores por ID e definições; manter contadores se usados na comparação/telemetria; N processing deve estar falso na fronteira |
| EnemyState / PooledEnemy | DefinitionId, Health/MaxHealth, Position, Knockback, InterruptionRemaining, TargetId, IsActive/RewardClaimed, encounterScaled/lastLease/lease; DamageMultiplier/combatCorrelation; Body/Shape, Target; contactFilterOverridden/originalExcludedLayers | T030: S combate/encounter/recompensa/ordinal local e corpo, alvo lógico; R novas leases/filtros e movimento pendente até ativação; N nextLease global/owner/delegates; não reaplicar ConfigureEncounter multiplicando HP outra vez; só ator vivo é capturado, portanto RewardClaimed=false |
| CombatTargetBinding | enemy/boss, Scheduler, configuredLease, delegates de Health/Damage/Control | R pelo ator lógico e nova lease; não publicar dano em Awake/Start de reidratação |
| EnemyUpdateScheduler | clock/tick/correlation/cursor; por Slot Enemy/Lease/Heading/LockedPoint, NextAttack/NextContact/WarningUntil/ChargeFrom/ChargeUntil, Warning/WarningLease; effects; settings | S deadlines/cursor/direção/execução e avisos; R atores/avisos por IDs; N advancing deve estar falso; métricas AdvanceCount/TotalAdvanceMilliseconds/SuppressedAttacks são diagnóstico, não tempo da simulação |
| EnemyAreaEffect | Warning, Age/Duration/Radius/SlowMultiplier, Owner/OwnerLease, posição de destino e LaunchPosition (T029); SourceDefinition/RestoredAuthorId; política SpiderWebVisualDefinition; line/audio/webMesh; LeaseId | T030: S fase/idade/área/lentidão/dono/origem de voo e posição/estado do áudio; R visual/novas leases e autoria histórica quando não há corpo vivo, política pela revisão de conteúdo; ActiveRadius/pose derivados de Age e política; duração não reinicia após load; aviso cancelado se dono/lease invalidar |
| WeaponRunner | slots(Definition,Level,Next), clock/tick/correlation, Facing, active; catalog/build/owner/terrain, historyVersion, areaHitCount/areaHits/contactLeases e buffers overlaps/contacts | S cooldown/ordem/Facing, projéteis e clock; R definições/alvos/donos; N buffers temporários, capturar só fora de AreaHit/Step/callback; preservar conjunto de atingidos durável no projétil |
| WeaponProjectile | Definition/Stats/Motion, Direction/Age/HitRadius, Position/rotation/scale, Target; Passage, hitIds/hitLeases/hitCount, emissionSequence/LeaseId | S trajetória/passage/stats autorados na emissão/atingidos por trecho; R target/dono por EntityId e visual; leases novas não limpam conjunto lógico; não refazer stats de um projétil já emitido sem regra explícita |
| FrogKingController | Phase, Health/MaxHealth, damageMultiplier, pending ataque, lockedTarget, lead/remaining/recovery, correlation/tick/pattern, pendingArea, safeAreas/hazards; configured; pools/settings/player; ActiveHazards/SuppressedHazards | S fase, próximo padrão, ataque/aviso/tempos/alvo, área e hazards vivos; R referências; N static correlations/nextLease não são identidade de snapshot |
| FrogKingHazard | IsWave, Age, Radius, speed/lifetime, posição e renderer | S expansão/perseguição/idade/vida restante e dono; R visual por tipo; sem Update próprio, avançado pelo chefe |
| FrogKingSafeArea | IsDestroyed, collider/renderer habilitados, posição/shape e identidade da área | S destruição e vínculos de ataque; R geometria antes dos atores; reidratar sem destruir outra área aleatória |
| PoolService | entries(key,family,type,Instances,Exhaustions), owners e active; disposed; ObjectPool interno | R capacidades/associações por família/ContentId e conjunto lógico vivo, leases novas; N pilha/Component/InstanceID/delegates do processo; não serializar ObjectPool |

### Recompensas, terreno, apresentação e entrada

| Dono/fonte | Campos/conjuntos e relações | Clock e tratamento |
|---|---|---|
| RewardLedger / RewardEntry | RunId/defeat count/capacity, entries/byId/storage; RewardId completo, Origin/Experience/Fraction/X/Y/State; Slot/Next/Previous/heads/tails/PendingCount; Collecting/ReleasedDuringClaim; IsClosed/Closure; RNG delegate/política | S obrigação, origem/valor/posição/estado/identidade e dedup; R índices/filas mantendo ordem; N captura proibida durante claim; não re-sortear cura nem suprimir obrigação por falta de view |
| ExperiencePickup / HealingPickup | rewardId/ledger, amount ou fração via ledger, ViewState, Attraction, AttractionTarget; aquisição/lease; posição/shape; XP rareEvents/rareId e nextRareId estático | S recompensa/posição/atração e raro lógico; R view/target/delegates e leases novas; não recriar como Grounded uma cura já Attracted/Discarded |
| AttractionState / PickupAttractionSystem | LeaseId/Phase (Grounded/Following/Discarded), Captured derivado de Following; CaptureRadius/Speed; player/body/policy/upgrades/relics | S fase por recompensa e alvo; R velocidade/raio efetivos; cura Grounded com vida cheia não atrai, cura já capturada e vida cheia descarta; preservar diferença |
| BatchedRewardPresentation | batches XP/cura; Slot(Entry,Position,Attraction), Count/generation; chunks/geometry/mesh/material, centerOffset/contactRadius | S obrigação/posição/atração de cada entrada, inclusive sem GameObject; R associações/ordem e meshes; N buffers gráficos; trocar view física/lote não duplica RewardId |
| TerrainZone / LakeArenaController | Volumes/retângulos/land-water e histerese; limites/colliders; projéteis refletíveis legados e posição/Velocity | R geometria autorada antes de recompor contatos; S flags/movimento de qualquer alvo ativo da cena; mundo procedural/regiões ainda não existem |
| QuackFeedbackBridge / UpgradeFeedbackBridge | Listas de feedback ativos/retorno ao pool, correlação do evento/dono e paused; View.age/radius/duration/tint/follow/outline/frontal/Facing/ConeAngle/IsPlaying; áudio clip/playhead/estado | S idade/dono e setor aceito dos efeitos que cruzam captura; R pool/visuais/audio e religações; N callbacks Finished/buffers; nunca reemitir evento de gameplay para reconstruir visual |
| WeaponVisuals | auras/frontals/innerFrontals, frontalStarted; bursts e seus tempos/raios/posições; geometria/materiais | R auras pelo estado da arma; S pulsos/explosões ainda ativos e seu início relativo ao clock do runner; N buffers renderizados |
| CartoonActorVisual | fase de animação, lastPosition/lastHealth/flash, moving/heading, sprite/outline e escala/âncora | R renderer/revisão artística; S continuidade visual se requerida; N lastHealth deve ser sincronizado sem fabricar flash/dano após load |
| LakeWaterAnimation | run, previous, arrays de posições/escalas/cores base e ripples | R da geometria base + ElapsedSeconds; não aplicar offset sobre ripple já animado nem iniciar clock novo |
| HUD/barras/dicas | HudSnapshot/ProgressSnapshot/SpecialEnemySnapshot, registros e views; dicas dos primeiros 10 s, estados recursos, XP/nível/relógio | R de Run/Player/build/IDs atuais; dicas dependem de tempo de simulação, não novo Start; caches de texto/rect/anchors não são estado de batalha |
| Modais/UI | UpgradeSelectionBridge/View/AreaPreview, RelicLoadoutView, ControlSettingsMenu/BindingsView, ResultsView, MenuNavigation/CancelRelay; oferta/banindo/reroll/seleção/foco/scroll, ownsPause e retornos | S contexto/modal lógico e oferta não resolvida; R foco válido e preview pelo estado; N submit/Cancel pendente; configurações atuais de controle fora do snapshot |
| Adaptadores de entrada | ActionPlayerInput/Keyboard/Gamepad/Unified; MobileInput/Joystick/ActionButton/CommandDevice, Source/activity/controller availability, gameplay/allowPause/suspended/focus; pressed/held/pointerId/ações e EventSystem | N botões/gestos/monitores antigos não reativados; R dispositivo/contexto atuais e ações já existentes; hotplug não vira evento de gameplay salvo |
| Preferências/I/O de controle | ControlProfile/ControlProfileStore/PlayerInputConfiguration, bindings/família/atalho | N snapshot da batalha não sobrescreve preferências atuais; R store separado e rótulos; não salvar hardware/InstanceID |
| Bridges de resultado | ResultAvailable → ResultsBridge → CommitProgress/ResultsView e cena seguinte | S recibo/resultado conforme transação; R UI; N flag restarting de coroutine antiga não reaplicada para reiniciar sozinha |

Sinais visuais, parâmetros de conteúdo e caches não são permissão para limpar
ataques lógicos. A classificação R pressupõe reconstrução equivalente na ordem
do modelo; se um campo influencia o próximo evento e não for derivável, torna-se
S no adaptador. Arrays/listas possuem **ordem**, não somente conjunto; desempates,
cursor de scheduler e ordinais de RNG precisam continuar iguais.

## 5. Caso coletado: contato periódico da Formiga

**Resultado: ausência de dano não reproduzida neste caso.** Não concluir que o
relato original é falso ou já foi corrigido. T024/T027 continuam responsáveis
por ampliar a reprodução e corrigir somente falhas demonstradas.

Sonda PlayMode usa cena normal carregada e prefab/definição autorados, binding
configurado com multiplicadores 1, sem alterar ScriptableObjects. Após startup,
diretor/runner/scheduler deixam de avançar automaticamente. Desativa apenas as
armas para a Formiga sobreviver; jogador dinâmico mantém shape real e inimigo
mantém corpo autorado. A sonda toma ownership de `Physics2D.simulationMode=Script`
temporariamente: por passo, Run.Advance(0,02) → FixedUpdate do jogador → scheduler
Advance(0,02) → Physics2D.Simulate(0,02) → SyncTransforms. Restaura modo e cena no
teardown. Isso exercita física real do Unity em integração controlada; não é
player Android, aceite manual nem ordem normal Update/FixedUpdate do produto.

Oito aproximações isoladas: 0°,45°,90°,135°,180°,225°,270°,315°, início a três
unidades do centro, dez segundos de simulação por direção. HP do jogador é
curado entre casos; clock continua e cada inimigo usa nova lease. Sem paredes,
outros inimigos, ataque do jogador ou transição de terreno imposta pela sonda.

| Dado | Observado em cada direção |
|---|---|
| Formiga | HP 8, velocidade 1,8, ContactDamage 4, AttackInterval 3 s |
| Player | HP inicial 100, collider raio 0,42; invulnerabilidade autorada 0,7 s |
| Inimigo | collider raio 0,4; contato mantém filtros físicos de jogador/terreno |
| Dano aceito relativo ao início | 1,120 / 4,140 / 7,160 s |
| Intervalos observados | 3,020 / 3,020 s, com passo float 0,02 |
| HP final / eventos | 88; três eventos DamageApplied de 4 |
| Menor distância entre shapes | Aproximadamente -0,009 unidades, tolerância de contato do solver |
| Após pausar e tentar avançar scheduler 3 s | Nenhum dano adicional |

Rastreamento do código: scheduler calcula distância do segmento de movimento ao
centro do jogador; alcance = `settings.ContactRadius (0,6) + raio efetivo inimigo
(0,4)`. Não usa somente OnCollisionStay. Exige linha de visão livre de layer 8,
clock ≥ NextContact e fora do retorno antecipado por empurrão/interrupção.
Marca NextContact = clock + AttackInterval **antes** de `PlayerState.TakeDamage`;
esta pode rejeitar por invulnerabilidade compartilhada. Outro inimigo pode
portanto consumir a janela de invulnerabilidade e fazer um contato elegível não
retirar HP, sem isso demonstrar falta de callback físico. Interrupção e pausa
também suspendem esse caminho. São hipóteses a distinguir em T024, não causas
confirmadas do relato. Arte visível e alcance lógico não têm o mesmo contorno.

Casos ainda não demonstrados por esta reprodução: hardware Android, múltiplas
Formigas com invulnerabilidade concorrente, pressão em margem/pedra, clocks
variáveis/reentrância, contato durante Quack/knockback, perks/slow, saída e
reentrada, chefes simultâneos e percepção da barra de vida. Não aplicar um patch
preventivo a AttackInterval/ContactRadius ou remover invulnerabilidade.

## 6. Evidências, validação e limites

- Exploração inicial: `Builds/003/T001/ValidationProject`, com cache de
  importação existente. Antes dos ensaios, os dez arquivos divergentes da cópia
  diagnóstica T001 foram restaurados dos originais (incluindo catálogo, quatro
  comuns, URP, settings e helper). Não reutilizou suas mutações de performance
  para concluir gameplay. O manifesto de produto da T001 continua comparável.
  Essa exploração não foi a única evidência final.
- Confirmação conforme quickstart: **cópia nova**
  `Builds/003/T002/ValidationProject`, somente Assets/Packages/ProjectSettings da
  origem e a sonda privada; sem Library/helpers/saves herdados. Importação nova
  pelo Unity, seguida das mesmas sete classes: **123/123**, zero falhas/ignorados/
  inconclusivos, saída de testes 0. A segunda execução de confirmação também
  passou. Nenhum produto normal/Android foi compilado ou alegado nesta task.
- A sonda `Logs/003/T002/Inventory003ProbeTests.cs` foi adicionada **só à cópia**;
  `.meta` gerado pelo Unity. Logs e XMLs são regeneráveis e ignorados no Git.
  Nenhuma fixture de teste foi apresentada como implementação antecipada T024.
- Primeiro ensaio: 1/2 passou (contato); falha de expectativa da sonda preservada
  em `probe-first.log` e `probe-first.xml`. Reteste `probe.xml`: **2/2 passou**,
  zero falhas/ignorados. Reprodução da cena e oito direções constam do output.
- Regressões dirigidas novas: **123/123 PlayMode**, sete classes, zero falhas,
  ignorados ou inconclusivos: EnemyUpdateScheduler 30, Inventory003Probe 2,
  PassiveIntegration 4, PlayerController 7, RunDirectorFlow 43, RunSceneFlow 2,
  WeaponRunner 35. O total inclui os dois casos da sonda, não soma 123+2.
  Exploração: XML `TestResults/003/T002/targeted.xml`, log
  `Logs/003/T002/targeted.log`. Confirmação nova: `fresh-targeted.xml` e
  `fresh-targeted.log` nos mesmos diretórios.
  Não reutiliza os totais 725/649 da T001 como execução desta task.
- Não foi necessário dispositivo físico para este inventário. Não transfere
  aceites Android, entrada física ou desempenho, nem encerra pendências antigas.
- Sem alteração de código/assets/metas/cenas/pacotes do checkout de produto;
  Desktop/Melhorias2.md não foi mapeado para commit.

Durante a primeira importação limpa apareceram CS0246 (`GUID`) nos pacotes de
Editor Memory Profiler e Shader Graph. A importação prosseguiu e a execução
terminou com os 123 testes aprovados no mesmo processo; não foi uma suíte
bloqueada. Log preservado em `Logs/003/T002/fresh-import-first.log`.
O status intermediário informado na conversa foi corrigido ao conferir o final.
Não houve patch de pacote ou engine. Também há aviso de token de licenciamento
indisponível para atualização e relatório `MemoryLeaks` no encerramento do Editor;
isso não equivale a diagnóstico de vazamento da partida nem ausência de avisos.

Integridade final: os **2.641 arquivos** de produto/configuração do manifesto
T001 estão idênticos tanto no checkout quanto na cópia nova; sonda igual nos dois
locais privados. Evidência local: `Logs/003/T002/fresh-source-check.json`.
SHA-256 da sonda: `f081d1143f05aa0202aa2576cb4f09676794fa32abc9af5e4f580aa35edddd3c`.
SHA-256 do XML final novo: `d15ff822bc84d49c050de95a9e743bcf10f84ae2c77ba0e203436689998c0e30`.

Reexecução: preparar a cópia nova conforme quickstart e adicionar a sonda
privada ao assembly PlayMode. Usar Unity 6000.4.3f1, `-batchmode`,
`--burst-disable-compilation`, `-buildTarget StandaloneWindows64`, `-runTests`,
`-testPlatform PlayMode` e filtro de classes `PlayerControllerTests`,
`WeaponRunnerTests`, `PassiveIntegrationTests`, `EnemyUpdateSchedulerTests`,
`RunSceneFlowTests`, `RunDirectorFlowTests`, `Inventory003ProbeTests` no namespace
`QuackQuack.Tests.PlayMode` (separadas por `;`). Não usar `-quit` com o runner;
conferir XML novo e término `Test run completed... code 0`, não apenas retorno
do shell que iniciou o processo gráfico. Código da sonda é regenerável e local;
os passos e resultados observáveis estão preservados nas seções 1 e 5.

## 7. Dependências para as próximas tasks, sem execução automática

T003 usa a baseline e este inventário para limites/tolerâncias; T004–T012 devem
introduzir identidade/RNG/fronteira/registry antes das mudanças de gameplay.
T015–T021 precisam comprovar a migração da matriz sem efeitos duplicados e sem
restringir passivas globais por engano; T024/T027 ampliam o caso da Formiga.
Capturadores por história T021/T030/T041/T054/T059 e restauradores T066–T074
precisam cobrir todos os donos acima, seus alvos e próximos eventos.
Mundo/duelos/auto/música terão estado novo; acrescentar ao inventário quando
existirem, em vez de alegar que o produto atual já satisfaz persistência exata.


## 8. Índice de cobertura das fontes existentes

Varredura de todos os C# sob Core/Systems/Gameplay/Presentation/Platform/Content,
excluindo Editor e Tests. A presença no índice não afirma que todo componente
esteja ativo em LakeRun. O mapa de ownership e a classificação S/R/N da seção 4
se aplicam aos grupos abaixo, inclusive estado de UI/feedback e treino.

- Content: definições autoradas e validadas, referências por ID/revisão;
  não instâncias mutáveis de sessão. Nenhum ScriptableObject é snapshot de ator.
- Core/Shared: contratos/projeções de leitura; `SpecialEnemyRegistry` no arquivo
  SpecialEnemySnapshot é projeção reconstruída dos atores, não novo dono de HP.
- Systems/Diagnostics: benchmark/telemetria/pressão/censo/captura possuem buffers,
  relógios, amostras e configurações sintéticas. Não entram na sessão normal nem
  podem fornecer invulnerabilidade/autoescolha ao produto restaurado.
- Presentation/UI: as skins/layouts/ResourceIconGraphic/ReferencePanelFit/
  CartoonTouchFeedback/SafeAreaController recalculam geometria/cores/feedback;
  não substituem o estado de oferta/loadout/pausa guardado pelos donos lógicos.
- Platform/Input: adaptadores/dispositivos e configurações são recriados no
  contexto atual. Valores de pointer/pressed/repeat/foco não são comandos salvos.
- Gameplay de treino (`MvpArena`, `LakeArenaController`, `FrogKingPracticeArena`)
  tem clocks/alvos próprios. Não foi confundido com composição normal na prova.

Cobertura: **120 arquivos**; manifesto local `Logs/003/T002/runtime-source-manifest.json`,
SHA-256 canônico de caminhos/hashes: `b679e623908b48a547be5b9760aa6a143ee4d64a9fcabf103dda9d2b51713541`.

| Grupo | Fontes conferidas/classificadas |
|---|---|
| Content/Catalogs | [LakeEncounterCatalog](../../Assets/QuackQuack/Content/Catalogs/LakeEncounterCatalog.cs), [PrototypeBuildCatalog](../../Assets/QuackQuack/Content/Catalogs/PrototypeBuildCatalog.cs) |
| Content/Characters | [CharacterDefinition](../../Assets/QuackQuack/Content/Characters/CharacterDefinition.cs), [QuackDefinition](../../Assets/QuackQuack/Content/Characters/QuackDefinition.cs) |
| Content/Encounters | [EncounterDefinition](../../Assets/QuackQuack/Content/Encounters/EncounterDefinition.cs), [LakeRunSettings](../../Assets/QuackQuack/Content/Encounters/LakeRunSettings.cs), [ResultsProgressionDefinition](../../Assets/QuackQuack/Content/Encounters/ResultsProgressionDefinition.cs) |
| Content/Enemies | [EnemyBehaviorSettings](../../Assets/QuackQuack/Content/Enemies/EnemyBehaviorSettings.cs), [EnemyDefinition](../../Assets/QuackQuack/Content/Enemies/EnemyDefinition.cs), [FrogKingSettings](../../Assets/QuackQuack/Content/Enemies/FrogKingSettings.cs) |
| Content/Passives | [PassiveDefinition](../../Assets/QuackQuack/Content/Passives/PassiveDefinition.cs) |
| Content/Pickups | [PickupPolicyDefinition](../../Assets/QuackQuack/Content/Pickups/PickupPolicyDefinition.cs) |
| Content/Relics | [PrototypeRelicCatalog](../../Assets/QuackQuack/Content/Relics/PrototypeRelicCatalog.cs), [RelicDefinition](../../Assets/QuackQuack/Content/Relics/RelicDefinition.cs) |
| Content/Shared | [ContentDefinition](../../Assets/QuackQuack/Content/Shared/ContentDefinition.cs) |
| Content/Weapons | [EvolutionDefinition](../../Assets/QuackQuack/Content/Weapons/EvolutionDefinition.cs), [WeaponDefinition](../../Assets/QuackQuack/Content/Weapons/WeaponDefinition.cs) |
| Core/Combat | [BreathSystem](../../Assets/QuackQuack/Core/Combat/BreathSystem.cs), [CombatEvent](../../Assets/QuackQuack/Core/Combat/CombatEvent.cs), [EffectiveAttributes](../../Assets/QuackQuack/Core/Combat/EffectiveAttributes.cs), [EnemyState](../../Assets/QuackQuack/Core/Combat/EnemyState.cs), [QuackSystem](../../Assets/QuackQuack/Core/Combat/QuackSystem.cs) |
| Core/Progression | [AttractionState](../../Assets/QuackQuack/Core/Progression/AttractionState.cs), [BuildState](../../Assets/QuackQuack/Core/Progression/BuildState.cs), [ExperienceState](../../Assets/QuackQuack/Core/Progression/ExperienceState.cs), [RelicLoadout](../../Assets/QuackQuack/Core/Progression/RelicLoadout.cs), [RewardLedger](../../Assets/QuackQuack/Core/Progression/RewardLedger.cs), [UpgradeConfirmation](../../Assets/QuackQuack/Core/Progression/UpgradeConfirmation.cs) |
| Core/Run | [EncounterSchedule](../../Assets/QuackQuack/Core/Run/EncounterSchedule.cs), [PlayerState](../../Assets/QuackQuack/Core/Run/PlayerState.cs), [RunProgression](../../Assets/QuackQuack/Core/Run/RunProgression.cs), [RunResult](../../Assets/QuackQuack/Core/Run/RunResult.cs), [RunResultSession](../../Assets/QuackQuack/Core/Run/RunResultSession.cs), [RunState](../../Assets/QuackQuack/Core/Run/RunState.cs), [SpawnRequest](../../Assets/QuackQuack/Core/Run/SpawnRequest.cs) |
| Core/Shared | [HudSnapshot](../../Assets/QuackQuack/Core/Shared/HudSnapshot.cs), [PlayerCommand](../../Assets/QuackQuack/Core/Shared/PlayerCommand.cs), [ProgressSnapshot](../../Assets/QuackQuack/Core/Shared/ProgressSnapshot.cs), [SpecialEnemySnapshot](../../Assets/QuackQuack/Core/Shared/SpecialEnemySnapshot.cs), [UpgradeSelectionSnapshot](../../Assets/QuackQuack/Core/Shared/UpgradeSelectionSnapshot.cs) |
| Gameplay/Bosses | [FrogKingController](../../Assets/QuackQuack/Gameplay/Bosses/FrogKingController.cs), [FrogKingHazard](../../Assets/QuackQuack/Gameplay/Bosses/FrogKingHazard.cs), [FrogKingPracticeArena](../../Assets/QuackQuack/Gameplay/Bosses/FrogKingPracticeArena.cs), [FrogKingSafeArea](../../Assets/QuackQuack/Gameplay/Bosses/FrogKingSafeArea.cs) |
| Gameplay/Enemies | [CombatTargetBinding](../../Assets/QuackQuack/Gameplay/Enemies/CombatTargetBinding.cs), [EnemyAreaEffect](../../Assets/QuackQuack/Gameplay/Enemies/EnemyAreaEffect.cs), [EnemyUpdateScheduler](../../Assets/QuackQuack/Gameplay/Enemies/EnemyUpdateScheduler.cs), [PooledEnemy](../../Assets/QuackQuack/Gameplay/Enemies/PooledEnemy.cs) |
| Gameplay/Pickups | [ExperiencePickup](../../Assets/QuackQuack/Gameplay/Pickups/ExperiencePickup.cs), [HealingPickup](../../Assets/QuackQuack/Gameplay/Pickups/HealingPickup.cs), [IPickupAttractionView](../../Assets/QuackQuack/Gameplay/Pickups/IPickupAttractionView.cs) |
| Gameplay/Player | [CartoonActorVisual](../../Assets/QuackQuack/Gameplay/Player/CartoonActorVisual.cs), [GameplayHudComposition](../../Assets/QuackQuack/Gameplay/Player/GameplayHudComposition.cs), [LakeArenaController](../../Assets/QuackQuack/Gameplay/Player/LakeArenaController.cs), [MvpArena](../../Assets/QuackQuack/Gameplay/Player/MvpArena.cs), [PlayerController](../../Assets/QuackQuack/Gameplay/Player/PlayerController.cs), [PooledQuackFeedback](../../Assets/QuackQuack/Gameplay/Player/PooledQuackFeedback.cs), [QuackFeedbackBridge](../../Assets/QuackQuack/Gameplay/Player/QuackFeedbackBridge.cs), [QuackTarget](../../Assets/QuackQuack/Gameplay/Player/QuackTarget.cs) |
| Gameplay/Terrain | [TerrainZone](../../Assets/QuackQuack/Gameplay/Terrain/TerrainZone.cs) |
| Gameplay/Upgrades | [ControlSettingsMenu](../../Assets/QuackQuack/Gameplay/Upgrades/ControlSettingsMenu.cs), [LakeBuildProgression](../../Assets/QuackQuack/Gameplay/Upgrades/LakeBuildProgression.cs), [LakeRelics](../../Assets/QuackQuack/Gameplay/Upgrades/LakeRelics.cs), [PooledUpgradeFeedback](../../Assets/QuackQuack/Gameplay/Upgrades/PooledUpgradeFeedback.cs), [UpgradeFeedbackBridge](../../Assets/QuackQuack/Gameplay/Upgrades/UpgradeFeedbackBridge.cs), [UpgradeSelectionBridge](../../Assets/QuackQuack/Gameplay/Upgrades/UpgradeSelectionBridge.cs) |
| Gameplay/Weapons | [WeaponProjectile](../../Assets/QuackQuack/Gameplay/Weapons/WeaponProjectile.cs), [WeaponRunner](../../Assets/QuackQuack/Gameplay/Weapons/WeaponRunner.cs) |
| Platform/Input | [ActionPlayerInput](../../Assets/QuackQuack/Platform/Input/ActionPlayerInput.cs), [ControlProfile](../../Assets/QuackQuack/Platform/Input/ControlProfile.cs), [ControlProfileStore](../../Assets/QuackQuack/Platform/Input/ControlProfileStore.cs), [GamepadInputAdapter](../../Assets/QuackQuack/Platform/Input/GamepadInputAdapter.cs), [IPlayerInput](../../Assets/QuackQuack/Platform/Input/IPlayerInput.cs), [KeyboardInputAdapter](../../Assets/QuackQuack/Platform/Input/KeyboardInputAdapter.cs), [MobileActionButton](../../Assets/QuackQuack/Platform/Input/MobileActionButton.cs), [MobileCommandDevice](../../Assets/QuackQuack/Platform/Input/MobileCommandDevice.cs), [MobileInputAdapter](../../Assets/QuackQuack/Platform/Input/MobileInputAdapter.cs), [MobileJoystick](../../Assets/QuackQuack/Platform/Input/MobileJoystick.cs), [PlayerInputConfiguration](../../Assets/QuackQuack/Platform/Input/PlayerInputConfiguration.cs), [UnifiedPlayerInput](../../Assets/QuackQuack/Platform/Input/UnifiedPlayerInput.cs), [UpgradeUiEventSystem](../../Assets/QuackQuack/Platform/Input/UpgradeUiEventSystem.cs) |
| Presentation | [PresentationPolicy](../../Assets/QuackQuack/Presentation/PresentationPolicy.cs) |
| Presentation/Terrain | [LakeWaterAnimation](../../Assets/QuackQuack/Presentation/Terrain/LakeWaterAnimation.cs) |
| Presentation/UI | [CartoonResourceLayout](../../Assets/QuackQuack/Presentation/UI/CartoonResourceLayout.cs), [CartoonTouchFeedback](../../Assets/QuackQuack/Presentation/UI/CartoonTouchFeedback.cs), [CartoonUiSkin](../../Assets/QuackQuack/Presentation/UI/CartoonUiSkin.cs), [CartoonUiTheme](../../Assets/QuackQuack/Presentation/UI/CartoonUiTheme.cs), [ContextualHintsView](../../Assets/QuackQuack/Presentation/UI/ContextualHintsView.cs), [ControlBindingsView](../../Assets/QuackQuack/Presentation/UI/ControlBindingsView.cs), [GameplayHud](../../Assets/QuackQuack/Presentation/UI/GameplayHud.cs), [MenuCancelRelay](../../Assets/QuackQuack/Presentation/UI/MenuCancelRelay.cs), [MenuNavigation](../../Assets/QuackQuack/Presentation/UI/MenuNavigation.cs), [ReferencePanelFit](../../Assets/QuackQuack/Presentation/UI/ReferencePanelFit.cs), [RelicLoadoutView](../../Assets/QuackQuack/Presentation/UI/RelicLoadoutView.cs), [ResourceIconGraphic](../../Assets/QuackQuack/Presentation/UI/ResourceIconGraphic.cs), [ResultsView](../../Assets/QuackQuack/Presentation/UI/ResultsView.cs), [SafeAreaController](../../Assets/QuackQuack/Presentation/UI/SafeAreaController.cs), [SpecialEnemyBarsView](../../Assets/QuackQuack/Presentation/UI/SpecialEnemyBarsView.cs), [UpgradeAreaPreview](../../Assets/QuackQuack/Presentation/UI/UpgradeAreaPreview.cs), [UpgradeSelectionView](../../Assets/QuackQuack/Presentation/UI/UpgradeSelectionView.cs) |
| Presentation/VFX | [QuackFeedbackController](../../Assets/QuackQuack/Presentation/VFX/QuackFeedbackController.cs), [UpgradeFeedbackController](../../Assets/QuackQuack/Presentation/VFX/UpgradeFeedbackController.cs) |
| Presentation/Weapons | [WeaponVisuals](../../Assets/QuackQuack/Presentation/Weapons/WeaponVisuals.cs), [PrimaryAimIndicator](../../Assets/QuackQuack/Presentation/Weapons/PrimaryAimIndicator.cs) |
| Systems/Combat | [GameplayEventBus](../../Assets/QuackQuack/Systems/Combat/GameplayEventBus.cs) |
| Systems/Diagnostics | [ArenaPressureDiagnostics](../../Assets/QuackQuack/Systems/Diagnostics/ArenaPressureDiagnostics.cs), [PerformanceBenchmark](../../Assets/QuackQuack/Systems/Diagnostics/PerformanceBenchmark.cs), [PerformanceMemoryCensus](../../Assets/QuackQuack/Systems/Diagnostics/PerformanceMemoryCensus.cs), [PerformanceProfileCapture](../../Assets/QuackQuack/Systems/Diagnostics/PerformanceProfileCapture.cs), [PerformanceTelemetry](../../Assets/QuackQuack/Systems/Diagnostics/PerformanceTelemetry.cs), [PolishPerformanceCapture](../../Assets/QuackQuack/Systems/Diagnostics/PolishPerformanceCapture.cs) |
| Systems/Pickups | [BatchedRewardPresentation](../../Assets/QuackQuack/Systems/Pickups/BatchedRewardPresentation.cs), [PickupAttractionSystem](../../Assets/QuackQuack/Systems/Pickups/PickupAttractionSystem.cs) |
| Systems/Pooling | [PoolService](../../Assets/QuackQuack/Systems/Pooling/PoolService.cs) |
| Systems/Run | [GameBootstrap](../../Assets/QuackQuack/Systems/Run/GameBootstrap.cs), [ResultsBridge](../../Assets/QuackQuack/Systems/Run/ResultsBridge.cs), [RunDirector](../../Assets/QuackQuack/Systems/Run/RunDirector.cs) |
| Systems/Save | [JsonSaveService](../../Assets/QuackQuack/Systems/Save/JsonSaveService.cs), [SaveData](../../Assets/QuackQuack/Systems/Save/SaveData.cs) |
| Systems/Spawning | [SpawnDirector](../../Assets/QuackQuack/Systems/Spawning/SpawnDirector.cs) |
| Systems/Upgrades | [UpgradeSystem](../../Assets/QuackQuack/Systems/Upgrades/UpgradeSystem.cs) |

## 9. Acréscimo T005 — registro lógico de identidades

A [T005](test-report-t005.md) acrescentou
[SimulationIdentity](../../Assets/QuackQuack/Core/Run/SimulationIdentity.cs) em
Core, sem substituir leases nem conectar o registro aos atores atuais.
Estado **S**: SessionId, NextEntityId, NextAttackOrdinal, NextEventOrdinal e cada
descritor registrado (EntityId, Owner, Target), inclusive origens retidas por
ataques. Não reconstruir os contadores pelo maior descritor ainda presente.
**R**: IncomingReferences é índice derivado das relações; validar grafo/recalcular
antes de publicar. **N**: cores temporárias da validação, estruturas internas do
dicionário e referências de processo. Não há clock/RNG/eventos nesse produtor;
seu ownership é a thread da simulação. A captura estável continua sendo gate
T010–T012. O índice/hash de 120 arquivos da seção 8 permanece a fotografia T002,
anterior a este acréscimo, e não foi reclassificado como evidência da T005.

## 10. Acréscimo T007 — propriedade e estado dos fluxos

A [T007](test-report-t007.md) substitui as fontes da sessão registradas na
seção 3 por [RandomStream](../../Assets/QuackQuack/Core/Shared/RandomStreamState.cs),
algoritmo `qq-xorshift32`, versão 1. A tabela anterior permanece fotografia T002;
não representa mais a composição RNG atual.

**S:** para cada um de terrain/spawn/drops/offers/auto-choice, AlgorithmId,
AlgorithmVersion, StreamId, DrawCount e quatro bytes little endian do estado
UInt32 não zero. Seed não substitui estes campos após consumo. **R:** instâncias
e bindings de delegate recompostos a partir dos cinco estados validados, sem
sortear no import/construtor dos produtores. **N:** referências/delegates de
processo, buffers temporários de exportação e estado privado de outros runtimes.

GameBootstrap.RandomStreams é o owner da composição normal. SpawnDirector usa
Spawn; LakeBuildProgression/UpgradeSystem usa Offers; RunDirector mantém Drops
e entrega seu NextDouble ao RewardLedger. MvpArena usa Spawn pelo alias legado
GameBootstrap.Random. Construtores isolados por seed criam suas próprias
instâncias; overloads aceitam instâncias importadas com domínio validado. Os
estados exportados pelos produtores são os efetivamente consumidos. Terrain e
AutoChoice existem sem consumo/novas mecânicas nesta entrega. Sequências antigas
da mesma seed mudam pela versão explícita, sem mudar regras de recompensa.

PerformanceBenchmark mantém sua fonte diagnóstica para preservar a referência;
ela não pertence à sessão jogável. Não há relógio ou evento no gerador. A thread
da simulação continua sendo o owner; capturar o conjunto junto com atores,
filas e ofertas ainda requer a fronteira estável T010–T012. O manifesto/hash
T002 não foi atualizado para disfarçar esta alteração como baseline intacta.

## 11. Acréscimo T009 — representação destacada da sessão

A [T009](test-report-t009.md) acrescenta os DTOs de
[RunSessionSnapshot](../../Assets/QuackQuack/Core/Run/RunSessionSnapshot.cs) e
o [preflight](../../Assets/QuackQuack/Core/Run/RunSessionSchema.cs), sem conectar
capturadores/restauradores aos produtores desta fotografia. **S:** envelope,
identidades/RNGs, estados 1–7 do modelo, clocks/agenda, ofertas/recursos/loadout,
resultado/transação e contexto musical/pausa. A captura deve preencher fontes,
atributos na emissão, hit histories, regiões e obrigações explicitamente,
incluindo os dados privados inventariados; DTO vazio não é sessão retomável.
**R:** registro/índices temporários da validação, bindings de conteúdo, física,
contatos e apresentação reconstituível. **N:** leases/instâncias, callbacks,
gestos segurados/submit/ponteiro e overrides de preferências atuais.

Validação não sorteia, incrementa ID, resolve oferta, concede recompensa, cria
GameObject ou muda DTO. Campos de comandos pendentes contêm operações de domínio
aceitas, não botões de dispositivo a reativar. Captura coerente em Update/
FixedUpdate e supressão/limpeza efetiva de entrada dependem de T010–T012 e dos
adaptadores posteriores. Metas de I/O/memória e comparação em processo novo
não foram aprovadas por testes de DTO; o manifesto T002 permanece histórico.

## 12. Acréscimo T011 — fronteira e clocks integrados

A [T011](test-report-t011.md) conecta
[SimulationCaptureCoordinator](../../Assets/QuackQuack/Systems/Run/SimulationCaptureCoordinator.cs)
ao RunDirector e PlayerController. Seus scopes delimitam Advance e o produtor
físico; hooks após física2D/LateUpdate esperam o fim do trabalho aceito, sem
executar outro tick para capturar. Novos comandos/passos ficam bloqueados desde
o pedido. A participação física da cena é retida e a pausa só é adquirida após
a etapa corrente. Descartar o coordenador restaura física/vínculo/hooks.

**S:** SourcePhase, clocks/ticks/tempo local/nextBatch/nextQuack exportáveis pelos
dois produtores e restante físico observado no pedido. CapturedClocks faz cópia;
estado/RNG/filas de outros produtores continuam responsabilidades dos adaptadores.
**R:** registros de corpos/pause ownership/índices de hook e bindings de processo;
não serializar Rigidbody2D ou delegados do callback. **N:** escopos abertos,
handles nativos e gestos descartados. Não capturar enquanto houver scope/claim
em curso. LastSnapshot só muda após retorno válido do exportador; falha mantém
contexto pausado e snapshot anterior.

Esta integração não completa o export/restore de cada linha da fotografia T002,
nem o protocolo T012. Pausa de captura preserva oferta/recursos e relógios; load
em novo processo, religações, contatos e propriedades específicas de produtores
continuam seus gates. O manifesto T002 permanece um registro anterior à mudança.

## 13. Acréscimo T012 — participantes e preparação Restore

[SessionSnapshotRegistry](../../Assets/QuackQuack/Systems/Save/SessionSnapshotRegistry.cs)
define participantes com ID, etapa, Export, Validate, Restore, ValidateRestored e
Rollback. A composição sela um manifesto exato; os adapters concretos de cada
produtor continuam nas tasks correspondentes. Exportar só pela barreira T011,
usando envelope novo/privado e sem eventos, sorteios ou mutação do clock/fase.

SessionRestoreContext possui a fotografia destacada, RunState pausado, RNGs
importados, SimulationIdentity e pools separados. Etapas de preparação, guards e
flag de oferta restaurada são estado operacional da transação, não comandos de
entrada reativados. Fonte da oferta é o OpenOffer persistido: uma nova captura
durante a pausa de uma restauração também deve manter essa oferta pendente.

GameBootstrap.Restore recebe esses serviços antes de Awake e não inicia o fluxo
NewGame. PlayerController/LakeBuildProgression/LakeRelics/RunDirector não executam
o Start normal nessa composição. PausedReady só ocorre após preflight, aplicação
por etapas e validação final; erro reverte participantes em ordem inversa,
incluindo o participante parcialmente aplicado, e descarta o contexto preparado.

Esse protocolo não reconstitui os estados concretos listados na fotografia T002,
nem fornece codec, disco, composição completa de load ou aceite físico em novo
processo. Detalhes e evidências da entrega em [T012](test-report-t012.md).

## Incremento T017 — principal manual

`PrimaryAttackState` passa a deter UsesInSequence, RecoveryLocked,
RemainingCooldown, SimulationTick e RecoveryLockedTick. UsesInSequence é apenas
diagnóstico não negativo, sem limite três ou efeito de bloqueio. RecoveryThreshold
vem da política; custo fixo 40 conforme correção do usuário durante T017. O estado recebe o mesmo
BreathSystem do jogador; não contém entrada, regeneração, eventos nem RNG.
BreathSystem mantém reserva assinada para o principal: consumo aceita reserva
positiva insuficiente e paga o custo inteiro, podendo ficar negativo. Recuperação
paga o saldo antes de preencher a barra normalizada. O consumo legado mantém
seu clamp a zero. O schema permite saldo negativo somente com RecoveryLocked,
sem truncar o valor; permite contador diagnóstico acima de três.
PlayerController continua dono de lastFacing, tick, simulationSeconds, ordinal
wave e da onda instantânea QuackSystem; o cooldown espelhado em nextQuack serve
também ao clock já exportado. A captura/restauração integral desses campos será
integrada na T021, sem presumir que o clock T011 substitui o estado do ataque.

A lista de candidatos, deduplicação e leases retidas durante uma resolução são
temporárias e esvaziadas no finally. Não sobrevivem entre ticks nem constituem
identidades persistentes de sessão. Um inimigo reutilizado pelo pool após a
consulta não recebe o golpe da lease anterior. A consulta recusa saturação antes
do consumo, sem publicar onda parcial. QuackSystem mantém a deduplicação dos
efeitos aceitos e limpa a onda anterior no próximo BeginWave.

WeaponRunner.PrimaryWeaponId identifica o principal e sua evolução por ID do
conteúdo; RefreshSlots os exclui do agendamento automático. Esse vínculo deriva
da política do PlayerController na composição atual ou é explícito nas fixtures;
não acrescenta slots, não muda ofertas e não remove o Bumerangue inicial (T018/19).

O complemento visual pedido na revisão T017 usa um evento efêmero
QuackRecoveryDenied; não cria AttackId/onda, consumo ou entrada pendente.
GameplayHudComposition controla a assinatura. GameplayHud guarda apenas instante
de início do pulso vermelho e cores normais para restaurar em 0,28 s ou ao
desativar/desvincular; apresentação local não altera clocks, barra lógica ou save.

## Incremento T018 — slots reservados e evolução

BuildState passa a distinguir o construtor legado vazio (seis armas/seis passivas)
do construtor com principal explícito (principal N1 + três adicionais/seis passivas).
WeaponCapacity é imutável por instância; AdditionalWeaponCapacity e PassiveCapacity
são limites separados. PrimaryWeaponId representa o ID atualmente equipado nesse
papel e muda para o resultado quando o principal evolui. Evolutions preserva a
origem; armas adicionais evoluídas não podem tomar o principal atual ou sua origem.

Inventários, evoluções, níveis, histórico e recursos continuam no mesmo BuildState
com views somente leitura. Consultas CanAddWeapon/CanAddPassive não mudam estado;
UpgradeSystem usa essas consultas apenas na elegibilidade de aquisição. Evoluir
preserva a quantidade de slots; recusas preservam histórico/recursos/identidade.
SlotLimit continua seis para compatibilidade de modo/buffers legados, não limita
a build reservada nem reduz passivas. A composição de produção só muda na T019.

O schema já distingue PrimaryWeaponId/evoluções no snapshot de produto 4/6.
Os adapters da T021 ainda precisam reconstituir identidade, níveis, histórico e
recursos sem executar novamente o caminho de nova partida. Esta entrega não
adiciona um caminho de importação nem transforma a build legada em save completo.

## Incremento T019 — composição e oferta vazia

LakeBuildProgression adota a build reservada na nova partida: PrimaryWeaponId
vem da PrimaryAttackPolicy do personagem, validada contra as definições e receita
do catálogo, e não da posição de Bumerangue na lista. O runner recebe o papel
manual explicitamente. Restore continua sem executar esse Start de nova partida.

GenerateOffer deixa de armazenar null para um conjunto vazio: mantém UpgradeOffer
com ID e Choices vazio até PULAR. Esse objeto participa do mesmo dicionário,
CurrentOffer, eventos e fechamento único das outras ofertas. pendingLevels perde
apenas o nível cuja oferta abriu; depois de PULAR, abre o próximo pendente sem
retomada intermediária. Não há escolha confirmada, nova recompensa ou alteração
de recurso por esse fallback. Snapshot concreto desses estados continua na T021.
RunSessionSchema aceita a oferta aberta sem candidatos como PULAR pendente,
preservando IDs, fase, limites e deduplicação; validar não resolve nem preenche
essa oferta. O schema anterior rejeitava esse estado e foi corrigido com reprodução.

Na interface, oferta vazia oculta cartas, desabilita rerrolagem inútil e mantém
PULAR com foco no grafo comum. Estado de navegação/comando pendente continua
local à apresentação e não é reativado no load. Banimento do último candidato
continua fechando a seleção corrente como antes; a próxima oferta vazia é
resolvida por PULAR. Não há modo automático novo nesta entrega.

## Incremento T020 — setor aceito e sinais de recuperação

CombatEvent acrescenta Direction/ConeAngle/Enhanced opcionais, capturados no
QuackActivated manual. Amount continua sendo o alcance efetivo, sem um novo
modificador visual. Consumidores antigos mantêm os defaults; eventos sem cone
preservam a apresentação circular legada. Não armazenar delegados nem publicar
de novo o ataque para reconstruir um efeito após carga.

QuackFeedbackController acrescenta frontal/Facing/ConeAngle e dois renderers de
arco reutilizados. Para continuidade de um pulso, preservar origem, direção,
raio, abertura, tint, duração e idade relativa ao clock de simulação; reconstruir
as três linhas a partir desses dados, sem serializar buffers ou referências Unity.
Finished e callbacks de pool continuam efêmeros. Reset limpa setor, idade,
buffers visíveis e áudio. A T021 permanece responsável pelos adapters.

HudSnapshot transporta RecoveryLocked/RecoveryThreshold derivados do estado e
política; a view não infere lock da contagem de usos nem da reserva isolada.
Cadeado e marca no limiar são reconstruíveis, não estado independente de save.
O pulso vermelho por tentativa recusada continua efêmero e único da T017.

Na revisão visual T020, PlayerController.QuackFacing apenas expõe lastFacing,
sem outro estado de mira. GameplayHudComposition reconstrói uma única
PrimaryAimIndicator, meia-lua frontal de 180° com ponta, a partir dessa direção e
da posição do Pato. Geometria, material e renderers são reconstruíveis e não têm
collider/relógio próprio. A direção fica inalterada ao parar e durante pausa;
fim da partida/desativação oculta o indicador. Não serializar a view como outro
produtor nem alterar lastFacing para acomodar a animação. O pulso frontal agora
tem três contornos adicionais reutilizados e curvas de espessura afiladas;
continuam derivados dos mesmos dados de setor/idade, sem novos acertos.

## Incremento T021 — adapter concreto de principal/build

[PrimaryBuildSnapshotAdapter](../../Assets/QuackQuack/Systems/Save/PrimaryBuildSnapshotAdapter.cs)
é participante Actors do registry. Exporta via APIs dos produtores, sem reflexão,
eventos ou RNG draws. A captura viva vinculada ao coordenador exige IsFrozen.
O envelope/descritores/counters e o mapa de identidades duráveis vêm da composição.
Ator restaurado permanece privado/inativo até a preparação completa.

| Produtor | Dados concretos adicionados/ligados ao DTO | Recomposição/limite |
|---|---|---|
| PrimaryAttackState / PlayerController | contador, lock/tick, cooldown, facing/onda, clock local/nextQuack; vida/fôlego/capacidade, terreno/slow/invulnerabilidade, pose/escala/movimento | sem ações de gameplay; velocidade fica pendente enquanto pausado e é aplicada uma vez ao retomar; awaitingRestoredNeutral é N, inicializado em toda carga |
| QuackSystem | SessionPrimaryHit por TargetEntityId: payload e flags de projétil/colisão/notificação | runtime IDs novos vinculados após criação dos atores; ondas manuais síncronas não são reexecutadas |
| BuildState | Changes com Kind/ItemId/PreviousId/Level, níveis/ordem, evolução, principal e recursos | construção destacada, sem replay; mantém cache de evolução e capacidade 4/6 |
| ExperienceState / UpgradeSystem | HasExperienceState, thresholds/XP/nível, níveis pendentes, CurrentOfferId aberto/fechado, candidatos atuais e de nível, ofertas/banidos, resoluções e RNG | importação direta sem GenerateOffer/Confirm/XP; BanishedOut distingue fechamento por banimento do contador de PULAR explícito |
| RelicLoadout | equipado/desbloqueado e Version | atribuição validada, sem Unlock/Equip e sem bônus cumulativo |
| WeaponRunner | SessionWeaponScheduler com clock/tick/correlação/facing/capacidade/historyVersion e slots com índice/nível/Next | cache desatualizado entre escolha e tick é preservado; projéteis ativos exigem seu participante para PausedReady |

SessionRestoreContext passa a manter mapas transitórios de ID durável→runtime,
callbacks diferidos de relacionamento e recursos privados descartáveis. São R/N,
não estado serializado. Relacionamentos são vinculados sob guards, após Restore
de todos e antes de ValidateRestored. Falha ou Dispose descarta o grafo privado;
ownership de um ator já existente não é transferido por uma factory inválida.

Metadados Player de outros participantes são preservados no export: região,
fontes de atributos, modificadores/efeitos, knockback e ordinal de dano. Continuam
dependendo dos adapters próprios. Não há descodificação/arquivo, migração,
composição de mundo/UI ou promessa de save completo nesta entrega. Detalhes,
reproduções e evidências em [T021](test-report-t021.md).

## Capturador concreto da US2 — T030

[EnemyEffectsSnapshotAdapter](../../Assets/QuackQuack/Systems/Save/EnemyEffectsSnapshotAdapter.cs)
é participante EffectsAndRewards do registry. Usa SessionActor.EnemyRuntime,
RunSessionSnapshot.EnemyScheduler/Slots e SessionAttack.EnemyField. Teias ficam
em SpiderWebs, outros campos em Areas; nenhuma lease é gravada no DTO.
Resolvedor de captura recebe instância **e lease**, inclusive para autora morta
ou reciclada. Descritores/EntityIds são fornecidos pelo compositor, sem alocar
IDs ou reemitir spawn/derrota durante captura/carga.

O slot do SpawnDirector e o índice de cada campo são preservados, assim como a
habilitação do scheduler, cursor do steering e deadlines no clock próprio. O diretor/fila
de spawn completo permanece da composição de mundo/agenda. A fábrica só pode
devolver um diretor novo do mesmo RunState/PoolService/jogador; objetos de outra
sessão são rejeitados antes de serem adotados ou descartados. Jogador também
deve pertencer ao contexto de restore e já estar vinculado à identidade salva.

Estado nativo é guardado durante o staging inativo e aplicado na ativação:
posição/heading canônico, velocidade/angular, tipo/constraints/layer, simulação
e sono. O adaptador não avança relógio para fazer o corpo assumir a pose.
O som de aviso não é disparado na carga; retoma da amostra salva na ativação.
Morte/reuso após restaurar preservam a procedência da teia por identidade/lease.
Na revisão explícita da T031, a zona continua ativa até expirar mesmo após morte
da autora: qualquer Aranha válida recebe 2× quando o Pato estiver nela, sem
acúmulo e sem beneficiar outras espécies. Isso não transfere a autoria ao ator
reciclado. As políticas imutáveis de conteúdo distinguem perseguição após lançar
e elegibilidade ao bônus; Cururu mantém seu comportamento anterior.

Religações do histórico de acertos do principal usam o QuackTarget restaurado,
não a instância antiga nem outro componente do mesmo GameObject. Rollback
descarta pools/raízes privados, sem dano ou recompensa. Persistência em arquivo,
novo processo, composição da cena completa e estados dos demais produtores
continuam nas tasks próprias. Evidências e limites em [T030](test-report-t030.md).
