# T017 — Estado e resolução manual do principal

29/12/2026, base `87d7da0`, Unity **6000.4.3f1**. Escopo exclusivo T017;
matriz [T016 e revisão T017](primary-attack-review.md). **T017 concluída após R3**:
o usuário corrigiu a intenção após jogar a primeira build; custo/limite iniciais
foram substituídos conforme D1.

## Implementação

- `PrimaryAttackState`: contador apenas diagnóstico, sem limite de três usos;
  bloqueio somente por esgotamento, cooldown por simulação e desbloqueio somente em tick posterior
  com pelo menos 75% da capacidade efetiva; recompôr atributos não recria estado.
- `PlayerController`: uma tentativa por borda já produzida pela entrada comum;
  orientação pelo último movimento válido, setor/alcance e linha de visão reais,
  dano/controle/reflexão apenas em alvos elegíveis. Sem dano circular somado.
  Usa custo fixo 40 e cooldown 0,3 s da política; cadência não herda o antigo intervalo
  do agendamento automático. Aplica uma vez passivas e relíquias previstas na matriz.
- `WeaponRunner`: identifica principal/evolução e os exclui dos slots automáticos;
  demais armas continuam automáticas. `UpgradeSystem.ResolvePlayerAttributes`
  usa capacidade e recuperação autoradas na política quando presente.
- `BreathSystem.TryConsumeWithOverdraft` mantém o custo inteiro do principal
  mesmo com reserva positiva insuficiente, preservando saldo negativo. Recuperação
  compensa o saldo antes de preencher a barra. O método legado TryConsume não muda.
  Schema aceita reserva negativa apenas com lock e contador acima de três;
  adapters de save/load reais continuam na T021.
- Buff de reserva cheia é fotografado antes do consumo, uma vez por onda.
  Multicolliders não duplicam efeitos. Até 512 identidades/2.048 contatos na consulta
  pré-alocada; saturação falha antes do gasto/publicação, sem aceitar onda parcial.
  Candidatos retêm a lease consultada para impedir dano em inimigo reciclado
  durante callbacks. Composições legadas sem política mantêm o resolver anterior.

## Testes e investigação

Execução numa cópia isolada em `Builds/003/T017/ValidationProject`, somente
Assets/Packages/ProjectSettings de origem, sem importar saves ou caches anteriores.
Os arquivos rastreados e o novo estado/meta foram comparados por SHA-256 antes
da suíte PlayMode; nenhuma divergência. Logs/XML/builds são regeneráveis e ignorados.

As linhas abaixo registram a primeira revisão, não o aceite da regra corrigida.

| Execução inicial R1 | Resultado |
|---|---|
| T013 — estado | 42/42 aprovados |
| T015 — integração, primeira rodada | 35/38; três falhas de fixture corrigidas abaixo |
| T015 — integração, reteste | 38/38 aprovados |
| Reutilização de inimigo, antes da correção | 1 falha reproduzida: nova lease recebeu 6 de dano, vida 8→2 |
| EditMode completo, cópia ressincronizada | 1.192 aprovados; 29 falhas T018_PENDING previstas, zero ignorados |
| PlayMode completo, primeira rodada | 758/759; somente expectativa circular antiga da arena de treino |
| PlayMode completo, após migração do teste de arena | 759/759 aprovados, zero ignorados, saída 0 |
| Player Windows IL2CPP | Compilação aprovada, saída 0 |
| Smoke físico Windows | Usuário rejeitou a regra de produto de três usos; substituída pela revisão abaixo |

As duas variantes do teste de dano procuravam uma única passiva Damage com
Single, apesar de Ninho e Óculos terem esse atributo. A fixture passou a escolher
ambas e conferir seu efeito combinado, sem reduzir expectativas. O caso no
PlayerLoop nativo esperava apenas frames renderizados, podendo terminar antes
de FixedUpdate: agora espera passos físicos reais e continua exigindo uma única
ativação/consumo após a borda e nenhuma repetição ao segurar.

Acrescentados casos de parede bloqueando dano/controle, excesso de identidades
sem cobrança parcial e reutilização real de pool entre consulta e resolução.
O último reproduziu dano indevido antes da retenção/verificação da lease.

O teste de arena de treino colocava o Pato abaixo do alvo e esperava o antigo
acerto circular. Com o principal frontal, esse alvo lateral corretamente não
recebia dano. A preparação agora coloca o Pato à esquerda do alvo, no setor da
orientação inicial à direita, preservando todas as verificações de dano, terreno,
pausa e concessão única da recompensa. Nenhum collider/cenário foi alterado.

