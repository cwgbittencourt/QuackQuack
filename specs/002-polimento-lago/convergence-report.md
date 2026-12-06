# Reconciliação da entrega — T053 / Polimento do Lago

Data: **06/12/2026** (America/Sao_Paulo). Base documental `641e0d8`; runtime
`1fba7a4`. Árvore inicialmente limpa. Escopo autorizado: somente T053, auditoria
e registro de lacunas. Nenhuma tarefa de produto adicional, alteração de regra,
asset, `.meta`, pacote ou configuração foi executada.

**Resultado:** reconciliação documental concluída; **feature 002 parcialmente
validada**, sem aceite global. T014, T049, T050 e T051 continuam abertas nos seus
limites explícitos. T075 da feature 001 mantém seu estado independente. Este
relatório não transforma ausência de hardware/participante em aprovação.

## Fontes e método

- [Especificação](spec.md): 16 MEL, 18 FR e nove SC; decisões vigentes em
  [decisions.md](decisions.md), sem reinterpretar a imagem como novo elenco.
- [Plano](plan.md), [modelo](data-model.md), [contratos C1–C7](contracts/gameplay-contracts.md),
  [pesquisa histórica](research.md) e [tasks](tasks.md): comparar desenho, mudanças
  explicitamente aprovadas e dependências com a entrega atual.
- [Manifesto](art-manifest.md), proveniência/prompts nele vinculados e arquivos
  rastreados em `Assets/QuackQuack/Art/LakeCartoon/`.
- [Constituição 2.0.0](../../.specify/memory/constitution.md), `ProjectVersion.txt`,
  manifest UPM, catálogos/assets, pipeline normal e pontos de integração de runtime.
- [Consolidação T052](validation-report.md), [desempenho](performance-report.md),
  [playtest](playtest-report.md) e [investigação P02 R2](investigation-p02.md).

Inspeção estática de arquivos rastreados e resolução das referências GUID dos
catálogos de build/encontros por seus `.meta`. Conferência de IDs no manifesto,
política de pickups e Sabão, além das exclusões de Git. Buscas dirigidas em C# do
produto por integrações de monetização/Entities/Jobs/Burst complementam a inspeção;
ausência nessas buscas não é prova universal de ausência de toda funcionalidade.
Scripts/resultados regeneráveis da auditoria ficam em `Temp/T053`, ignorado.

Não houve nova execução Unity, build, profiling ou teste físico nesta task
documental. Resultados anteriores continuam identificados por revisão em seus
relatórios; não são reexecuções da T053.

## Escopo aprovado e inventário real

| Item | Evidência no checkout | Reconciliação |
|---|---|---|
| Engine/plataformas | Unity 6000.4.3f1; pipeline Windows x64/Android ARM64 IL2CPP | Versão constitucional mantida; produto usa RunBootstrap/LakeRun, diagnóstico separado |
| Jogador/bioma | Pato e Lago; chefe Sapo-Rei no encontro final/FrogKingSettings | Nenhum novo jogador/bioma autorizado ou adicionado neste incremento |
| Build | PrototypeBuildCatalog resolve seis armas, seis passivas e três receitas | Armas: Bumerangue, Ovos, Quack frontal, Aura, Foguetes, Bolhas; resultados Tornado, Incubadora e Quack supersônico preservados |
| Inimigos | LakeEncounterCatalog resolve cinco comuns, dois minibosses, seis ondas e dois encontros de miniboss | Formiga, Aranha, Vespa, Besouro, Caramujo; Libélula Alfa/Cururu; encontro final do Rei separado |
| Relíquias | Dez assets em Content/Relics/Prototype | Catálogo fechado preservado; não há novo poder por compra |
| Arte | 36 arquivos não-meta rastreados em LakeCartoon, todos com `.meta` | Número inclui fontes/materiais; não significa 36 espécies ou sprites. IDs de catálogo conferidos no manifesto |
| Fora do escopo | Nenhuma integração encontrada nas buscas dirigidas de anúncios/IAP/serviços de compra; catálogos inspecionados continuam fechados | Loja, anúncios, compras, novos biomas/personagens continuam excluídos; sem remoção necessária nesta auditoria |

O pedido atual autoriza esta reconciliação, não uma nova aprovação artística ou
mudança de escopo. Aprovações anteriores: D1–D8, amostra T042 antes de T043,
Bolhas escolhidas na T044, HUD revisado conforme texto de duas barras, hierarquia
dos especiais/Rei e C2/X3 definitivos na T047. As imagens de referência contêm
elementos não autorados (por exemplo tartarugas/números nos recursos); não são
autorização para incorporá-los. Áudio procedural permanece provisório, permitido
no protótipo; substituição sonora não é requisito de implementação novo da 002.

## Requisitos, plano e entrega

