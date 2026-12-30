# T020 — Arcos do principal e recuperação no HUD

30/12/2026, base `6285e20`, Unity **6000.4.3f1**. Escopo exclusivo T020,
conforme a matriz de [revisão do principal](primary-attack-review.md).
**T020 concluída.** Funcionamento e desenho dos arcos aprovados pelo usuário;
indicador reduzido na R3 após o pedido de tamanho menor.

## Implementação

QuackActivated transporta direção, cone e sinal de reserva cheia capturados na
aceitação do ataque. O bridge usa esses dados e o alcance efetivo já resolvido;
não consulta uma direção futura, não multiplica novamente dano/alcance e não
publica outra onda. Eventos legados sem setor preservam o feedback circular de
compatibilidade. Impactos, reflexos e contornos críticos mantêm seus efeitos.

O principal manual usa três arcos abertos, nos raios 40%/70%/100% do alcance.
O arco externo e suas extremidades coincidem com alcance e abertura do setor;
não há linhas até a origem nem sprite em funil sobreposto. O ponto de emissão
fica fixo e somente opacidade/espessura diminuem durante os 0,45 s. Reserva cheia
usa dourado; demais ataques usam ciano. Na revisão R2, os arcos receberam pontas
afiladas, caps suaves e contorno escuro. Seus seis renderers (três cores/três
contornos) são reutilizados pelo pool limitado existente, sem instanciar novas
linhas a cada Advance.
WeaponVisuals compartilha a geometria para seu caminho frontal de compatibilidade
e preserva o clock/pausa do runner. Auras e detonações não foram alteradas.

O HUD recebe o lock e o limiar do estado/política reais. Enquanto bloqueado,
mostra cadeado, preenchimento dessaturado e marca no ponto de desbloqueio (75%
no perfil aprovado), inclusive com reserva negativa representada por barra vazia.
Não acrescenta números nem outra barra. O pulso vermelho por tentativa negada
continua sendo o único da T017; manter o botão pressionado não cria novos pulsos.
Pausa mantém os sinais; desbloqueio, Unbind e desativação os removem.

O gerador existente incorpora os indicadores sem duplicação. Lake e LakeRun
foram salvas pelo Unity, adicionando apenas esses dois objetos por cena. A
migração de conteúdo altera somente os dez cooldowns das duas definições para
0,3 s, a base usada pelo principal em todos os níveis/evolução. Demais valores,
arte, seis armas, seis passivas, três receitas e todos os `.meta` existentes permanecem.
O gerador de catálogo respeita esse intervalo da política; os cards mostram cone
em graus no frontal em lugar de um raio de área sem uso nesse ataque.

As regras aprovadas de custo fixo 40, débito negativo, esgotamento, desbloqueio
a 75%, alcance/cone, dano, empurrão, interrupção e reflexão continuam nos
resolvers existentes. Os arcos comunicam o envelope do setor; obstáculos ainda
bloqueiam os acertos pelo teste de linha de visão do combate.

Na primeira revisão Windows, o usuário confirmou o funcionamento e pediu melhor
acabamento dos arcos e orientação visível no Pato. Após esclarecer que bastaria
uma meia-lua, foi incluída PrimaryAimIndicator: arco frontal de 180° com ponta
triangular, contorno escuro e tons creme/dourado. A view acompanha QuackFacing,
uma leitura de lastFacing usado pelo combate; mantém a direção em repouso e na
pausa e some no término/desativação. O tamanho considera a arte do Pato, sem
colliders ou mudança de movimento/ataque. Alcance continua nos arcos do golpe;
a meia-lua sinaliza orientação. Material e mesh são criados uma vez e liberados
com a view. O `.meta` do novo script foi gerado pelo Unity na cópia isolada.

## Evidências

Cópia isolada `Builds/003/T020/ValidationProject`, criada somente com
Assets/Packages/ProjectSettings. Logs, XML e binários ficam fora do Git.

