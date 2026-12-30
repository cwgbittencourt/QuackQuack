# T022 — Validação integrada de US1

30/12/2026. Base de produção `6a7ea1e`, Unity **6000.4.3f1**.
**Concluída no escopo disponível:** partida normal e roteiros dirigidos aprovados
no Windows/Xbox. Reteste da atualização dos automáticos no laboratório dispensado
pelo usuário após identificação da causa; não registrado como executado.
Android e teclado não estão disponíveis para esta rodada conforme o usuário.

## Escopo e proveniência

T022 confere o principal manual e a build existentes, não implementa US2, menus
de save ou novos efeitos/regras. Hardware/entradas ausentes ficam pendentes;
nenhuma plataforma recebe aceite por equivalência com testes Editor.

A partida normal usa o binário de produção da T021, sem alteração de runtime
desde aquele build, com a proveniência verificada antes de abrir:

- `Builds/003/T021/Windows/QuackQuack T021.exe`.
- GUID `f8f56a05415245ba8685d34529bffa47`.
- SHA-256 GameAssembly.dll:
  `5D91D1A914A588541333F89D05CB1A89604DA0F0C21926741346C471F66A686B`.
- Log da rodada: `Logs/003/T022/windows-normal.log` (local, fora do Git).

O laboratório é um player separado, produzido em cópia nova
`Builds/003/T022/ValidationProject`, apenas Assets/Packages/ProjectSettings da
base atual, sem Library/saves/helpers anteriores. O código de diagnóstico usa
assembly próprio e define `QUACK_T022_LAB`, fora do repositório e do player normal.
Prepara cenários com APIs de produção; não substitui o resolver, comandos ou
dados de balanceamento. Logs/builds/testes regeneráveis permanecem fora do Git.

## Disponibilidade desta rodada

| Plataforma/entrada | Disponibilidade | Resultado |
|---|---|---|
| Windows / Xbox Series | Disponível, informado pelo usuário | Partida normal e roteiros dirigidos aprovados; dispensa do reteste do laboratório registrada |
| Windows / teclado físico | Não disponibilizado nesta rodada | Pendente |
| Windows / DualSense | Não disponibilizado nesta rodada | Pendente |
| Windows / 8BitDo | Não disponibilizado nesta rodada | Pendente |
| Android / S23 / toque | Usuário informou somente Windows/Xbox | Pendente |
| Android / S23 / Xbox ou DualSense | Não disponível nesta rodada | Pendente |
| Android / S23 / 8BitDo | Adiado previamente pelo usuário | Continua adiado |
| Outros Android | Não disponíveis | Sem aprovação inferida |

## Aceite da partida normal

Roteiro realizado com Xbox Series. O usuário respondeu a cada uma das duas
perguntas dirigidas, após esclarecer que **A** confirma a carta destacada:

1. “tudo funcionando corretamente”: início apenas com Quack manual, movimento,
   indicador de direção, ataque por A, segurar sem repetição, Menu para pausa,
   View para Relíquias e manutenção do dono da pausa ao fechar Relíquias.
2. “funciona corretamente”: XP, escolha de NOVA ARMA, ataque automático dessa
   arma com Quack ainda manual, confirmação por A sem disparar Quack na retomada.

Esses relatos aprovam o roteiro enviado; não são estendidos a Android, teclado,
outros controles ou às tarefas de save completo. O usuário foi orientado a
deixar a partida pausada ao terminar.

## Roteiro controlado do laboratório

Comandos de preparação somente durante a pausa: **Y** próximo cenário, **X**
reinicia, **RB** alterna parede; **LB** executa etapas de ofertas no cenário de
slots. Menu/A/View mantêm as funções de produção. O overlay exibe valores para
medição, sem acrescentar números ao HUD normal.

| Cenário | Preparação | Conferência |
|---|---|---|
| 0 | Principal N1, terra | Uma onda por borda; dano cheio 6; setor, reflexo elegível, cooldown, esgotamento/75% |
| 1 | Principal N1, água | Mesma regra; recuperação 24/s em vez de 12/s, sem lock por contagem |
| 2 | Principal N5, terra | Dano cheio 10,8; alcance 4,6 e cone 60°; sem ataque principal automático |
| 3 | N5 + Pulmão N5, terra | Capacidade 140, custo fixo 40; terceiro/quarto positivos não bloqueiam; esgotar bloqueia até 105 |
| 4 | Quack supersônico + Pulmão N5 | Dano cheio 36; alcance 7,6/cone 120°; mesmo comando/cooldown/custo/lock |
| 5 | Quatro armas, cinco passivas, principal N5 | Sexta passiva com armas cheias, quinta arma bloqueada/PULAR e evolução no slot reservado |

Os alvos A/B/C/D medem frente/trás/fora do cone/fora do alcance. R é projétil
leve/refletível; P é pesado. Os alvos ficam estacionários para repetir a medição
e registram dano/controle; não representam aceite de todas as trajetórias/IA de
inimigos. A parede é Collider2D real na camada de bloqueio. O laboratório usa
terreno controlado, zoom ampliado, sem spawning/IA e preenche fôlego na preparação.
Colliders de obstáculos originais são desativados apenas nesse player para
isolar a parede controlada e os alvos; a contenção natural pertence ao player normal.
Não é usado para aprovar progressão natural, arte/desempenho ou novos valores.

### Verificação técnica do laboratório

