# Implementation Plan: Evolução do Lago

**Branch Git**: `main` | **Date**: 21/12/2026 | **Spec**: [spec.md](spec.md)
**Feature Directory**: `specs/003-evolucao-lago`
**Input**: Melhorias2.md externo + decisões D1/D2/D3 aprovadas pelo usuário.
**Status**: Planejamento Phase 0/1 concluído; execução incremental em [tasks.md](tasks.md).
D1 revisada pelo usuário durante T017; demais incrementos permanecem nas tasks próprias.

## Summary

Preparar a fundação e evoluir o Lago em nove incrementos verificáveis: principal manual frontal com
Fôlego/slots; clareza/contato/teia; mundo procedural limitado; duelos de miniboss;
progressão automática; sessão persistente exata; menus/inventário; identidade/áudio;
balanceamento e aceite transversal. Persistência é preocupação da fundação e dos
contratos de todos os incrementos, não serialização superficial ao final.

D1 revisada na T017: custo fixo 40, sem limite de três usos; apenas esgotamento
bloqueia até 75% do máximo efetivo, pagando antes eventual saldo negativo. D2: Lago gerado durante partida finita com pedidos aos
300/600/900 s; vitória após chefe. D3: save exato inclusive em batalha, sem
checkpoint substituto. [Decisões/políticas](decisions.md) diferenciam aprovação
explícita, design adotado e gates locais de autoria.

Fonte fica na Área de Trabalho e fora dos commits. Os artefatos derivados
versionáveis são esta pasta, não uma cópia do arquivo externo. Não desfazer o
revert anterior nem restaurar decisões não aprovadas do rascunho cancelado.

## Technical Context

**Language/Version**: C#, Unity **6000.4.3f1** fixada, constituição 2.0.0.
**Dependencies**: URP 2D 17.4.0, Input System 1.19.0 incorporado com hotfix T050,
uGUI 2.0.0, Test Framework 1.6.0, Physics2D e pools existentes; nenhuma nova biblioteca
selecionada. Preservar [proveniência do hotfix](../../Packages/INPUTSYSTEM-HOTFIX.md).
**Storage**: ScriptableObjects para definições; snapshot de sessão local versionado
separado de save de progressão, perfis de controle e preferências de áudio/acessibilidade.
**Testing**: regras C#, integração PlayMode, conteúdo Editor, players IL2CPP,
save/load em novo processo, entrada física, gameplay e profiling separados.
**Targets**: Windows x64/Android ARM64, teclado/controle/toque, quatro proporções,
Safe Area e autorrotação nos dois lados de paisagem.
**Type/Scope**: jogo2D, um Pato/Lago, seis armas/seis passivas/três evoluções,
cinco comuns/dois minibosses/Sapo-Rei/dez relíquias e partida finita.
**Performance**: 200/400 inimigos, 60 FPS Windows/intermediário com opção30 e
30 estáveis na entrada; gerar regiões/duelos/save/áudio sem crescimento irrestrito.
Referência400 MiB anterior não é orçamento universal para nova carga/processo.
**Constraints**: metas/cenas/assets via Unity; não serializar objetos Unity/leases
como identidade durável; sem DOTS/ECS/Jobs/Burst ou backend/nuvem/monetização novos.

## Constitution Check

| Gate | Antes da pesquisa | Após design Phase1 |
|---|---|---|
| I — Quack ativo/água-terra/builds | D1 manual aprovado, D2 finito | PASS de design: comando ativo frontal permanece; exploração conserva água/terra; limite de build define escolhas. Balanceamento precisa playtest |
| II — regras/dados | Novas políticas requerem contratos | PASS de design: dados autorados, estado exportável, IDs/RNGs separados e snapshots; nenhum valor de balanceamento inventado como aprovado |
| III — adaptadores | UI/menus novos devem manter matriz | PASS de design: mesma regra por entrada, pausa por contexto e Safe Area; execução física futura obrigatória |
| IV — desempenho | Streaming/save elevam custos | PASS de design condicionado a perfil: bounds, filas/budgets, pooling e teste de memória; sem alegar FPS ou hardware aprovado nesta etapa |
| V — escopo | Mundo contínuo poderia virar infinito | PASS de design: mesmo bioma/elenco e 900 s até pedido de chefe, sem novo modo infinito ou monetização |
| Governança | Gates 001/002 parciais | PASS de processo: nenhuma exceção/emenda aplicada; documentos identificam pendências e execução só por task solicitada |

Não há violação constitucional proposta. Se implementação exigir trocar esses
limites, registrar evidência/revisão em vez de tratar este PASS de design como
dispensa de aceite de produto. Novas habilidades dos minibosses continuam no
elenco existente e seus sinais/valores exigem aprovação antes de arte final.

## Project Structure