As primeiras tentativas completas não são evidência de aprovação: houve saída
198 por licença, arquivos de execução inválidos após interrupção e uma cópia com
13 assets divergentes, produzindo 15 falhas de conteúdo. A licença voltou a ser
aceita após intervenção do usuário; os assets foram ressincronizados da origem
e o EditMode completo refeito, sem modificar conteúdo de produção ou testes
para contornar essas falhas. Só os 29 casos de slots da T018 continuam vermelhos.

SHA-256 dos resultados finais locais, sem versionar os XML:

- `TestResults/003/T017/full-edit-synced.xml`:
  `903A264BA3829DA8FF658F99917116BED544E2A38AA41F896CC8D53CC615E570`.
- `TestResults/003/T017/full-play-final.xml`:
  `F0374736A9C4818DB70733708E44A59D2DC976656AAEE74C447F9C7B62BC95A9`.

## Windows IL2CPP inicial R1 (superado)

Player x64 normal, `BuildOptions.None`, cenas RunBootstrap/LakeRun. Helper
somente Editor na cópia isolada, sem laboratório ou probe de runtime. Produto
`QuackQuack T017` para separar os dados locais deste smoke dos produtos anteriores.

- Executável: `Builds/003/T017/Windows/QuackQuack T017.exe`.
- GUID: `7c6ce506415241d6a81aee518c23f638`.
- SHA-256 de GameAssembly.dll:
  `6BEBF42C1C8D0192B5C93C7B38405F9F3E87472943D99CB3A3972CCB5025ECD0`.
- Log: `Logs/003/T017/windows-player.log`, sem exceção gerenciada na inicialização.

Roteiro enviado: movimento, Quack frontal, botão segurado sem repetição, três
bordas/esgotamento e bloqueio até 75%, pausa/retomada, melhoria e ausência de
ataque automático ao confirmar. O usuário informou que o comportamento não
correspondia à intenção: recuperação suficiente não deve penalizar o terceiro.
Esta build foi superada; não representa aceite final da T017.

## Revisão R2 — esgotamento, custo 40 e saldo negativo

O usuário esclareceu que três Quacks rápidos devem penalizar por esgotarem o
recurso, não pela quantidade. Escolheu explicitamente custo fixo 40, preservando
o ganho de capacidade do Pulmão. O quarto ataque é permitido enquanto houver
reserva positiva e cooldown concluído; bloqueia somente se o gasto esgotar.
Exemplos sem regeneração: 100→60→20→-20/bloqueio; 140→100→60→20→-20/bloqueio.
Se a recuperação mantiver o saldo positivo após terceiro/quarto, não há bloqueio.

O asset foi atualizado/salvo pelo Unity, preservando GUID e referência no Pato.
O parâmetro maximumUses e o gatilho de três usos foram removidos. UsesInSequence
permanece observação diagnóstica não negativa; não limita os ataques. O envelope
agora mede recuperação após esgotamento e separa triplas que esgotam das que não
esgotam, sem considerar recuperação suficiente um bypass.

Envelope de 76.032 combinações: 19.888 triplas rápidas esgotam e 56.144 não esgotam.
Recuperação mínima de zero até 75% no catálogo: ~2,12585 s; saldo negativo acrescenta
seu tempo de reposição. Esse número é análise de dados, sem novo timer de bloqueio.

| Validação revisada R2 | Resultado |
|---|---|
| EditMode completo | 1.196 aprovados, 29 T018_PENDING previstos, zero ignorados |
| PlayMode completo | 761/761 aprovados, zero ignorados, saída 0 |
| Player Windows R2 IL2CPP | Compilação aprovada, saída 0; player normal sem laboratório |
| Reteste físico Windows R2 | Usuário: “está funcionando como esperado após a correção”; solicitou aviso vermelho adicional |

Os testes anteriores que exigiam lock com reserva positiva foram substituídos
pelos novos requisitos explícitos. Mantidas verificações de custo único, ticks,
pausa, 74,99%/75%, capacidade e recomposição. Acrescentados recuperação da dívida,
mais de três ataques espaçados, schema com saldo negativo e quarto ataque com
Pulmão terminando positivo/negativo. A interface usa a normalização existente
0..1, sem exibir preenchimento negativo.

