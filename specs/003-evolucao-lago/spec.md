# Feature Specification: Evolução do Lago

**Feature Directory**: `specs/003-evolucao-lago`
**Branch Git**: `main` — nome da feature não altera a branch.
**Created**: 21/12/2026
**Status**: D1–D3 resolvidas; D1 revisada pelo usuário durante T017 para bloqueio só por esgotamento. Execução incremental e evidências em [tasks.md](tasks.md).
**Input**: `C:/Users/lucas/Desktop/Melhorias2.md`, organizado como uma melhoria
integrada de balanceamento, combate, exploração, interface e identidade audiovisual.

A fonte permanece externa, sem cópia/adicionamento ao Git. Seu hash e as respostas
do usuário estão em [decisions.md](decisions.md). A 003 não restaura automaticamente
o rascunho cancelado nem encerra gates da 001/002.

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Dominar o principal e construir a build (Priority: P1)

Como jogador, quero controlar um ataque frontal limitado por Fôlego e escolher
três armas adicionais, para que posicionamento e uso do ataque sejam decisões.

**Why this priority:** define o combate e a dificuldade usados pelos demais sistemas.
**Independent Test:** iniciar uma partida, atacar alvos à frente/atrás, completar
três/quatro usos com e sem esgotamento, recuperar Fôlego e preencher slots durante subidas de nível.
**Acceptance Scenarios:**

1. **Given** uma nova partida, **When** o Pato surge, **Then** somente Quack frontal
   está equipado, é manual e não há Bumerangue nem Quack circular independente.
2. **Given** Fôlego esgotado por consumo fixo de 40, **When** tenta atacar novamente,
   **Then** o principal fica bloqueado até a recuperação de 75% da capacidade efetiva,
   quando a contagem diagnóstica reinicia; saldo negativo é compensado pela recuperação.
   Terceiro, quarto ou mais usos com reserva positiva não bloqueiam; manter botão não gera ativações extras.
   Nova tentativa durante o bloqueio faz a barra de Fôlego piscar em vermelho,
   inclusive vazia, sem consumir ou disparar ataque.
3. **Given** principal + três armas adicionais, **When** recebe ofertas,
   **Then** não há novas armas diferentes; upgrades/evoluções elegíveis permanecem.
4. **Given** evolução do principal, **When** a obtém, **Then** continua manual,
   no mesmo slot, sujeita à sequência/Fôlego e sem emissão automática duplicada.

### User Story 2 — Reconhecer e enfrentar inimigos (Priority: P1)

Como jogador, quero inimigos orientados de forma legível, contato perigoso e
teias compreensíveis, para poder reagir ao combate.

**Why this priority:** separa defeitos de apresentação/contato de decisões de balanceamento.
**Independent Test:** perseguir em oito direções, sustentar contato com Formiga,
atravessar pickups e entrar/sair de teias de duas aranhas.
**Acceptance Scenarios:**

1. **Given** inimigo muda direção, **When** persegue, **Then** permanece visualmente
   em pé e à frente de XP/cura, sem mudar sua geometria de ataque.
2. **Given** Formiga em contato, **When** passam os intervalos de dano elegíveis,
   **Then** continua causando dano; afastar interrompe os pulsos.
3. **Given** teia ativa, **When** o Pato entra, **Then** todas as Aranhas recebem
   2× velocidade efetiva, sem beneficiar outras espécies ou acumular por
   sobreposição. O bônus continua após a morte da autora até a teia expirar;
   sair de todas as teias encerra o bônus. A teia só causa lentidão; a Aranha
   persegue até causar dano por contato.

### User Story 3 — Explorar um Lago contínuo (Priority: P1)

Como jogador, quero novas áreas ao caminhar e poder retornar sem perder o estado
do mundo, dentro de uma partida finita.

**Why this priority:** altera geometria, spawn, câmera, desempenho e salvamento.
**Independent Test:** percorrer fronteiras de regiões, contornar lagoas/rochas,
retornar a locais visitados e alcançar o chefe pelo relógio normal.
**Acceptance Scenarios:**

1. **Given** seed e região iguais, **When** visita/regressa, **Then** terreno e
   alterações persistentes são coerentes; itens e inimigos não duplicam por streaming.
2. **Given** fronteira entre regiões, **When** atravessa, **Then** não há terreno
   ausente, spawn dentro de rocha ou confinamento invisível da arena antiga.
3. **Given** partida em andamento, **When** relógio chega a 5/10/15 min simulados,
   **Then** encontros correspondentes são solicitados uma vez; vitória depende
   de derrotar o chefe e não há modo infinito implícito.

### User Story 4 — Aprender duelos de miniboss (Priority: P1)