```text
specs/003-evolucao-lago/
  spec.md
  decisions.md
  plan.md
  research.md
  data-model.md
  contracts/gameplay-contracts.md
  quickstart.md
  checklists/requirements.md

Assets/QuackQuack/                   # alterar só em futura implementação
  Core/Combat, Progression, Run      # principal, build, identidade e snapshot puro
  Content/                         # políticas autoradas sem números duplicados na UI
  Gameplay/Player, Enemies, Weapons, Pickups, Upgrades
  Systems/Run, Spawning, Save       # composição, tick, captura/restauração e agenda
  Systems/World/                   # proposta nova: streaming/composição de regiões
  Presentation/UI, Weapons, Audio/ # proposta: menus/inventário e diretor musical
  Platform/Input                   # comandos e perfis existentes
  Editor, Scenes, Tests            # geradores, startup e validação
```

**Structure Decision**: estender camadas existentes. Novas responsabilidades
propostas: PrincipalAttackState/Policy, RunSessionSnapshot/SessionSnapshotService,
WorldState/RegionStreamer, DuelArenaState/Controller, UpgradeAutoPolicy,
MainMenu/PauseInventory e MusicDirector. São nomes de design, não arquivos
presentes; tasks posteriores fixarão nomes/assemblies após conferir dependências.
Sem criar toda a árvore antecipadamente ou introduzir acesso Presentation→Systems
para buscar estado a cada frame. Definições/visuais consomem snapshots/contratos.

## Phase 0 — Research concluída

[research.md](research.md) registra inspeção local, decisões, alternativas e riscos,
incluindo o limite da pesquisa delegada de combate/fluxo e sessão/mundo, que não
retornou novas leituras verificáveis. Não depende de assumir
que relatos de Formiga/duas armas foram reproduzidos. Os contratos resolvem o
desenho, e os gates de autoria têm dono/etapa sem adiar perguntas arquiteturais.

### Fronteiras e alternativas rejeitadas

- Principal usa um único resolver manual; runner continua demais armas automáticas.
  Rejeitar manter Quack circular oculto ou deixar evolução duplicar ataque automático.
- Capacidade de armas/passivas separada; não trocar uma constante6→4 compartilhada.
- Streaming limita view/física e conserva lógica/alterações; rejeitar mapa infinito
  todo carregado, restart de região ou descarte de pickups como otimização.
- Snapshot representa domínio completo com IDs/RNGs; rejeitar JSON de transforms,
  seed sem estado, serialização de referências Unity e checkpoint em lugar de D3.
- Captura em fronteira estável e restauração em etapas com supressão de eventos de
  concessão; rejeitar reconstrução via eventos de spawn/derrota que causem efeitos novos.
- Sessão/progressão separadas com transação idempotente entre arquivos; não supor
  atomicidade conjunta por simplesmente usar dois renames independentes.
- Música de contexto e preferências separadas; não criar AudioSource persistente
  novo a cada cena/load ou usar volume zero como substituto de pausa do playhead.

## Phase 1 — Modelo e contratos concluídos

[data-model.md](data-model.md) define estado/identidades/transições;
[contracts/gameplay-contracts.md](contracts/gameplay-contracts.md) define C1–C9;
[quickstart.md](quickstart.md) reúne validação reproduzível futura. Nenhum código
completo de implementação é gerado nos documentos. Setup-plan executado com
SPECIFY_FEATURE_DIRECTORY da 003; BRANCH retornada é identificador de feature,
Git continua main. Checklist de requisitos16/16, sem considerar produto executado.

## Sequência de implementação para decomposição em tasks

| Incremento | FR / contrato | Trabalho e dependência | Gate de saída |
|---|---|---|---|
| 0 Fundação/diagnóstico | Todos / C6 | Baseline003, reproduzir relatos, inventariar efeitos/estados, IDs/clock/RNG exportáveis, schema e teste round-trip antes de ampliar produtores | Falhas demonstradas, inventário sem estado transitório omitido, capacidades e critérios de save definidos |
| 1 Principal/build | 001–003 / C1–C2 | Manualfrontal, migração de efeitos, sequência75%, slot4/6 e evolução; depende0 | Red/green, modificadores, todos os comandos, nenhum ataque duplicado, sem ofertas sem saída |
| 2 Clareza/contato/teia | 004–006 / C3 | Orientação/sorting físico+batching, indicadores, causa da Formiga e teia 2×; depende1 | Oito direções, contato/teias/reuso/pausa; dados físicos preservados e estados exportáveis |
| 3 Mundo | 007–008 / C4 | Região determinística/conectividade, câmera, confinamento local, budgets/pinning e spawn; depende0–2 | Explorar/voltar, seed, fronteiras, carga prolongada e estado de região salva; sem descartar drops |
| 4 Duelo/miniboss | 009–010 / C5 | Protótipo3habilidades por espécie, dano/repulsão e arena, comuns externos e fila300/600/900; depende1–3 | Padrões aprovados/janelas justas, nenhuma invasão/trava, estado de todas as fases exportável |
| 5 Acessibilidade | 011 / C2 | Autoescolha opcional com RNG/fallback/feedback e modo manual preservado; depende1 | Vários níveis/slots/maximizados/banimentos; determinismo e snapshot de oferta |
| 6 Persistência exata | 014–015 / C6–C7 | Completar capturadores/restauradores de todos os produtores0–5, envelope/backup, reidratação e reconciliação entre saves | Save/novo processo/load em batalha com todos os transitórios e RNG; falha não destrói save nem duplica progresso |
| 7 Fluxo/UI | 012–013,016–017 / C7–C8 | Main menu, última partida/Sobre, pausa/engrenagem, penas, confirmação de substituir/abandonar, perfis; depende5–6 | Imagem de referência recebida antes da arte; matrizfoco/Cancel/hotplug/pausa/quatroproporções/duaspaisagens |
| 8 Identidade/áudio | 018–019 / C9 | Amostras/marca título/CEMG/ícones, faixas/efeitos/licenças, diretor/pausa/playhead e volumes; depende7 | Artes/áudio aprovados, sem fontes duplicadas, snapshot/restore de contexto e opções atuais preservadas |
| 9 Balanceamento/aceite | 005,020 / C3/C9 | Comparar cura/dano/padrões, suítes/players completos, perfis200/400/streaming/save, entradas/participantes e convergência; depende1–8 | Valores autorados/aceites reais; cada falha retestada e hardware ausente pendente |

