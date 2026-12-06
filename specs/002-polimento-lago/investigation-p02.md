# T051/P02 — investigação e correções R2

Iniciada em 06/12/2026, por solicitação explícita de investigar a versão Android e
corrigir defeitos reproduzidos. Base do checkout: `54e1a17`; o APK R1 associado à
ficha é o runtime `d378efd`, identificado em [playtest-p02.md](playtest-p02.md).
Checkout inicialmente limpo. Escopo limitado às ocorrências de P02; T052/T053 não
iniciadas. Nenhum balanceamento, chance de cura, XP, raio/velocidade de coleta,
quantidade de cartas ou condição de vitória foi alterado.

**Hardware:** o usuário solicitou continuar sem aparelho. Reproduções executáveis
em PlayMode/Editor Unity **6000.4.3f1**, com regras, física e cena autoral comuns ao
Android. Isso não aprova entrada física, gameplay nem desempenho Android.
Reteste no aparelho de P02/S23 pendente; APK R2 compilado, identificado abaixo.

## Resultado por ocorrência

| Ocorrência | Evidência técnica | Resultado/limite |
|---|---|---|
| P02-01 — sensação de não terminar | Escolha aberta por avanço diagnóstico de 1.800 s não incrementou o relógio da simulação; após resolver, chefe solicitado uma vez aos 900 s simulados | Bug de cronograma/encerramento não reproduzido. 15 minutos inicia o chefe; vitória depende de derrotá-lo. Tempo real inclui escolhas/pausas e luta; falta relógio final da sessão P02 |
| P02-02 — Quack garante segurança | 300 leituras de touch mantido não geraram bordas extras; soltar/pressionar gerou nova ação | Auto-fire por manutenção do toque não reproduzido no teste. Dificuldade percebida continua válida para revisão; não mudar dano/custo/cura por suposição |
| P02-03 — para muito | Relógio suspenso em ChoosingUpgrade e retomada válidos; suíte cobre escolhas e fases | Pausas de melhoria são regra atual. Sem dados para distinguir percepção de ritmo de congelamento no aparelho; não implementar coleta remota sugerida nem remover escolhas |
| P02-04 — bolinhas bloqueiam inimigos | 40 triggers XP não impediram perseguição no teste original; teste final usa 40 instâncias do prefab autoral | Bloqueio físico por XP não reproduzido nessa condição. Não determina qual objeto P02 chamou de bolinha nem exclui falha específica do aparelho |
| P02-05 — inimigos presos em cantos | Spawn dentro de pedra na LakeRun; perseguição reta bloqueada apesar de rota livre; aranha segurando posição sem linha de visão | Três defeitos reproduzidos e corrigidos no runtime compartilhado; reteste Android real pendente |

## Reproduções antes da correção

1. **Spawn sem teste de terreno:** `SpawnDirector.TryPosition` considerava região,
   distância e exclusão da câmera, mas não o corpo nem o terreno sólido. Três casos
   falharam: região coberta por parede e centro livre com corpo escalado sobrepondo
   borda. Repetição na **LakeRun autoral** encontrou Formiga em `(5,21; -3,02)`
   sobreposta à `South rock`, distância assinada **−0,991911**. Não é hipótese
   baseada apenas no relato nem alteração de colisão para tornar o teste vermelho.
2. **Perseguição presa:** com pedra entre inimigo e jogador, depois de 300 passos
   de 0,02 s o inimigo continuava em x **1,60070753**, embora houvesse caminho ao
   redor. A repetição vermelha usa a tolerância real de contato do Physics2D;
   não confunde aproximadamente 0,01 de skin com atravessar uma parede.
3. **Aranha sem linha de visão:** a condição de manter distância preferida ignorava
   obstrução. Durante seis segundos de teste ficou exatamente na posição inicial
   e não pôde sinalizar ataque válido, apesar de existir rota ao redor da pedra.

