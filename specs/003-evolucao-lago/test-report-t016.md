# T016 — Política autorada e matriz de migração do principal

29/12/2026, base `587bb76`, Unity **6000.4.3f1**, escopo exclusivo T016.
Referências: [revisão aprovada](primary-attack-review.md), [decisões](decisions.md),
[inventário T002](state-inventory.md), [C1](contracts/gameplay-contracts.md) e
[modelo §1](data-model.md).

## Autoria e aprovação

O perfil e a matriz foram preparados e validados antes da decisão do usuário.
O asset candidato existia apenas na cópia isolada, sem vínculo ao personagem.
O usuário respondeu **“Aprovar perfil e matriz da revisão”** à proposta de custo 50,
capacidade 100, cooldown 0,3 s, recuperação 12/24, três usos/limiar 75%, dano frontal
3/5,4 e evolução 18, dobrados com reserva cheia sem somar o dano circular antigo.
Valores de alcance, setor e efeitos adicionais estão discriminados na revisão.

Somente depois dessa resposta foi chamado BindReviewedPolicy. A alteração do
Pato.asset é uma referência nova; PatoQuack.asset e definições existentes de
armas/passivas/relíquias permanecem inalterados. O consumo da política em combate
**não** foi antecipado: o resolver legado ainda usa custo 35; a T017 deve migrá-lo.

## Implementação

- [PrimaryAttackPolicyDefinition](../../Assets/QuackQuack/Content/Weapons/PrimaryAttackPolicyDefinition.cs):
  dados editáveis de custo/capacidade/cooldown/recuperação/controle, referências
  explícitas ao frontal/evolução e regras normativas de três usos/75%. Dano,
  alcance e cone vêm das definições de arma, sem adicionar a base circular.
- IsValid recusa referências inválidas, arma não frontal, números não finitos,
  custo fora da capacidade, recuperação inválida ou alteração silenciosa de D1.
  SupportsPenaltyEnvelope é validação de autoria; não impõe outro temporizador
  no estado, não resolve ataques nem publica eventos.
- [PrimaryAttackSetup](../../Assets/QuackQuack/Editor/PrimaryAttackSetup.cs):
  criação de candidato e vínculo revisado separados. CreateOrLoadCandidate preserva
  GUID/edições deliberadas, recusa sobrescrever outros tipos e não toca personagem
  ou cenas. BindReviewedPolicy revalida o envelope antes de salvar a referência.
- CharacterDefinition possui PrimaryAttackPolicy opcional. Composições legadas
  sem política continuam válidas; referência presente inválida não é ignorada.
- [Asset autorado](../../Assets/QuackQuack/Content/Weapons/PrimaryAttackPolicy.asset):
  criado/salvo pelo Unity e copiado com seu meta ao checkout. GUID
  `7dfc8acfdefe3764c9ef11609cd2d30b`; vínculo Pato preserva o meta original.
- [Matriz](primary-attack-review.md) cobre dano/controle/reflexão, geometria,
  colisão, seis passivas, categorias das dez relíquias, evolução, eventos e
  feedback, identificando fontes legadas que não devem ser somadas novamente.

## Envelope numérico

O analisador usa os assets atuais e todas as combinações de níveis 0–5 de Pulmão,
Amuleto e Pena, dois terrenos e 176 subconjuntos de até três das dez relíquias.
Outras passivas/atributos não modificam os termos deste orçamento de Fôlego.
São **76.032 combinações**, sem RNG ou execução de um principal substituto.

| Medida | Resultado |
|---|---:|
| Casos que neutralizam a espera adicional de referência | 0 |
| Capacidade máxima | 140 |
| Recuperação máxima | 35,279999/s |
| Cooldown mais lento | 0,300000 s |
| Menor recuperação até 75% após terceiro iniciado cheio | 0,425170 s |
| Menor recuperação adicional ao cooldown | 0,125170 s |

A verificação exige espera de recuperação maior que cooldown+um passo de
referência 0,02 s, sem acrescentar esse tempo como regra de runtime. A análise
considera até um terceiro uso iniciado cheio, cobrindo recuperação entre usos.
Custos 35/40/45 são estruturalmente válidos, mas falham nesse envelope; há testes
que distinguem validade local de conteúdo e aprovação do orçamento composto.
Esse resultado não prova sensação de combate, DPS, FPS ou equilíbrio de inimigos.
Mudanças nos dados/limites/modificadores exigem nova validação e revisão.

## Testes e arquivos gerados

[PrimaryAttackPolicyTests](../../Assets/QuackQuack/Tests/EditMode/PrimaryAttackPolicyTests.cs)
tem **44 casos aprovados**: defaults/referências, argumentos/valores não finitos,
D1 fixo, combinações/envelope inseguro, vínculo por cópia sem alterar legado,
asset revisado persistido, recusa de fallback inválido, GUID/idempotência,
preservação de edições e proteção contra sobrescrita de outro tipo de asset.
Assets temporários desses testes são criados/removidos com AssetDatabase na cópia.

| Rodada | Resultado |
|---|---|
| EditMode antes do vínculo | 1.219 casos; 1.148 aprovados, 71 pendências anteriores |
| PlayMode completo sem vínculo | 756 casos; 722 aprovados, 34 T017_PENDING anteriores |
| EditMode final após vínculo | **1.221 casos; 1.150 aprovados**, incluindo 44 novos; 42 T017_PENDING + 29 T018_PENDING anteriores |
| PlayMode direcionado após vínculo | **63/63 aprovados**, zero falhas/ignorados |

Nenhuma rodada teve falha inesperada ou teste ignorado/inconclusivo. EditMode
terminou com saída 2 pelas pendências previstas; geração/vínculo e PlayMode final
com saída 0. A rodada final inclui os dois testes persistência/vínculo acrescentados
após a revisão. PlayMode pós-vínculo cobre PlayerController, PassiveIntegration,
PrimaryIntegrationFixture, RunSceneFlow, RunDirectorFlow e AuthoredBuildCatalog.

Cópia nova `Builds/003/T016/ValidationProject`, inicialmente somente Assets/
Packages/ProjectSettings, sem Library/saves/helpers anteriores. Comparação final
de 2.677 arquivos rastreados/novos de produto/configuração: zero diferenças entre
checkout e cópia. Metas novos gerados pelo Unity, metas existentes preservados;
nenhum YAML de asset/cena foi escrito manualmente. Metadata NativeFormatImporter
permanece no formato emitido pelo Unity, incluindo campos vazios com espaços.

Evidências regeneráveis, ignoradas pelo Git:
`Logs/003/T016` e `TestResults/003/T016`; JSON `candidate-balance.json`, XMLs
`editmode-candidate.xml`, `playmode-unbound.xml`, `final-editmode.xml`,
`final-playmode.xml`, logs/saídas do gerador/vínculo e manifesto de fontes.

SHA-256:

- Asset: `429D120D283C6019A9A9442DB03CF531911A1D6F52E3F41AA212E2BE45ABB74A`.
- EditMode final: `31741B5990AFD81FDA2127B6C99E72679E48C0C052E17FE90EC4386DE0021F80`.
- PlayMode final: `2D5ACA0AC39BB4526F87D2710D981BEC9178C1D9193B32DEDDD6A6B8EA5F0C00`.

Checklist de requisitos 16/16 sem alterar marcadores; extensões ausentes, sem
hooks antes/depois. Nenhuma build, medição de desempenho, teste físico ou aceite
novo de Windows/Android foi realizado nessa entrega de dados. T016 concluída;
T017 implementará o novo combate. As demais tasks continuam pendentes.