A matriz completa **MEL→FR→tasks→evidência** e SC-001–009 está em
[validation-report.md](validation-report.md#rastreabilidade-mel--fr--task--evidência).
Esta reconciliação verifica sua interpretação sem duplicar aceites como se fossem
novos resultados de participantes.

| Grupo | Implementação/evidência | Conclusão de reconciliação |
|---|---|---|
| FR-001/002/006 — arte e reconhecimento | T041–047, manifesto, US6; fontes IA e revisões com proveniência | Lotes entregues e revisão dirigida aprovada; reconhecimento global SC-007 continua incompleto |
| FR-003–005/012/017 — HUD, dicas, barras, layout | Snapshots, dicas 10 s de simulação, barras por lease, US5/T050 | Texto normativo e layout final concordam: duas barras sem números/terreno, XP no rodapé e sem tarja; limites de hardware preservados |
| FR-007–009 — combate/passivas | EffectiveAttributes, visuais de alcance, aura, ida/volta e US3 | Regras compartilhadas e dados mantidos; cobertura por arma/evolução da nova rodada não inferida de testes |
| FR-010–012 — recompensas | LakePickupPolicy, RewardLedger/atração, US4/T049 | 10%/15% cura comum, 50% miniboss; raio 3× físico, velocidade 1,25× água; sem XP/cura do chefe, captura cheia descartada |
| FR-013–015 — comandos/menus | Adaptadores/perfis/foco; hotfix UPM T050 e retestes R5 | Revisões disponíveis aprovadas no escopo dirigido; 8BitDo/S23 adiado mantém US2/T050 abertas |
| FR-016 — contenção | Diagnóstico T003–005 e US1; nova investigação de inimigos P02 | Contenção do Pato e contorno de inimigos têm causas/regressões distintas; não generalizar contorno local para navegação arbitrária |
| FR-018 — revalidação | T048, T049, T050, T051, consolidação T052 | Cobertura automatizada e dirigida disponível; hardware/participantes/reteste P02 pendentes impedem aceite integral |

### Mudanças de design registradas, sem ampliar o produto

- **Sabão:** decisão inicial +8%/40% foi substituída por aprovação explícita
  +16%/nível, teto +80%, somente Bolhas na T023. Asset vigente confirma
  `modifierPerLevel=0.16`, `modifierLimit=0.8`, cinco níveis. Não aplicar novo dobro
  sugerido na T032 como se já aprovado/implementado.
- **Cura capturada:** revisão T029 descarta se a vida ficar cheia; ainda no chão,
  vida cheia não inicia captura. Não conservar cura seguindo o Pato indefinidamente.
- **Chefe final:** revisão T030 remove XP/cura, preserva moedas/vitória/estatísticas.
  RewardLedger rejeita origem FinalBoss; RunDirector registra BossCoins. O parágrafo
  T026 com `BossExperience=50` no modelo é histórico, superado pela revisão T030;
  não restaurar campo removido ou recompensa antiga.
- **Saturação:** T049 acrescentou apresentação em meshes pré-aquecidas preservando
  identidade/posição/atração/claim de cada recompensa, sem reduzir chance/valor
  ou conceder remotamente. Plano/modelo/contratos foram atualizados; WaitingForView
  continua recuperação do adaptador, não licença para atraso normal por pool cheio.
- **Dependência de entrada:** Input System continua 1.19.0, incorporado em fontes
  UPM com hotfix mínimo e licença/proveniência em
  [INPUTSYSTEM-HOTFIX.md](../../Packages/INPUTSYSTEM-HOTFIX.md). Sem atualizar Unity,
  PackageCache ou instalação compartilhada; manifest não descreve sozinho a fonte
  efetiva. Não confundir essa incorporação com um framework novo.
- **P02 R2:** três defeitos reproduzidos corrigidos em `1fba7a4`, sem mudar política
  ou dificuldade: spawn no terreno, perseguição em pedra contornável e aranha sem
  linha de visão. APK R1 preservado; R2 distinto. Não considerar resolvidos os
  relatos de ritmo, duração percebida ou objetos azuis que não foram reproduzidos.

### Manifesto: propostas versus produção

O início do manifesto é inventário T041; seções T042–T047 registram a execução e
substituem estados provisórios. C2/X3 são definitivos na T047; fontes IA achatadas,
materiais, parâmetros reais e referências de proveniência estão registrados.
Nenhuma licença pública/CC0 é presumida. `LegacyRuntime.ttf` é recurso do Unity,
sem fonte externa de marca de controle acrescentada nesta task.

Perfis iniciais propunham sheets de 4–8 quadros e ASTC 6×6, sujeitos a validação;
a produção combina sprites com animação procedural/simulação, importação sem
compressão e preservação de colisões/raio real. A proposta não é contrato de criar
sheets ou comprimir Android. A T049 investigou memória e o usuário aprovou manter
qualidade com referência **provisória** de 400 MiB do contador Unity Windows/S23.
Isso não concede exceção constitucional nem aprova Android ausente ou RAM total.

## Constituição e arquitetura

| Princípio | Evidência/limite | Parecer |
|---|---|---|
| I — jogabilidade primeiro | Quack, terra/água e builds preservados; relatos P02 de pouca ameaça/interrupções ainda relevantes | Implementação alinhada; experiência global não aprovada sem completar T051 |
| II — regras/dados | Core/Content/Gameplay/Presentation; política/atributos editáveis, catálogo fechado e regressões | Sem nova regra duplicada introduzida nesta auditoria; inspeção não substitui prova exaustiva de determinismo |
| III — adaptadores | Comandos compartilhados, perfis/foco/Safe Area, Windows/S23 físicos | Parcial por combinação adiada; não aceitar todo HID ou Android por extrapolação |
| IV — desempenho | Pools/atualização central, T049 e R2 Windows; sem uso de Entities/Jobs/Burst encontrado no C# do produto | Metas ainda parciais: Android intermediário/entrada e R2 Android não medidos. Pacotes Unity transitivos não provam uso de DOTS pelo jogo |
| V — escopo protegido | Catálogos e pipeline conferidos; referências não viraram espécies adicionais | Escopo preservado; não há remoção de produto necessária nesta auditoria |
| Fluxo e governança | Specify/Plan/Tasks, incrementos, evidências e esta reconciliação | Sem emenda ou dispensa de gate proposta; concluir T053 documental não conclui a feature |

## Lacunas e condições de fechamento

| ID | Tipo / vínculo | Estado e próximo trabalho necessário |
|---|---|---|
| G01 | Hardware/desempenho — T049, SC-008 | Android intermediário/entrada indisponíveis; obter aparelhos e medir 200/400, 60/30 e sessão longa com os custos atuais. Manter pendente por decisão do usuário |
| G02 | Entrada física — T014/T050, SC-002 | 8BitDo/S23 adiado; retomar reconhecimento Android/OTG e cinco contextos somente quando disponibilizado |
| G03 | Participantes/cobertura — T051, SC-007/009 | P01 e P02 são duas fichas, não cinco aceites; faltam P03–P05, identificação sem explicação, cobertura de armas/evoluções e critérios 1–15/retestes |
| G04 | Correção P02 R2 — T051, FR-018 | 725/725 EditMode e 649/649 PlayMode, APK compilado e carga Windows 65 s não aprovam aparelho. Reteste Android físico e avaliação do custo atual pendentes; continuar sem aparelho foi autorizado |
| G05 | Feedback não reproduzido — P02 | Esclarecer entrada/modelo/OS, relógio da partida, interrupções e objetos azuis; não fechar percepção de dificuldade nem aplicar balanceamento por inferência |
| G06 | Sugestões de balanceamento — T032 | Menor chance de cura e novo aumento do Sabão aguardam definição/revisão própria; dados vigentes continuam 10% e +16%/80%. Não é requisito silenciosamente implementado nesta task |
| G07 | Metas/diagnóstico — T049/P02 | GC não zero, limites de foco/logs e cleanup nativo documentados. Não afirmar ausência absoluta de exceções/vazamentos; referência de memória provisória não substitui medições por classe |
| G08 | Validação histórica — T075/001 | Permanece parcial no [relatório próprio](../001-prototipo-lago/validation-report.md); nenhuma linha antiga foi marcada por equivalência com a 002 |

G01–G05/G07/G08 são pendências de validação/investigação, sem defeito novo
reproduzido por esta inspeção. G06 é proposta de produto a definir, não remoção
autorizada de requisitos. Reutilizar as tasks abertas quando aplicável; qualquer
novo trabalho de produto exige solicitação própria. Não foram criadas tasks extras
nem executado ajuste automático para aparentar convergência.

## Verificação da T053 e decisão

Checklist requirements 11/11, sem modificar marcadores; hooks de implementação
ausentes. Auditoria estática resolveu GUIDs e contagens de catálogos, conferiu dez
relíquias, presença dos IDs no manifesto e `.meta` dos 36 arquivos de arte.
**135 links locais/âncoras** conferidos nos seis arquivos Markdown da entrega;
somente o checkbox T053 mudou, sem criar IDs de task nem marcar pendências.
Preservação de T014/T049–T051 e T075 antiga conferida;
`git diff --check` aprovado. Ignorados Unity/build/logs/resultados preservados.

T053 concluída como reconciliação do estado parcial. Aprovação de direção/escopo
histórica registrada; **nenhum aceite global novo solicitado ou presumido**.
Sem publicar/reempacotar builds, alterar assets ou apagar conteúdo. Próxima ação
depende de retomar uma das validações abertas ou solicitar um incremento específico.
