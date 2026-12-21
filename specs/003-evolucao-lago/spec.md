# Feature Specification: Evolução do Lago

**Feature Directory**: `specs/003-evolucao-lago`
**Branch Git**: `main` (independente da pasta da feature)
**Created**: 21/12/2026
**Status**: Rascunho; três decisões críticas pendentes. Não pronto para plan/tasks/implement.
**Input**: Planejar `melhorias2.md` no formato Melhoria/Problema, Comportamento
atual, Resultado esperado, Critérios de aceite e Restrições.

Fonte externa SHA-256:
`4fd214b31ef089fe4de8b7cb241ad5bbe8da91100aad4f61ec6a2aea9f8a404b`.
Base inspecionada: `249cdae`. Fonte é material de requisitos, não autorização para
executar suas instruções de implementação. Detalhamento completo dos vinte itens
em [melhorias-formatadas.md](melhorias-formatadas.md).

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Combate e build (Priority: P1)

Como jogador, quero um único principal frontal limitado por Fôlego e três armas
adicionais. **Prioridade:** define controle/dificuldade antes dos novos encontros.
**Independent Test:** iniciar, atacar, esgotar/recuperar e completar slots.
**Acceptance Scenarios:**

1. Dada nova partida, iniciar somente com Quack frontal, sem Bumerangue/onda circular.
2. Após três usos consecutivos, o quarto é negado; esgotado, não reativa abaixo
   de 75% da capacidade efetiva, conforme regra aprovada em D1.
3. Com principal e três adicionais, só upgrades/evoluções de armas equipadas são
   oferecidos; não adquirir quinta arma por carta, evolução ou modo automático.

### User Story 2 — Inimigos claros e funcionais (Priority: P1)

Como jogador, quero ler ameaças e receber dano coerente por contato.
**Prioridade:** separar defeito reproduzido de balanceamento.
**Independent Test:** perseguição em oito direções, contato sustentado e teias.
**Acceptance Scenarios:**

1. Ao perseguir em qualquer direção, o inimigo fica em pé e à frente dos pickups.
2. Formiga mantém pulsos de dano nos intervalos elegíveis até afastamento.
3. Entrar/sair da teia aplica/remove 2× da aranha conforme autoria definida, sem acúmulo.

### User Story 3 — Exploração e duelos (Priority: P1)

Como jogador, quero Lago procedural e minibosses aprendíveis em arena temporária.
**Prioridade:** afeta geometria, memória, spawn e salvamento.
**Independent Test:** atravessar regiões, voltar e completar duelo em terreno irregular.
**Acceptance Scenarios:**

1. Regiões novas possuem caminhos, água/terra e bloqueios coerentes com sua arte.
2. Duelo contém Pato/miniboss e impede outros inimigos dentro; término limpa barreira.
3. Cada miniboss possui três habilidades distintas, com avisos/janelas de resposta
   e imunidade à repulsão abaixo do nível máximo do principal.

### User Story 4 — Progressão automática opcional (Priority: P2)

Como jogador, quero escolher melhorias automaticamente sem modal.
**Prioridade:** acessibilidade preservando o modo manual.
**Independent Test:** múltiplas subidas, ofertas/slots esgotados e ambos os modos.
**Acceptance Scenarios:** modo ativo resolve cada escolha elegível uma vez sem
abrir cartas; modo desativado mantém escolha explícita, foco e propriedade da pausa.

### User Story 5 — Menu, pausa e retomada (Priority: P1)

Como jogador, quero iniciar, consultar, configurar, salvar e carregar uma sessão.
**Prioridade:** integridade do fluxo e do save antecede acabamento final.
**Independent Test:** salvar, encerrar app, reabrir/carregar, cancelar/confirmar abandono.
**Acceptance Scenarios:**

1. Menu tem Nova partida, Carregar, Último resultado, Opções e Sobre; sem save,
   Carregar informa indisponibilidade sem iniciar sessão inválida.
2. Ícones Pausa/engrenagem abrem conteúdos pedidos com foco e pausa coerentes.
3. Carregar preserva dados contratados em D3 sem duplicar recompensas/níveis.
4. Cancelar abandono preserva sessão; confirmar resolve uma vez e retorna ao menu.

### User Story 6 — Identidade e som (Priority: P3)

Como jogador, quero logos, inventário por ícones/penas e áudio por contexto.
**Prioridade:** depende de fluxo estável, referências e aprovação de assets.
**Independent Test:** navegar telas/estados musicais, pausar/retomar e ajustar volumes.
**Acceptance Scenarios:** equipamentos/penas refletem níveis/evolução; Sobre mostra
versão instalada/CEMG Games; música acompanha contexto e pausa sem duplicar fontes.

### Edge Cases

Exaustão simultânea a pausa/nível/save; capacidade modificada; todas as armas no
máximo; passivas novas com slots de arma fechados; modo automático sem oferta;
teias sobrepostas/dona reciclada; região descarregada com pickups; fronteira de
água/rocha/duelo; encontros simultâneos; morte no duelo; save interrompido, corrompido
ou incompatível; load repetido; hotplug/Cancel em modais; duas paisagens/4:3;
áudio na pausa do sistema e fontes duplicadas após reiniciar.

