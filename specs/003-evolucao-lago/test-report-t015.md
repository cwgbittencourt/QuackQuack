# T015 — Integração do ataque principal manual

29/12/2026, base `8cb9325`, Unity **6000.4.3f1**, escopo exclusivo T015.
Referências: [C1](contracts/gameplay-contracts.md), [FR-001/002 e SC-002](spec.md),
[modelo §1](data-model.md), [inventário de efeitos](state-inventory.md) e
[V01/V06/B03/B04](validation-matrix.md).

## Entrega

[PrimaryAttackIntegrationTests](../../Assets/QuackQuack/Tests/PlayMode/PrimaryAttackIntegrationTests.cs)
contém **34 contratos PlayMode** do principal e **quatro testes independentes da
fixture**. Não há implementação substituta do ataque nem alteração de produção.

| Grupo | Casos finais | Contratos |
|---|---:|---|
| Comando | 8 | Teclado/controle/toque no comando comum; segurar Space/South nos adapters reais não repete; nova borda após soltar; um caso de PlayerLoop nativo; pausa/confirmação descartam comando pendente |
| Geometria | 8 | Frente/trás/laterais, dentro/fora do cone autorado, fora do alcance e última direção preservada ao parar |
| Identidade/densidade | 3 | Dois colliders por alvo e vários ticks não duplicam aplicação; 200/400 alvos com dois colliders recebem um acerto cada |
| Migração de efeitos | 9 | Dano N1/N5 com passiva/relíquia uma vez, sem somar dano circular antigo; empurrão/interrupção elegível só à frente; reflexão exige frente+leve+refletível |
| Agendamento | 3 | Principal/evolução não disparam automaticamente; excluir principal não desliga a Aura automática adicional |
| Evolução | 1 | Continua manual, conserva objeto de estado/contagem/cooldown, passiva e dano com relíquia |
| Recomposição | 2 | Pulmão/Amuleto recomputam sem refill/empilhamento; mudança de build não troca o estado bloqueado |

Os 34 casos exigem o tipo real PrimaryAttackState em SetUp. Sua ausência falha
com `T017_PENDING`, sem Ignore, Inconclusive, erro de compilação ou simulação do
resolver dentro da fixture. Nesta entrega, os corpos desses contratos ainda não
executaram: deverão passar contra as implementações das T016/T017/T020.

## Composição da fixture

O rig isolado instancia PlayerController, WeaponRunner, UpgradeSystem, RunState,
GameplayEventBus e pools reais. Usa uma cópia em memória do asset Pato e lê os
catálogos de armas/passivas/evoluções/relíquias atuais, sem gravá-los. A política
autorada pela T016 deverá ser vinculada pelo caminho de Initialize do personagem.

BuildState existente recebe somente o ID explícito `quack-frontal` na preparação
da fixture. Não usa o novo construtor reservado da T014: T017 precisa executar
estes testes antes da implementação de slots na T018. Limites de slots e composição
normal da cena continuam nas T018/T019; esse setup não comprova o início de partida.

Os receptores têm QuackTarget/colliders/Rigidbody2D reais. O backend de teste apenas
registra os valores recebidos de dano/controle e subtrai o dano da reserva de HP;
não decide alcance, elegibilidade, multiplicadores, deduplicação ou emissão. Não
substitui EnemyUpdateScheduler nem comprova dano/invulnerabilidade de miniboss.

Comandos comuns usam uma fila de teste que entrega uma borda e depois fica neutra.
Os casos de botão segurado usam UnifiedPlayerInput/Input System com teclado e
gamepad virtuais, não uma implementação própria de detecção de bordas. Dispositivos
originais/configuração de foco são restaurados no Dispose. Toque é ensaiado no
comando comum, não por um aparelho ou botão touch físico nesta task.

As verificações controladas chamam Update/FixedUpdate dos componentes reais e
WeaponRunner.Advance, sincronizando transforms para as queries 2D. Um contrato
UnityTest percorre o PlayerLoop real; ele também permanece vermelho até T017.
Eventos QuackActivated/BreathConsumed e sua correlação observam emissão/cobrança;
listas do receptor observam aplicações de efeitos, sem sintetizar esses eventos.