| Rodada | Resultado |
|---|---|
| Regressões antes da implementação | 3/3 falhas esperadas: círculo manual e dois cones com linhas até a origem |
| PlayMode direcionado inicial | 89/89 aprovados, zero ignorados |
| Primeiro EditMode completo | 1.229 aprovados e uma falha: cenas ainda sem os indicadores autorados |
| EditMode após salvar as cenas pelo gerador | 1.230/1.230 aprovados, zero ignorados; idempotência e GUIDs preservados |
| Primeiro PlayMode completo | 771 aprovados e uma fixture ainda procurando o sprite em funil removido |
| PlayMode completo final, incluindo o ajuste dos cards | 773/773 aprovados, zero ignorados, saída 0 |
| Build Windows IL2CPP | Aprovada, saída 0; player normal sem laboratório |
| Smoke Windows da primeira build | Usuário: “Está funcionando corretamente”; pediu revisão de desenho e direção |
| PlayMode direcionado da revisão | 97/97 aprovados, zero ignorados; meia-lua, pulso, geometria e combate |
| PlayMode completo da revisão | 774/774 aprovados, zero ignorados, saída 0 |
| EditMode completo da revisão | 1.230/1.230 aprovados, zero ignorados, saída 0 |
| Build Windows IL2CPP R2 | Aprovada, saída 0; aberta para revisão visual da meia-lua e acabamento |
| Revisão do usuário sobre a R2 | Arcos aprovados; solicitou somente orientador menor e adiou polimento gráfico adicional |
| Reteste R3 da composição após redução | 6/6 aprovados, zero ignorados, saída 0 |
| Build Windows IL2CPP R3 | Aprovada, saída 0; aberta com indicador 25% menor |

Os testes verificam raios/endpoints em 60°/120°, geometria fixa durante o fade,
finalização única, reset e reutilização sem novas linhas, setor efetivo publicado
em N1/N5/evolução com relíquia, sinais do HUD com reserva negativa e pausa, além
do intervalo autorado em todos os níveis. Os testes anteriores de dano/controle,
cadência, esgotamento, passivas, evolução e exclusão do scheduler continuam ativos.

A fixture de arte frontal passou a inspecionar as três linhas abertas em vez do
SpriteRenderer removido. Mantém as verificações de contenção no setor, pausa,
expiração e ausência de decoração sobreposta; não foi ignorada. O teste novo dos
cards exige intervalo base 0,3 s e cone de 60° nas prévias atual/seguinte.

Primeira build em `Builds/003/T020/Windows/QuackQuack T020.exe`, GUID
`1b145fe7a93d499dbbea8fd063c697f6`.
SHA-256 de GameAssembly.dll:
`D9618336D2FD6F3A537589722CC185B9681E9B792AC36D67BE72BB1A701AD18D`.
SHA-256 dos XML finais (evidências regeneráveis, não versionadas):

- EditMode: `D891F845BF8C2E6075FBE53FDB336C979D0407991A72554A34BEC98AD44205E1`.
- PlayMode: `1BF1DDCADF8181593E5621099D9346954CA1079D75EE384E6556673469CFD5A3`.

O hash dos arquivos rastreados Assets/Packages/ProjectSettings coincidiu entre
fonte e cópia antes das execuções finais e do build. Nenhum `.meta` mudou.
O diff de código/documentação/assets passa sem whitespace novo; as quatro
linhas `m_Name: ` vazias nas cenas mantêm a escrita padrão do Unity.

O teste novo da meia-lua usa a composição real: compara orientação com o evento
do Quack, verifica arco aberto de 180°, mantém direção em repouso/pausa, não cria
colliders, não duplica a view ao reativar o HUD e oculta todos os renderers após
o término. O último ajuste da revisão elevou apenas as ordens de renderização
do indicador sobre os inimigos; EditMode e build foram executados após ele.

Revisão em `Builds/003/T020/WindowsR2/QuackQuack T020 R2.exe`, GUID
`bb3ec15147a34ab684b2e49001fb1cd0`.
SHA-256 de GameAssembly.dll:
`A307622FF1EDBA84E2EF4FBA77AEB54D2A4A6EF882EC9529DEE7454A4DDC90EF`.
XML da revisão: EditMode
`81AA0F27E1B04057D188D58BCE68E9849C7930E4BD34BCC7D0BBF8537D4A36CA`;
PlayMode `6B618D13DD107A7AD02259050E347CF0BB7B24DE5AE9502E3112F866652DECAF`.
Usuário aprovou os arcos da R2 e pediu reduzir o indicador. Na R3, raio,
espessura e ponta passaram a 75% do tamanho anterior. O ataque permanece igual.
O reteste da composição confirma orientação real, pausa, reativação sem
duplicação e término. Não foram repetidas as suítes completas para essa redução
cosmética; seu último resultado é o da R2 acima. O tamanho R3 fica disponível
para revisão, sem registrar outra confirmação física que o usuário não deu.

Build R3: `Builds/003/T020/WindowsR3/QuackQuack T020 R3.exe`, GUID
`db2dcbec118144be85e0459b9655484f`, SHA-256 de GameAssembly.dll
`E901A572445C2B32A26D7E96F21B3DA2BABDD73A7AEE1A4308D8C932C56C5690`.

## Limites

T021 (adapters/round-trip) e T022 (matriz de aceite Windows/Android) não foram
executadas. Nenhum aceite Android, controle físico ou desempenho é inferido de
testes de regras/Editor. O estado adicional foi registrado no inventário para os
adapters posteriores; esta entrega não implementa carga de partida.
