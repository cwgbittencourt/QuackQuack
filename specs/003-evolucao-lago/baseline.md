# Baseline de referência — 003 / T001

Iniciada em **22/12/2026** (America/Sao_Paulo), escopo exclusivo T001.
**Estado: T001 concluída como registro de baseline, com limites e falhas de desempenho documentados.**
Este registro não concede aceite de gameplay, plataforma ou desempenho.

## Origem, identidade e isolamento

- Revisão de referência: `52855e92fb9834f95171ea2c78cdbb231f579d0b`; runtime herdado
  de `1fba7a4`, sem alteração de produto entre essas revisões documentais.
- Árvore inicialmente limpa; T002 e tarefas seguintes não executadas.
- Cópia nova: `Builds/003/T001/ValidationProject`, criada somente com Assets,
  Packages e ProjectSettings; sem reutilizar Library, helpers ou catálogo mutado
  de cópia anterior. Nenhum ajuste da cópia retorna ao checkout.
- Manifesto dos **2.641 arquivos rastreados** de produto/configuração:
  `Logs/003/T001/source-manifest.json`, SHA-256 agregado
  `06d075924e1f412f66b4a7c1f7650a68865b56dd3a6f33ec3309388ccb87c938`.
  Hash agregado usa JSON canônico dos caminhos e SHA-256 individual dos arquivos,
  não hash de uma pasta ou de timestamps. Manifesto não inclui logs/builds/saves.
- Logs/resultados/builds são regeneráveis, ignorados pelo Git. Não versionar
  seriais do aparelho, credenciais, licença ou saves pessoais.
- Arquivo `C:/Users/lucas/Desktop/Melhorias2.md` permanece externo, sem alteração
  nem inclusão no commit desta baseline.

## Ambiente e disponibilidade observada

| Item | Referência desta execução |
|---|---|
| Unity | 6000.4.3f1, revisão39d1a88d4dd1, executável instalado |
| Windows | Windows11 Professional10.0.26300, x64 |
| CPU/GPU | AMD Ryzen7 5800X3D / NVIDIA GeForce RTX4070Ti |
| RAM informada pelo Editor | 65.447 MB; não confundir com consumo do jogo |
| Pacotes | URP17.4.0, Input System1.19.0 incorporado/hotfix T050, uGUI2.0.0, Test Framework1.6.0, Memory Profiler1.1.9 |
| Android | S23 Ultra SM-S918B, Android17/API37, autorizado por ADB depois de o usuário confirmar disponibilidade |
| Android intermediário/entrada | Não disponibilizados; nenhuma extrapolação do S23 |
| Entradas físicas | Usuário não solicitou matriz nova de controles nesta task; não transferir aceites002 |
| Checklist | requirements16/16, zero pendências, marcadores preservados |

O executável instalado não implica licença ativa. A primeira execução batch
encontrou **“No valid Unity Editor license found. Please activate your license.”**
e terminou com **saída198**, antes de executar testes ou produzir XML.

Evidência preservada: `Logs/003/T001/editmode.log.license-failed` e
`worker.err.license-failed`. O log também registra
entitlement ausente para `com.unity.editor.headless`; isso não prova erro de
gameplay, conteúdo, pacote ou teste. Foi solicitado ao usuário ativar/renovar a
licença pelo Unity Hub. Não contornar licenciamento nem atribuir passe às suítes
que não iniciaram. Preservar essa tentativa se houver retomada.

## Conteúdo e parâmetros a manter comparáveis

Catálogos autorais existentes: Pato/Lago, seis armas/seis passivas/três evoluções,
cinco comuns/dois minibosses/Sapo-Rei/dez relíquias. Semente de partida42 e cenário
determinístico de benchmark71; confirmar metadados gerados antes do aceite.
Nenhuma regra da003 está integrada: principal continua na composição anterior,
mundo finito e save de progressão vigente. Este documento não implementa alterações.

