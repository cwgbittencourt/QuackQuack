# Matriz de validação e limites técnicos — 003 / T003

28/12/2026. Referência `caa9bbf`, Unity **6000.4.3f1**.
Escopo: especificar budgets, comparadores e cenários, sem implementar T004 em
diante. Bases: [T001](baseline.md), [T002](state-inventory.md),
[modelo](data-model.md), [contratos](contracts/gameplay-contracts.md),
[decisões D1–D13](decisions.md), [plano](plan.md), [quickstart](quickstart.md) e
[constituição](../../.specify/memory/constitution.md).

## 1. Como interpretar os números

- **M — medido/constatado:** execução ou dado autorado identificado na T001/T002.
- **L — limite de engenharia definido na T003:** critério verificável para a
  implementação futura. É hipótese de capacidade/custo a ensaiar, **não** medida
  de desempenho já obtida, aprovação de produto ou emenda às metas existentes.
- **G — gate futuro:** task que deve demonstrar que o limite e a integridade de
  estado são atendidos juntos. Falhar exige corrigir/profilar ou revisar este
  documento com evidência; não truncar arrays, apagar atores ou perder drops.

T003 termina com critérios especificados e coerentes. Não termina com streaming,
save ou memória da feature aprovados: esses sistemas ainda não existem. Nenhum
valor de custo/regen/dano/cura, padrão de miniboss ou arte/áudio é autorizado aqui.
O checklist de requisitos permanece 16/16, sem alteração de seus marcadores.

Detalhamento documental T032: [parâmetros do mundo](world-budget.md), com
partição 29/16 de regiões, streaming incremental, pins e simulação lógica fora
da view. Preserva os tetos abaixo; explicita que conteúdo ainda não autorado e
histórico pós-900 exigem prova de admissibilidade antes da integração. T032 não
mede streaming nem aprova o envelope de memória/arquivo para duração arbitrária.

### Base empírica que limita as inferências

| Dado M | Windows | S23 | Consequência |
|---|---:|---:|---|
| Benchmark 200, primeira/repetição FPS | 59,89 / 59,99 | 60,01 / 60,01 | Referência de cadência próxima de 60; não prova folga para novos subsistemas |
| Benchmark 400, primeira/repetição FPS | 58,28 / 58,19 | 41,76 / 17,90 | **Meta não atendida**; não usar 30 FPS para declarar o alvo 60 aprovado |
| p95 no benchmark 400 repetido, ms | 18,206 | 366,598 | Preservar pior rodada e condições; causa não isolada |
| Máximo global do contador Unity, MiB | 357,02 | 365,26 | Inclui inicialização/instrumentação; não é RSS/PSS nem RAM do processo |
| Run 900, FPS | 59,98 | 60,01 | População real 0–44 / 0–42; não equivale a 400 constantes |
| Recompensas emitidas/materializadas no stress | 4.140/4.140 | 3.947/3.947 | Pending/MaxPending 0; não testa preenchimento de todas as entradas |
| Espera máxima de materialização entre cenários, ms | 17,924 | 17,066 | No stress isolado: 17,508 / 16,878; não é tempo de coleta/save |
| Capacidade de derrotas do ledger no stress | 32.768 | 32.768 | Storage provisionado para até 65.536 entradas; ocupação máxima não demonstrada |

Condições comparáveis: Windows 1280×720/D3D12, S23 3088×1440/Vulkan, IL2CPP
Development, alvo 60, seeds 42/71, GUIDs e hashes na T001. A repetição S23 ocorreu
a 38,8→39,1°C via USB; não há A/B térmico controlado. Não extrapolar para Android
intermediário/entrada. As assinaturas dex-finalizer e os avisos de encerramento
Unity continuam registrados, sem alegar logs universalmente livres de exceções.

## 2. Budgets de capacidade, filas e streaming

Todos os limites L devem virar dados/validação de configuração antes da integração
do produtor correspondente. São tetos de recursos, não quantidade que precisa
estar presente em toda partida. O catálogo atual de produção continua em 200
ativos; este documento não o altera para 400.