Como jogador, quero minibosses ameaçadores com três padrões e uma arena de duelo,
para que a vitória dependa de aprender os ataques.

**Why this priority:** sustenta a revisão de dificuldade sem apenas aumentar dano.
**Independent Test:** enfrentar Libélula e Cururu em terrenos distintos, nos níveis
do principal abaixo/máximo, incluindo encontros com outros inimigos próximos.
**Acceptance Scenarios:**

1. **Given** duelo inicia, **When** arena aparece, **Then** contém Pato/miniboss e
   impede inimigos comuns dentro, inclusive os presentes antes da transição.
2. **Given** cada miniboss, **When** combate progride, **Then** apresenta ao menos
   três habilidades próprias, com avisos, execução e janelas de resposta legíveis.
3. **Given** principal abaixo de N5, **When** acerta miniboss, **Then** causa dano
   elegível sem repulsão; N5/evolução permite repulsão elegível.
4. **Given** vitória, morte ou abandono, **When** duelo termina, **Then** barreiras,
   filas e efeitos são limpos/restaurados sem recompensa falsa ou invasão antecipada.

### User Story 5 — Progredir com acessibilidade (Priority: P2)

Como jogador, quero optar por melhorias automáticas sem abrir cartas, preservando
a opção de escolher manualmente.

**Why this priority:** acessibilidade com as mesmas regras de elegibilidade.
**Independent Test:** alternar o modo fora de uma oferta e ganhar vários níveis,
com slots livres/cheios e sem opções de upgrade restantes.
**Acceptance Scenarios:**

1. **Given** automático habilitado, **When** sobe de nível, **Then** aplica uma
   escolha elegível uma vez, sem modal nem consumir recursos de rerrolar/banir.
2. **Given** modo manual, **When** sobe de nível, **Then** continua escolhendo com
   foco/Cancel/confirmação corretos; automático não altera o acionamento do ataque.
3. **Given** não há melhoria elegível, **When** deve resolver nível,
   **Then** usa a regra de fallback explícita, sem travar ou inventar recompensa.

### User Story 6 — Pausar, salvar e retomar exatamente (Priority: P1)

Como jogador, quero salvar a sessão inclusive em batalha e continuar do mesmo
estado, sem perda ou repetição de eventos.

**Why this priority:** compromisso explícito de persistência, mais amplo que save de progressão.
**Independent Test:** salvar durante investida, teia, projétil/retorno, atração de
recompensas e duelo/chefe; encerrar o processo e carregar em uma nova execução.
**Acceptance Scenarios:**

1. **Given** engrenagem aberta em batalha, **When** Salvar conclui,
   **Then** registra um estado consistente com relógio/atores/ataques/recompensas.
2. **Given** app reaberto, **When** Carregar conclui, **Then** sessão aparece pausada
   no mesmo estado salvo; Continuar não reinicia cooldowns, arenas ou encontro.
3. **Given** save repetido/carregado novamente, **When** ocorre coleta/derrota/fim,
   **Then** identidades e progressão não concedem o mesmo resultado novamente.
4. **Given** gravação interrompida/incompatível/corrompida, **When** abre o menu,
   **Then** informa a condição e preserva a última gravação recuperável, sem
   apresentar uma retomada parcial como sucesso.

### User Story 7 — Navegar menus e consultar a build (Priority: P2)

Como jogador, quero menu principal e pausa/configurações separados, para iniciar,
consultar equipamentos, ajustar controles/som e abandonar conscientemente.

**Why this priority:** torna os novos recursos acessíveis em todas as entradas.
**Independent Test:** navegar sem mouse, com toque e hotplug; salvar/carregar,
consultar resultado e cancelar/confirmar abandono em quatro proporções.
**Acceptance Scenarios:**

1. **Given** abertura normal, **When** menu aparece, **Then** oferece Nova partida,
   Carregar, Último resultado, Opções e Sobre, com disponibilidade correta.
2. **Given** partida, **When** abre Pausa, **Then** vê informações, ícones de armas/
   passivas e penas de nível, mais Relíquias; engrenagem oferece Continuar/Salvar/
   Opções/Abandonar. Cada modal preserva o dono da pausa.
3. **Given** abandono, **When** cancela, **Then** sessão/save não mudam; confirmar
   invalida retomada daquela sessão e retorna ao menu uma vez, sem apagar carteira.

### User Story 8 — Reconhecer identidade e ouvir o contexto (Priority: P3)

Como jogador, quero identidade visual e trilha apropriadas, com controle de volume.