Política vigente de pickups: chance comum0,10, cura comum0,15 da vida máxima,
cura miniboss0,50, raio de captura3× raio físico e velocidade1,25× água efetiva;
chefe final sem XP/cura. Novos valores de balanceamento continuam por definir nas
tasks próprias. Quack/passivas/relíquias seguem revisão de origem, sem correção T002.

## Protocolo de execução preparado

### Suítes e conteúdo

Executar sequencialmente na cópia nova, sem Editor interativo concorrente:

```text
Unity.exe -batchmode -projectPath <cópia> --burst-disable-compilation -buildTarget StandaloneWindows64 -runTests -testPlatform EditMode -testFilter QuackQuack.Tests -testResults <editmode.xml> -logFile <editmode.log>
Unity.exe -batchmode -projectPath <cópia> --burst-disable-compilation -buildTarget StandaloneWindows64 -runTests -testPlatform PlayMode -testFilter QuackQuack.Tests -testResults <playmode.xml> -logFile <playmode.log>
Unity.exe -batchmode -quit -projectPath <cópia> -buildTarget StandaloneWindows64 -executeMethod QuackQuack.Editor.ContentValidationWindow.ValidateForCI -logFile <content.log>
```

Conferir exit/result/total/discovery/falhas/ignorados; exit0 isolado ou XML antigo
não aprova execução nova. Não usar -quit com -runTests nem -nographics em fixtures
visuais. Argumento de processo para Burst não muda dependências/assets do produto.

### Produtos normais

Helper privado somente na cópia chama PrototypeBuildPipeline para Windows x64 e
Android ARM64 IL2CPP, BuildOptions.None e RunBootstrap/LakeRun autorais. Identidade
utilizada: QuackQuack Baseline 003; Android `com.cemggames.quackquack.baseline003`.
Sem laboratório/invulnerabilidade no produto normal; saves separados dos habituais.
Registrar GUID/hash, cenas e inicialização observada após compilar, nunca antes.

### Desempenho

Após construir produtos normais, helper diagnóstico existente na cópia separa
cenários de produção e perfil. `PolishPerformanceBuild` altera **somente a cópia**
para activeLimit400 e pools comuns80; manter essa diferença registrada e não
compilar produto normal com catálogo diagnóstico por engano.

1. `benchmark60`: seed71,200/400, warmup e fases existentes, executado renderizado.
2. `stress60`:65s, reposição200/400 com efeitos, água, drops/atração/batching;
   ledger diagnóstico32.768 e população real conferida por fase.
3. `run60`:900s de simulação sem acelerar tempo, produção/ledger autorais do
   cenário, sem alegar playtest natural por ser instrumento sintético.

Repetir Windows/S23 quando ferramentas estiverem prontas e aparelho desbloqueado.
Nenhum Editor/compilador concorrente durante captura; registrar foco/interferência.
Validar JSON/CSV/header/GUID/samples/overwritten/VisualOnly e coerência de
recompensas/pendências antes de calcular FPS/p95/p99/CPU/GPU/GC/memória/latência.
Identidade de perfil isolada003 utilizada, preservando código/cenários, para não
herdar configuração t049 de identidade anterior.

## Resultados desta execução

| Evidência | Estado atual |
|---|---|
| EditMode nova | **725/725**,43 classes, zero falhas/ignorados após ativação |
| PlayMode nova | **649/649**,56 classes, zero falhas/ignorados |
| Validador de conteúdo | **67 assets**, zero erros/dois avisos URP conhecidos; saída0 |
| Produto Windows normal | IL2CPP/BuildOptions.None concluído; roteiro inicial aprovado pelo usuário |
| Produto Android normal | APK ARM64 IL2CPP compilado/instalado; roteiro por toque aprovado pelo usuário |
| Benchmark/stress Windows | Concluídos; benchmark repetido, 400 abaixo da meta nas duas rodadas |
| Benchmark/stress S23 | Concluídos; benchmark repetido, 400 abaixo da meta nas duas rodadas |
| run900 Windows/S23 | Concluídos, cerca de 60 FPS; duração e integridade conferidas nos arquivos finais |