| ID | Recurso e limite L | Sustentação M / critério G |
|---|---|---|
| B01 | Até **400 hostis lógicos vivos**, incluindo comuns, suspensos/externos, miniboss, chefe e invocações; jogador separado, total de atores ≤401 | Cargas 200/400 da T001; contar uma identidade uma vez mesmo com view suspensa. T032/T038/T040/T050/T103 |
| B02 | Até **128 entidades de ataque móveis** simultâneas e **128 áreas/avisos/ondas** simultâneos; partição por produtor autorada | M: pool de arma de produção 32, HazardCapacity do chefe 24 e campos inimigos 8 por tipo. 128 é teto L, não prova de 128 ataques novos. T015/T025/T046/T048/T068/T103 |
| B03 | Até **512 identidades atingidas por passagem/ataque**, conservando históricos de ida e volta separados quando necessários | M: WeaponProjectile possui buffers de 512. Autoria precisa provar limite de alvos únicos durante a vida inteira, não somente os 400 simultâneos. T015/T032/T068 |
| B04 | Query de combate dimensionada para **2.048 resultados**, com no máximo **2 colliders consultáveis por entidade** nos domínios B01/B02 | (401+128+128)×2=1.314≤2.048. Não autoriza reduzir os 400 inimigos ao buffer atual de 128 resultados. Saturação de query deve ser detectada/testada, nunca perder acertos silenciosamente. T015/T023/T032 |
| B05 | Até **32 pedidos comuns de spawn** pendentes, **8 materializações de inimigo por passo do diretor**; coalescer pedidos equivalentes ainda não aceitos | M: QueueCapacity 32/SpawnBudget 8. Prioridade, expiração e redução de pedidos seguem dados vigentes; não transformar inimigo já vivo em pedido descartável. T040/T050 |
| B06 | Até **3 solicitações especiais totais**, 300/600/900 uma vez cada; até 3 pendentes e **1 arena especial ativa** | D2/D6 e agenda finita. Não emitir por frame nem fazer um segundo duelo para liberar fila. T042/T043/T050/T051 |
| B07 | Base de ensaio do mundo: região de **32×32 unidades**, grade **32×32** células; vizinhança ativa 3×3, prefetch 5×5 | L inicial para T032; não foi medida geração na T001. Dimensão/célula devem ser confirmadas contra footprints, câmera e custo antes de autorar geometria definitiva |
| B08 | Até **29 descritores/recursos de região residentes**: 25 da janela + até 4 pins distintos externos; até **16 regiões com física habilitada**, incluindo transição/staging | Nove ativas cabem no teto; pins de Pato/duelo/ataques são obrigatórios, não vítimas de eviction. T032 precisa provar que seus alcances/tempos máximos cabem; se não couberem, revisar orçamento antes de integrar, sem expirar ataque |
| B09 | Até **64 pedidos únicos de geração/streaming**; **1 região em construção**; no máximo **1 commit de região por frame** | Priorizar região atual, pins e caminho imediato. Pedido especulativo obsoleto pode ser cancelado antes de gerar; não cancelar delta, ator, ataque, recompensa ou pedido especial. T032/T037/T038 |
| B10 | Dados de ensaio/snapshot: até **4.096 registros de região** e **32.768 deltas de mundo**, além dos limites próprios de atores/recompensas | L de dimensionamento para fixtures e validação de arquivo; não significa parede global ao atingir região 4.096 nem licença para esquecer história. Prova de alcance/duração e armazenamento completo é gate T032/T041/T061 |
| B11 | Até **256 comandos de domínio pendentes** por fronteira, **1.024 níveis pendentes** e **1.024 entradas de histórico de escolhas** | L de defesa/fixture. T003 não altera curva ou número de níveis. T009/T010/T056/T059 validam dados e recursos; nenhum comando/nível já aceito pode sumir por truncamento |
| B12 | **Uma operação Save/Load ativa**, sem fila ilimitada; uma solicitação de UI em curso com feedback | Novos submits não iniciam exportação/commit concorrente. Cancel não interrompe escrita transacional. T061/T073/T078/T083 |

**Reservas:** chefe/invocações/miniboss usam B01/B02, não uma população extra fora
da contagem. T032/T045 devem calcular reserva a partir do pior conjunto autorado
concorrente antes de admitir comuns. Suspender comuns preserva IDs/HP/cooldowns
e continua contando em B01. Falta de reserva não autoriza matar comuns, conceder
drop ou iniciar arena parcial. Benchmark de 400 deve declarar composição; não
confundir 400 comuns + extras com 400 hostis totais.

**Prova de admissibilidade:** simular máximos de velocidade, alcance, duração,
cooldown, quantidades e cruzamentos de borda das definições, incluindo vários
projéteis consecutivos e IDs de alvos reciclados. Os tetos B02/B03/B08 não foram
deduzidos como máximos reais de conteúdo ainda não autorado. Uma configuração
que possa excedê-los falha na preparação, antes de gameplay, ou exige revisão
de orçamento sustentada por perfil. Não cortar hits, telegráficos ou vida útil
para esconder a falha de capacidade. Isso é gate, não solução implementada.

