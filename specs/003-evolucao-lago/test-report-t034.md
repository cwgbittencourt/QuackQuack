# T034 — Definição autorável e estado lógico do mundo

Base `ac1430b` (T033), Unity **6000.4.3f1**. Escopo: definição, perfil de dados
e estado lógico limitado. Sem implementação do gerador T035, streaming T038,
integração da cena T040 ou adapter de sessão T041.

## Entrega

- `Content/World/WorldDefinition.cs`: ScriptableObject com seed/versão, grade,
  janelas, tetos de população/ataques/filas/ledger, tempos e partições de memória
  da [T032](world-budget.md). CreateState/CreateLimits recusam definição inválida;
  valores são parâmetros de admissão, não clamps de gameplay nem perfil aprovado.
- `Content/World/LakeWorld.asset`: perfil inicial autorado pelo Unity, ID
  `lake-world`, seed 42, versão 1, regiões 32×32/32 células, janelas 3×3/5×5,
  29 residentes/16 físicas. Não está vinculado à partida atual.
- `Core/Run/WorldState.cs`: RegionKey por valor com floor/overflow e WorldLimits
  imutável; WorldState detém regiões/visitas/clocks, deltas, fila/construção,
  pins, origem local e próximos ordinais. Sem GameObject por região, geometria,
  RNG, entrada, emissão de dano/recompensas ou operações de arquivo.

## Invariantes

| Responsabilidade | Comportamento |
| --- | --- |
| Identidade de região | Inteiros x/y completos, incluindo negativos/extremos; igualdade pelos dois eixos e hash coerente; posição global usa floor em intervalos semiabertos |
| Dados de configuração | Tetos de região/física/fila/deltas derivados também do schema vigente; não elevar catálogo de produção para 400 por carregar esse asset |
| Descarregar apresentação | Muda flags e clock; preserva região visitada, deltas e identidade. Não há operação de esquecimento/eviction do histórico |
| Pressão de capacidade | Try retorna false antes de criar região, gastar ordinal ou perder construção; RecordDelta lança erro explícito antes de mutar quando não cabe |
| Deltas | Indexados globalmente por ID e por RegionKey; mesma identidade pode atualizar estado, sem mudar alvo/região/posição. Leituras/exportações são cópias destacadas |
| Fila | Unicidade por região; ordem prioridade menor → RequestedTick → ordinal; repriorizar conserva pedido/tick/ordinal. Construção em curso conta nas 64 vagas |
| Construção | Uma operação lógica ativa; estágio não regride; commit só publica flags quando há capacidade e avança ordinal uma vez. Trabalho físico e budget por frame pertencem ao streamer futuro |
| Cancelamento | Somente pedido especulativo não fixado e fora da região do Pato; não apaga histórico/deltas, não cancela construção em curso |
| Pins | Relações idempotentes por região/dono lógico/motivo; liberar um dono não libera os demais. Região do Pato e pins protegem retirada da física/apresentação |
| Reserva externa | Até 4 chaves distintas fora da janela ativa; vários pins da mesma região não multiplicam geometria. Movimento do Pato que violaria essa reserva é recusado atomicamente |
| Round-trip | SessionWorld exportado/importado sem referências mutáveis compartilhadas; origem, clocks, fila, construção, pins, IDs e ordinais preservados |

Os pins explícitos desta fundação são reservas conservadoras de geometria. A
retenção lógica de todo estado histórico existe independentemente de pin e não
consome uma região física. Pins podem ser solicitados antes de a geometria estar
pronta; o streamer precisa concluí-la antes de admitir interação. Não se afirma
que criar o pin sozinho habilite física. Limite defensivo de relações de pin:
**4.096**, editável até esse teto; é hipótese técnica adicional, não prova de
admissibilidade para o conteúdo futuro. O mesmo vale para capacidade de histórico
em sessão arbitrariamente longa: gates T032/T041/T043 continuam abertos.

WorldState aceita limites menores para fixtures e perfis admitidos; importar
conteúdo real deve resolver DefinitionId e fornecer os limites correspondentes.
A sobrecarga sem limites usa o perfil técnico padrão, não contorna validação do
catálogo. Referências de OwnerEntityId em pins/deltas precisam ser validadas
contra o registry da sessão pelo compositor T041; esta classe não conhece todos
os atores nem substitui RunSessionSchema. Import inválido não modifica o DTO.