Os resultados da002 (inclusive725/649,167 por player e suas métricas) são históricos
e **não** preenchem as linhas acima. Os725/649 deste relatório foram executados
novamente na003. Não misturar GUID/hash de build histórica com medição não realizada.

### Produto Windows normal — nova execução

BuildFinished Success/PROTOTYPE_BUILD_OK e saída0. GUID
`e6b62b1b40a0460c90b68bbcbe687a70`; identidade de código GameAssembly.dll SHA-256
`dd6aa8a67c4f482ac329080180c3ee734194b082fcdebd9e8384a3a431091e8b`.
Artefato local `Builds/003/T001/ValidationProject/Builds/Baseline003/Windows/QuackQuack Baseline 003.exe`.
Sem laboratório; referência de cenas/conteúdo do produto normal preservada.

A janela foi iniciada com resolução solicitada1280×720. O usuário confirmou
“Todos esses passos funcionaram” ao roteiro de inicialização, movimento/Quack,
uma escolha de melhoria e pausa/retomada, deixando pausada. Não atribuir modelo
de entrada não informado nem matriz completa a esse retorno.

O kernel de Computer Use/node_repl não iniciou neste ambiente (falha de criação
do processo); fallback CUA também encerrou antes de capturar imagem. Logo o aceite
visual dessa sessão é o relato manual do usuário, não uma screenshot observada
pelo agente. Log `windows-normal-player.log` sem marcadores Error/Exception na
inspeção realizada. Janela fechada depois do roteiro para não contaminar perfil;
builds Android ainda estavam em preparação, portanto não é captura de FPS.

### Produto Android normal — nova execução

APK normal ARM64 IL2CPP/BuildOptions.None, versão1.0.1/code1, pacote
`com.cemggames.quackquack.baseline003`, mínimoSDK25/target36, conferidos por aapt.
Build concluída com saída0/PROTOTYPE_BUILD_OK; GUID
`9a1b20e5549a44beb1fa3bf6ef2a5bbf`; SHA-256 do APK
`d69b0537e4a82f4ba29840d62dcd178523b97e71d07974e5b92d305917e3be78`.
Assinatura pública verificada por apksigner, certificado SHA-256
`ad9e70148198b1f2248a169895755f49b40f10e0de582008e071cc2aa11ec04c`.
Artefato: `Builds/003/T001/ValidationProject/Builds/Baseline003/Android/QuackQuackBaseline003.apk`.

S23 autorizado e instalação Success; usuário respondeu “Todos esses passos
funcionaram por toque” para inicialização/joystick/Quack, uma melhoria e pausa/
retomada com controles Bluetooth desligados. Não é matriz de controles, duas
paisagens ou experiência com participantes novos.

Capturas `android-normal-initial.png`/`android-normal-paused.png` não mostram a
partida (a segunda foi inspecionada e está preta); não são evidência visual válida.
O roteiro tem confirmação manual e log do processo, sem marcadores de
FATAL EXCEPTION/NullReference/MissingReference/InvalidOperation/ArgumentException
na coleta inspecionada. Isso não garante ausência absoluta de falhas possíveis.
App normal foi encerrado antes do perfil para não coexistir consumindo recursos.

### Isolamento, builds diagnósticas e conexão

Comparação de hashes dos2.641 arquivos com a origem: checkout sem divergências e
fontes C# de runtime da cópia idênticas. Diferenças isoladas: três assets URP
atualizados na importação, ProjectSettings de identidade/IL2CPP/frame timing,
catálogo activeLimit400 e quatro comuns elevados ao mínimo80; Formiga já comportava
esse mínimo. PolishPerformanceBuild da cópia só mudou os textos de identidade.
Helper privado/scenes diagnósticas/metas geradas não voltam ao projeto fonte.