**Why this priority:** acabamento depende dos fluxos e referências aprovadas.
**Independent Test:** abertura, menu, partida, duelos/chefe, vitória/derrota,
pausa/retomada e reinício, com volumes alterados e versão conhecida.
**Acceptance Scenarios:**

1. **Given** abertura/menu, **When** apresentados, **Then** usam logos/ícones aprovados;
   Sobre mostra versão da build e CEMG Games.
2. **Given** mudança de contexto, **When** trilha muda, **Then** só há a faixa
   correspondente; pausa suspende e Continuar retoma sem fontes duplicadas.
3. **Given** volumes ajustados, **When** reinicia/carrega, **Then** preferências
   persistem e avisos essenciais continuam visualmente compreensíveis.

### Edge Cases

- Terceiro uso/exaustão no mesmo tick de pausa, evolução, save ou mudança de capacidade;
  botão segurado, dupla confirmação e Fôlego já acima de 75% ao bloquear.
- Slots cheios, item banido, última evolução, múltiplos níveis e automático sem oferta;
  nova passiva depois de fechar armas, carregar escolha manual ainda aberta.
- Teia com dona morta/reciclada, duas teias, corpo fora da câmera e dano invulnerável.
- Região descarregada com inimigos/pickups/áreas, retorno e save; arena cruzando
  regiões, terreno irregular, fila de encontros e solicitação do chefe durante duelo.
- Save com projétil atravessando retorno, leases antigas, RNG parcialmente consumido,
  recompensa pendente/batched, golpe sinalizado, boss/refúgio danificado e vitória
  ainda não persistida; falha entre save da sessão e da progressão.
- Perfil/áudio alterado depois do save; hotplug em restauração; duplo Carregar;
  nova partida com save antigo; perda de foco/suspensão do Android e falta de espaço.

## Requirements *(mandatory)*

### Functional Requirements

| ID | Obrigação |
|---|---|
| FR-001 | Principal manual Quack frontal único; transferir efeitos elegíveis uma vez, restringir empurrão/reflexão/interrupção ao setor; preservar evolução manual |
| FR-002 | Custo fixo 40; somente esgotamento bloqueia até recuperação >=75% do máximo efetivo, preservando saldo negativo; terceiro/quarto com reserva positiva não bloqueiam; mesma regra em toda entrada |
| FR-003 | Só principal inicial; Bumerangue por escolha; quatro slots de armas no total, seis de passivas; evolução substitui origem, ofertas respeitam capacidades separadas |
| FR-004 | Usar arcos sem funil, inimigos visualmente em pé, atores acima de XP/cura física/em lote, sem indicadores direcionais de Formiga/Aranha/Vespa; Besouro preservado |
| FR-005 | Contato periódico da Formiga em intervalos de 1,5 s, dano base 4 (revisão aprovada na T031); recalibrar cura comum nas tasks próprias com dados e aprovação de gameplay |
| FR-006 | Teia sai pequena da Aranha ao alcançar distância de lançamento, viaja ao local registrado do Pato sem homing/indicador prévio e expande até raio 1,5; somente lentidão, sem dano da teia. Aranha persegue e causa dano base 8 por contato. Enquanto o Pato está em qualquer teia ativa, todas as Aranhas recebem 2×; outras espécies não recebem, sobreposição não acumula e morte da autora não encerra o efeito antes da expiração |
| FR-007 | Gerar continuamente o mesmo bioma Lago, com água/rochas irregulares transitáveis, seed/estado de regiões e recursos limitados; remover premissa de confinamento global finito |
| FR-008 | Manter pedidos únicos aos 5/10/15 min simulados e vitória após chefe; pausar suspende o relógio; duelos não o reiniciam nem autorizam modo infinito |
| FR-009 | Cada miniboss tem ao menos três habilidades distinguíveis, dano/intervalos autorados e repulsão somente com principal N5/evolução; sem imunidade indevida a dano |
| FR-010 | Arena temporária válida contém Pato/miniboss, exclui comuns existentes/novos, limita horda externa/fila e limpa/restaura ao terminar; save preserva duelo |
| FR-011 | Opção de melhoria automática persistente, determinística entre ofertas elegíveis, sem modal/consumo implícito de recursos; manual preservado, fallback explícito |
| FR-012 | Menu principal é entrada normal com Nova partida, Carregar, Último resultado, Opções e Sobre; versão real/CEMG Games e resultado sem concessão repetida |
| FR-013 | Dois ícones superiores Pausa/engrenagem, conteúdos solicitados, foco/atalhos/Cancel/hotplug e dono da pausa; configurações de controle/som acessíveis |
| FR-014 | Salvar pela engrenagem e Carregar retomam estado exato da sessão, inclusive batalhas, atores, ataques, temporizadores, RNGs, pickups/mundo e eventos pendentes |
| FR-015 | Gravação local versionada/atômica com recuperação, validação de conteúdo e prevenção de duplicação ao carregar/reiniciar; progresso/perfis/sessão separados |
| FR-016 | Confirmar abandono/perda da sessão; cancelar preserva; confirmar invalida save da sessão e registra resultado parcial uma vez sem apagar progressão permanente |
| FR-017 | Pausa mostra armas/passivas reais por ícones e uma pena por nível N1–N5, evolução identificável; referência visual solicitada antes do lote |
| FR-018 | Logos CEMG Games/título, ícones Windows/Android e abertura/menu aprovados com proveniência/licença; sem substituir apresentação Unity indevidamente |
| FR-019 | Trilhas de menu/partida/miniboss/chefe/vitória/resultados vitória e derrota, efeitos por habilidade, volumes master/música/efeitos persistentes e música pausável sem duplicação |
| FR-020 | Validar regras, integração, saves, entradas físicas, quatro proporções/duas paisagens e desempenho nos dispositivos exigidos, sem inferir aceite por hardware ausente |