### Ledger: obrigações são independentes das views

| ID | Limite L / regra | Base e verificação |
|---|---|---|
| B13 | Envelope inicial até **32.768 derrotas** e **65.536 entradas de recompensa** por snapshot/ledger dimensionado | Capacidade provisionada no stress T001; 2 entradas por derrota é pior caso XP+cura, **não** média de 10% |
| B14 | Views físicas **256 XP + 16 cura = 272**; reservas de cura de miniboss conforme autoria atual; demais entradas mantidas em apresentação lógica/em lote | Dados atuais e caminhos de batching. Falta de view não reduz chance, valor, emissão ou existência da recompensa |
| B15 | Materializar até **256 obrigações por frame**, priorizando especiais sem impedir XP; atraso desejado ≤1 frame, p95≤2 frames e máximo **100 ms** em cenário suportado | M: esperas de materialização ≤17,925 ms e zero pendentes nos cenários T001. 256/100 ms são L a validar sob saturação em T070/T103; exceder não cancela obrigação |
| B16 | No fim de teste drenado: Pending=0, Unresolved=0, sem in-flight claims; igualdade de cada ID/valor/estado antes/depois de save | Materialized pode incluir batching; não confundir com XP coletado. Em fixture que salva fila pendente, comparar a fila exata e só exigir drenagem depois de continuar |

Limite conservador autorado existente, conforme
[LakeRunSettings](../../Assets/QuackQuack/Content/Encounters/LakeRunSettings.cs):

`D = 2×QueueCapacity + Σ[(ceil((fim−início)/intervalo_float32)+1)×Σquantidades]`.

| Onda | Lotes conservadores | Quantidade/lote | Contribuição D |
|---|---:|---:|---:|
| 1 | 51 | 2 | 102 |
| 2 | 57 | 4 | 228 |
| 3 | 64 | 6 | 384 |
| 4 | 73 | 8 | 584 |
| 5 | 85 | 10 | 850 |
| 6 | 101 | 11 | 1.111 |
| Reserva 2×32 | — | — | 64 |
| Total | — | — | **3.323 derrotas / 6.646 recompensas no pior caso** |

O envelope B13 é aproximadamente 9,86× D atual, mas não é prova para cronograma
novo, conteúdo futuro ou partida de duração arbitrária. **900 s é pedido de
chefe, não término obrigatório.** T032/T043/T050 precisam provar o total máximo
de emissões considerando duelo que atravessa 900, filas atrasadas e tempo até
derrotar o chefe. Se houver emissão comum contínua sem limite temporal autorado,
essa fórmula finita não basta: redimensionar/usar armazenamento lógico completo
com prova de custo antes da integração. Não desligar drops, forçar vitória,
impor timeout ao combate nem reduzir chance para caber no ledger.

B10/B13 também não são permissão para negar save de uma sessão válida somente
porque foi longa. O dimensionamento deve cobrir toda sessão admitida pela
configuração; atingir um teto durante gameplay é falha do gate de capacidade.
Em falha inesperada, não sobrescrever o último save válido nem limpar estado.

## 3. Budgets de tempo, memória e arquivos

### Desempenho comparável