Windows diagnóstico: GUID`29b3deb548ac4b658d0391317aadfd15`, GameAssembly SHA-256
`45316f1e170f16a89c905ec0ea9647eedbe459556de7ae7cee528c66a39986ed`.
Android diagnóstico: GUID`f075c93ea36f4617bf989e61cd7c9cc7`, APK SHA-256
`d28c7208a82bc476cc8a553dce0bbf0d3a29e0ed0d2cabd673be77c3ca054cca`.
São Development IL2CPP, distintos dos produtos normais; caminhos T049Windows/
T049Android são nomes de saída legados do helper, não builds antigas reutilizadas.

Houve reinícios do ADB/estado unauthorized durante as trocas de build; primeira
instalação não ocorreu. Após fim de todos os Editors, serviço dedicado contínuo
em localhost5038 e confirmação USB manual estabilizaram a conexão. Sem trocar
chaves, ler credenciais ou contornar autenticação; registrar causa exata das
interrupções como não demonstrada, sem atribuí-la a defeito do jogo.

## Primeiras capturas — resultados preservados

Windows1280×720 e S233088×1440, renderizados, alvo60. Benchmark seed71 usa população
constante200/400; stress repõe200/400 mas há derrotas, portanto sua população oscila.
Resultados desses cenários não são intercambiáveis.

| Plataforma/cenário/população | FPS | p95/p99 ms | Scheduler p95 ms | GPU p95 ms | Memória Unity máxima na janela MiB |
|---|---:|---:|---:|---:|---:|
| Windows benchmark200 | 59,89 | 16,672/18,206 | 1,844 | 2,566 | 308,62 |
| Windows benchmark400 | 58,28 | 18,285/19,536 | 6,232 | 3,644 | 310,44 |
| S23 benchmark200 | 60,01 | 16,667/16,748 | 7,173 | 7,538 | 314,96 |
| S23 benchmark400 | 41,76 | 49,992/50,008 | 12,964 | 10,758 | 316,70 |
| Windows stress168–200 | 59,98 | 16,668/16,965 | — | — | 354,54 |
| Windows stress296–400 | 59,97 | 16,668/16,892 | — | — | 357,02 |
| S23 stress166–200 | 60,01 | 16,667/16,751 | — | — | 351,29 |
| S23 stress298–400 | 60,01 | 16,667/16,733 | — | — | 354,14 |

Benchmarks: GC máximo0 nas janelas; stress tem GC não zero, pico/frame358.806/
165.322 bytes Windows e199.115/201.006 Android, incluindo produtor/recompensas/
instrumentação. Zero recompensas pendentes/máximo pendente nos dois stress;
espera máxima observada17,508ms Windows/16,878ms S23. Não equivale a latência de
save003, que ainda não existe.

Zero sobrescritas e perdas de foco nos metadados iniciais conferidos. **400 no
benchmark ficou abaixo de60FPS**, sobretudo no S23; não aprovar a meta nem
atribuir causa única por correlação com resolução/scheduler. Repetição curta
executada após sessões longas, sem modificar código/parâmetros; temperatura/
estado de carga distintos exigem registrar a condição, não alegar A/B térmico.

Capturas simultâneas em aparelhos distintos, com host apenas para o player
Windows, ADB/logs e pequenas checagens/análises; sem Editor/compiladores. Essa
observação não é isolamento laboratorial completo. S23 viaUSB,100% e36°C antes
do stress retomado; sem controle de ambiente. Registro anterior de bateria foi
sobrescrito no runner retomado, logo não fornece condição inicial isolada do
primeiro benchmark.

O benchmark Android concluiu/gerou arquivos, mas o runner privado falhou ao
aplicar Trim a retorno vazio de pidof depois da saída normal. Corrigida só a
checagem, arquivos recuperados com metadata válida, falha preservada em
`android-benchmark-runner-failed.err`; stress/run retomados sem fingir novo benchmark.

## Limites e próximo passo

Usuário ativou a licença pelo Hub e autorizou retomada. Suítes foram repetidas com
sucesso; XMLs em `TestResults/003/T001` e logs novos com os nomes originais. Uma
checagem privada do runner usava argumentos posicionais inválidos de Select-String
após o validador ter concluído com sucesso; corrigida apenas no runner ignorado,
com falha preservada em `worker-content-check-failed.err`. Builds retomadas sem
reexecutar testes aprovados e sem tocar no produto.

