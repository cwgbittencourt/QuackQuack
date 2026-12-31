# T024 — Reprodução de contato sustentado da Formiga

31/12/2026. Base `f64b2b4`, Unity **6000.4.3f1**. Escopo exclusivo T024;
referências: FR-005, US2/C3, V02 e [caso T002](state-inventory.md#5-caso-coletado-contato-periódico-da-formiga).

## Resultado

**A falha de dano único não foi reproduzida nos cenários executados.**
[AntSustainedContactTests](../../Assets/QuackQuack/Tests/PlayMode/AntSustainedContactTests.cs)
acrescenta **23 testes PlayMode Editor, todos aprovados**, usando a composição
real da partida. Isso não invalida o relato original, não declara defeito
corrigido e não autoriza mudar dano, alcance, AttackInterval ou invulnerabilidade.
A análise/correção condicional da T027 e o aceite jogável da T031 continuam pendentes.

| Grupo | Casos | Resultado |
|---|---:|---|
| Contato físico por 10 s em oito direções | 8 | Três danos de 4 em cada direção |
| Contato por seis pulsos, sem reentrada | 1 | Dano continua pelos intervalos |
| Passos de física 0,01 / 0,02 / 1/30 s | 3 | Cadência autorada preservada com tolerância de discretização |
| Invulnerabilidade inicial e cobrindo pulso posterior | 2 | Negação válida; contatos posteriores voltam a causar dano |
| Duas Formigas simultâneas e segunda após saída da primeira | 2 | Invulnerabilidade compartilhada; segunda não fica desativada |
| Afastar/retornar antes e depois do prazo de contato | 2 | Sem pulso antecipado ou fora de alcance; retorno elegível |
| Mesmo objeto pooled, nova lease antes de limpar o slot antigo | 1 | Não herda NextContact; lease antiga rejeitada |
| Pausa/retomada | 1 | Relógio e dano congelados, sem pulso extra ao retomar |
| Collider adicional na mesma Formiga | 1 | Sem multiplicar dano por collider/frame |
| Quack real, empurrão/interrupção e retorno | 1 | Inimigo sobrevive e contato continua após os efeitos |
| PlayerLoop nativo, sem chamadas manuais aos produtores | 1 | Três pulsos aceitos com cadência do scheduler |
| **Total T024** | **23** | **23 aprovados, zero falhas/ignorados** |

## Fixture e limites

Cada caso carrega `RunBootstrap` → `LakeRun`, espera o diretor/build reais,
usa o Pato dinâmico, Formiga/prefab autorados e binding de combate com
multiplicadores 1. Save de progresso é desviado para um diretório diagnóstico
único em `Logs/003/T024/session-*` da cópia, fora do Git. Input é substituído
por entrada neutra para não depender do controle físico conectado.

Após startup, o diretor automático é interrompido e as leases iniciais são
liberadas sem derrotas, mantendo apenas as Formigas preparadas pelo SpawnDirector
real. O runner de armas é desativado para não matar os alvos. Não são alterados
ScriptableObjects, colliders autorados, filtros de jogador/terreno ou código
de dano. O caso de collider adicional adiciona e remove somente seu objeto de teste.

O modo controlado assume temporariamente `Physics2D.simulationMode=Script`;
por passo avança Run → FixedUpdate real do Pato → scheduler → Physics2D.Simulate
→ SyncTransforms, como a T002. Posicionamentos de preparação/afastamento são
explícitos, não representam comandos físicos do jogador. Compara HP e eventos
de dano aceitos, cadência, lease, saúde do inimigo e contato real entre shapes.
Nos dois casos de invulnerabilidade, uma chamada explícita à API PlayerState
simula um dano concorrente de 1; não é usada para produzir os pulsos da Formiga.

O caso nativo reativa o FixedUpdate automático do scheduler e a física normal,
deixando GameBootstrap avançar o relógio pelo Update. Não chama Step nem o
resolver de dano manualmente durante a observação. Spawning/armas continuam
isolados; esse caso também é um ensaio Editor, não o player normal sem diagnóstico.
Teardown restaura modo de física, fixedDeltaTime e provedor de save; destrói
apenas a sessão de teste e descarrega sua cena. Nenhuma exclusão de arquivos
históricos/caches ou alteração de input do usuário é realizada pela fixture.

## Observações da rodada final

- Oito direções: dano em **1,120 / 4,140 / 7,160 s**, HP **100 → 88**;
  intervalos de **3,020 s** com passo float 0,02. Geometria 0,42/0,4, menor
  separação aproximadamente -0,009, dentro da tolerância física observada na T002.
- Dados autorados preservados: ContactDamage **4**, AttackInterval **3 s**,
  invulnerabilidade do Pato **0,7 s**.
- Invulnerabilidade cobrindo um pulso: danos da Formiga em **0,020 / 6,060 s**;
  a ausência em torno de 3,04 s é uma negação válida, não perda permanente.
- Segunda Formiga após a primeira sair: dano volta em **3,280 s** pela segunda.
- Reuso imediato: mesma instância, lease nova, danos em **0,020 / 0,860 / 3,880 s**;
  o primeiro intervalo curto é entre criaturas/leases distintas, após a imunidade.
- Afastamento além do prazo: sem dano afastado; retorno causa pulso em **3,260 s**.
- PlayerLoop nativo: danos em aproximadamente **0 / 3,017 / 6,033 s**, HP 88.
  O relógio de Update e os ticks de FixedUpdate têm discretizações distintas;
  a asserção nativa verifica também a distância entre ticks do scheduler.

Os cenários não incluem toda pressão em pedras/margens, chefes simultâneos,
classes Android, slow/perks ou percepção visual da barra. Não são aceite físico,
gráfico, de dificuldade ou de desempenho. Retestes Android/participantes e
8BitDo/S23 permanecem nas pendências anteriores.

## Validação e proveniência

Reutilizada **uma única cópia** `Builds/Validation003`, sem helpers T022 e sem
nova build jogável. O Unity gerou o `.meta`, copiado sem modificar seu GUID.
Comparação SHA-256 de **2.693 arquivos** de Assets/Packages/ProjectSettings,
incluindo os novos, encontrou **zero diferenças** entre fonte e cópia final.
SHA-256 do teste: `7E19364E597185B7FA0329DE02960F5E0A2E93F776381988B1653AEAFB1D68EE`.

Primeira execução dirigida: **22/22**, saída 0. Após reforçar o reuso imediato
e acrescentar afastamento além do prazo, rodada final conjunta:
**258 casos: 166 aprovados, 92 falhas conhecidas T026, zero ignorados**.

| Fixture | Aprovados | Falhas |
|---|---:|---:|
| AntSustainedContactTests | 23 | 0 |
| ActorReadabilityTests (T023) | 70 | 92 previstas |
| EnemyUpdateSchedulerTests | 30 | 0 |
| PickupRewardFlowTests | 35 | 0 |
| CartoonActorVisualTests | 4 | 0 |
| CombatArtTests | 4 | 0 |

Sem falhas novas, erros de compilação/preparação ou casos ignorados nesta task.
A saída 2 da rodada conjunta corresponde às 92 asserções T026_PENDING da T023;
não representa uma suíte totalmente verde nem falha de contato da Formiga.

Reprodução: Unity em lote, `-runTests -testPlatform PlayMode -testFilter
QuackQuack.Tests.PlayMode.AntSustainedContactTests`; acrescentar os outros cinco
nomes de fixture separados por ponto e vírgula para a rodada conjunta.
Logs locais em `Logs/003/T024/`; XMLs em `TestResults/003/T024/`, rodada final
`contact-and-regressions`. Artefatos regeneráveis não versionados. Sem hooks
registrados. Apenas teste, `.meta` e documentação entram no commit.
