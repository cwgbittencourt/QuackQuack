# T014 — Contratos de slots, principal reservado e ofertas

29/12/2026, base `778900b`, Unity **6000.4.3f1**, escopo exclusivo T014.
Referências: [FR-003/SC-001](spec.md), [C2](contracts/gameplay-contracts.md),
[modelo §2](data-model.md), [D4](decisions.md) e [V01/V08](validation-matrix.md).

## Entrega

[BuildSlotPolicyTests](../../Assets/QuackQuack/Tests/EditMode/BuildSlotPolicyTests.cs)
adiciona **32 casos EditMode** no assembly existente, sem dependências novas:

| Grupo | Casos | Contratos |
|---|---:|---|
| Política/build | 20 | Três adicionais + principal, seis passivas independentes, inicial apenas principal N1, ID explícito, argumentos inválidos, duplicatas, upgrades com slots cheios, evolução sem abrir vaga, papel de principal preservado, pré-requisitos e isolamento |
| Ofertas reais | 9 | Bumerangue adquirido por escolha, aquisições filtradas separadamente de upgrades/passivas, evolução elegível com slots cheios, origem/resultado não reaparecem, revalidação na confirmação, PULAR sem opções, banidos/maximizados e rerrolagem |
| Validação independente da fixture | 3 | Catálogo transitório válido com/sem evolução liga no UpgradeSystem real; referência inválida falha na preparação |

O BuildState atual ainda possui SlotLimit=6 compartilhado; não implementa a
composição com principal reservado da T018. A fixture exige esse contrato em
SetUp e falha por `T018_PENDING` antes das asserções de regras. Isso permite
compilar a etapa vermelha sem criar uma implementação substituta nos testes.

Os três testes independentes não passam por esse guard: criam e validam os
catálogos com WeaponDefinition/EvolutionDefinition e constroem o UpgradeSystem
real usando a composição já existente. Assim, dados inválidos de fixture não
ficam ocultos pela falta do novo construtor. Definições são ScriptableObjects
transitórios, configurados por SerializedObject e descartados com Dispose;
nenhum asset/cena de produção é gravado ou modificado.

## Fronteira de API para T018/T019

O plano define responsabilidades, mas não assinaturas. A fixture propõe esta
superfície mínima em `QuackQuack.Core.Progression.BuildState`:

```csharp
BuildState(string primaryWeaponId); // principal adquirido em N1; adicionais vazios
public const int AdditionalWeaponCapacity = 3;
public const int PassiveCapacity = 6;
string PrimaryWeaponId { get; }
```

Reflexão aparece apenas no novo construtor, constantes e propriedade; todas as
aquisições/upgrades/evoluções e ofertas usam as APIs de produção já existentes.
As exceções do construtor são desembrulhadas; argumentos inválidos aceitam
ArgumentException ou derivadas, sem transformar ausência de API em teste verde.

PrimaryWeaponId aponta para a forma equipada: ao evoluir o principal, passa ao
resultado; evoluir um adicional não altera o principal. Evolução troca origem
pelo resultado dentro dos quatro slots, sem liberar quinta arma ou reapresentar
origem/resultado como aquisição. Não há exigência de trocar indiscriminadamente
SlotLimit nos consumidores atuais; a migração pertence às T018/T019.

Para uma composição reservada válida sem melhorias elegíveis, o contrato de
oferta usa Choices vazio e TrySkip existente como ação explícita, resolvível
uma vez. A saída preserva inventário/histórico/recursos/XP e retoma a partida;
não fabrica um ID de melhoria, moeda ou XP. Catálogo inválido é recusado na
preparação. Essa convenção ainda exige integração T019; a T014 não altera o
comportamento legado de GenerateOffer nem sua interface.

## Execução

- Cópia nova `Builds/003/T014/ValidationProject`, inicialmente apenas
  Assets/Packages/ProjectSettings, sem Library, saves ou helpers anteriores.
- Primeira rodada: 1.177 casos, 1.106 aprovados e 71 falhas previstas. Ajuste final
  na asserção de argumentos inválidos para permitir subclasses de ArgumentException;
  suíte completa recompilada/reexecutada com o mesmo resultado.
- **Final: 1.177 casos; 1.106 aprovados; 71 falhas previstas; zero inesperadas,
  ignoradas ou inconclusivas.** São 1.103 testes anteriores aprovados, três novos
  de catálogo aprovados, 42 T017_PENDING preservados da T013 e 29 T018_PENDING.
- Os 29 contratos de política/oferta falham em SetUp pela ausência do construtor
  reservado. Seus corpos ainda precisam executar e passar contra a implementação
  real: política na T018 e integração de ofertas na T019. Não constituem aceite
  do novo comportamento em gameplay. Os três testes de catálogo executaram e passaram.
- Processo Unity: saída 2, esperada nessa etapa vermelha. Nenhuma falha de compilação
  da fixture foi usada como evidência de regra.
- Meta gerado pelo Unity na cópia e copiado ao checkout: GUID
  `ae053b2d7ba72a24fbae7e6ca812ec86`. Metas existentes preservados.
- Comparação de 2.667 arquivos de produto/configuração entre checkout e cópia,
  incluindo fixture/meta: zero diferenças.
- XML final: `TestResults/003/T014/final-editmode.xml`; logs/saídas/manifesto em
  `Logs/003/T014`, todos regeneráveis e ignorados pelo Git.
- SHA-256 do XML final:
  `7A89EB95C730378A4FDC439D35B1483A60B692886AEF65BADB1FC7750AA61556`.
- Checklist de requisitos 16/16 sem alterar marcadores; arquivo de extensões
  ausente, sem hooks antes/depois da implementação.

## Limites e continuidade

Somente testes, meta e documentação foram alterados. Não houve execução PlayMode,
build nova, aceite físico, Android, gameplay ou desempenho. Produção permanece
na T012; integração inicial da cena sem Bumerangue, UI, automático e persistência
não foram antecipados. Os números/IDs dos catálogos são dados de ensaio.

T014 concluída como entrega de testes. Próxima task T015. T017 continua responsável
pelas 42 pendências da T013; T018/T019 deverão comprovar os contratos desta fixture.