| ID | Critério L para as próximas medições | Condição |
|---|---|---|
| P01 | Alvos 60 FPS Windows/intermediário e opção 30; entrada 30 | Metas constitucionais preservadas; S23 é aparelho de referência disponível, não intermediário aprovado |
| P02 | Critério operacional de cadência: FPS médio ≥99% do alvo; alvo60 p95≤16,9 ms/p99≤20 ms; alvo30 p95≤33,6 ms/p99≤40 ms | 1% absorve medição/limitador, não troca o alvo. Reportar também média exata, contagem >25/>40 ms e pior frame. Falhar qualquer critério impede aceite daquela carga |
| P03 | Trabalho novo de streaming em gameplay ≤**0,5 ms por frame**, somado entre geração/commit/retirada; medir spans exclusivos, sem somar tempos sobrepostos | É 3% de 16,667 ms, **não folga medida**. Gate de total P01/P02 continua obrigatório; subdividir tarefas que não caibam, sem esconder tempo fora do marker |
| P04 | Latência de região necessária pronta: p95≤**250 ms**, máximo **1 s** desde pedido; nenhum acesso a geometria não pronta | Medir fila+geração+commit. Prefetch deve anteceder alcance máximo; carregamento seguro com feedback, sem empurrar Pato para sólido ou criar limite finito invisível. T032/T038/T103 |
| P05 | Loop novo de combate estabilizado sem alocação recorrente por frame | T001 benchmark GC máximo 0; stress/run tiveram GC não zero. Identificar produtor/instrumentação e reportar bytes/frame e soma; não alegar GC zero global com base só no benchmark |
| P06 | Orçamento experimental de incremento de memória Unity: **+32 MiB** sobre controle pareado, incluindo estado/cache/serialização simultâneos novos | Partição L: até 8 MiB streaming, 16 MiB estado lógico/índices/DTOs e 8 MiB I/O transitório. T032/T061/T103 precisam medi-lo; não é aprovação de RAM total ou de novas texturas/áudio |
| P07 | Sem aumento acumulativo inexplicado após **10 ciclos** de ida/regresso e save/load; incremento de retenção pós-aquecimento ≤**4 MiB** sobre primeiro ciclo estabilizado | Medir sempre mesma população/mesma janela; excluir somente caches identificados, contabilizados e limitados. Crescimento repetido exige investigação mesmo abaixo de 4 MiB. T001 cresceu 1,04/2,89 MiB entre máximos dos terços; isso não foi teste de ciclos |

Para P06, aplicar +32 aos máximos históricos produziria **389,02 MiB Windows /
397,26 MiB S23**, apenas referência aritmética. O gate real usa controle/candidato
pareados na mesma rodada, mais os máximos globais completos. Não transfere o
aceite provisório de 400 MiB da002 nem autoriza comprimir arte para obter passe.
Registrar separadamente Unity Used/Reserved, heap gerenciado, texturas, meshes,
driver gráfico e RSS/PSS, sem somar contadores que se sobrepõem. Novas artes e
áudio têm orçamento próprio nos lotes correspondentes; qualquer incremento
adicional exige dado e revisão, não um aumento silencioso do teto.

Perfis: mesmas cenas, conteúdo, seed, resolução, API, build options e taxa alvo;
sem Editor/compiladores concorrentes, processo de jogo único por aparelho.
Registrar temperatura/carga/USB/foco e ordem frio/aquecido; **3 repetições** por
controle/candidato, mantendo todas, não só a melhor. Usar janelas T001 para
benchmark/stress/run e adicionar cenário novo separado. Não comparar p95 de
populações variáveis ao benchmark constante como se fossem equivalentes.

### Save/load: metas novas, sem baseline temporal disponível

T001/T002 não mediram captura, serialização, escrita ou restauração de sessão.
Os critérios abaixo são L de responsividade e proteção, não extrapolações de
17 ms de materialização. Cronometrar início/fim e bytes de **cada fase**.

| ID | Limite L | Verificação futura |
|---|---|---|
| S01 | Arquivo de sessão completo, não comprimido: até **32 MiB**; profundidade estrutural≤**32** | Rejeitar arquivo excessivo antes de criar atores/alugar pools. Compressão não contorna limite do conteúdo expandido. T008/T061/T075 |
| S02 | IDs de conteúdo/algoritmo/versão: até **128 bytes UTF-8** por string; SessionId/ResultTransactionId com formato canônico validado; até **8 fluxos RNG** de **256 bytes** cada | Fluxos necessários do modelo devem todos existir; capacidade extra não mistura fluxos. Não usar texto de UI como ID. Overflow/NaN/Infinity e referências inexistentes são erro |
| S03 | Até B01–B14 registros por categoria; contador/EntityId/ordinais inteiros de 64 bits positivos, monotônicos e operações checked | Próximo ID maior que qualquer emitido, inclusive ator já destruído. Sem truncar para int/float, sem restaurar InstanceID/lease literal |
| S04 | Buffers de leitura/escrita em blocos≤**64 KiB**; pico de I/O/validação dentro dos **8 MiB** P06, sem strings/cópias integrais ocultas | 32 MiB é teto de arquivo, não reserva de quatro cópias em RAM. T061 mede formato/serializer reais; se implementação exigir mais memória, rever com evidência antes de integrar |
| S05 | Espaço máximo para main+backup+tmp: **96 MiB**, mais journal de intenção≤**64 KiB** e metadados; ensaiar cenário com **128 MiB livres** e falhas em cada escrita | É reserva de ensaio, não exigência mínima fixa para qualquer save pequeno; preflight usa tamanho real e preserva backup. Não prometer transação entre dois arquivos por dois renames |
| S06 | Pausa efetiva/feedback na primeira fronteira segura; espera sem trabalho de fronteira≤**2 frames apresentados** | Não executar ticks extras para satisfazer o prazo; concluir operação já iniciada e congelar clocks/RNG/claims. Se exceder, apresentar progresso e registrar falha, não exportar estado misto |
| S07 | Captura + validação de domínio p95≤**100 ms**, máximo **500 ms**; commit completo p95≤**1 s**, máximo **3 s** | Cenário máximo legal/arquivo real; medir bytes e contribuição de serializer, flush e backup. UI pausada continua responsiva; frame de UI p95≤33,6 ms. Exceder não autoriza omitir estado |
| S08 | Load até PausedReady p95≤**2 s**, máximo **5 s**; **10 saves/loads** consecutivos e reinícios de processo | PausedReady só após grafo inteiro validado/restaurado. Nada de continuar sem projéteis para cumprir tempo. Volume/perfis atuais fora do snapshot; erro mantém último arquivo recuperável |