T001 concluída por registrar a referência atual, incluindo resultados abaixo da
meta. Isso não aprova desempenho geral nem elimina pendências antigas de hardware
ou participantes. T002 e seguintes permanecem pendentes; não houve alteração no
produto para melhorar os números desta baseline.


## Consolidação final das oito capturas

Arquivos locais em `Logs/003/T001/Captures/`; os três arquivos de status
terminaram em `complete`. As duas repetições contêm `T074_PROFILE_COMPLETE`,
GUIDs correspondentes às builds acima, população constante 200/400 nas janelas
e nenhum registro sobrescrito ou perda de foco. Os cenários stress/run têm
`VisualOnly=false`, recompensas materializadas e nenhum registro não resolvido.
Android utilizou Vulkan; Windows, Direct3D12. Todas as execuções tiveram alvo 60.

Método: FPS = 1.000 / média de `frame_ms`; percentis pelo posto superior
ceil(n×p). Benchmark usa ticks 260–1740 e 1760–3240; stress, segundos 5,2–34,8
e 35,2–64,8; partida longa, 5,2–899,8. Tempos Main incluem espera/limitador,
não representam somente computação. GPU considera amostras positivas válidas;
contadores indisponíveis na inicialização não entram nos percentis. Máscara dos
contadores nas janelas medidas: 15. GC é alocação observada por frame, incluindo
instrumentação; soma não é memória retida nem número de coleções.

Semente autoral verificada: `RunBootstrap.unity=42` e benchmark=71. O campo
`seed=0` nos CSVs stress/run é default da telemetria quando não vinculada ao
benchmark, não evidência de que a sessão usou RNG de semente zero.

Os números de memória por fase excluem warmup. O máximo global da tabela de
integridade inclui todas as linhas, inclusive inicialização. São contadores
Unity instrumentados; não representam o total do processo/PSS ou orçamento
aprovado para a feature003. A referência provisória de 400 MiB da002 não é
transferida como aceite. Não foi executada nova matriz com alvo 30 FPS.

| Captura/fase | Ativos mín–máx | FPS | p95/p99 ms | Main/scheduler p95 ms | GPU p95 ms | Unity máx MiB | GC total/pico bytes |
|---|---|---|---|---|---|---|---|
| windows-benchmark60/200 | 200–200 | 59,89 | 16,672/18,206 | 16,726/1,844 | 2,566 | 308,62 | 0/0 |
| windows-benchmark60/400 | 400–400 | 58,28 | 18,285/19,536 | 18,298/6,232 | 3,644 | 310,44 | 0/0 |
| android-benchmark60/200 | 200–200 | 60,01 | 16,667/16,748 | 19,385/7,173 | 7,538 | 314,96 | 0/0 |
| android-benchmark60/400 | 400–400 | 41,76 | 49,992/50,008 | 40,618/12,964 | 10,758 | 316,70 | 0/0 |
| windows-stress60/5.2–34.8 | 168–200 | 59,98 | 16,668/16,965 | 16,669/0,871 | 1,075 | 354,54 | 1030213/358806 |
| windows-stress60/35.2–64.8 | 296–400 | 59,97 | 16,668/16,892 | 16,699/1,995 | 2,330 | 357,02 | 905485/165322 |
| android-stress60/5.2–34.8 | 166–200 | 60,01 | 16,667/16,751 | 18,987/3,314 | 10,382 | 351,29 | 1034782/199115 |
| android-stress60/35.2–64.8 | 298–400 | 60,01 | 16,667/16,733 | 19,314/4,904 | 14,419 | 354,14 | 947591/201006 |
| windows-run60/5.2–899.8 | 0–44 | 59,98 | 16,668/16,894 | 16,669/0,166 | 0,812 | 331,34 | 353178/15976 |
| android-run60/5.2–899.8 | 0–42 | 60,01 | 16,668/16,774 | 17,399/0,694 | 13,994 | 328,23 | 308990/17502 |
| windows-benchmark60-r2/200 | 200–200 | 59,99 | 16,668/16,711 | 16,660/1,790 | 2,139 | 311,89 | 0/0 |
| windows-benchmark60-r2/400 | 400–400 | 58,19 | 18,206/20,728 | 18,201/6,142 | 3,208 | 312,58 | 0/0 |
| android-benchmark60-r2/200 | 200–200 | 60,01 | 16,667/16,727 | 19,785/6,175 | 7,623 | 314,72 | 0/0 |
| android-benchmark60-r2/400 | 400–400 | 17,90 | 366,598/383,343 | 360,027/123,175 | 10,818 | 316,73 | 0/0 |