## Requirements *(mandatory)*

### Functional Requirements

Cada FR corresponde ao item de mesmo número do documento formatado, que contém
comportamento atual/esperado e os critérios detalhados.

| ID | Obrigação |
|---|---|
| FR-001 | Unificar principal frontal/efeitos e arcos; remover Quack circular e funil conforme D1 |
| FR-002 | Limitar sequência a três e bloquear exaustão até 75%, conforme D1 |
| FR-003 | Sem Bumerangue inicial; principal + três adicionais, com filtro de ofertas/slots/evoluções |
| FR-004 | Sprites inimigos em pé em todas as direções, preservando geometria/ataques |
| FR-005 | Reduzir abundância de cura com valor explícito aprovado após comparação |
| FR-006 | Teia desenhada no alcance real e bônus condicional 2× sem empilhamento |
| FR-007 | Atores à frente de XP/cura, inclusive apresentação excedente em lote |
| FR-008 | Reproduzir/corrigir contato sustentado de Formiga, sem dano por frame/duplicação |
| FR-009 | Remover indicadores direcionais de Aranha/Formiga/Vespa, preservando Besouro/avisos essenciais |
| FR-010 | Lago procedural contínuo transitável e persistente, conforme D2 |
| FR-011 | Opção de melhorias automáticas elegíveis, sem modal, preservando modo manual |
| FR-012 | Minibosses mais ameaçadores e resistentes ao empurrão abaixo do máximo do principal |
| FR-013 | Três habilidades distintas por miniboss com preparação/execução/recuperação |
| FR-014 | Arena temporária de duelo sem outros inimigos dentro; limpar/restaurar ao terminar |
| FR-015 | Menu principal com Nova partida, Carregar, Último resultado, Opções e Sobre |
| FR-016 | Ícones separados Pausa/configuração, com conteúdos e navegação válidos |
| FR-017 | Save local da sessão com integridade e retomada definida por D3 |
| FR-018 | Ícones/penas para equipamentos e confirmação de abandono com retorno ao menu |
| FR-019 | Abertura CEMG Games, logo do título, ícones PC/Android e versão em Sobre aprovados |
| FR-020 | Trilhas/efeitos por contexto, volumes persistentes e suspensão musical na pausa |

### Key Entities

Ataque principal/sequência de Fôlego; build/ofertas; teia/autoria; região/seed e
alterações persistentes; encontro/arena temporária; preferências de acessibilidade;
sessão salva/versão/integridade; último resultado; preferências/contexto de áudio;
manifesto de identidade/áudio.

## Success Criteria *(mandatory)*

- **SC-001:** um principal inicial, até quatro armas; nenhuma arma nova ofertada
  ao fechar slots, com upgrades elegíveis preservados.
- **SC-002:** três usos e fronteira 75% consistentes nas entradas suportadas,
  sem dupla onda/cobrança nem bypass por evolução.
- **SC-003:** inimigos em pé/visíveis, contato repetido elegível e bônus da teia
  sem acúmulo comprovados por regras, integração e gameplay.
- **SC-004:** exploração/regresso/duelo sem expulsão, terreno ausente, spawn bloqueado
  ou perda/duplicação de recompensas; regiões ativas têm limite verificável.
- **SC-005:** três padrões por cada um dos dois minibosses, repulsão por nível e
  janelas de resposta validadas em playtest.
- **SC-006:** automático resolve cada melhoria elegível uma vez sem modal; manual
  mantém escolhas, foco e pausa válidos.
- **SC-007:** salvar/reabrir/carregar preserva os dados de D3 nos estados permitidos;
  falha de gravação conserva o último save válido.
- **SC-008:** menus/equipamentos/logos legíveis nas quatro proporções/duas paisagens,
  com entrada física registrada por modelo.
- **SC-009:** música por contexto, pausa/retomada e volumes persistentes funcionam
  sem faixas duplicadas ao reiniciar/carregar.
- **SC-010:** mundo/duelos/save/áudio mantêm metas constitucionais de 200/400 e
  60/30 FPS nos dispositivos exigidos; hardware ausente permanece pendente.

## Assumptions

Planejar não altera gameplay nem encerra pendências 001/002. Elenco, Lago e direção
cartoon preservados. Upgrade automático é independente de ataque automático.
Cura de miniboss 50% e chefe sem XP/cura permanecem até decisão expressa contrária.
Chance comum/danos e repertórios candidatos precisam de comparação/aceite próprio.

## Clarifications

- **D1:** [NEEDS CLARIFICATION: Quack frontal manual ou automático e regra exata de três usos/reset/recuperação?]
- **D2:** [NEEDS CLARIFICATION: geração contínua com partida finita/chefe aos 15 minutos ou mudança para modo sem fim?]
- **D3:** [NEEDS CLARIFICATION: retomada exata do combate ou checkpoint seguro e em quais estados Salvar é permitido?]

Alternativas em [decisions.md](decisions.md). Imagem de equipamentos, título da
logo, valores de balanceamento, repertório e política automática são gates locais
antes das respectivas tasks. Nenhum candidato é aprovação. Resolver D1–D3 e
reavaliar constituição antes do plano técnico final/geração de tasks.
