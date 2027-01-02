# Modelo de dados — Evolução do Lago

Design proposto para implementação posterior. Nomes abaixo são contratos de
responsabilidade, não classes já existentes. IDs de conteúdo autorados preservados;
identidades de sessão são distintas de GameObject/instanceId/lease de pool.

## 1. PrincipalAttackPolicy / PrimaryAttackState

Política autorada: arma principal, setor/raio, custo fixo 40 de Fôlego, cooldown,
recoveryThreshold=0,75 e parâmetros de empurrão/interrupção/reflexão. Sem limite de usos.
Estado: usesInSequence >=0 (diagnóstico, não gatilho de bloqueio), RecoveryLocked, remainingCooldown, lastFacing,
simulationTick, attackOrdinal e fase/tempo de cada onda ainda ativa.

Transições: Ready → AcceptedUse (consome uma vez, incrementa ordinal/contador) →
Cooldown; somente esgotamento (Fôlego <=0 após consumo) → RecoveryLocked. Desbloqueio só em tick
de simulação posterior, após recuperação >=0,75 × MaxBreath efetivo; contador=0.
Negação não gasta recurso nem cria onda. Pausa/save/load não avançam o estado.
Se uma escolha altera MaxBreath, usar a nova capacidade sem remover o bloqueio
por simples recomposição do ator. Custo/cadência precisam de validação com os
modificadores; não preencher a lacuna com cooldown mágico no código.

Consumo com reserva positiva insuficiente aceita o ataque e mantém o saldo
negativo; recuperação paga a diferença antes de encher a barra. Snapshot preserva
esse saldo quando bloqueado, sem truncá-lo a zero. Terceiro/quarto ou mais usos
com reserva ainda positiva não bloqueiam. Pulmão aumenta capacidade, mantendo
custo fixo 40; não neutralizar seu benefício por um contador obrigatório.
Recuperação/alteração de capacidade não autoriza desbloquear no mesmo tick.
Um novo acionamento sempre exige nova borda do comando, inclusive após carregar.

Implementação T021: o dano manual é síncrono; sua última onda conserva ordinal,
payload e deduplicação por TargetEntityId em SessionPrimaryHit. Não há onda de
gameplay prolongada para reiniciar. Pulsos de apresentação e ataques automáticos
ativos exigem os adapters/restorers próprios na cobertura T061/T068–T069.

## 2. BuildPolicy / BuildState / UpgradeResolution

PrimaryWeaponId reservado, AdditionalWeaponCapacity=3, PassiveCapacity=6;
weapons/passives por ContentId+nível, vínculos de evolução, rerolls/banish/skip e
histórico de decisões. Evoluir troca origem pelo resultado no mesmo slot e
conserva identidade de principal. Nível máximo do principal=5; evolução conta
como estágio máximo para repulsão, sem voltar ao disparo automático.

OpenOffer.Candidates admite 0..3 itens. Zero representa uma oferta PULAR ainda
aberta, sem conteúdo ou confirmação inventados; guardar ID e manter a resolução
pendente. Validar o snapshot não fecha nem preenche essa oferta.

Implementação T021: Changes conserva o histórico estrutural da build, distinto
de ChoiceHistory. BanishedOut diferencia fechamento sem escolha por banir a
última carta de um PULAR explícito (SkipsUsed). HasExperienceState distingue XP
ainda não inicializado; CurrentOfferId preserva também a referência atual já
fechada. CandidateIds/LevelCandidateIds mantêm suas ordens sem sortear no load.

UpgradeResolution: Manual/Automatic, oferta/offerId, candidatos em ordem estável,
itens banidos, escolha/skip aceito uma vez e RNG dedicado. Armas fechadas não
bloqueiam aquisição de passivas até seus seis slots. Sem candidato: resolver com
o PULAR elegível vigente; se não há ação válida, falhar na preparação/teste de
conteúdo e corrigir a política, nunca modal sem saída ou recompensa fabricada.
Mudança de modo só fora de oferta; snapshot preserva oferta já aberta.

## 3. SimulationIdentity / RandomStreamState

SessionId, EntityId crescente não reutilizado na sessão, NextEntityId,
EventId/AttackId, OwnerEntityId e revisão do conteúdo. Leases efêmeras continuam
protegendo pools no runtime; load cria novas leases e religa por EntityId.

Fluxos separados: geração de terreno por coordenada/versão, spawn, drops, ofertas
e escolha automática. Cada RandomStreamState registra algoritmo/versão e estado
completo necessário ao próximo sorteio. Seed sozinha não é estado de uma sequência
já consumida. Não serializar System.Random por reflexão ou confiar em versão do
runtime; encapsular gerador de estado exportável e verificar replay contratual.

## 4. WorldDefinition / RegionState / WorldState