| Execução local | Resultado | Uso |
|---|---|---|
| `red.xml` | 1/6 passou; 5 falharam | Spawn e primeiro diagnóstico de percurso; asserção de skin inicialmente estrita |
| `red-scene.xml` | 3/9 passaram; 6 falharam | Confirmação de spawn na cena autoral; XP/touch/relógio passaram |
| `red-pursuit.xml` | 0/2 passaram | Confirmação de bloqueio permanente após corrigir a tolerância da asserção |
| `red-webcaster.xml` | 0/1 passou | Aranha imóvel atrás de pedra |
| `green-r4.xml` | 15/15 passaram | Marco intermediário de spawn/percurso/controles, antes da cobertura final |
| `full-playmode.xml` | 648/648 passaram | Primeiro conjunto completo; ainda sem correção da aranha |
| `full-playmode-final.xml` | **649/649 passaram**, zero falhas/ignorados | Conjunto final, incluindo as 19 regressões novas |
| `full-editmode-final.xml` | **725/725 passaram**, zero falhas/ignorados | Regras, dados e contratos do projeto |

XML em `TestResults/T051/P02`; logs homônimos em `Logs/Polimento002/T051/P02`.
Sem testes de pacotes upstream indevidamente contados como testes do projeto.
As falhas vermelhas/intermediárias não entram como aceite final.

## Correções e salvaguardas

- `SpawnDirector` pré-calcula raio envolvente do collider autoral, escala e offset;
  rejeita candidatos sobre terreno sólido da camada 8 antes de adquirir inimigo.
  Usa consulta sem alocação, buffer pré-alocado, número de tentativas/budget já
  autorados, e preserva prioridade, expiração, pools e RNG determinístico. Área
  indisponível reduz/rejeita spawn conforme contrato existente; não desloca o inimigo
  para lugar arbitrário nem o cria fora do pool. Triggers não impedem o nascimento.
- Perseguição normal ganha um passo tangencial limitado pela distância restante,
  escolhendo lado pelo alvo relativo ao obstáculo para evitar oscilar em ataque
  frontal. Não é pathfinding geral nem garantia de resolver labirintos arbitrários.
  Empurrão/interrupção do Quack e investida sinalizada continuam sem desvio autônomo.
- Uma consulta próxima adicional e limitada valida o corpo após o sweep: o motor
  pode omitir um contato rasante no canto dentro da tolerância. Projeção corrige
  somente skin pequena; não teleporta um corpo profundamente enterrado. Buffer cheio
  cancela esse deslocamento de forma conservadora. Camadas de jogador e terreno,
  triggers de XP e contatos físicos continuam separados.
- Aranha mantém sua distância preferida apenas com linha de visão; quando uma
  pedra obstrui, pode reposicionar antes do ataque já sinalizado existente.
- Regressões cobrem quatro direções com obstáculo alinhado/deslocado, corpo escalado
  no spawn, triggers, XP autoral, Knockback, investida, cena real, Quack mantido e
  relógio das melhorias. A suíte também preserva os casos anteriores de pressão,
  contato com jogador, dano, aura, bumerangue, pooling e retorno de menus.

