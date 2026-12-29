# T013 — Contratos da sequência do ataque principal

29/12/2026, base `ccd6daf`, Unity **6000.4.3f1**, escopo exclusivo T013.
Referências: [D1](decisions.md), [FR-002/SC-002](spec.md),
[C1](contracts/gameplay-contracts.md), [modelo §1](data-model.md) e
[V01](validation-matrix.md).

## Entrega e escopo

[PrimaryAttackStateTests](../../Assets/QuackQuack/Tests/EditMode/PrimaryAttackStateTests.cs)
contém **42 casos EditMode** no assembly existente, sem novas dependências ou
alteração de asmdef. O tipo de produção PrimaryAttackState ainda não existe:
pertence à T017. A fixture usa reflexão apenas nessa fronteira, sem um substituto
que implemente sequência, bloqueio ou cooldown nos testes.

SetUp exige o tipo real antes de qualquer Assert.Throws. Sua ausência resulta em
asserção `T017_PENDING`, nunca em Ignore/Inconclusive, erro de compilação ou
aprovação indevida de teste de argumentos. A ponte de chamadas também verifica
construtor/membros e preserva as exceções originais do futuro tipo de produção.

| Grupo | Casos | Expectativa |
|---|---:|---|
| Construção | 9 | Contagem/lock/cooldown/tick iniciais; estado no assembly Core; limites positivos e limiar finito válido |
| Sequência e esgotamento | 7 | Três usos e uma cobrança por aceitação; quarto negado; esgotamento no primeiro/segundo uso; recuperação entre usos não zera sequência; novo ciclo e reserva vazia |
| Fronteira e tick | 12 | 74,99%/75%/75,01% em capacidades 80/100/200; reserva cheia/75% no tick de lock não libera; terceiro com 97% também bloqueia até observação posterior |
| Pausa e cooldown | 3 | Pausa não avança cooldown/tick nem libera; negação em cooldown não cobra/incrementa; cooldown concluído não substitui recuperação de Fôlego |
| Custo negado | 6 | Zero, negativo, acima da capacidade, NaN e infinitos recusados sem mudar recurso, contagem, lock ou cooldown |
| Capacidade/recomposição | 5 | Aumento sem refill usa novo limiar; redução/clamp não limpa lock no mesmo tick; troca da reserva efetiva preserva sequência; mudança antes do lock conserva um/dois usos |

## Superfície mínima para T017

Nomes fixam uma fronteira observável para a futura implementação, sem determinar
seus campos internos, integração com input, resolver de dano ou formato de save.
Tipo em `QuackQuack.Core.Combat.PrimaryAttackState`:

```csharp
PrimaryAttackState(int maximumUses, float recoveryThreshold);
int UsesInSequence { get; }
bool RecoveryLocked { get; }
double RemainingCooldown { get; }
long SimulationTick { get; }
bool TryUse(BreathSystem breath, float cost, double cooldownSeconds, long simulationTick);
void Advance(BreathSystem breath, double seconds, long simulationTick, bool isSimulating);
```

A política ensaiada é a aprovada: máximo 3 e limiar 0,75. Valores de custo/cooldown/
capacidade/recuperação das fixtures são entradas de ensaio, não balanceamento
aprovado. T016 continua responsável por autoria/revisão de dados coerentes com a
penalidade. O caso de custo 1, com 97% após terceiro uso, não autoriza esse custo no
produto nem reset no próprio tick de bloqueio; observa a liberação em tick posterior.

TryUse aceita uma tentativa já entregue pelo adapter, sem implementar borda de
input. O teste usa o BreathSystem real: reserva positiva pode pagar parcialmente
um custo válido e chegar a zero; custo acima da capacidade é recusado. Isso
preserva a semântica existente, sem inventar outra política de consumo na fixture.

Advance recebe segundos/tick de simulação e observa o Fôlego já recuperado pelo
seu produtor. Não regenera a reserva por conta própria, não chama TryUse e não
representa tempo de parede. Após recuperar 75% em tick posterior, libera e zera
contagem; a próxima tentativa aceita inicia em 1. Reconfiguração só muda a reserva
efetiva observada, sem recriar PrimaryAttackState para apagar sua sequência.

## Execução

- Cópia **nova** `Builds/003/T013/ValidationProject`, inicialmente apenas
  Assets/Packages/ProjectSettings, sem Library, saves ou helpers de tasks anteriores.
- Suíte completa EditMode do projeto: **1.145 casos**, sendo **1.103 anteriores
  aprovados e 42 novos falhando por T017_PENDING**. Zero falhas inesperadas,
  ignorados ou inconclusivos. Processo Unity terminou com código 2, esperado para
  a etapa vermelha, após compilar e executar a suíte.
- Os 42 falharam no guard de presença do tipo em SetUp. Os corpos dos contratos
  ainda precisam executar e passar contra a implementação real na T017; esta
  entrega não demonstra que o novo comportamento de combate já funciona.
- Meta gerado pelo Unity na cópia e copiado ao checkout: GUID
  `fff70bb8165bc7a4b934daf472e233d0`. Metas existentes preservados.
- Comparação de 2.665 arquivos de produto/configuração rastreados/novos entre
  checkout e cópia, incluindo a fixture/meta: **zero diferenças**.
- XML: `TestResults/003/T013/editmode.xml`; log/saída/manifesto:
  `Logs/003/T013`. Todos regeneráveis e ignorados pelo Git.
- SHA-256 do XML:
  `DC89840134C9017E2D091087C65EF94D5FC818CBA45CA3FDC24D31783C931140`.
- Checklist de requisitos 16/16, sem editar marcadores; arquivo de extensões
  ausente, sem hooks antes/depois da implementação.

## Limites e continuidade

Nenhum arquivo de produção, cena, asset de balanceamento, pacote ou configuração
foi alterado. Não houve build, teste PlayMode novo, aceite de entrada física,
Android, gameplay ou desempenho nesta task de contratos. O produto permanece na
revisão T012; seus aceites não são transferidos para a nova sequência.

T013 concluída como etapa de testes. T014/T015 continuam pendentes; T016 autorará
os dados e T017 implementará o estado/integrará os comandos para tornar estes
contratos verdes. O round-trip do principal/build permanece em T021. Não implementar
essas tasks apenas para eliminar os resultados vermelhos previstos da T013.