WorldDefinition: GeneratorVersion, seed de mundo, dimensão de região, resolução
de geometria, regras de conectividade/água/rochas, raio ativo/prefetch, máximo de
regiões com apresentação/física e budgets de geração por frame. Valores concretos
são autorados e perfilados; nenhum crescimento irrestrito é fallback permitido.
Parâmetros técnicos e contratos de autoria consolidados na T032:
[world-budget.md](world-budget.md). São limites de ensaio com gates de
admissibilidade, não valores já integrados ou desempenho aprovado.

T034 implementa [WorldDefinition](../../Assets/QuackQuack/Content/World/WorldDefinition.cs)
e [WorldState/WorldLimits/RegionKey](../../Assets/QuackQuack/Core/Run/WorldState.cs),
com perfil LakeWorld autorado pelo Unity, índices de deltas, filas/pins limitados
e round-trip lógico destacado por SessionWorld. O perfil ainda não está ligado à
cena. [T035](test-report-t035.md) implementa o gerador puro versionado e dados
imutáveis de região, com amostragem por coordenada, bordas compatíveis,
validação corporal de caminho e aplicação de deltas. [T036](test-report-t036.md)
adiciona RegionGeometryBuilder, perfil/material/prefab e gerador Editor, com
footprints visuais/físicos comuns e recursos reutilizáveis. Streaming/simulação
distante, integração nas cenas e adapter de sessão permanecem nas tasks seguintes;
[contratos e evidências T034](test-report-t034.md).

RegionKey inteira (x,y), parâmetros determinísticos de terreno e RegionDelta
(obstáculos/refúgios danificados, entidades/recompensas persistentes, flags de
encontro). WorldState: região do jogador, regiões visitadas, deltas, filas de
geração e streaming e, quando usada, origem local de coordenadas.

Terreno base pode ser regenerado se seed+versão asseguram equivalência; deltas
jamais são descartados só porque o objeto saiu da câmera. Persistência lógica
não exige manter GameObjects de todas as regiões. Limite de entidades derivado
dos budgets globais e cronograma de 900 s; não reemitir obrigação de drop ao
reativar região. Fora do raio ativo, atores relevantes mantêm estado lógico e
regras definidas de simulação; não destruir projétil ativo para simplificar save.

Região que contém Pato/duelo/ataque relevante fica fixada até saída segura;
conectividade de borda é determinada por pares de coordenadas estáveis, sem depender
da ordem de visita. Câmera acompanha o Pato; confinamento usa geometria local válida
e arena temporária, não os limites globais finitos de LakeRun.

## 5. ActorState / SpiderWebState / ContactState

ActorState: EntityId, ContentId, papel, região, posição/velocidade/heading,
vida/máximos, efeitos/tempos restantes, fases/contadores táticos, cooldowns de
contato/ataque, alvo/OwnerId, deslocamento/empurrão e ordinais de eventos.
Player: vida/Fôlego, modificadores, invulnerabilidade, atributos de base e fonte,
lastFacing, build/relicLoadout e PrimaryAttackState. Recomputar atributos de forma
idempotente; não aplicar bônus duas vezes sobre valor efetivo salvo.

SpiderWebState: EntityId, OwnerEntityId, posição/raio, aviso/ativa/restante,
identidades de origem e flags necessárias à limpeza. Revisão T031: toda Aranha
elegível recebe speedFactor=2 se qualquer teia ativa contém o jogador; demais
espécies ficam em 1. Sem empilhamento; a morte da autora não cancela antes de
expirar. Autoria histórica permanece para captura/religações, sem definir a
elegibilidade. Sinais de preparação e slow existente são distintos.
Revisão T029: preservar também origem de voo (LaunchPosition), destino fixo,
Age/Duration e política por revisão de conteúdo; raio efetivo e pose de
voo/expansão derivam desses dados. Não recapturar o alvo após restaurar.

Concretização T030: EnemyScheduler preserva habilitação/clock/tick/correlação/cursor e slots
com índice, EntityId, heading, ponto travado, deadlines de ataque/contato,
aviso/investida e WarningEntityId. SessionActor.EnemyRuntime contém o slot do
diretor, estado de encontro/recompensa/ordinal local de dano, posição lógica,
interrupção e flags do corpo/habilitação; a pose/velocidade física permanecem
em SessionBody. SessionAttack.EnemyField contém índice de campo, fase, idade,
duração, slow, origem do voo, validade da autora e áudio/amostra. Os registros
WebCaster usam SpiderWebs; outros avisos/áreas do scheduler usam Areas. A
composição fornece IDs duráveis por ciclo, inclusive descritores históricos.
Leases novas e grafo privado são apenas R, não parte serializada. O ordinal
local de dano é próprio de cada entidade, sem restaurar contador global do processo.

ContactState registra próximo instante elegível; contato continuado usa AttackInterval
autorado e regra vigente de invulnerabilidade. Não resetar timer em cada frame,
ao sair da câmera ou reconstruir GameObject.

