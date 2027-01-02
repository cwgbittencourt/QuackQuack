# T032 — Parâmetros técnicos do mundo procedural

Implementação parcial posterior: [T034](test-report-t034.md) cria definição/perfil
autorável e armazenamento lógico com os tetos abaixo. Não é implementação de
geração/streaming nem validação de custo; o restante deste documento preserva
a classificação L/G e as pendências de admissibilidade da T032.

[T035](test-report-t035.md) implementa geração síncrona em dados para o perfil
inicial v1, sem integrá-la ao loop de gameplay. Parâmetros de terreno foram
autorados em LakeWorld; custo de geração, geometria, streaming e simulação
distante ainda exigem implementação/medições nos gates abaixo.

[T036](test-report-t036.md) constrói a view geométrica v1 com uma Mesh, dois
colliders e um corpo estático em quatro GameObjects. Reserva conservadora:
4.412 vértices/6.618 índices/246 caixas de água/64 rochas; perfil admite até
4.608/6.912/256/64. Buffers de staging são compartilhados sob preparação única.
A dedução inclui destruição de rochas e não aprova tempo/RAM do conjunto residente.

Base: `f60d6ac` (T031), Unity **6000.4.3f1**. Entrega documental: parâmetros
autoráveis e critérios de admissibilidade para T034–T043, sem alterar runtime,
cenas, assets, cronograma, velocidade, alcance ou duração de ataques.