SHA-256 EditMode R2 (`TestResults/003/T017/exhaustion-edit.xml`):
`2954B102ACE30B2B5E6B5B4F2134DFFB2A6B6D0D77E7C3CE6DF728679B48CA23`.
SHA-256 PlayMode R2 (`TestResults/003/T017/exhaustion-play.xml`):
`F41A9C39C7261A977C0AE4985D0F450B492C3EF41C56F9CDFDAFC79E5D6C3458`.

Player R2 aprovado na regra de esgotamento: `Builds/003/T017/WindowsR2/QuackQuack T017 R2.exe`.
GUID `0552c35bfc6a42b582f64630d6841a7a`; SHA-256 GameAssembly.dll:
`20AB022D2B67FD6001BFBF97CA7499B2AFF8E2082C3C7989DA3074E91FA3BA2D`.
A cópia foi novamente conferida por SHA-256, sem divergências dos arquivos
rastreados e do estado/meta novos, antes da build. A janela R1 foi substituída
pela R2. Roteiro: mais de três ataques espaçados sem lock, esgotamento com rápidos,
recuperação até 75%, segurar sem repetir, movimento, pausa e confirmação de melhoria.

## Complemento R3 — aviso de tentativa durante o bloqueio

Após aprovar o comportamento R2, o usuário pediu que a barra de Fôlego piscasse
em vermelho em cada tentativa de Quack antes de a penalidade acabar. Complemento
autorizado dentro da T017, sem antecipar os arcos e o restante da T020.

PlayerController emite sinal de apresentação apenas quando uma nova tentativa
alcança o resolver bloqueado. Não cobra recurso, não incrementa contador/onda,
nem emite ataque. Cooldown comum e comandos descartados em menus/pausa/captura
não disparam esse sinal. Botão segurado continua gerando só uma borda.
GameplayHudComposition liga/desliga a assinatura com o HUD. GameplayHud tinge
barra, trilho e ícone de vermelho e retorna suavemente à cor normal em 0,28 s,
usando tempo não escalado somente para a apresentação. O trilho torna o aviso
visível mesmo quando o preenchimento está vazio por saldo negativo. Nenhum novo
objeto por tentativa, animação recorrente ou alteração do fillAmount/regra.

R2 aprovado não substitui a conferência visual do complemento R3. Suíte
direcionada R3: **76/76 PlayMode aprovados**, cobrindo PrimaryAttackIntegrationTests,
GameplayHudTests e GameplayHudCompositionRuntimeTests. Inclui três casos novos:
teclado/controle segurado versus novas bordas durante lock, sem gasto/onda, e
composição real que colore o trilho vazio, restaura cores, não cria objetos por
tentativa e remove a assinatura ao desvincular. A suíte completa R2 anterior
continua registrada separadamente; os 76 casos são reteste direcionado, não
uma segunda suíte completa de 761.

XML local `TestResults/003/T017/denial-hud.xml`, SHA-256:
`6AA85EEB696E35B186D7BACD8251B8E17ADD2D653D196C78FCCCC9694490D54C`.
Build R3 IL2CPP aprovada, saída 0, sem probe/laboratório:
`Builds/003/T017/WindowsR3/QuackQuack T017 R3.exe`.
GUID `53ffc6fa86d54cfa8327571faba13f8d`; SHA-256 GameAssembly.dll:
`7084B6D2C20ECA4B3F931591B984EB39BDE76E48002A5B13974923AE6D3A5031`.
Conferência da cópia por SHA-256 sem divergências antes da build. No roteiro visual
da R3 — aviso vermelho com barra vazia, repetição só por nova pressão, retorno das
cores e ataque normal após 75% — o usuário confirmou **“funciona corretamente”**.
R2 já havia sido aprovada na regra: **“está funcionando como esperado após a
correção”**. A entrada física específica não foi informada; não atribuir esse
aceite a todas as famílias de controle. Log R3 sem exceções gerenciadas na
conferência final. Player vigente é o R3 acima, deixado disponível para revisão.

Checklist de requisitos 16/16, sem alterar marcadores. Extensões ausentes, sem
hooks antes/depois. Somente T017 encerrada; próxima task T018.

## Limites

Não altera slots/ofertas/composição inicial (T018/19), não entrega apresentação
final dos arcos/lock75% (T020), nem captura/restauração integral do novo estado
(T021). O efeito cosmético do Quack ainda é o legado; a área lógica já é frontal.
A partida normal ainda começa com Bumerangue até a T019. Android, N1/N5/evolução
jogáveis e aceite transversal de US1 pertencem à T022; os testes de integração
não substituem esses aceites nem comprovam desempenho.
