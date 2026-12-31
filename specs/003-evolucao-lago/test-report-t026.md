# T026 — Orientação e ordem de desenho dos atores

31/12/2026. Base `98c6692`, Unity **6000.4.3f1**, escopo exclusivo T026.
Referências: FR-004, US2/C3, V02 e contratos da [T023](test-report-t023.md).

## Correção

Os sprites herdavam a rotação física de perseguição e as recompensas, com
sorting 12, apareciam sobre Pato (5) e inimigos/chefe (10). Os três indicadores
redundantes também permaneciam ativos nos prefabs. As falhas foram reproduzidas
pelos testes T023, ainda vermelhos na rodada T025 sobre a mesma base de produção.

- `CartoonActorVisual` compensa a rotação apenas no filho sem collider. Corpo,
  heading, escudo e trajetória físicos continuam na raiz. A compensação também
  funciona quando uma pose física começa pausada, sem avançar pulso ou flash.
- O espelhamento horizontal do inimigo usa seu heading e respeita o flip
  autorado de cada sprite. Ao devolver ao pool, restaura a rotação local autorada,
  junto de escala/tint/flip, evitando carregar compensação da lease anterior.
- XP comum, XP raro, cura e recompensa de fôlego do treino usam ordem **2**:
  acima da decoração de chão (1) e abaixo do Pato (5), inimigos/chefe (10),
  escudo (12) e avisos de área (15). Sorting Layers e Z físicos não mudam.
- `BatchedRewardPresentation` já herda layer/order do mesmo prefab usado pelo
  pickup físico. A alteração desse dado corrige os dois caminhos; não foi
  criado outro renderer, material ou política paralela de batching.
- Somente `Facing` de Formiga/Aranha/Vespa fica inativo. Os objetos continuam no
  prefab, preservando identidades/referências. Escudo frontal do Besouro,
  direções das outras espécies e avisos visuais/sonoros de perigo permanecem.

## Autoria e preservação

`PolishArtSetup.ApplyActorReadability`, disponível em **QuackQuack → Art →
Apply actor readability**, aplica a migração pela API do Unity. O comando confere
a assinatura física antes/depois de cada prefab e só salva assets alterados.
Os geradores de personagens, recompensas e catálogo inicial também preservam
a regra, para não recriar os indicadores ou o sorting incorreto na regeneração.

O comando executou na cópia de validação com saída 0 e
`T026_READABILITY_OK directions=3 pickups=4 physics=unchanged`. Os sete prefabs
foram copiados de volta após geração pelo Unity. O diff serializado contém
somente três mudanças de `m_IsActive` e quatro de `m_SortingOrder`; nenhum
collider, Rigidbody, pose física, sprite, material ou cena foi reescrito.
**Todos os `.meta` existentes foram preservados.**

Reaplicar o comando após as suítes retornou 0 e **zero alterações de hash nos
sete prefabs**. Isso verifica idempotência da migração específica; não equivale
a executar novamente todos os geradores artísticos históricos.

## Testes

Os 162 contratos originais da T023 ficaram verdes, sem enfraquecer as asserções.
Oito regressões adicionais foram incluídas em ActorReadabilityTests:

- Três espécies com pose física alterada durante pausa: arte em pé e animação
  congelada, sem mudança no transform físico.
- Restauração da rotação local autorada ao liberar o objeto pooled.
- Formiga/Aranha em dois headings horizontais: respeito ao flip autorado.

| Suíte/casos | Total | Aprovados | Falhas | Ignorados |
|---|---:|---:|---:|---:|
| EditMode completo | 1.237 | 1.237 | 0 | 0 |
| PlayMode completo | 1.017 | 1.003 | 14 previstas T028 | 0 |
| ActorReadabilityTests (incluído no PlayMode) | 170 | 170 | 0 | 0 |
| AntSustainedContactTests (incluído no PlayMode) | 23 | 23 | 0 | 0 |
| SpiderWebOwnershipTests (incluído no PlayMode) | 25 | 11 | 14 previstas T028 | 0 |

As 92 falhas anteriores de legibilidade foram resolvidas. A suíte completa não
está totalmente verde: somente os 14 casos `T028_PENDING` de bônus das teias
continuam falhando. Nenhuma falha inesperada, erro de fixture ou teste ignorado.
Saída do Editor: **0 EditMode / 2 PlayMode**, correspondente a essas asserções.

Os testes verdes cobrem perseguição em oito direções, collider/corpo/heading,
reuso, shield/avisos, Pato autorado e oito ameaças diante de XP/cura físicos e
em lote. O lote cruza o limite de 1.024 sprites por chunk com os renderers reais.
Isso comprova a configuração/integridade exercitada, não aprovação visual sob
todas as cargas, shaders, resoluções ou plataformas.

## Proveniência e limites

Uma única cópia reutilizada em `Builds/Validation003`, sem nova cópia por task
ou build jogável. Após execução e reaplicação, comparação SHA-256 de **2.695
arquivos** de Assets/Packages/ProjectSettings encontrou **zero diferenças**
entre fonte e cópia. Logs em `Logs/003/T026/`, XMLs em `TestResults/003/T026/`:
`apply-readability`, `repeat-readability`, `full-editmode` e `full-playmode`.
Artefatos regeneráveis não entram no Git. Sem hooks registrados.

Reprodução: executar o comando Editor acima quando necessário e depois Unity
em lote com `-runTests -testFilter QuackQuack.Tests`, alternando `-testPlatform
EditMode` e `PlayMode`, na cópia isolada. A assinatura física do gerador e os
56 casos de preservação de geometria da T023 são evidências complementares.

Não houve alteração de EnemyUpdateScheduler, dano, contato, teia, principal,
slots, áudio ou persistência. T027/T028/T029/T030 não foram antecipadas.
Aceite jogável/visual sob carga continua na T031; não houve build/player IL2CPP,
teste físico Windows/Android ou profiling nesta task. As builds históricas e
os pacotes dos participantes permanecem intactos. 8BitDo/S23 continua adiado.