Validar formatos em `0`, `limite−1`, `limite` e `limite+1`, além de overflow de
produto/soma e payload truncado. A prova de capacidade deve construir **estado
máximo conjuntamente válido**, serializá-lo e demonstrar S01/S04 com o formato
escolhido: limites individuais não provam que todas as combinações cabem em
32 MiB. Se o envelope não comportar conteúdo legal, o schema não passa T061;
não classificar a sessão legal como corrupção para mascarar o dimensionamento.

## 4. Igualdade, tolerâncias e exclusões do comparador

Comparar três objetos distintos: **A0**, snapshot exportado; **B0**, snapshot
reexportado após load pausado em outro processo; **A(t)/B(t)**, continuação com
o mesmo roteiro de comandos. Comparação é por campo, com relatório de primeiro
desvio, não somente screenshot, seed ou hash final.

| Grupo | Exigência |
|---|---|
| Envelope/domínio | Exatos: versões, revisão de conteúdo/gerador, SessionId, SaveRevision, SimulationTick e contadores monotônicos. Separar generation da nova gravação, sem alterar geração do arquivo carregado |
| Identidades/relacionamentos | Exatos: EntityId/Owner/Target/Attack/Event/Reward IDs, conjunto de vivos, mortes já registradas, próximas identidades e ordens relevantes. Resolver referências, não apontar para objeto reciclado |
| Jogador/principal | Exatos: HP/máximos/Fôlego, usos 0..3/lock, facing lógico, cooldown/tempo restante, invulnerabilidade, modificadores/fontes, terreno e estado de controle |
| Build/progressão | Exatos: arma principal, slots/níveis/passivas, origem→evolução, histórico ordenado, recursos, XP/nível/fila, oferta/offerId/candidatos em ordem/banidos/confirmações e modo |
| Atores/ataques | Exatos: definições/stats efetivos na emissão, fases/vida/timers, heading/alvo travado, ida/volta, conjuntos de atingidos por passagem e ordinal, próximos ticks de aplicação |
| Mundo/encontros | Exatos: seed/versão/RegionKeys/deltas/ordem das filas/pins, pedidos emitidos/pendentes/tempo de origem, arena/participantes/comuns suspensos, fases/habilidades/refúgios |
| Recompensas | Exatos: identidade, origem/valor/posição lógica/estado, atração, claimed/discarded/cancelled, obrigações pendentes e ordem de materialização. Físico/lote pode trocar view, nunca obrigação |
| RNG | Exatos: algoritmo/versão/estado de **cada fluxo** e contagem; comparar próximos **1.024 sorteios** em cópias de teste do estado, sem consumir os RNGs vivos |
| Clocks e eventos | Exatos: relógios/acumuladores/NextAttack/NextContact, próximas ocorrências de domínio, tick/ordem/IDs/quantidade/valor. Nunca tolerar dano ou recompensa duplicada por uma margem de tempo |
| Resultado/transação | Exatos: estatísticas, outcome, intenção/commit/invalidação e recibos lógicos; reabrir/finalizar o mesmo save paga uma única vez |
| UI/mídia | Exatos: contexto lógico, oferta e dono da pausa, clip/contexto musical e posição salva em amostras. Controles/volumes atuais não são comparados com preferências antigas do save |