Fontes: [baseline T001](baseline.md), [matriz T003](validation-matrix.md),
[modelo](data-model.md#4-worlddefinition--regionstate--worldstate),
[contrato C4](contracts/gameplay-contracts.md#c4--mundo-procedural-e-limites-fr-007008),
[decisões](decisions.md) e [tasks](tasks.md).

## Natureza dos valores e referência medida

Mantém-se a distinção da T003: **M** = medido/constatado; **L** = limite de
engenharia para autoria/ensaio, não aprovação de desempenho; **G** = gate de
implementação/medição. Os nomes de campos abaixo são contratos de autoria
propostos para WorldDefinition e configuração de sessão; ainda não são APIs.

| Referência M — T001 | Windows | S23 | Consequência |
| --- | ---: | ---: | --- |
| Benchmark 200, FPS inicial/repetição | 59,89 / 59,99 | 60,01 / 60,01 | Não demonstra folga de CPU para geração |
| Benchmark 400, FPS inicial/repetição | 58,28 / 58,19 | 41,76 / 17,90 | Meta 60 não aprovada; preservar a pior rodada |
| Maior memória Unity observada, MiB | 357,02 | 365,26 | Não é RSS/PSS nem novo teto aprovado |
| Maior espera de materialização, ms | 17,924 | 17,066 | Não mede streaming nem save |

S23 é referência disponível, não aceite de Android intermediário/entrada.
O teste visual T031 com 150 atores também não substitui benchmark 200/400.
Não há geração procedural medida nesta entrega. Tetos da T003 são conservados;
os refinamentos de geometria e divisão de trabalho são L novos, a medir.

## 1. Geometria, identidade e janelas

| Campo autorável | Perfil inicial L | Regra / origem |
| --- | --- | --- |
| GeneratorVersion | 1 para o primeiro gerador; revisão obrigatória se mudar saída | Seed, versão e coordenadas identificam terreno; versão não consome RNG |
| RegionSize | 32 × 32 unidades | B07; dimensão comum a todas as regiões do mesmo mundo |
| CellsPerAxis | 32 | 1.024 células por região, célula de 1 unidade; detalhe artístico não cria células físicas extras |
| ActiveRadius | 1 em distância de Chebyshev | 3 × 3 = 9 regiões de simulação física local, incluindo a do Pato |
| PrefetchRadius | 2 em distância de Chebyshev | 5 × 5 = 25 descritores/recursos prontos ou em preparação; não 25 regiões físicas obrigatórias |
| MaxResidentRegions | 29, contando staging | B08: 25 da janela + 4 regiões externas fixadas distintas |
| MaxPhysicsRegions | 16, contando staging habilitado | B08: 9 locais + até 4 pins externos + até 3 de transição |
| MaxConcurrentBuilds / MaxCommitsPerFrame | 1 / 1 | B09; construção incremental, publicação atômica |
| MaxStreamingRequests | 64 únicas, incluindo a operação em curso | B09; evitar contar a mesma região em fila e construção |
| CollisionSkin | 0,02 unidade como margem técnica de ensaio | Não altera collider do Pato; validar com tolerâncias físicas da T003 |

`RegionKey = (floor(worldX / 32), floor(worldY / 32))`, inclusive negativos;
intervalos de propriedade são semiabertos, por exemplo [-32,0) e [0,32).
Estado lógico usa coordenadas inteiras de região + posição local canônica.
Rebase de apresentação, se necessário, salva OriginX/Y e não muda RegionKey,
IDs, RNG, posição lógica ou ordem de eventos. Overflow é detectado, não wrap.

Cada borda usa chave canônica do par de regiões adjacentes e orientação;
gerar A antes de B ou B antes de A produz a mesma passagem/água/rocha. Grade,
arte e colliders derivam dos mesmos dados. T033/T035 precisam testar costuras,
conectividade e passagem do **corpo inteiro**, não apenas do centro. A célula
de 1 unidade não é licença para criar canal que não comporte collider + margem.
Nenhum GameObject por região histórica; geometria base não modificada é
regenerável por seed/versão, sem usar fluxos de drops/ofertas/spawn.

### Câmera, alcance e antecedência

Envelope técnico L de ensaio: câmera ortográfica com semialtura **até 9**,
aspectos 4:3, 16:9, 18:9 e 19,5:9; semilargura máxima **19,5**.
Não mudar o zoom atual (LakeRun autorado: 4,5) para consumir esse envelope.
Movimento efetivo máximo L **16 unidades/s**, incluindo modificadores e
deslocamentos forçados, e extensão relevante L **32 unidades** para teste
de aquisição/varredura de ataques. São envelopes de validação, não clamps de
velocidade/alcance. Autoria que os exceda exige recalcular antecedência/pins.

Com região de 32, vizinhança 3×3 garante no pior ponto da região central
distância de 32 até sua borda externa; margem horizontal da câmera é
32 − 19,5 = **12,5**. Prefetch 5×5 aumenta a margem para **44,5**.
No limite P04 de 1 s e velocidade 16, margem de prefetch excede o deslocamento
por **28,5** unidades. Isso justifica antecipar o pedido, **não** prova que
um commit de física tardio seja seguro. Para 250 ms, deslocamento é 4 unidades.

Região adiante deve estar pronta antes de sua geometria ser necessária ao corpo,
câmera ou varredura de ataque; o horizonte mínimo é
`extensãoRelevante + velocidadeRelativaMáxima × latênciaMáxima + margem`.
Medir também investidas/projéteis, não só o Pato base (4 terra/6 água).
Se o horizonte exceder a janela residente, validar terreno por consulta lógica
determinística ou revisar perfil **antes** de integrar; não encurtar o ataque.
Ataques fora da janela não exigem view física de todo seu trajeto (seção 4).

Na mudança diagonal, união de duas janelas 3×3 tem **14 regiões**. Somar
quatro pins externos produziria 18, acima de 16: é proibido habilitar a união
inteira. Construir no máximo três de staging; retirar apenas física já fora
do horizonte de interação e publicar as próximas em etapas. Sem retirada
segura, manter região atual válida e feedback de preparação; nunca expulsar o
Pato, atravessar sólido ou sacrificar pin. T037/T039 verificam esse pior caso.

## 2. População, ataques e reservas

| Parâmetro L | Teto global | Contagem / vínculo T003 |
| --- | ---: | --- |
| Hostis vivos | 400 | B01: inclui suspensos, fora da view, invocações e especiais; jogador separado, total 401 |
| Ataques móveis | 128 | B02: soma de todos os produtores, não 128 por arma |
| Áreas/avisos/ondas | 128 | B02: incluindo teias, chefe e principal; partição por produtor validada |
| Histórico de atingidos por passagem | 512 | B03: ida/volta separadas; contar alvos únicos durante toda a vida |
| Resultados de query / colliders por entidade | 2.048 / 2 | B04: (401 + 128 + 128) × 2 = 1.314 ≤ 2.048; detectar saturação |
| Pedidos comuns de spawn / materializações por passo | 32 / 8 | B05; fila de pedidos não substitui identidade já viva |
| Pedidos especiais totais / arenas ativas | 3 / 1 | B06: 300/600/900 uma vez; preservar pedido, origem e atraso |

`CommonAllowance = 400 − livingSpecials − livingSummons − reservedSpecialSlots`.
Uma vaga para o único especial ativo é a reserva mínima conhecida; invocações
e ataques das três habilidades futuras não estão autorados. T045/T047 devem
declarar máximo concorrente e provar partições B01/B02 antes da admissão.
Reserva não é população extra. Se faltar vaga, aguardar sem ativar arena parcial;
comuns suspensos continuam contando, sem dano, derrota ou drop sintético.
O perfil atual de produção não é elevado automaticamente para 400.

## 3. Estado persistente, filas e histórico

| Parâmetro L de sessão | Limite | Política |
| --- | ---: | --- |
| Registros de região históricos | 4.096 | B10, total no snapshot, **não** número de regiões residentes |
| Deltas de mundo | 32.768 | B10, global, **não** por região; referenciar entidades globais por ID sem duplicá-las |
| Derrotas / obrigações de recompensa | 32.768 / 65.536 | B13; XP+cura no pior caso, sem supor chance média |
| Views de XP / cura | 256 / 16 | B14; demais recompensas continuam lógicas/em lote |
| Materialização de recompensas por frame | 256 | B15; p95 ≤2 frames e máximo 100 ms, sem cancelar excedentes |
| Comandos / níveis pendentes / histórico de escolhas | 256 / 1.024 / 1.024 | B11; uma confirmação não pode desaparecer por overflow |
| Save/load concorrente | 1 | B12; envelope não comprimido ≤32 MiB, profundidade ≤32 |

Fila de streaming deduplica por RegionKey e ordena por prioridade, RequestedTick
e ordinal crescente; exporta estágio, cursor e próximos ordinais. Prioridades:
região atual/colisão iminente → pins necessários → próximo caminho/câmera →
prefetch especulativo. Repriorizar não emite nova identidade nem consome RNG.
Pedido especulativo ainda sem estado pode ser cancelado; delta, entidade,
recompensa e pedido especial aceitos nunca são cancelados por pressão de cache.
Retirada de view só ocorre após transferência lógica confirmada; falha reverte
staging, sem publicar metade da região. Save inclui filas e construção em curso.

**Prova finita disponível:** ondas atuais têm limite conservador de **3.323
derrotas / 6.646 recompensas**, incluindo reserva 2×32 (fórmula/tabela T003).
Cabem em B13, mas isso não demonstra o novo cronograma. Não há prova equivalente
para histórico de exploração sem limite de duração: **900 s solicita chefe e não
encerra a partida**. Até um percurso que mantenha todas as entidades cabe no
cache apenas se a admissão de conteúdo provar os tetos de histórico/arquivo.

Portanto, 4.096/32.768/65.536 e 32 MiB continuam **envelope de ensaio e schema
atual**, não promessa de suportar duração arbitrária. Nenhuma dessas quantidades
é parede de mapa, tempo máximo, condição de vitória ou permissão para negar save
de sessão válida. T034/T041/T043 devem apresentar a prova para toda configuração
admitida, inclusive pós-900 e pedidos atrasados. Sem prova, a integração desse
perfil fica bloqueada: revisar capacidade/schema com medições ou projetar
histórico paginado completo com contrato de persistência revisado. Paginação
não existe hoje e não torna disco finito ilimitado. Não reinterpretar Regions
do schema atual como cache de 4.096 enquanto omite o restante do snapshot.

Em falha inesperada, preservar estado e último save válido, registrar motivo e
impedir publicação parcial; não truncar histórico, reciclar RewardId/EntityId,
diminuir chance de cura/XP ou impor timeout ao chefe para obter um passe.

## 4. Pinning e simulação fora da view

Pin é relação lógica `(RegionKey, OwnerEntityId, ReasonId)`, liberada por motivo
concluído, nunca por LRU. Contagem de regiões usa chaves distintas; vários donos
não multiplicam geometria. Separar pin lógico (retenção de estado) de pin de
geometria (consome os tetos 29/16). Até **4 regiões geométricas externas distintas**;
Pato e horizonte local já pertencem à janela. Proposta de arena: footprint inteiro,
barreira/saídas/margem em no máximo 2×2 regiões; T045 deve provar posicionamento
e alcance de habilidades. Não cortar arena/ataque para forçar esse encaixe.

| Estado fora da câmera | Política determinística a implementar |
| --- | --- |
| Pato, interação iminente, arena/ataque que exige física local | Geometria pronta e pin até passagem segura; entrada em área não pronta aguarda com feedback |
| Hostis fora da janela física | Continuam com ID/HP/fases/cooldowns e atualização lógica no mesmo passo fixo; não teletransportar, resetar ou executar só ao revisitar |
| Ataque móvel/área fora da janela | Avançar idade/trajeto/acertos em lógica, consultando geometria base+deltas; manter hits e autor histórico. Sem colisão física disponível, não fingir ausência de obstáculo |
| Entidade passando entre lógica e física | Um único proprietário de simulação por tick; transferir pose/velocidade/timers/hits atomicamente sem colisão/dano duplicados |
| XP/cura em repouso | Registro de posição/valor/fase preservado sem view individual; consultas espaciais locais, sem varrer 65.536 entradas a cada frame |
| Recompensa atraída | Continua seguindo o Pato independentemente da distância; fase/atração e regra de descarte com vida cheia preservadas |
| Pausa, melhoria ou captura estável | Congelam os clocks de simulação locais e distantes juntos; streaming pode preparar apresentação, sem publicar mutação de domínio na captura |

Região histórica sem entidade mutável não precisa de GameObject nem simulação
por célula. Estado mutável nunca é descartado ao sair da view. Se equivalência
do simulador lógico/físico não estiver comprovada, não descarregar o participante:
esse perfil falha na admissão, em vez de exceder pins silenciosamente.
Manter ordem canônica por tick/produtor/ID, sem RNG dependente da visita. Exportar
acumuladores e NextContact/NextAttack evita recuperar tempo em um único golpe
ao reaparecer. T037/T041 cobrem ida/regresso, morte da autora e reuso de pool.

## 5. Trabalho por frame, memória e instrumentação

| Campo autorável L | Orçamento inicial | Critério |
| --- | --- | --- |
| StreamingFrameBudgetMs | 0,50 ms | P03, soma exclusiva de trabalho incremental, sem ocultar commit/retirada |
| GenerationBudgetMs / CellsPerSlice | 0,25 ms / até 64 células | Parar no primeiro limite, no máximo 16 slices de 64 para 1.024 células, sem supor que completam em 16 frames reais |
| CommitBudgetMs / RetireBudgetMs | 0,15 / 0,10 ms | Inclui geometria/render/Physics2D.SyncTransforms; ativação não fracionável precisa caber ou perfil falha |
| RegionReadyLatency | p95 ≤250 ms, máximo 1 s | P04; fila+geração+publicação, mesma sequência de pedidos |
| StreamingMemoryIncrement | 8 MiB | P06: região base/recursos/pools/staging/cache e índices locais |
| LogicalStateIncrement / IOIncrement | 16 MiB / 8 MiB | P06: total novo +32 MiB em controle pareado, contando DTO simultâneo e buffers |
| RetainedGrowthAfter10Cycles | ≤4 MiB sobre primeiro ciclo estabilizado | P07; crescimento repetido não explicado continua sendo defeito |

16 slices + um frame de publicação, em caso ideal sem fila, custam 283,3 ms a
60 Hz ou 566,7 ms a 30 Hz: **não garantem p95 de 250 ms**. 64 é teto inicial de
trabalho, não throughput prometido. Distribuir mais de um slice quando couber nos
0,25 ms, antecipar prefetch e medir; não arredondar 283 para passar. Em rajada
diagonal/teleporte/restauração, validar latência de fila separadamente. Preparação
inicial/carga pode usar tela de preparação fora de gameplay, sem disfarçar custo.

29 × 1.024 = **29.696 células residentes**. Um buffer compacto proposto de
16 bytes/célula ocuparia **475.136 bytes**; isso não inclui arrays/headers,
meshes, colliders, materiais, pools ou driver. É cálculo de planejamento, não
medida de RAM. Reutilizar malhas/materiais e pré-alocar buffers; proibir um
GameObject/collider por célula como fallback não perfilado. Geometria combinada
precisa preservar bordas e footprint visual. Limitar também segmentos/vértices
por recurso no validador da T036, com custo real, antes de aprovar o perfil.

Não presumir que 65.536 recompensas + 32.768 deltas + índices + DTO caibam em
16 MiB: medir tamanho real IL2CPP e pico de captura. Densidade/limites de delta
não viram quantidade artificial de objetos destrutíveis por balanceamento.
Estados longos, arquivo expandido de 32 MiB e buffers I/O de até 64 KiB devem
ser ensaiados juntos sem cópias integrais ocultas (S01/S04).

Markers obrigatórios de geração, fila, commit, retirada, consulta lógica e
transição de proprietário; registrar contagens resident/physics/pins/queues,
idades de pedidos, células/slices, bytes retidos/transitórios, hits perdidos,
recompensas pendentes e GC. Mesmos perfis/repetições/temperatura/foco da T003;
incluir alvos 60/30, 200/400 constantes e partida real separadamente.
Mudança de modo 30 FPS não aprova falha do alvo 60. Sem Jobs/DOTS/Burst novos.

## 6. Contratos verificáveis e passagem às próximas tasks

| Gate | Verificação exigida antes de integrar o subsistema |
| --- | --- |
| T033–T035 | Coordenadas negativas/bordas, mesma seed+versão em visita permutada, conectividade e passagem corporal; dados rejeitam perfil inconsistente |
| T036–T038 | Máximos 29/16/64, 1 construção/commit; câmera em canto; união diagonal com quatro pins externos; retirada sem reiniciar entidades |
| T037/T039/T040 | Sem gap de colisão; travessia máxima/investida/ataque longo, rebase e física/lógica sem tick duplo; loading com feedback e sem clamp global |
| T041 | Retorno/save com região distante, teia de autora morta, projétil em voo, XP/cura física/lote/atraída, fila/construção/pins; estado exato antes/depois |
| T042/T043/T050 | Pedidos únicos e atraso dos especiais; prova de emissões após 900 s e reservas reais; overflow não descarta domínio |
| T061/T070/T073 | Histórico máximo, arquivo/DTO simultâneo, saturação de ledger/materialização, falha transacional preservando último save |
| T051/T103 | Roteiro jogável Windows/Android disponível e perfil pareado completo; hardware ausente fica pendente |

Cada configuração recebe relatório de admissibilidade: máximos derivados do
conteúdo efetivo (modificadores, tempos, velocidade relativa e footprint), tetos
acima e resultado de custo/integridade. Prova combinatória de contagens não é
perfil de CPU/memória nem teste jogável. Falhas bloqueiam a integração relacionada;
T032 conclui os parâmetros e contratos, **não** encerra esses gates futuros.

## Verificação desta entrega

Checklist de requisitos 16/16; **6 links locais**, **12 comparações aritméticas**
e **5 tetos do schema atual** conferidos, sem divergências; `git diff --check`
sem erros. Sem hooks de implementação em `.specify/extensions.yml` (ausente).
T001/T003 distinguem medido de hipótese e sustentam as escolhas conservadoras.
RunSessionSchema atual confirma limites 29/16/64, 4.096/32.768 e 400/128,
sem alteração de schema nesta task. Sem Unity, build, profiling ou novo aceite
de gameplay: somente documentação. T033 e demais tasks não foram executadas.