Build Windows IL2CPP aprovada, saída 0, em
`Builds/003/T022/Lab/QuackQuack T022 Lab.exe`.
GUID `c2ad554ad5ad422bba66b61b65b2e0f2`;
SHA-256 GameAssembly.dll
`5D3ACEB08701A027CA2A9CFA73EA8FA987129AC0582884CEB348F5BA78DC5A5F`.

Execução nativa `-batchmode -nographics -t022-lab-smoke`: saída 0,
`T022LAB_SMOKE_CASE_OK` para os seis cenários e `T022LAB_SMOKE_OK cases=6`.
Verificou preparação, primeiro ataque cheio 6/6/10,8/10,8/36 nos cinco cenários
de combate, zero hits em B/C/D, reflexão leve/pesado e três etapas dos slots
(sexta passiva, quinta arma/PULAR, evolução sem aumentar armas).
Log: `Logs/003/T022/native-lab-smoke.log`.

Essa checagem usa chamadas de domínio para verificar o laboratório e não é
entrada física ou revisão visual. A rodada manual usa o mesmo binário, com
janela e Xbox, sem o argumento de smoke, e tem log `windows-lab.log`.
O primeiro build do diagnóstico falhou por referência de Input System; o
diagnóstico foi isolado em assembly próprio. Nenhum asmdef/runtime de produção
foi alterado para contornar isso.

### Aceite manual parcial — Xbox Series

Após reabrir o laboratório no cenário 0, o usuário confirmou: somente A recebe
o primeiro dano cheio de 6; B/C/D permanecem sem hits; R parece refletido e P
não é afetado. Segurar A não repete o ataque. A parede impede dano em A e
X/Y/RB apenas preparam durante a pausa. Relato: “Sem falhas aparentes”.
Log desta abertura: `Logs/003/T022/windows-lab-reopened.log`.
Esse aceite cobre setor, reflexão, obstrução e comandos descritos.

Na sequência, o usuário confirmou todos os passos do roteiro de esgotamento
N1/terra: três ataques rápidos aceitos, bloqueio por esgotamento com aviso
vermelho nas novas tentativas, recuperação até 75, pausa congelando a
recuperação e retomada continuando-a. Mais de três ataques espaçados não
bloqueiam por contagem. Deixou o laboratório pausado.
O usuário aprovou os dois roteiros seguintes: no cenário 1 (N1/água),
recuperação mais rápida e congelamento durante a pausa; no cenário 2
(N5/terra), A recebe 10,8 e B/C/D permanecem sem hits, os arcos acompanham
a direção e segurar A não repete. Relatou ambos funcionando corretamente
e deixou pausado.

No roteiro seguinte, aprovou Pulmão N5 com custo fixo 40 e bloqueio até 105
ao esgotar. Na evolução, confirmou B/C/D sem hits e ausência de repetição ao
segurar A, mas informou dano 37, divergindo dos 36 previstos sem modificadores.
O log registra exatamente 37,8 na evolução e 11,34 no N5 nessa rodada: ambos
correspondem ao valor base cheio multiplicado por 1,05. A origem desse bônus
foi confirmada pelo usuário: havia uma relíquia de dano equipada. Após retirá-la
e reiniciar o cenário 4, A recebeu 36, aprovando o dano nominal da evolução.
O laboratório não limpa o loadout de relíquias entre preparações; portanto,
comparações nominais devem ser feitas sem modificadores equipados. Não houve
defeito de cálculo reproduzido nessa divergência. O aceite de slots consta abaixo.

### Slots e atualização das armas no laboratório

O usuário confirmou seis passivas com quatro armas, quinta arma bloqueada com
PULAR disponível e evolução substituindo o principal sem Quack na confirmação.
Informou, porém, ausência de ataques automáticos. A inspeção encontrou uma
falha na preparação do diagnóstico: `RunDirector.AutomaticTick=false` interrompe
o diretor, enquanto o runner de armas permanece com `AutomaticTick=false`,
pois normalmente é avançado pelo diretor. Portanto, os automáticos não eram
atualizados nesse laboratório; a orientação de que atacariam estava incorreta.

Foi preparada correção exclusivamente na cópia ignorada do laboratório:
habilitar `progression.Runner.AutomaticTick` apenas no cenário 5, preservando
os cenários de medição do principal. O código de produção permanece intacto.
A tentativa de compilar a R2 foi rejeitada na autorização de execução; ainda
não há binário corrigido nem reteste aprovado dos automáticos nesse cenário.
O usuário dispensou expressamente esse reteste após conhecer a causa.
Os ataques automáticos da arma adquirida já tinham sido aprovados por ele na
partida normal (seção de aceite acima). A dispensa não transforma o laboratório
R2 em build compilada/testada, nem estende o aceite a plataformas ausentes.

## Encerramento da T022

Concluída a validação com o hardware disponibilizado (Windows/Xbox Series),
conforme o escopo “disponíveis” da task. Permanecem pendentes os testes físicos
de teclado, demais controles e Android descritos na matriz de disponibilidade;
não há aceite Android/toque nesta rodada. Não se iniciou T023.
Somente documentação foi alterada no repositório; runtime e assets permanecem
na base T021. Não foram repetidas suítes de regras para essa documentação.

Os testes técnicos da T021
(1.237 EditMode / 799 PlayMode) são evidência herdada sobre a mesma base, não
uma nova execução nem aceite físico da T022.