Incrementos são ordem de planejamento, **não tasks executadas ou autorização de
executar todos**. Geração de tasks deverá criar testes de regra/integração antes
de alterações correspondentes e aceites físicos/performance/artes separados.
Capturadores/estado são trabalhados em cada incremento; não descobrir apenas em6
que uma fase de ataque ou RNG não pode ser restaurada.

## Validação e critérios para revisão

Baseline de código atual é histórico, não comparação automática com a003. Registrar
commit/sourcehash/contentrevision/seed e separar build normal, laboratório/testplayer
e profiling. Rodar novo processo no teste de save — round-trip no mesmo objeto
não prova recuperação de identidades/caches/estado nativo. Comparar campo a campo
o tick restaurado e continuação de próximos eventos com comandos registrados,
usando tolerâncias físicas justificadas; contar exatamente concessões/transações.

Matriz: principal N1/N4/N5/evolução, fronteira74,99/75%, recuperação entre usos,
capacidade modificada; quatroslots e seispassivas; teias e contato; região/borda/
água/rocha; três habilidades por miniboss/arena/chefe/refúgios; tiros/retorno/hits
por passagem; XP/cura Grounded/Attracted/Discarded/batched/pendente; pausa/oferta/
fim; save com crash/corrupção/versão; UI+áudio+hotplug e várias cargas consecutivas.

Metas condicionam fechamento: perfil de 200/400 e900 s com streaming/duelo/áudio, memória
com domínio explícito, latência de criação/save/load e p95/GC medidos. Estabelecer
budgets numéricos de geração/save na baseline e validá-los antes de integrar o
mundo; não fingir meta absoluta de milissegundos aprovada nesta etapa.

## Riscos, entregas de autoria e limites

Maior risco: estado escondido em timers/dicionários/Physics2D, recompensas e RNGs;
mitigar com inventário de produtores, interfaces de exportação e testes diferenciais.
Outra física/versão não garante replay bit-a-bit; incompatibilidade deve ser
explícita, sem reduzir o estado de gameplay pedido. Regiões não podem liberar
recursos de ataques ainda relevantes; validar custo antes de otimizar agressivamente.

Gates locais: custo/regen/cura/dano, desenho de três padrões por miniboss, imagem
de penas, grafia/samples de logos e faixas/licenças. São entregas obrigatórias de
autoria/aceite, não campos abertos de arquitetura. Propostas visuais/sonoras não
se tornam definitivas sem resposta. Sem produção de imagens/músicas nesta fase.

Não encerrar T014/T049–T051/002 ou T075/001 por este plano. 8BitDo/S23, classes
Android ausentes e retestes/participantes continuam pendentes nas features originais.
Não alterar arquivo externo, constituição, runtime, Packages ou assets no planejamento.

## Complexity Tracking

Nenhuma violação constitucional proposta. Complexidade adicional justificada pelo
pedido explícito de mundo procedural + save exato em batalha: estado lógico de
região, snapshots por produtor e reconciliação de transações. Alternativa mais
simples de checkpoint foi rejeitada pelo usuário; manter arena finita ou salvar
somente vida/build não atende. Não adicionar engine/serviço/framework para compensar.

## Verificação documental desta etapa

Setup-plan e check-prerequisites concluídos; oito artefatos presentes, checklist
16/16, cobertura de 20 FR e 11 SC, 21 links locais/âncoras e quatro blocos PowerShell
conferidos. Hash da fonte Desktop reconferido sem alteração; arquivo externo não
adicionado ao Git. Sem hooks registrados. Nenhuma execução Unity/teste de gameplay,
build, profiling ou validação física ocorreu nesta entrega de planejamento.

## Próximo passo

Planejamento concluído para revisão. Gerar `tasks.md` com speckit-tasks em solicitação
seguinte, usando dependências/gates acima; depois implementar somente task/intervalo
explicitamente solicitado. Esta entrega não contém tasks marcadas nem produto pronto.