Campos serializados existentes SessionWorld/SessionRegion/SessionWorldDelta/
SessionRegionRequest/SessionRegionPin foram reutilizados, sem mudar SchemaVersion.
Isso não é salvamento completo, codec, transação de arquivo ou load em processo
novo. O suporte de políticas de simulação distante permanece nas tasks de
streaming/integração, sem congelar ou descartar inimigos no jogo nesta entrega.

## Autoria e reprodução

Perfil criado por AssetDatabase/SerializedObject no Unity. Helper local
`Logs/003/T034/T034Author.cs.template`, marcador `T034_WORLD_AUTHORED_VALID`,
log `Logs/003/T034/author.log`, saída 0. Nenhuma edição manual de YAML.
Scripts/assets/pasta World têm `.meta` gerados pelo Unity e preservados.
Para novo perfil no Editor: Create → QuackQuack → World definition; preencher ID
e manter/revisar os valores técnicos com os gates de admissão da T032.

## Validação

`WorldStateTests.cs` contém **54 casos novos** entre estado e definição:
limites/falha atômica, deltas/índices, clock, cópias, jogador/área não pronta,
pins/donos/reserva, ordenação/deduplicação/cancelamento, construção/overflow de
ordinais, import inválido, perfil real e rejeição de dados/custos incompatíveis.

Primeira rodada dirigida: 85 casos, 61 aprovados, 23 red futuros e uma asserção
incorreta da fixture. Ela proibia referências Unity no assembly Core inteiro,
que já contém tipos legítimos com Vector2; foi corrigida para inspecionar o grafo
de campos do novo WorldState por referências a UnityEngine.Object. Não se alterou
runtime para contornar essa asserção. Logs/XMLs dessa rodada foram preservados.

Rodada dirigida final: **93 casos**, **70 aprovados**, **23 red esperados** por
ProceduralRegionGenerator ausente, **0 ignorados/falhas inesperadas**. São 54
novos verdes da T034 + 16 verdes da T033; os 23 restantes dependem da T035.
XML local `TestResults/003/T034/directed-final.xml`, log correspondente em
`Logs/003/T034`. Saída Unity 2 esperada pelo conjunto red, sem erro de compilação.

Suítes completas novas:

| Suíte | Total | Aprovados | Falhas | Ignorados |
| --- | ---: | ---: | ---: | ---: |
| EditMode | 1.341 | 1.318 | 23 esperadas da T035 | 0 |
| PlayMode | 1.058 | 1.058 | 0 | 0 |

XMLs `TestResults/003/T034/full-EditMode.xml` e `full-PlayMode.xml`; logs de
mesmo nome em `Logs/003/T034`. Cada falha EditMode foi auditada: somente
ProceduralRegionTests com marcador T033_RED_CONTRACT e tipo ausente
ProceduralRegionGenerator. Sem regressão inesperada, sem declarar EditMode
inteiramente verde. Validação de projeto/conteúdo também integra essa suíte.

Helper de autoria movido para `Logs/003/T034/archived-validation-helpers`, sem
exclusão permanente. Assets de perfil gráfico reserializados pelo Editor na cópia
de validação foram repostos a partir da fonte; nenhuma cena/configuração de jogo
foi alterada. Logs/XMLs/caches não integram o commit. Checklist 16/16 e nenhum
hook de implementação em `.specify/extensions.yml` (ausente).

Comparação final: **2.728 arquivos** de Assets/Packages/ProjectSettings, incluindo
os novos, idênticos à cópia validada. Os dois `.meta` de pasta/asset preservam o
formato gerado pelo Unity (campos vazios com espaço final); a checagem de whitespace
dispensa somente esse formato nesses dois arquivos, mantendo a regra normal
nos demais. Não houve configuração global de Git nem alteração manual dos GUIDs.

Sem nova build/aceite físico/Android ou medição de desempenho nesta entrega;
o perfil novo não participa ainda das cenas jogáveis.