### Key Entities

Principal/sequência de Fôlego; build/oferta/seleção automática; ator/teia e dona;
região procedural/alterações persistentes; encontro/duelo/agenda; sessão e snapshot
exato; resultado/transação de progressão; preferências de entrada/áudio; contexto
musical e manifesto de identidade/áudio.

## Success Criteria *(mandatory)*

- **SC-001:** nova partida com um principal; até quatro armas e seis passivas,
  sem arma nova indevida após fechamento ou duplicação na evolução.
- **SC-002:** quarto uso negado na sequência, bloqueio abaixo de 75%, liberação
  na fronteira e reset coerente após modificadores, pausa e carregar.
- **SC-003:** oito direções de inimigos legíveis, atores sobre recompensas e
  teia/contato corretos nos cenários sustentados, sobrepostos e de reuso.
- **SC-004:** mesma seed/versão produz terreno coerente; explorar/regressar não
  perde/duplica entidades, permite travessia e mantém regiões ativas limitadas.
- **SC-005:** pedidos únicos 300/600/900 s, três habilidades por miniboss, arena
  sem invasores e repulsão por nível, com janelas de reação aprovadas em gameplay.
- **SC-006:** automático resolve cada melhoria elegível uma vez sem modal;
  manual e fallback continuam utilizáveis com múltiplas subidas/slots esgotados.
- **SC-007:** salvar, encerrar processo e carregar em batalha preserva todos os
  campos contratuais e próximos eventos, sem reset de ataques/duelos ou recompensas repetidas.
- **SC-008:** saves interrompidos/corrompidos/incompatíveis não destroem o último
  save recuperável nem substituem retomada exata por checkpoint silencioso.
- **SC-009:** fluxo completo de menus, penas, confirmações, logos e áudio legível/
  utilizável em quatro proporções e duas paisagens, com entradas físicas por modelo.
- **SC-010:** 60 FPS Windows/intermediário com opção 30 e 30 estáveis na entrada,
  picos 200/400 e custos novos medidos; sem crescimento ilimitado em streaming/reloads.
- **SC-011:** chance de cura e ameaça têm baseline/valores/playtest identificados;
  percepção de dificuldade não é aprovada apenas por teste de regra.

## Assumptions

Decisões fundamentais aprovadas em [decisions.md](decisions.md). Novo principal
preserva controle ativo, mundo continua Lago e partida finita: sem emenda
constitucional proposta. Se implementação exigir alterar esses pilares, interromper
o lote e revisar governança. Sem novos personagens/biomas/monetização.

Retomada exata é do estado de gameplay no tick salvo, no mesmo conteúdo/versão
compatível; não promete identidade binária do solver da física entre plataformas.
Não reduz o pedido a checkpoint nem remove projéteis/inimigos para facilitar carga.
Carregar restaura pausado, aguardando Continuar; tempos de fechamento do app não
avançam simulação. Detalhes técnicos em contratos/modelo.

Balanceamento numérico, aparência de inventário, repertório dos minibosses e assets
finais têm entregas de autoria/revisão no plano; não há valores sugeridos tratados
como aprovação. Fonte Desktop nunca será adicionada ao Git. Pendências históricas
e aceites incompletos da 001/002 permanecem independentes.

## Clarifications

Usuário aprovou propostas 1 e 2 e escolheu retomada exata inclusive batalhas.
As três definições estão resolvidas e vinculadas em decisions.md. Não há decisão
arquitetural aberta que obrigue adiar o planejamento; os gates locais de autoria
estão listados no plano e antecedem implementação dos respectivos lotes.