## 6. EncounterTimeline / DuelArenaState / BossState

Timeline: tempo/tick, pedidos 300/600/900 emitidos, pending ordenado, encontro ativo,
fase, emissão/expiração de spawn e razões de atraso. Fila especial limitada às
solicitações únicas; não gerar uma nova a cada frame após atingir limiar.

DuelArenaState: EncounterId, área/world-region keys, barreiras/aberturas, participantes,
comuns temporariamente deslocados/suspensos, fila externa limitada e fase
Preparing/Active/Finishing/Released. Preparação é atômica: se falta geometria segura,
repetir ponto válido sem teleportar Pato para sólido/iniciar duelo incompleto.

Cada MinibossAbilityState guarda AbilityId/phase, elapsed/remaining, target point,
lockedDirection, próximo evento e marcas de hit por identidade/ataque. BossState
acrescenta fase/autômato vigente, refúgios, áreas e projéteis/ataques do chefe.
Abandono/morte interrompem por política terminal, load não reinicia preparação.

## 7. ProjectileState / AreaEffectState / RewardState

Projétil: EntityId/OwnerId/AttackId, definição efetiva, trajetória, posição/velocidade,
idade/vida restante, destino/origem/raio, outbound/inbound, ordinal e conjunto de
alvos já atingidos por trecho/lease lógica. Áreas/avisos: fase, relógio, geometria,
alvo fixado, próximos ticks de dano e hit history. Visual consome o mesmo alcance.

RewardState: ledger/RewardId estável, origem/defeatId, posição, tipo/valor,
Due/Waiting/Grounded/Attracted/Claimed/Discarded/cancelado e flags de emissão/coleta,
vínculo lógico/atração. Preservar recompensas físicas e em lote como registros
equivalentes. Escolher nova view ao restaurar não altera identidade/valor/posição.
Somente estados visuais recomputáveis podem ser omitidos; obrigações/hit history
não podem ser reconstruídos com notificação de derrota que conceda de novo.

## 8. RunSessionSnapshot / SaveEnvelope

Envelope: SchemaVersion, ContentRevision, GeneratorVersion, build/version metadata,
SessionId, SaveRevision, SimulationTick, generation monotônica de gravação, dados
de integridade e payload. Sem credenciais/serial de aparelho. Validar versão,
finitude, IDs/quantidades/referências e tamanho antes de criar entidades.

Payload: todos os estados 1–7, clocks/acumuladores locais dos produtores e física,
RunPhase de origem, resultado/transação pendentes,
estatísticas da sessão, curva/XP/nível, recursos de escolha e oferta aberta,
relíquias, filas/agendas, contadores globais e flags terminais. Contexto de UI
sem input transitório: nenhum botão segurado ou submit pendente é reativado.
MusicPlaybackState guarda contexto/clip/posição de reprodução quando suportado;
efeitos de gameplay são obrigatórios mesmo se áudio usa reconstrução visual.

CapturePhase: WaitingStableTick → Capturing → Validating → Writing → Committed
ou Failed. Simulação congelada desde a abertura da engrenagem; nenhuma mutação de
domínio durante exportação. Salvar não avança RNG/time nem resolve ofertas.
RestorePhase: Reading → Validating → Terrain → PoolsAndIds → Actors → Relationships
→ EffectsAndRewards → TimelineAndUI → PausedReady. Só publicar sessão pronta após
validar todo o grafo. Erro aborta/limpa sessão parcial sem afetar arquivo válido.

## 9. ProgressTransaction / UserPreferences / Results

Progressão permanente, sessões e preferências são arquivos separados, com
SessionId/ResultTransactionId para reconciliação idempotente. Resultado/abandono
carregado repetidamente não paga duas vezes. Operação que invalida sessão e grava
resultado utiliza registro de intenção/commit recuperável ou equivalente; ordem
entre arquivos não pode permitir perda/duplicação após crash.

Preferências: perfis de controle existentes, upgradeMode, master/music/SFX,
acessibilidade e tela; valores finitos normalizados. Carregar sessão não reverte
controles/volumes atuais. LastResult consulta resultado persistido sem executar
novamente finalização. Sessão salva permanece até substituição confirmada ou
invalidação por fim/abandono da mesma SessionId.

## 10. PresentationManifest / MusicContext

Cada asset de logo/ícone/música/efeito: função, fonte/licença, autoria, revisão,
aprovação, import settings, targets e testes associados. Novas artes preservam
metas/raízes físicas e autoria existente. MusicContext enumera menu, partida,
duelo, chefe, vitória/transição, resultados vitória/derrota e pausa efetiva;
prioridade terminal > chefe > duelo > partida, menu quando não há sessão ativa.
Uma voz musical de contexto; fades não podem simular sessões concorrentes.
