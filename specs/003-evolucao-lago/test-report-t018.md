# T018 — Política de slots e identidade do principal

30/12/2026, base `07e863b`, Unity **6000.4.3f1**. Escopo exclusivo T018;
composição inicial/oferta vazia continuam na T019. **T018 concluída**.
Referências: [T014](test-report-t014.md), [C2](contracts/gameplay-contracts.md),
[modelo §2](data-model.md), [D4](decisions.md) e [tasks](tasks.md).

## Entrega e fronteiras

- `BuildState(string primaryWeaponId)` exige ID explícito válido e inicia apenas
  o principal N1, com três vagas adicionais. `PrimaryWeaponId` acompanha o ID
  equipado após evolução; o vínculo origem→resultado permanece em Evolutions.
- `AdditionalWeaponCapacity=3`, `PassiveCapacity=6` e `WeaponCapacity` por build.
  Aquisição respeita limites distintos; upgrades de itens já possuídos continuam
  válidos com inventário cheio. Evolução substitui a origem no mesmo slot, sem
  reaquisição da origem, evolução dupla ou transferência indevida do principal.
- `CanAddWeapon`/`CanAddPassive` são consultas sem mutação, usadas também pela
  aquisição. Rejeições não alteram inventário, identidade, histórico ou recursos.
- Alteração seletiva em `UpgradeSystem.Eligible`: somente as consultas de
  aquisição passam a usar essa política. Assim uma oferta não apresenta uma quinta
  arma que o BuildState recusaria, e armas cheias não impedem a sexta passiva.
  Confirmação continua revalidando pelos caminhos existentes. Nenhuma mudança
  em sorteios, banimentos, geração de ofertas, fallback ou modo automático.

`BuildState()` mantém o contrato legado vazio/seis armas/seis passivas até a
migração explícita da composição na T019. `SlotLimit=6` foi preservado para esse
modo e para buffers compatíveis; não é a política da build com principal reservado.
Não houve substituição global por quatro: WeaponRunner mantém seu buffer seguro,
RelicLoadout continua com três relíquias e passivas usam a capacidade própria.
LakeBuildProgression ainda não usa o construtor reservado, portanto esta entrega
não declara que a partida normal já iniciou sem Bumerangue ou com a nova build.

## Validação

Cópia nova em `Builds/003/T018/ValidationProject`, somente Assets, Packages e
ProjectSettings da origem, sem Library/saves/helpers herdados. Comparação SHA-256
de todos os arquivos rastreados de produto/configuração antes do PlayMode: zero
diferenças. Metas existentes preservados; nenhum asset/cena foi alterado.

| Rodada | Resultado |
|---|---|
| Antes da implementação, T014 | 32 casos: três fixtures verdes e 29 falhas T018_PENDING no SetUp pela ausência do construtor reservado |
| Política implementada + regressão BuildState | 59 casos: 57 aprovados e duas falhas de oferta vazia/PULAR da T019 |
| EditMode completo final | 1.227 casos: 1.225 aprovados, duas falhas previstas T019, zero ignorados |
| PlayMode completo | 764/764 aprovados, zero ignorados, saída 0 |

Todos os **20 contratos de política da T014** executaram seus corpos e passaram,
assim como sete dos nove cenários de ofertas usando o UpgradeSystem real e as
três fixtures de catálogo. Acrescentados dois testes de invariantes:

- consultas de capacidade repetidas não alteram inventário, histórico ou recursos;
- evolução de uma arma adicional não pode tomar o ID atual/antigo do principal,
  e evoluir ambos não cria quinta vaga nem altera passivas.

São, portanto, 22 testes de política aprovados. O modo legado permaneceu coberto
pelos 27 testes existentes de BuildState, sem reduzir seus limites esperados.

### Duas pendências explícitas da T019

Os casos abaixo continuam **falhando**, sem Ignore, exclusão de suíte ou alteração
das expectativas. Agora alcançam o comportamento real, em vez do SetUp ausente:

- `MaxedOutBuildHasAnExplicitSkipWithoutInventedRewardsOrAnUnclosableModal`:
  GenerateOffer ainda retorna null quando não há candidatos; o contrato exige
  uma oferta resolúvel por PULAR.
- `BanishedAndMaxLevelItemsDoNotReturnOnRerollOrLaterOffers`: filtragem, banimento
  e rerrolagem passam até a última oferta composta só por item banido/maximizado;
  nesse ponto ela também deveria permitir PULAR, mas recebe null.

Essa integração está explicitamente na T019 e já era distinguida na entrega T014.
Não foi corrigida nesta solicitação para não antecipar a próxima task. O retorno
2 do EditMode corresponde a esses dois casos, não a uma suíte integralmente verde.

SHA-256 dos XML locais, regeneráveis e não versionados:

- `TestResults/003/T018/before.xml`:
  `C33DC57D6BB2E7789E9D39300A38171F0B7DEBAD139BBD668D131133F53D04D5`.
- `TestResults/003/T018/full-edit.xml`:
  `EE43096B09374B904AD12FC619F1B36CF2AA97967CF94D1442AC33EF1552428A`.
- `TestResults/003/T018/full-play.xml`:
  `DA156C1FBAA8BC27F1C98AB162204B930B3FD8706C93AD0C84A2FC5A4BB59783`.

Checklist de requisitos 16/16, sem alteração de marcadores. Arquivo de extensões
ausente, sem hooks antes/depois da implementação. Somente T018 concluída;
próximo incremento T019, incluindo as duas pendências de oferta explicitadas.

## Limites

Não altera a regra de fôlego, aviso vermelho ou resolver manual da T017. Não
migra a composição inicial, não cria oferta vazia/PULAR, não implementa adapters
de save/load (T021), visual final (T020), nem aceite transversal Windows/Android
(T022). Sem novo player/build, aceite físico ou medição de desempenho nesta task
de política; regressões PlayMode não substituem esses aceites. Artefatos de teste
e logs são regeneráveis e ficam fora do Git.