Os casos densos ensaiam 400/800 colliders, conforme B04, sem aceitar truncamento
silencioso ou colisores duplicados como acertos novos. Não validam todos os domínios
simultâneos do teto de 2.048 resultados, nem desempenho. O multiplicador cheio e os
parâmetros de controle/reflexão vêm dos dados atuais; dano/alcance efetivos vêm do
resolver de atributos real. Revisão/autoria da matriz e dos valores continua na
T016; a fixture não aprova novo balanceamento nem inspeção de arte/áudio da T020.

## Fronteira mínima para T017

Sem fixar campos privados ou um novo formato de save, os contratos usam:

```csharp
// PlayerController: estado vivo e custo autorado/resolvido, não cópias recriadas.
PrimaryAttackState PrimaryAttack { get; }
float PrimaryAttackCost { get; }
// WeaponRunner: papel manual explícito antes de Initialize; inclui sua evolução.
string PrimaryWeaponId { get; set; }
```

UsesInSequence/RecoveryLocked/RemainingCooldown usam o contrato puro da T013.
QuackReady deve refletir o cooldown/lock real. O rig usa as APIs existentes para
input, Initialize, ActivateQuack, ofertas, atributos, evolução e relíquias. Reflexão
fica na observação/vinculação das novas propriedades, sem reproduzir suas regras.

## Execução e evidências

- Cópia nova `Builds/003/T015/ValidationProject`, inicialmente apenas
  Assets/Packages/ProjectSettings, sem Library, saves ou helpers de tasks anteriores.
- **Suíte PlayMode completa inicial: 754 casos, 722 aprovados e 32 T017_PENDING**;
  são os 718 casos anteriores e quatro novos de apoio aprovados. Zero falhas
  inesperadas, ignoradas ou inconclusivas.
- Depois foram acrescentados os dois cenários densos e reforçados o comando
  pendente de confirmação e a consistência entre QuackReady e cooldown/lock.
- **Fixture final recompilada/reexecutada: 38 casos, quatro aprovados e 34
  T017_PENDING**, zero falhas inesperadas/ignorados/inconclusivos. Produção não mudou
  entre as rodadas; não foi repetida desnecessariamente a suíte anterior inteira.
- Os quatro testes verdes validam catálogo/evolução, controller legado com
  receptor e bordas reais de Space/South. Isso valida a preparação da fixture,
  não o novo principal. As 34 falhas finais ocorreram no guard de presença do tipo.
- Ambos os processos Unity terminaram com saída 2, esperada nessa etapa vermelha.
- Meta gerado pelo Unity na cópia e copiado ao checkout: GUID
  `42a48ddcafaae8c4bafbd92f54d0d821`; metas existentes preservados.
- Comparação de 2.669 arquivos de produto/configuração, incluindo fixture/meta,
  entre checkout e cópia final: zero diferenças.
- XMLs em `TestResults/003/T015`: `playmode.xml` e `final-primary.xml`. Logs,
  saídas e manifesto em `Logs/003/T015`. Todos regeneráveis e ignorados pelo Git.
- SHA-256 XML completo inicial:
  `44527A58CA47FEBE35655326EF7F93BC96F8FAD17128F0CEB8DF3B9DD3ECC2AA`.
- SHA-256 XML direcionado final:
  `4DB099B7617DF79D9666CBDC82ED4102BA35F0A2D92050C8F504CD0A35791E70`.
- Checklist de requisitos 16/16, sem editar marcadores; arquivo de extensões
  ausente, sem hooks antes/depois da implementação.

## Limites e continuidade

T015 concluída como entrega de testes. Não houve build, aceite físico/Android,
gameplay, visual ou desempenho novos. Produção permanece na T012. Os resultados
EditMode das T013/T014 continuam em seus relatórios; essa suíte não foi reexecutada
nem suas pendências ocultadas pela T015.

T016 exige autoria/revisão dos dados; T017 implementará estado/resolução e integração;
T020 completará apresentação/migração. T021 deverá estender a fixture com round-trip
de principal/build/ondas e entrada limpa. Save/load exato, integração de cena e
aceite Windows/Android permanecem nas tasks próprias. Próxima task: T016.