**Valores serializados:** inteiros/enums/bools/strings e floats/doubles finitos
do DTO precisam fazer round-trip sem arredondamento de gameplay. Não usar epsilon
em HP, Fôlego, dano, chance, deadlines, RNG ou posição lógica salva. Registrar
representação canônica de zero antes das duas exportações; não transformar NaN
em zero. Mapas/conjuntos podem ser ordenados por ID para comparar; **não** ordenar
históricos, filas, cartas ou eventos cuja ordem tem significado.

**Observações físicas nativas:** mesmo engine/build/backend/plataforma do par;
posição e velocidade observadas após reidratação/continuação têm erro absoluto
máximo **0,001 unidade / 0,001 unidade por segundo**, rotação **0,1 grau**.
Não acumular a margem a cada tick. 0,001 é cerca de 0,24% do raio 0,42 do Pato;
é menor que o skin de contato de aproximadamente 0,009 observado na T002.
Esses epsilons **não** permitem mudar alvo, ordem/tick de evento, número de hits,
HP, RNG ou recompensa. Caso de limiar que altere evento falha e exige correção
de fronteira/cache/identidade, em vez de relaxar a comparação.

Penetração contra sólido/ator: preservar regra física atual e verificar distância
de shapes ≥`−Physics2D.defaultContactOffset−0,001`; nenhuma passagem através de
rocha/margem/barreira, mesmo se ponto final parecer válido. É tolerância do solver,
não tolerância para atravessar obstáculo fino. O caso T002 de contato teve HP
100→88, danos 1,120/4,140/7,160 s, e não reproduziu ausência de dano.

**Excluídos conscientemente:** InstanceIDs, leases novas, endereços/referências,
ordem interna do ObjectPool, handles, duração de I/O, wall clock, FPS, contadores
do profiler, caminho temporário, geometria de UI e caches recalculáveis. A origem
semântica do dado continua comparada. Botões/submit/ponteiros segurados são
limpos em **ambos** os ramos antes de continuar; esta limpeza é requisito, não
perda de estado de batalha. Áudio salva sample position exata no DTO; observação
do AudioSource pode variar até **um buffer DSP**, cujo tamanho/taxa devem ser
registrados, sem trocar faixa/contexto ou avançar música enquanto pausado.

Não prometer replay binário entre APIs/drivers/plataformas/versões diferentes.
Testar Windows e Android separadamente com mesma identidade entre processos do
respectivo par. Qualquer compatibilidade cruzada precisa de gate explícito;
não alterar silenciosamente versões para aceitar snapshot incompatível.

## 5. Contrato da fixture de continuação de comandos

Esta seção especifica a fixture, **não cria o runner** T010/T073/T076. Não usar
SendKeys, tempo de parede ou eventos de apresentação como fonte de comandos de
domínio. A entrada física tem seu gate próprio.

| Campo do roteiro | Registro obrigatório |
|---|---|
| Cabeçalho | ScenarioId/versão, commit/content revision, engine/backend, seed e estados RNG iniciais, taxa alvo, build GUID, política de clock/física |
| Passo de frame | FrameOrdinal, delta de Update e sequência de deltas FixedUpdate **exatamente representados**, número/ordem dos passos, pontos de entrega de comandos e fronteiras |
| Comando | CommandOrdinal único, frame/fase, Move(x,y) normalizado, QuackPressed/PausePressed/RelicsPressed por borda, origem; operação de UI/choice com offerId explícito |
| Checkpoint | Tick/frame/fase de captura, quantidade de passos físicos já concluídos e acumulador restante, IDs esperados de ataque/atores/obrigações |
| Expectativas | Snapshot canônico por estágio e log de eventos aceitos: ordinal/tick, origem/alvo/attack/reward ID, tipo, valor e ordem |

Procedimento obrigatório:

1. Preparar A em contexto novo, sem progresso pessoal; seed 42, e alcançar o
   checkpoint com roteiro registrado. Repetir casos de RNG com seeds 0, −1 e
   2.147.483.647; benchmark usa 71. Conteúdo idêntico nos ramos do mesmo caso.
2. Pedir captura em ponto registrado. Bloquear novas bordas, concluir o trabalho
   já em andamento sem iniciar outro tick, física/claims/callbacks reentrantes;
   capturar somente na fronteira estável T011. Pausa não resolve carta, não
   sorteia RNG e não simula para “reconstruir” contatos.
3. Exportar A0, gravar, preservar cópia imutável; registrar clocks de todos os
   produtores. No ramo A continuar a partir desse mesmo estado, limpando input
   transitório por D9. No ramo B encerrar **processo**, abrir mesma identidade de
   validação, carregar, obter B0 e comparar antes de Continuar. PausedReady pode
   diferir da fase de origem externa, mas a ResumePhase/origem salva é idêntica.