Tentativas de contorno anteriores tiveram penetração residual/oscilações e foram
rejeitadas antes da versão final. Uma sonda temporária, **somente na cópia isolada**,
registrou posição física, Transform, bounds e separação; não foi adicionada ao
produto. Normal/separação foram conferidas nos dados da sonda e na documentação
[ColliderDistance2D da Unity](https://docs.unity3d.com/ja/6000.0/ScriptReference/ColliderDistance2D.html).
Não relaxar colisões/tolerâncias para fazer a correção passar.

## Builds, carga e retestes

Cópia isolada: `Builds/T051/P02InvestigationProject`, criada de Assets/Packages/
ProjectSettings sem modificar as cenas/assets do checkout. Builds normais usam o
pipeline existente; helpers Editor e diagnóstico ficam na cópia ignorada.

R1 de 11/11 permanece preservada. R2 tem versão 1.0.1/code 2 no mesmo pacote de
playtest, permitindo atualização sem apagar progresso; isso não torna comparáveis
condições de save desconhecidas. Não substituir silenciosamente pacotes congelados
nem atribuir os relatos R1 aos resultados da correção R2. A rodada T051 continua
parcial e precisa de retestes identificados e demais participantes.

### Android R2

- Build normal IL2CPP ARM64, sem laboratório, seed/conteúdo autorais preservados.
- APK: `Builds/T051/P02InvestigationProject/Builds/P02-R2/Android/QuackQuack-T051-P02-R2.apk`.
- Pacote `com.cemggames.quackquack.playtest002`, versão `1.0.1`, code `2`;
  mínimo SDK 25 e target 36, conferidos com `aapt dump badging`.
- SHA-256: `b24aa0e83a21385241df6b211126113f01686ea8814bcc638e42bdae6aaaaf83`.
- Build GUID: `fb118916637d4c8f99e194df01792ea6`.
- Assinatura verificada por `apksigner`; certificado público SHA-256
  `ad9e70148198b1f2248a169895755f49b40f10e0de582008e071cc2aa11ec04c`,
  igual ao APK R1. Compilação terminou com exit 0; isso não substitui instalação/
  execução física. Não foi instalado nem distribuído como aceite de participante.

### Windows — carga diagnóstica

Build diagnóstico Windows IL2CPP/Development concluído com exit 0 e runtime igual
ao checkout (hashes dos dois scripts conferidos). Cópia isolada somente recebeu
catálogo/cena diagnósticos após gerar o APK normal; não distribuir esse diagnóstico
como jogo normal. Captura renderizada `stress60`, 1280×720, D3D12, Ryzen 7 5800X3D /
RTX 4070 Ti, 65,01 s simulados / 65,12 s reais, sem compilador Unity concorrente.
GUID `0c1f1365b6ac401ba751ec557ca183f2`; `VisualOnly=false`, 3.903 amostras,
zero sobrescritas, **duas perdas de foco**. Não é comparação A/B com carga idêntica.

| Janela simulada / alvo | Ativos mín–máx | FPS | p95 / p99 de frame (ms) | Scheduler p95 (ms) | GPU p95 (ms) | Unity máximo (MiB) |
|---|---|---|---|---|---|---|
| 5,2–34,8 s / 200 | 173–200 | 60,00 | 16,669 / 16,679 | 1,091 | 0,150 | 355,46 |
| 35,2–64,8 s / 400 | 297–400 | 60,00 | 16,668 / 16,683 | 2,420 | 0,214 | 356,57 |

Zero frames acima de 25 ms nas duas janelas. Memória máxima de todas as amostras
também 356,57 MiB, abaixo da referência provisória de 400 MiB do contador Unity;
não é RAM total do processo. Main Thread p95 16,667/16,668 ms inclui espera pelo
limitador. GC não zero: 671/871 frames positivos, 1.181.182/512.752 bytes totais,
pico por frame 361.412/165.224 bytes; produtor, mortes, feedback e instrumentação
estão inclusos, sem atribuir alocação a um subsistema sem stacks.

4.129 recompensas materializadas, zero pendentes ou não resolvidas ao terminar,
2.444 apresentadas por batching; espera máxima observada 16,883 ms, pendente mais
antiga 0 ms. Não foram encontradas exceções/assertions no log dessa captura.
O encerramento nativo emite `PlayerConnection::Cleanup ... MemoryLeaks` com
1.732.447 bytes por labels; registrar esse diagnóstico sem afirmar ausência
absoluta de vazamentos ou atribuí-lo às correções por inferência.

CSV/JSON, contexto por frame, objetos/tipos/memória e log em
`Logs/Polimento002/T051/P02/windows-stress60-r2*`; resumo calculado em
`windows-stress60-r2.csv.summary.json`. Artefatos regeneráveis ficam ignorados.
Captura curta não substitui sessão longa, teste jogável ou perfil Android.
Não declarar meta Android atendida sem aparelho nem encerrar hardware pendente
da T049/T050. T051 continua aberta para participantes/cobertura/retestes.
