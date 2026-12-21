# Plano preliminar de implementação — Evolução do Lago

21/12/2026. Feature **003**, base `249cdae`, Git `main`. Documento de proposta para
revisão, **não é o plan.md final do speckit-plan**. D1–D3 e os gates constitucionais
precisam ser resolvidos antes de Phase 0/1 e tasks. Nenhuma implementação iniciada.

## Escopo e rastreabilidade

Fonte `melhorias2.md` organizada nos vinte itens de
[melhorias-formatadas.md](melhorias-formatadas.md), mantendo o formato solicitado.
[Spec preliminar](spec.md) define FR-001–020/SC-001–010 e cenários;
[decisions.md](decisions.md) identifica escolhas e candidatos. Fonte externa não
é alterada; instruções nela contidas, como pedir imagem no momento da implementação,
são dependências futuras, não ações executadas nesta etapa.

## Ordem proposta e dependências

| Etapa | Entrega proposta | FR | Dependência | Verificação para avançar |
|---|---|---|---|---|
| 0 | Fechar D1–D3, política de passivas/abandono e gates; baseline da revisão 003 e inventário de efeitos do Quack | Todos | Decisões de produto e constituição | Spec/plan revisados, RNG/save/slots/encontros contratados; nenhuma pendência 002 encerrada por inferência |
| 1 | Principal frontal, Fôlego/seqüência, quatro armas e ofertas; remover dupla apresentação | 001–003 | 0 | Regras e integração red/green; entradas físicas, migração de passivas/relíquias/evolução e N1/N5 |
| 2 | Orientação, sorting, indicadores, reprodução do contato da Formiga, teia e aranha | 004, 006–009 | 1 para combate; baseline antes das correções | Oito direções, contato sustentado, batching, autoria/reset de teia, física preservada |
| 3 | Núcleo procedural: seed/regiões/transitabilidade, streaming, spawn e persistência do mundo | 010 | 0 e regras estabilizadas | Regresso/reprodução por seed, margens entre regiões, água/rocha/colisão, memória e p95 medidos |
| 4 | Repertório dos dois minibosses, dano/repulsão e arena temporária | 012–014 | 1–3, desenho dos padrões aprovado | Três habilidades por criatura, invasores/filas, encerramento/limpeza e resposta justa em playtest |
| 5 | Política opcional de melhorias automáticas e feedback | 011 | 1 e contrato de ofertas/fallback | Múltiplos níveis, slots/maximizados, modo manual preservado, sem concessão duplicada |
| 6 | Snapshot/checkpoint, reidratação, versão/integridade e persistência do último resultado | 017 e parte 015/018 | D3 + 1–5 estabilizados | Round-trip dos estados permitidos, RNG/mundo/pickups, falha de escrita/carga inválida; sem dupla recompensa |
| 7 | Menu principal, pausa/engrenagem, opções, inventário de penas e abandono | 015–018 | 5–6; imagem de referência e política de abandono | Foco, atalho/Cancel, dono da pausa, hotplug, Save/Load/resultado/nova partida em ambas as plataformas |
| 8 | CEMG Games, título/ícones, trilha e efeitos finais, mixagem/opções | 019–020 | Fluxos 7 estáveis; amostras/licenças aprovadas | Legibilidade de ícones, contextos musicais, pausa/retomada, persistência de volumes e origem de cada asset |
| 9 | Balanceamento comparativo e aceite transversal/participantes; documentação e convergência | 005 e todos | 1–8 | Perfil 200/400 e sessão prolongada por classe; desempenho/experiência distintos; falhas retestadas |

Protótipos dos padrões e amostras de áudio/identidade podem ser estudados antes da
integração final, sem implementar lotes automaticamente. Uma task por solicitação
após tasks aprovadas; testes de regra não substituem gameplay/plataforma/performance.

## Pontos de integração a investigar no plano técnico

- `Gameplay/Player/PlayerController.cs` contém ativação manual circular;
  `Gameplay/Weapons/WeaponRunner.cs` contém armas. Unificar resolução/dados sem
  acionar ataque duplicado nem misturar cooldown da arma com custo do principal.
- `Core/Progression/BuildState.cs` tem `SlotLimit=6` usado por armas/passivas;
  `Systems/Upgrades/UpgradeSystem.cs` filtra ofertas. Separar capacidade de armas
  da de passivas antes de reduzir slots; evolução não cria um quinto slot.
- `Gameplay/Upgrades/LakeBuildProgression.cs` e a composição das cenas precisam
  confirmar por que o material observa duas armas iniciais; não declarar reprodução
  só pela presença de duas definições no catálogo.
- `Gameplay/Enemies/EnemyUpdateScheduler.cs` já mantém `NextContact`/AttackInterval;
  reproduzir a Formiga em cena/Android, incluindo invulnerabilidade, antes de corrigir.