4. Aplicar Continuar explicitamente e entregar os mesmos comandos futuros nos
   mesmos pontos. Não chamar Run.Advance, director.Advance ou Physics2D.Simulate
   duas vezes no mesmo passo. O runner controla a interleaving completa ou usa a
   disciplina unificada comprovada em T011; não supor que fim de Update seja
   fronteira de FixedUpdate. Sem callbacks Start normais de nova partida.
5. Comparar A(t)/B(t) após **cada fronteira estável** e evento por pelo menos
   **1.000 passos físicos** de referência a 0,02 s, além de atravessar todos os
   deadlines relevantes. Variações obrigatórias de frame: 1/60, 1/30 e sequência
   repetida [1/120, 1/40, 1/60]; registrar os passos físicos reais, sem acelerar
   o relógio por Time.timeScale. Para agenda, estender até pedido 900 e além.
6. Perturbar ordem de aquisição das views/pools e IDs nativos no ramo B. Lógicas
   e próximos eventos continuam iguais. Trocar saída física/lote para a mesma
   recompensa não muda o log. Repetir load do mesmo arquivo dez vezes.
7. No primeiro desvio emitir caminho do campo, esperado/obtido, IDs e passo;
   preservar ambos os snapshots/roteiro/log. Hash canônico auxilia integridade,
   mas não substitui diagnóstico campo a campo. Nenhum botão held pode gerar
   primeiro Quack/confirmar carta ao carregar.

Ensaios de barreira em T010: pedido antes/durante/depois de Update, passo físico,
dano, início/fim de claim, transição para oferta e retorno síncrono de callback.
Usar produtor fake para testar orquestração; só adaptadores reais + novo processo
demonstram a persistência de batalha. Injetar falha em cada etapa de restauração,
com rollback e grafo parcial nunca publicado.

## 6. Cenários de referência e rastreabilidade

Todos abaixo são **especificados, não executados pela T003**. Cada execução futura
identifica build, plataforma, seed, campos comparados, limites e task responsável.

| Cenário | Preparação/checkpoints e oráculo | Requisitos/contratos | Execução futura |
|---|---|---|---|
| V01 Principal/build | N1/N4/N5/evolução, três bordas/quarto negado, esgotamento, 74,99%/75%, reserva alta, capacidade modificada, parado/frente/atrás; quatro armas/seis passivas e evolução no mesmo slot | FR-001–003; SC-001/002; C1/C2 | T013–022; save T066/068 |
| V02 Contato/teia/clareza | Oito direções T002 e saída/reentrada, múltiplas Formigas/invulnerabilidade, pausa/reuso/knockback; duas aranhas, sobreposição de teias e dona morta/reciclada; físico+lote no sorting | FR-004–006; SC-003/011; C3 | T023–031; sem presumir que o relato da Formiga já corrigiu |
| V03 Região/deltas | Rota (0,0)→(1,0)→(1,1)→(0,1)→(0,0), ordem inversa e coordenadas negativas; bordas/cantos, pins/streaming, água/rocha, voltar após descarregar, saturação B08/B09 | FR-007; SC-004/010; C4 | T032–041/T044/T103 |
| V04 Agenda/duelo | Fronteiras 299,98/300/300,02; 599,98/600/600,02; 899,98/900/900,02; duelo ainda ativo aos 900, manter até 1.200 s no ensaio; um pedido por encontro e motivo de atraso | FR-008–010; SC-005; C4/C5 | T042–055; 1.200 s é horizonte de teste, não timeout de produto |
| V05 Ataques especiais | Três AbilityIds por miniboss; capturar preparo/execução/recuperação e alvo travado; N4 não repele, N5/evolução elegível; barreira e comuns externos/suspensos, chefe e refúgios | FR-009/010/014; SC-005/007; C5/C6 | T045–055/T068/T072/T077 |
| V06 Armas/transitórios | Bumerangue antes/depois de hit na ida/volta, projeção na meia-vida; ovo antes da detonação; foguete virando/retarget; Bolhas, aura antes de próximo tick, principal com onda ativa e hit history | FR-001/014; SC-007; C1/C6 | T015/T021/T066/T068/T069/T076 |
| V07 Recompensas | Due/Waiting/Grounded/Attracted/Claimed/Discarded/Cancelled, física+lote, capturada seguida de cura cheia, fila ainda pendente, saturação B13–16 e derrota duplicada após load | FR-014/015; SC-007/008; C6/C7 | T062/T070/T071/T076; chance em T100 |
| V08 Ofertas/RNG | Oferta manual aberta, banir/rerrolar/pular, vários níveis em fila, automático ligado/desligado fora de oferta; maximizadas/slots cheios/sem candidato; próximos sorteios e histórico | FR-003/011/014; SC-001/006/007; C2/C6 | T056–060/T073/T076 |
| V09 Save/falhas | Batalha normal/duelo/chefe, diferentes checkpoints acima; arquivo máximo válido; excesso, corrupção, versão, NaN, ID duplicado/dangling; falha em cada estágio/I/O; crash intenção→commit→invalidação | FR-014–016; SC-007/008; C6/C7 | T062–077/T083/T084 |
| V10 Menus/entrada | Menu sem sessão, load pausado, Nova/substituir/abandonar/cancelar/último resultado, UI penas N1–N5/evolução; hotplug em cada modal sem ação held; preferências atuais | FR-012/013/016/017/020; SC-009; C7/C8 | T078–088/T104 |
| V11 Marca/áudio | Referências aprovadas, contextos e prioridade, sample position em save, pausa efetiva, master/music/SFX atuais, dez cargas/reinícios sem fonte duplicada | FR-018/019; SC-009; C9 | T089–099; nenhum arquivo musical gerado nesta task |
| V12 Performance/capacidade | Controle/candidato 200/400 constantes, stress 65 s, run 900 s, rota ida/regresso, duelos, água, drops, música e dez save/loads; repetir quente/frio, pior conjunto legal e filas saturadas | FR-020; SC-010; C4/C6/C9 | T032/T061/T102–104; falhas 400 da T001 permanecem abertas |
| V13 Experiência/balanceamento | Valores autorados identificados, chance de cura por morte sem quota em amostra pequena, ameaça/reação e motivo para repetir; pelo menos cinco participantes | FR-005/009/020; SC-011; C3/C5/C9 | T100/T101/T105; evidência humana não substituída por replay |

