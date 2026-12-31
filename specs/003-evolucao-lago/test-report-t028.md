# T028 — Bônus de velocidade por teia própria

31/12/2026. Base `6eb5b54`, Unity **6000.4.3f1**, escopo exclusivo T028.
Referências: FR-006, US2/C3 e [contratos da T025](test-report-t025.md).

## Comportamento implementado

A Aranha recebe **2× no deslocamento de perseguição** quando sua dona runtime
é válida e existe ao menos uma teia própria ativa contendo o centro do Pato.
Fora dessa condição usa **1×**. Duas ou três teias não somam/multiplicam bônus.
Outra Aranha e outra espécie não herdam o efeito.

- [SpiderWebState](../../Assets/QuackQuack/Gameplay/Enemies/SpiderWebState.cs)
  é uma leitura readonly do estado atual da área: autoria/lease de origem,
  posição, raio, aviso, idade, duração e tempo restante. Não cria outro relógio
  nem um buff acumulado. Deve ser obtida novamente para cada avaliação de tick.
- EnemyAreaEffect identifica o tipo WebCaster ao configurar o campo, expõe essa
  leitura e limpa a classificação no reset do pool. Avisos e campos de outras
  espécies não são teias elegíveis.
- A validade exige dona viva/pronta e ativa, mesma instância e lease de origem.
  Morte, despawn, componente desativado ou reuso da mesma instância não deixam
  um bônus armazenado na criatura seguinte.
- EnemyUpdateScheduler consulta o array limitado de efeitos existente e retorna
  2 no primeiro campo próprio válido, senão 1. O fator é aplicado uma única vez
  ao deslocamento calculado. Não há lista crescente de buffs nem mudança de RNG.
- O caminho antecipado de interrupção/knockback continua separado: empurrão do
  Quack não é dobrado. Cooldowns, cadência, dano e preparação de ataques não mudam.

O raio usa a mesma convenção geométrica já empregada pelas áreas: centro do
Pato e borda inclusiva. Idade/duração continuam em EnemyAreaEffect e só avançam
com simulação ativa; pausar não consome duração nem move a dona.

**Lentidão preservada:** o Pato mantém o slow autorado (0,65 na Aranha atual),
usando o efeito mais forte em sobreposição, sem multiplicá-lo. A área já
lançada mantém sua lentidão/duração mesmo se a dona morrer, como antes; o
bônus de velocidade deixa de ser elegível. Nenhum ScriptableObject foi alterado.

## Estado e fronteira de persistência

As referências e leases dessa leitura protegem o ciclo de vida **em execução**;
não são IDs persistentes e o tipo não é um DTO de save. A T030 continua responsável
por capturar/restaurar áreas e religações por EntityId, inclusive donos ausentes
e timers. A T028 não introduz um segundo estado de cooldown/velocidade que
precisaria ser serializado: a elegibilidade é derivada das áreas e da dona atuais.

## Validação

Os 25 contratos originais da T025 ficaram verdes, sem enfraquecer as asserções.
Quatro regressões foram adicionadas à mesma fixture:

1. Leitura usa o relógio existente e fica vazia após o reset do pool.
2. Aviso contém geometricamente o Pato, mas não concede bônus.
3. Desativar/reativar a dona resulta 2×/1×/2× sem buff residual.
4. Um empurrão de 4 unidades/s mantém deslocamento 0,08 em 0,02 s dentro da teia.

| Execução | Total | Aprovados | Falhas | Ignorados |
|---|---:|---:|---:|---:|
| Dirigida: teias + scheduler | 59 | 59 | 0 | 0 |
| EditMode completo | 1.237 | 1.237 | 0 | 0 |
| PlayMode completo | 1.021 | 1.021 | 0 | 0 |
| SpiderWebOwnershipTests (incluído no PlayMode) | 29 | 29 | 0 | 0 |
| AntSustainedContactTests (incluído no PlayMode) | 23 | 23 | 0 | 0 |
| ActorReadabilityTests (incluído no PlayMode) | 170 | 170 | 0 | 0 |

Todas as execuções retornaram **0**. As 14 falhas T028_PENDING anteriores foram
resolvidas; não houve falha de preparação, ignorado ou regressão na rodada final.
Os ensaios medem deslocamento real do scheduler fora da distância em que a
Aranha intencionalmente para para avisar/atacar, distinguindo velocidade de
imobilidade tática. Incluem bordas, entrada/saída/reentrada, autores distintos,
uma/duas/três teias, expiração seletiva/última, morte, reuso de efeito/aranha,
pausa e slow. As durações estendidas para sobreposição são apenas da fixture em
memória e não do conteúdo de produção.

## Proveniência e limites

Reutilizada a única cópia `Builds/Validation003`; nenhum novo projeto de
validação ou build jogável. `.meta` de SpiderWebState gerado pelo Unity e
preservado. Comparação SHA-256 de **2.697 arquivos** de Assets/Packages/
ProjectSettings, incluindo os dois arquivos novos, encontrou **zero diferenças**
entre fonte e cópia final. SHA-256 do novo estado:
`B854AE42A78A06B9EDF1051A218F4E255ACFAFE748E56213B56FC31E98061402`.

Reprodução: Unity em lote, `-runTests -testPlatform PlayMode`, filtro
`QuackQuack.Tests.PlayMode.SpiderWebOwnershipTests;QuackQuack.Tests.PlayMode.EnemyUpdateSchedulerTests`
para a rodada dirigida; `-testFilter QuackQuack.Tests` para as suítes completas,
alternando EditMode/PlayMode. Logs locais em `Logs/003/T028/` e XMLs em
`TestResults/003/T028/`: `webs`, `full-editmode` e `full-playmode`.
Artefatos regeneráveis fora do Git; sem hooks registrados.

Não foram alterados prefabs, cenas, arte, áudio, conteúdo autorado ou Packages.
A arte reconhecível continua na T029 e os adapters em T030. Aceite jogável,
Android, IL2CPP e perfil sob carga não são inferidos dos testes Editor; continuam
nos gates próprios, incluindo T031. 8BitDo/S23 permanece adiado.