- `Gameplay/Player/CartoonActorVisual.cs` e visuais de inimigos são alvos de orientação;
  separar corpo físico de sprite. Camadas de pickups incluem views e batching T049.
- `Systems/Save/SaveData.cs` e `JsonSaveService.cs` guardam progressão atual; não
  serializam automaticamente a simulação completa, regiões e RNGs. Criar contrato
  de sessão separado; não converter um save de relíquias em retomada por suposição.
- Streaming, gerador procedural, snapshot de sessão e diretor musical são novas
  responsabilidades; nomes de novas classes/APIs serão definidos na pesquisa
  técnica, depois das decisões. Reusar o que for compatível sem reescrita geral.

Estas constatações são inspeção estática local, sem execução Unity nesta etapa.
Não há biblioteca nova escolhida nem afirmação externa sobre API/compatibilidade.

## Gates constitucionais

| Gate | Avaliação preliminar |
|---|---|
| I — Quack ativo, água/terra, builds | Principal manual frontal pode preservar o pilar; ataque automático exige revisão explícita. D1 bloqueia conclusão |
| II — regras/dados | Planejar regras puras, parâmetros autorados, RNGs e snapshots versionados; valores propostos não são aprovados |
| III — plataformas/adaptadores | Manter Unity 6000.4.3f1, URP/Input System/uGUI, Windows x64/Android ARM64, Safe Area e quatro proporções; custos físicos precisam ser medidos |
| IV — pooling/perfil | Streaming/duelos/save/áudio devem ser limitados e perfilados; sem DOTS/ECS/Jobs/Burst por antecipação; retomada não pode duplicar objetos |
| V — Lago/15 minutos/elenco fechado | Procedural no mesmo Lago com partida finita é proposta compatível a validar; modo sem fim muda o escopo constitucional e exige revisão. D2 bloqueia conclusão |
| Governança | Planning-only autorizado; nenhuma emenda automática, nenhuma dispensa dos gates abertos da 001/002 |

Não há exceção constitucional aprovada neste documento. D1/D2 podem exigir emenda
proposta/revisada antes da implementação, conforme escolhas; não atualizar a engine
nem assumir que planejamento autoriza redefinir o produto inteiro.

## Estratégia de testes e aceite

1. Regras: sequência/custo/75%, modificadores, ofertas/slots/evolução, seleção
   automática, contato por intervalo, multiplicador 2×, imunidade a repulsão e save.
2. Integração: onda única, raio real/arcos, orientação sem trocar física, pickups
   em lote, teia/reuso/pausa, geração conectada, arena/filas e restauração por estado.
3. Persistência: falha de escrita e save incompatível; salvar/carregar nos pontos
   permitidos por D3, sem restaurar referências/leases antigos ou repetir recompensas.
4. Interface: menus novos, inventário, controles de som, confirmações e foco nos
   cinco contextos; quatro proporções, recortes e ambas as paisagens reais.
5. Produto: build normal separada de laboratório; Windows/Android IL2CPP, teclado,
   toque e modelos de controle disponíveis; cada ausência explicitamente pendente.
6. Desempenho: baseline antes/depois da 003, 200/400, streaming prolongado e duelo,
   save/retomada/áudio; FPS/p95/CPU/GPU/GC/memória/capacidades/pendências/latência.
   S23 não representa Android intermediário/de entrada; 400 MiB anteriores são
   referência provisória contextual, não autorização automática para ampliar RAM.
7. Gameplay: comparar abundância de cura e ameaça dos encontros com números e
   observação de decisões; usar participantes com cobertura de armas/padrões e
   registrar/retomar falhas. Não aprovar pela média ou por respostas genéricas.

## Riscos e dependências visuais/sonoras

Procedural invalida premissas de confinamento/câmera/spawn; snapshot depende da
estabilidade de regiões, recompensas e encontros; fechar slots pode deixar ofertas
vazias; levar passivas de Quack a frontal pode duplicar efeitos ou banalizar Fôlego;
arena pode prender atores ou acumular horda externa; carregar pode repetir moedas
e XP; pausa pode ter múltiplos donos e faixas sonoras. Cada risco exige cenário
antes da implementação correspondente.

Solicitar imagem do inventário no lote 7; confirmar grafia do título e amostras
visuais/áudio/licenças no lote 8. Não gerar imagens ou música só para preencher
um planejamento sem referências aprovadas.

## Próximo passo do Spec Kit

Resolver D1–D3 em [decisions.md](decisions.md), atualizar spec/checklist e verificar
gates. Só então executar `speckit-plan`/`setup-plan.ps1 -Json` para gerar **plan.md**,
research.md, data-model.md, contracts/ e quickstart.md; depois gerar tasks por
dependência. Não foram criados tasks executáveis nem executada Phase 0/1 com
clarificações abertas. O plano acima já serve para revisar escopo/ordem e comparar
o material original com o comportamento proposto.