Layout: 16:9 1920×1080, 18:9 2160×1080, 19,5:9 2340×1080 e 4:3 1440×1080;
recortes esquerdo/direito e duas paisagens físicas no Android. Resoluções dessa
matriz visual são diferentes da referência de performance T001; identificar a
diferença e não atribuir regressão de GPU a código sem controle pareado.

Plataformas: regras EditMode, integração PlayMode, seleção portátil IL2CPP e
produto normal são evidências distintas. Novo processo em Windows e S23 quando
disponível, teclado/toque/Xbox/DualSense e 8BitDo Windows por modelo. Android
intermediário/entrada e 8BitDo/S23 continuam pendentes; não requerê-los para
especificar T003, nem marcá-los aprovados. Não iniciar teste físico sem roteiro
e build identificados ou reaproveitar respostas históricas como aceite003.

## 7. Validação da T003 e passagem para a fundação

Entrega documental: conferir links/IDs, cobertura de FR-001–020/SC-001–011/C1–C9,
aritmética do ledger e tetos, coerência com o inventário, ausência de checkbox
adiantado e diff restrito a esta matriz e tasks. Não há execução nova de Unity,
build, medição de streaming/save ou fixture implementada nesta task.

Conferência T003: **20 verificações documentais passaram**, incluindo os nove
links locais, IDs únicos B01–B16/P01–P07/S01–S08/V01–V13, cobertura dos requisitos
pelas linhas dos cenários e aritmética baseada nos assets autorados (quantidades
inteiras little-endian e intervalos float32). Verificador e resultado regeneráveis
locais: `Logs/003/T003/check-matrix.py` e `document-validation.json`; não entram
no commit. São verificações de documentação, não 20 testes de gameplay.
`.meta`, conteúdo, código e pacotes intactos;
fonte Desktop permanece externa. Checklist de requisitos não foi editado.

T004–T012 podem usar estes contratos para testes/IDs/RNG/schema/barreira. T032
consolida os parâmetros de mundo e **prova** B01–B16/P03–P07 antes da geometria
final; T061 valida arquivo/latência/memória conjuntamente; T076 prova novo
processo; T103 mede produto ampliado. Qualquer revisão de limite informa valor
anterior/novo, causa, impacto em todos os produtores, cenário e evidência, sem
alterar D1/D2/D3 ou salvar apenas checkpoint. Nenhuma dessas tasks foi executada
pela criação desta matriz.
