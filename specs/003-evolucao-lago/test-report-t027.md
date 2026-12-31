# T027 — Investigação do contato da Formiga

31/12/2026. Base `b714b92`, Unity **6000.4.3f1**. Escopo exclusivo T027;
referências: FR-005, C3 e [reprodução executável T024](test-report-t024.md).

## Decisão

**Não aplicar patch de combate: falha de dano único não reproduzida nos
cenários executados.** A T027 é concluída pela condição expressa da task:
“se relato não reproduzir, registrar condições e não inventar alteração de dano”.
Isso não declara o relato original inválido, um defeito corrigido ou o contato
universalmente livre de falhas. Não houve alteração de EnemyUpdateScheduler,
PlayerState, dados da Formiga, invulnerabilidade, geometria ou testes.

## Caminho verificado

O scheduler usa distância do segmento percorrido ao centro do Pato, alcance
de contato e linha de visão, junto de `clock >= NextContact`. Registra o próximo
instante com `clock + AttackInterval` antes de submeter o dano à API PlayerState.
Esta rejeita dano durante `InvulnerableUntil`; somente dano aceito publica
DamageApplied. Pausa, lease inválida e controle/empurrão também limitam o caminho.

Essas condições foram confrontadas com os cenários da T024, não consideradas
corretas apenas por inspeção. O caso que cobre um pulso com invulnerabilidade
voltou a causar dano no intervalo posterior: a negação observada é válida e
não desativou o contato permanentemente. Isso não confirma a causa do relato original.

## Nova execução na base atual

Os **23 testes T024 passaram, zero falhas/ignorados, saída 0**. A fixture e suas
asserções permaneceram intactas. Inclui composição real RunBootstrap/LakeRun,
corpos/colliders autorados, oito direções, seis pulsos sem reentrada, passos
0,01/0,02/1/30 s, duas Formigas, invulnerabilidade concorrente, saída/retorno,
nova lease imediata do mesmo objeto, pausa, collider adicional, Quack e PlayerLoop nativo.

| Cenário | Observação desta rodada |
|---|---|
| Cada direção, 10 s | Dano de 4 em 1,120 / 4,140 / 7,160 s; HP 100 → 88 |
| Intervalos de contato controlado | 3,020 s, respeitando discretização do passo float 0,02 |
| Pulso coberto por invulnerabilidade | Dano da Formiga em 0,020 / 6,060 s; retorna depois da negação |
| Segunda Formiga após saída da primeira | Dano pela segunda em 3,280 s |
| Reuso imediato | Mesma instância, lease nova; danos em 0,020 / 0,860 / 3,880 s |
| Afastado além do prazo | Sem dano fora do alcance; retorno causa pulso em 3,260 s |
| Duas Formigas simultâneas | Pulsos aceitos em 0,020 / 3,040 / 6,060 / 9,080 s, sem duplicação por frame |
| PlayerLoop nativo | Pulsos em aproximadamente 0,017 / 3,033 / 6,050 s; HP 88 |

Dados preservados: ContactDamage **4**, AttackInterval **3 s**, invulnerabilidade
do Pato **0,7 s**. O intervalo curto entre os dois primeiros danos do caso de
reuso pertence a criaturas/leases distintas, depois de encerrada a imunidade.

## Proveniência, reprodução e limites

Reutilizada a única cópia `Builds/Validation003`. Antes da execução, comparação
SHA-256 de **2.695 arquivos** de Assets/Packages/ProjectSettings encontrou zero
diferenças com a fonte. Nenhum novo projeto de validação, pacote ou build jogável.

Comando: Editor em lote, `-runTests -testPlatform PlayMode -testFilter
QuackQuack.Tests.PlayMode.AntSustainedContactTests`, saída XML em
`TestResults/003/T027/contact.xml` e log em `Logs/003/T027/contact.log`.
Artefatos regeneráveis ficam fora do Git; somente este relatório e tasks.md
são versionados. Sem hooks registrados.

As condições de isolamento da T024 continuam: input neutro, armas/spawning
automático interrompidos, saves de diagnóstico separados e preparação explícita
dos encontros. A maioria dos casos controla os passos de física; o caso nativo
usa FixedUpdate real com o mesmo isolamento de spawning/armas. Isso é integração
Editor, **não validação da versão normal sem diagnóstico nem aceite físico**.

Combate sob toda pressão em pedras/margens, chefes simultâneos, outros efeitos,
percepção da barra e Android não foram esgotados. C3 não é encerrado como aceite
de produto por esses testes: a rodada jogável normal continua na T031. Caso a
falha reapareça, a correção deve começar pela nova condição reproduzível, sem
reduzir AttackInterval, ampliar alcance ou retirar invulnerabilidade preventivamente.
As 14 pendências de teia pertencem à T028; não foram modificadas ou retestadas
nesta task. 8BitDo/S23 continua adiado conforme decisão anterior.
