# T029 — Teia reconhecível, lançamento e expansão

Base: `82564b5` (T028). Escopo exclusivo da T029 e das revisões de desenho e
trajetória solicitadas pelo usuário nesta task. T030 permanece pendente.

## Resultado implementado

Arte procedural original com fios de seda e contorno escuro, centro transparente,
sorting abaixo dos atores e recursos compartilhados. Gerador Editor reproduz
malha, material, prefab, política editável e prancha de referência. Somente a
Aranha troca as referências de apresentação; não há alteração dos demais ataques.
Fonte, direitos, raios e revisão em [manifesto](art-audio-manifest.md).

Depois de ver a primeira amostra estática, o usuário pediu teia pequena saindo da
Aranha, expansão na chegada e, em seguida, destino fixado no lançamento para
permitir desvio, sem indicador da área no chão. O scheduler conserva aproximação,
alcance autorado e posição capturada. A apresentação percorre essa trajetória,
depois cresce de 0,18 até o raio autorado de 1,5 em 0,15 s. Voo usa o tempo de
aviso existente de 0,7 s; os novos parâmetros de abertura estão em ScriptableObject.

Malha, slow e pertencimento para o bônus de 2× da própria teia usam o mesmo raio
efetivo durante a abertura. O impacto único usa o pequeno raio visível na chegada,
em vez de aplicar dano invisível no raio final. A expansão não repete dano.
Valores de dano, slow, intervalo e duração autorados não foram alterados. Pausa
congela a apresentação junto da idade do efeito; reset do pool esconde os fios,
limpa origem/autoria e restaura escala. O cache dos componentes também funciona
no prewarm de GameObjects inativos, antes de Awake.

Uma amostra intermediária apresentou trechos apenas escuros: a atualização da
malha não refletiu todos os fios claros na captura. Após substituir a cópia
serializada pela atualização explícita dos buffers, duas capturas sucessivas
mostraram os fios completos. É correção de renderização, não sombra de gameplay.

## Validação automatizada

Unity 6000.4.3f1, Windows Editor; cópia única `Builds/Validation003`, sem novo
projeto de validação ou pacote jogável. Rodada dirigida: **65/65 PlayMode**
(35 de SpiderWebOwnershipTests + 30 de EnemyUpdateSchedulerTests), antes da
correção de conformidade do prefab ao catálogo. Os mesmos casos entram na suíte
completa final. Não há remoção de casos de autoria, slow, lease ou expiração.

Coberturas acrescentadas: origem na Aranha, posição intermediária do voo, destino
fixo sem homing, ausência de anel de área, desvio sem dano, raio efetivo durante
abertura, sincronização com slow/bônus, pausa no voo/abertura e reset/reuso visual.
Os testes de borda existentes agora aguardam a abertura completa antes de medir
o raio final, preservando os casos dentro/sobre/fora. Nove casos EditMode conferem
geometria determinística limitada ao raio unitário, transparência central,
recursos compartilhados, sorting, vínculos de produção e validação da política.

A primeira suíte completa detectou oito falhas dependentes do catálogo: o novo
prefab não continha EnemyAreaEffect, exigido pelo catálogo real, apesar de o
scheduler adicionar o componente dinamicamente na fixture. O gerador foi
corrigido para salvá-lo no prefab; o contrato passou a ser coberto no teste de
asset. Também foi registrado o validador da nova política, eliminando o aviso
de tipo sem validação. Não foram enfraquecidas regras do catálogo.

Suítes completas finais: **1.246/1.246 EditMode** e **1.027/1.027 PlayMode**,
zero falhas e zero ignorados. Incluem 9/9 testes novos de assets/política,
35/35 de teias, 30/30 do scheduler, 23/23 de contato sustentado e 170/170 de
legibilidade. Integração e ambas as execuções finais terminaram com código 0.

Reprodução: `-runTests -testPlatform EditMode` ou `PlayMode`, filtro
`QuackQuack.Tests`. Para os dirigidos, filtro
`QuackQuack.Tests.PlayMode.SpiderWebOwnershipTests;QuackQuack.Tests.PlayMode.EnemyUpdateSchedulerTests`.
XMLs regeneráveis em `TestResults/003/T029/`; logs/pranchas locais em
`Logs/003/T029/`, fora do Git.

## Proveniência e limites

`.meta` e assets serializados produzidos/preservados pelo Unity. Comparação
SHA-256 de **2.711 arquivos** de Assets/Packages/ProjectSettings entre fonte e
cópia usada na validação: **zero diferenças**. Sem extensões de implementação
registradas em `.specify/extensions.yml`.

Nenhum aceite físico, IL2CPP/Android, desempenho sob carga ou persistência é
inferido dos testes Editor ou da prancha ilustrativa. T031 cobre o roteiro
jogável Windows/Android; T030 exportará a origem de voo e demais estados
inventariados. Não foi gerada nova build normal nesta task. 8BitDo/S23 continua
adiado, sem alterar as pendências históricas da T022.
