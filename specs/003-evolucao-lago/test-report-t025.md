# T025 — Autoria e bônus condicional das teias

31/12/2026. Base `4b956e3`, Unity **6000.4.3f1**. Escopo exclusivo T025;
referências: FR-006, US2, C3, ActorState/SpiderWebState e V02.

## Entrega e resultado

[SpiderWebOwnershipTests](../../Assets/QuackQuack/Tests/PlayMode/SpiderWebOwnershipTests.cs)
acrescenta **25 contratos PlayMode Editor**: **11 aprovados e 14 falhas previstas
para T028**. Não há alteração no jogo de produção. Os testes não exigem um tipo
futuro por reflexão nem param na ausência de SpiderWebState: executam casts,
campos, reuso e deslocamento pelo scheduler real.

| Grupo | Casos | Aprovados | T028_PENDING |
|---|---:|---:|---:|
| Autoria/lease/raio/duração e aviso cancelado | 2 | 2 | 0 |
| Dentro, borda exata e fora do raio | 3 | 1 | 2 |
| Entrar/sair/reentrar | 1 | 0 | 1 |
| Dona versus outra espécie/aranha, dois autores, campo distante e morte de outro autor | 5 | 1 | 4 |
| Uma/duas/três teias próprias sobrepostas: exatamente 2× | 3 | 0 | 3 |
| Expiração seletiva/última e reset do efeito devolvido ao pool | 2 | 1 | 1 |
| Mesmo efeito pooled com nova dona | 1 | 0 | 1 |
| Morte/despawn da dona e reuso imediato da aranha | 2 | 2 | 0 |
| Nova lease usa apenas sua teia nova em outra posição | 1 | 0 | 1 |
| Pausa/retomada com a mesma autoria | 1 | 0 | 1 |
| Lentidão existente do Pato, uma/duas teias e saída | 2 | 2 | 0 |
| Disable do scheduler e fim da partida | 2 | 2 | 0 |
| **Total novo** | **25** | **11** | **14** |

As 14 falhas são cenários parametrizados/compostos da funcionalidade ainda
ausente, não 14 defeitos independentes corrigidos nesta task. São asserções
reais, sem Ignore, Inconclusive ou inversão do resultado esperado. As etapas
de preparação e observação desses casos executaram; por exemplo, o caso de
pausa confirma o congelamento antes de falhar na exigência de 2× após retomar.

## Composição da fixture

Usa PlayerController inicializado com Pato autorado/input neutro, RunState,
SpawnDirector, EnemyUpdateScheduler, pools, prefabs de Aranha/Formiga e
EnemyAreaEffect reais. O scheduler avança explicitamente, com SyncTransforms,
em uma arena vazia isolada. Não carrega a partida completa nem comprova o
PlayerLoop/plataformas; é integração controlada entre os componentes reais.

Definições de inimigos são cópias em memória: capacidade do pool reduzida a
três por espécie. Para teias sobrepostas da mesma dona, somente na cópia a
duração é ampliada a 12 s, permitindo casts separados pelo AttackInterval
autorado. Velocidade, alcance, aviso, slow, raio e dano continuam os autorados.
Isso não aprova 12 s como balanceamento do jogo nem grava ScriptableObjects.

Teias são produzidas por avisos/lançamentos reais, não pela construção de um
resolver falso ou escrita em flags internas de bônus. A fixture confere que
os campos pedidos realmente existem e pertencem à lease correta. Campos de
outros pools são excluídos das consultas.

O WebCaster para intencionalmente enquanto avisa ou está na distância preferida.
Por isso a medição reposiciona a criatura além do alcance de ataque, sem terreno
ou contato bloqueando, e mede deslocamento / (0,02 s × MoveSpeed autorado).
Deslocar a dona não move o campo já lançado. O critério exige 2× somente quando
o centro do Pato está no raio real de ao menos uma teia própria ativa; a borda
é inclusiva, preservando a convenção já usada pela lentidão. Outros autores,
outras espécies, raio+0,001 e leases antigas devem manter 1×.

No código atual, a velocidade observada é aproximadamente **1,000007×** tanto
dentro quanto fora. Isso explica os 14 casos vermelhos: não é a imobilidade de
preparação de ataque nem uma API ausente na fixture. A tolerância da medição é
0,002; 4×/8× também falharão nos testes após implementar o bônus.

O caso de lentidão usa FixedUpdate real do Pato e confere velocidade base em
terra × 0,65, sem elevar o slow ao quadrado na sobreposição. Os testes positivos
de reset/lease não significam que o bônus novo já funciona; somente preservam
comportamentos de base necessários à implementação da T028.

## Validação

Reutilizada a única cópia `Builds/Validation003`; sem nova build jogável,
alteração de runtime, prefab, cena, Packages ou configurações de produção.
`.meta` gerado pelo Unity e preservado. Comparação SHA-256 de **2.695 arquivos**
de Assets/Packages/ProjectSettings, incluindo os novos: **zero diferenças**
entre fonte e cópia final. SHA-256 do teste:
`D2C708164F8A3F0AC17CF02702AA39D2E10216DAFDF70A43997E73F0509BBF18`.

Primeira tentativa não compilou porque Assert.Multiple não existe no NUnit
desta instalação. A fixture foi adaptada para comparar sequências de medições
com tolerância; nenhuma versão de pacote foi alterada. Esse erro de preparação
não é tratado como evidência de defeito do produto.

Rodada dirigida compilada: **25 casos, 11 aprovados, 14 T028_PENDING**.
Rodada final conjunta: **283 casos, 177 aprovados, 106 falhas previstas,
zero ignorados e zero falhas inesperadas/erros de fixture**.

| Fixture | Aprovados | Falhas previstas |
|---|---:|---:|
| SpiderWebOwnershipTests | 11 | 14 T028 |
| ActorReadabilityTests | 70 | 92 T026 |
| AntSustainedContactTests | 23 | 0 |
| EnemyUpdateSchedulerTests | 30 | 0 |
| PickupRewardFlowTests | 35 | 0 |
| CartoonActorVisualTests | 4 | 0 |
| CombatArtTests | 4 | 0 |

O processo retorna **2** por asserções pendentes conhecidas. Não é uma suíte
totalmente verde. Reprodução: Editor em lote, `-runTests -testPlatform PlayMode
-testFilter QuackQuack.Tests.PlayMode.SpiderWebOwnershipTests`; acrescentar os
outros nomes acima separados por ponto e vírgula para a rodada conjunta.
Logs em `Logs/003/T025/`, XMLs em `TestResults/003/T025/`, rodada final
`webs-and-regressions`; artefatos regeneráveis fora do Git. Sem hooks registrados.

T028 implementará estado/autoria e bônus condicional. T029 tratará arte
reconhecível e T030 ampliará os testes para snapshot/religações por EntityId;
esses trabalhos não foram antecipados. Nenhum aceite visual, físico, Android,
IL2CPP ou de desempenho é inferido destes testes. 8BitDo/S23 continua adiado.