| Captura | GUID | CSV SHA-256 | Amostras/foco/sobrescritas | Máximo global MiB | Auditoria log |
|---|---|---|---|---|---|
| windows-benchmark60 | 29b3deb548ac4b658d0391317aadfd15 | 6149bd8ccde80215fba9e6ad40bcab784c631c4193e50b528e78eb8b1e035289 | 3845/0/0 | 310,44 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":0,"nativeCleanupBytes":[1244671]} |
| android-benchmark60 | f075c93ea36f4617bf989e61cd7c9cc7 | 5fd39db5eb118fda27872982ca5b749baaba461bed9512435a046ea7db682c86 | 3352/0/0 | 316,70 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":2,"nativeCleanupBytes":[1220904]} |
| windows-stress60 | 29b3deb548ac4b658d0391317aadfd15 | 1d5d319d9b72cbf4ef6ff8aadb301af8046c31415254b9ad33bf6c135c9bb173 | 3910/0/0 | 357,02 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":0,"nativeCleanupBytes":[3556959]} |
| android-stress60 | f075c93ea36f4617bf989e61cd7c9cc7 | 5da7da36822a6c052a300a5e8b0766e9d852ff2f9ac8e43b820f715a3f358c30 | 3916/0/0 | 365,26 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":2,"nativeCleanupBytes":[3544794]} |
| windows-run60 | 29b3deb548ac4b658d0391317aadfd15 | 9e30d9b346ef1cca00a031fbaccd2f8182d01f628bb79d4d67de91a76bc0d976 | 53977/0/0 | 331,34 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":0,"nativeCleanupBytes":[1242559]} |
| android-run60 | f075c93ea36f4617bf989e61cd7c9cc7 | f0eeb2eadf869ca09e2c9e13b53266965199f29fed1082c7446332876e568032 | 54005/0/0 | 343,76 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":2,"nativeCleanupBytes":[3044274]} |
| windows-benchmark60-r2 | 29b3deb548ac4b658d0391317aadfd15 | 5dfbf38add965f05ff10f0bf1ff82f09e18a7f8c3d11ee0de6c91de8e6420dd4 | 3846/0/0 | 312,58 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":0,"nativeCleanupBytes":[1244407]} |
| android-benchmark60-r2 | f075c93ea36f4617bf989e61cd7c9cc7 | 8487933db0258f34de659e64ef2216580cf1aec16e743e24d2a757c07409c8e3 | 2664/0/0 | 316,73 | {"managedExceptionLines":0,"fatalLines":0,"dexFinalizerLines":2,"nativeCleanupBytes":[1220904]} |


### Duração, recompensas e evolução de memória

| Cenário | Simulação/parede s | Derrotas | Emitidas/materializadas | Pendentes/máximo | Espera máxima observada ms |
|---|---:|---:|---:|---:|---:|
| Windows stress | 65,007/65,231 | 3.756 | 4.140/4.140 | 0/0 | 17,508 |
| S23 stress | 65,003/65,336 | 3.579 | 3.947/3.947 | 0/0 | 16,878 |
| Windows run | 900,004/900,305 | 3.042 | 3.352/3.352 | 0/0 | 17,924 |
| S23 run | 900,001/900,670 | 2.569 | 2.831/2.831 | 0/0 | 17,066 |

Partidas longas usam ledger autoral de 3.323, enquanto stress usa 32.768.
Há batching, proteção e escolhas automatizadas. A espera reportada mede
materialização, não latência de captura/coleta de todo pickup nem persistência
da003. Na partida longa não houve amostras de atração (`AttractedSamples=0`);
não inferir teste de coleta dessa sessão. Stress teve 40/45 amostras de atração
Windows/S23. Não se trata de 900 segundos com 400 inimigos constantes: a tabela
mostra os intervalos efetivamente observados, 0–44/0–42 na partida longa.

Máximos de memória Unity por terço (5,2–300 / 300–600 / 600–899,8 s): Windows
330,30 / 330,66 / 331,34 MiB; S23 325,33 / 326,96 / 328,23 MiB.
Variação entre máximos do primeiro e último terço: +1,04 / +2,89 MiB.
O máximo global Android run foi 343,76 MiB, acima da janela estabilizada.
Essas observações finitas não provam ausência de vazamentos. Máximo entre todas
as capturas: 357,02 MiB Windows e 365,26 MiB S23.

### Repetição e falhas observadas

Com 400 constantes, Windows registrou 58,28 e 58,19 FPS; S23, 41,76 e 17,90 FPS.
Na segunda rodada Android o p95 foi 366,598 ms, apesar de 200 continuar em
60,01 FPS. A redução de amostras (3.352 para 2.664) acompanha a piora dos frames;
as janelas ainda alcançaram a população/ticks finais e não houve sobrescrita.
Preservar ambas as rodadas, sem descartar a pior nem calcular média que esconda
o problema. A causa não foi isolada: não atribuir automaticamente a throttling,
física, GPU ou resolução. Ao retomar stress o aparelho estava a 36,0°C; após
run, 38,8°C; repetição 38,8→39,1°C, via USB e carga 100%. Não há controle térmico
comparável ao início do primeiro benchmark. Aproximadamente 60 FPS no stress
com população variável e nos 900s não aprova o benchmark constante de 400.

Auditoria dos logs novos: zero ocorrências dos marcadores gerenciados
NullReference/MissingReference/InvalidOperation/ArgumentException e FATAL
EXCEPTION nas oito capturas. Isso é uma busca por assinaturas, não prova de
ausência de qualquer exceção. Cada execução Android contém duas linhas
`java.lang.AssertionError: Failed to close dex file in finalizer`, assinatura
também documentada em `../002-polimento-lago/performance-report.md`. Execuções
terminaram normalmente; origem exata não demonstrada nesta task. Não declarar
Android livre de exceções nem diagnosticar uma regressão nova por esse registro.

Unity também emite `MemoryLeaks` no encerramento; os bytes por execução estão
preservados em `nativeCleanupBytes` na auditoria acima. Esses avisos não foram
transformados em diagnóstico de vazamento de gameplay nem suprimidos.

### Integridade e escopo final

Análise local reproduzível: `Logs/003/T001/analyze.mjs` e
`summarize-all.mjs`, gerando `all-summary.json` e resumos por CSV. Hashes dos CSVs
acima vinculam resultados aos artefatos locais regeneráveis, que ficam fora do
commit. XMLs novos, logs de builds/conteúdo e manifestos permanecem nos caminhos
registrados. Comparação final dos 2.641 arquivos: nenhuma divergência no checkout
de produto/configuração e nenhum C# de runtime alterado na cópia.

O arquivo externo Desktop/Melhorias2.md não foi editado nem incluído no Git.
Na conferência final esse caminho não estava disponível; não foi possível
recalcular seu hash, e sua ausência não foi tratada como alteração do repositório.

Somente baseline.md e o estado T001 de tasks.md compõem o commit. Não houve
nova implementação, teste de save em batalha, aceite de controles, Android
intermediário/entrada ou conclusão de pendências das features anteriores.
Os dados abaixo da meta precisam orientar os limites da T003 e as validações
futuras, sem implementar essas tasks nesta solicitação.
