# Guia de validação — Polimento do Lago

Atualizado na T052 em **06/12/2026**, base `1fba7a4`. Comandos para reproduzir
validações; não são prova de execução nesta task. Estado/evidências e matriz
MEL→FR→task em [validation-report.md](validation-report.md). Regras:
[spec](spec.md), [modelo](data-model.md), [contratos](contracts/gameplay-contracts.md), [tasks](tasks.md).

## Estado e execução jogável

- Abrir o projeto no Unity **6000.4.3f1**, carregar
  `Assets/QuackQuack/Scenes/RunBootstrap.unity` e clicar Play para a partida atual
  LakeRun. `Bootstrap.unity`/Lake é a arena legada de treino, não a partida normal.
- Teclado: WASD/setas, Espaço para Quack, Esc para pausa e R para Relíquias.
  Controle: sul A/Cross confirma/Quack, leste B/Circle retorna, Menu/Options pausa,
  View/Create abre Relíquias; bindings/família efetivos aparecem em CONTROLES.
  Toque é exibido quando não há controle disponível. Não injetar teclas para
  declarar aceite físico.
- Vida/fôlego são duas barras com ícones; XP/nível no rodapé, sem tarja de status.
  Dicas duram 10 s de simulação. Minibosses têm barras próprias. Chefe é solicitado
  aos 15 min **simulados**, e vitória depende de derrotá-lo; escolhas/pausa suspendem
  o relógio, e tempo real não é uma duração fixa da partida.
- Última revisão técnica P02: **725/725 EditMode e 649/649 PlayMode**, sem falhas/
  ignorados. T048 histórica: 167/167 em cada player IL2CPP e conteúdo 67 assets,
  dois avisos URP. Não atribuir os testes novos ao player Android histórico.
- Windows/S23 têm os roteiros físicos registrados; Android intermediário/entrada,
  8BitDo/S23, participantes/cobertura T051 e reteste Android P02 R2 permanecem
  pendentes. T075 antiga continua aberta. Ver [gates consolidados](validation-report.md#estado-consolidado-t052--06122026).

## Selecionar esta feature no Spec Kit

Na raiz, executar em PowerShell 7:

```powershell
$env:SPECIFY_FEATURE_DIRECTORY = 'specs/002-polimento-lago'
pwsh -NoProfile -File .specify/scripts/powershell/check-prerequisites.ps1 -Json -RequireTasks -IncludeTasks
```

Conferir que FEATURE_DIR termina em `specs/002-polimento-lago`; o ponteiro local
não altera branch nem autoriza executar todas as tasks. Solicitar só a task/intervalo.

## Preparação

Unity 6000.4.3f1 com Windows IL2CPP e Android ARM64, dependências do manifest atual, ADB e aparelho autorizado. Usar cópia isolada nova com Assets, Packages e ProjectSettings completos; não reutilizar cópia de outra feature nem copiar Library. Procedimento detalhado e helper Invoke-ValidationUnity: [guia existente](../001-prototipo-lago/quickstart.md), seção comandos PowerShell. Não abrir Editor da cópia durante batch.

Na cópia, usar nome QuackQuack Validation 002 e pacote Android com.cemggames.quackquack.validation002, backend IL2CPP/ARM64 e paisagem autorrotativa dos dois lados. Não copiar essas configurações ou saves de volta ao produto. Logs, XML, APKs, screenshots regeneráveis, caches e serial de aparelho não entram em commit.

Variáveis de exemplo, após criar e importar a cópia isolada:

```powershell
$repo = 'C:/Users/lucas/source/repos/QuackQuack'
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.4.3f1/Editor/Unity.exe'
$copy = Join-Path $repo 'Temp/Polimento002Validation'
$logs = Join-Path $repo 'Logs/Polimento002'
$results = Join-Path $repo 'TestResults/Polimento002'
foreach ($required in @($unity, (Join-Path $copy 'Assets'), (Join-Path $copy 'Packages/manifest.json'), (Join-Path $copy 'ProjectSettings/ProjectVersion.txt'))) {
    if (!(Test-Path -LiteralPath $required)) { throw "Prepare a cópia isolada; falta: $required" }
}
if ((Get-Content (Join-Path $copy 'ProjectSettings/ProjectVersion.txt') -Raw) -notmatch '(?m)^m_EditorVersion: 6000\.4\.3f1\s*$') { throw 'Versão incorreta.' }
New-Item -ItemType Directory -Force -Path $logs, $results | Out-Null
function Invoke-ValidationUnity {
    param([string[]]$UnityArguments)
    $quoted = @($UnityArguments | ForEach-Object {
        if ($_.Contains('"')) { throw 'Argumento contém aspas embutidas.' }
        '"' + $_ + '"'
    })
    $process = Start-Process -FilePath $unity -ArgumentList $quoted -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Unity falhou: $($process.ExitCode). Consulte log." }
}
```

## Suítes e conteúdo

```powershell
foreach ($suite in @('EditMode', 'PlayMode')) {
    Invoke-ValidationUnity @('-batchmode', '-projectPath', $copy, '-buildTarget', 'Win64', '-runTests', '-testPlatform', $suite, '-testFilter', 'QuackQuack.Tests', '-testResults', (Join-Path $results "$suite.xml"), '-logFile', (Join-Path $logs "$suite.log"))
    [xml]$xml = Get-Content (Join-Path $results "$suite.xml") -Raw
    $run = $xml.'test-run'
    if ($run.result -ne 'Passed' -or [int]$run.total -le 0 -or [int]$run.failed -ne 0 -or [int]$run.skipped -ne 0) { throw "Suíte não aprovada: $suite" }
}
Invoke-ValidationUnity @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Win64', '-executeMethod', 'QuackQuack.Editor.ContentValidationWindow.ValidateForCI', '-logFile', (Join-Path $logs 'content.log'))
if (!(Select-String -LiteralPath (Join-Path $logs 'content.log') -Pattern 'T073_CONTENT_VALIDATION_OK' -Quiet)) { throw 'Validação de conteúdo sem sucesso.' }
```

Não passar -quit a -runTests. Durante implementação, usar -testFilter com a classe da task e registrar falha esperada antes da correção quando previsto. Contagens antigas 465/258/34 não são meta fixa; todas as novas classes devem estar descobertas, sem suites vazias/ignoradas.

Após criar testes de runtime portáveis, executar nos players reais:

```powershell
$runtimeFilter = 'PlatformBuildSmokeTests;InputParityTests;IntegratedUiLayoutTests;ArenaContainmentTests;ControllerAvailabilityTests;PickupAttractionTests;SpecialEnemyBarsTests'
foreach ($target in @(
    @{ Build = 'Win64'; Platform = 'StandaloneWindows64'; Name = 'windows' },
    @{ Build = 'Android'; Platform = 'Android'; Name = 'android' }
)) {
    Invoke-ValidationUnity @('-batchmode', '-projectPath', $copy, '-buildTarget', $target.Build, '-runTests', '-testPlatform', $target.Platform, '-testFilter', $runtimeFilter, '-playerHeartbeatTimeout', '120', '-buildPlayerPath', (Join-Path $copy "Builds/Tests002/$($target.Name)"), '-testResults', (Join-Path $results "$($target.Name)-runtime.xml"), '-logFile', (Join-Path $logs "$($target.Name)-runtime.log"))
    [xml]$runtimeXml = Get-Content (Join-Path $results "$($target.Name)-runtime.xml") -Raw
    if ($runtimeXml.'test-run'.result -ne 'Passed' -or [int]$runtimeXml.'test-run'.total -le 0 -or [int]$runtimeXml.'test-run'.skipped -ne 0) { throw 'Revisar player e descoberta de todas as classes esperadas.' }
}
```

O filtro contém classes existentes, porém é somente um subconjunto. Conferir
descoberta por classe além do total positivo para não aprovar execução parcial
silenciosa. Setup/fixtures de runtime não podem depender de UnityEditor. Para testes
Android, conectar exatamente um aparelho ADB autorizado como no guia 001. Registrar
modelo/OS/entrada, nunca serial. Validar também `failed=0`, resultado Passed e as
contagens esperadas por classe em cada XML.

Na T048, a seleção ampliada também inclui CartoonActorVisualTests, CombatArtTests, LakeWaterAnimationTests, BubbleAreaTests, AuraOcclusionTests, PassiveIntegrationTests, QuackFeedbackTests e UpgradeFeedbackTests. As duas últimas usam as cenas legadas Bootstrap/Lake: preserve essas cenas habilitadas na lista do **test player**, junto de RunBootstrap/LakeRun. Não substitua a lista do test player apenas pelas cenas de produção. O PrototypeBuildPipeline continua selecionando explicitamente somente RunBootstrap/LakeRun para o produto real.

Capturas das barras especiais e da matriz de interface usam a pasta temporária da aplicação nos players (gravável no Android). No Editor, o destino pode ser isolado por execução usando a variável de ambiente `QUACKQUACK_UI_CAPTURE_DIR`; não suponha que uma variável do host Windows será herdada pelo app Android. Os totais finais da T048 e a descoberta por classe estão em [validation-report](validation-report.md).

Build de produto, separada do test player:

```powershell
Invoke-ValidationUnity @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Win64', '-executeMethod', 'QuackQuack.Editor.PrototypeBuildPipeline.BuildWindows', '-logFile', (Join-Path $logs 'windows-build.log'))
Invoke-ValidationUnity @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Android', '-executeMethod', 'QuackQuack.Editor.PrototypeBuildPipeline.BuildAndroid', '-logFile', (Join-Path $logs 'android-build.log'))
```

Saídas do pipeline: Builds/Windows/QuackQuack.exe e Builds/Android/QuackQuack.apk dentro da cópia. Verificar marcador de sucesso, iniciar produto real e testar RunBootstrap/LakeRun; teste de player não confirma gameplay da build final.

## Roteiro por história

| História | Ação | Resultado obrigatório |
|---|---|---|
| US1 | Horda reproduzível pressiona cada borda, canto, pedra e arena do chefe; remover parte da horda | Corpo permanece dentro; movimento volta ao surgir espaço; preservar pressão. Guardar causa, seed e condições antes/depois |
| US2 | Conectar/desconectar/desabilitar controle durante gameplay, pausa, relíquias, melhoria e resultados; navegar só por controle | Touch condicional, sem comandos presos; foco/confirmar/voltar/atalho/perfil funcionam; pausa não muda dono |
| US3 | Cada passiva por nível, repetir resolução, terreno, relíquias e evoluções; medir Bolhas antes/depois; aura atrás de parede; bumerangue ida/volta | Seis efeitos reais, Bolhas 1,16× e 1,80× raio, visual correspondente; aura dentro sim/fora não; um hit por trecho |
| US4 | Mortes comuns/miniboss/chefe; vida cheia/parcial/morta; saturação; pickup na fronteira e fora do raio; afastar/pausar | XP sempre em comuns/minibosses; chefe sem XP nem cura; cura comum só sorteio de 10%, miniboss uma cura 50%, chefe sem cura automática; sem perda/duplicação; captura 1,26 base e velocidade 7,5 base; cura já capturada é descartada se a vida ficar cheia, sem voltar ao chão |
| US5 | Múltiplos níveis, último limiar, dicas com pausa/troca de input, especiais próximos e mortos/reusados | XP/nível corretos; duas barras sem números/terreno; dicas 10s sem reset; barras individuais acima das entidades |
| US6 | Cena-amostra e depois todos os assets; jogar sem explicar silhuetas/ícones | Elenco/colisão reconhecíveis, estilo aprovado, armas diferenciadas além da cor; água não esconde perigos |

Probabilidade: usar RNG injetado para testar fronteira 0,10 e replay de derrotas. Não esperar exatamente uma cura em cada dez mortes reais, nem aprovar estatística por uma pequena amostra. Em gameplay registrar frequência/quantidade sem alterar regra para atingir quota.

## Matriz física e visual

- Windows: teclado, Xbox, PlayStation e genérico suportado. Android: toque e cada família suportada com hotplug real. Se dispositivo ausente, marcar pendente, sem extrapolar testes sintéticos.
- 16:9 (1920×1080), 18:9 (2160×1080), 19,5:9 (2340×1080), 4:3 (1440×1080). Insets sintéticos dos dois lados e Android em ambas as paisagens com rotação do sistema habilitada.
- Revisar recursos vazios/parciais/cheios, prévia Bolhas, dicas, XP/nível, especiais sobrepostos, relíquias/cartas/resultados, perfil de controle e touch ausente/presente. Marcadores de estado não dependem só da cor.

## Profiling e nova avaliação

Reproduzir protocolo [T074](../001-prototipo-lago/test-report-t074.md) e benchmark PerformanceBenchmark existente com 200/400 inimigos. Acrescentar água/animações/aura e maiores taxas autorais de XP/cura/atração, além de partida 15 minutos sem coletar para estressar ledger/views. Registrar FPS, frametime p95, CPU/GPU/memória/GC, pendências e latência de materialização. Medir baseline e final nas mesmas condições, sem supressão silenciosa de recompensas para melhorar resultado.

Windows/intermediário: alvo 60 FPS com opção 30; entrada: 30 estáveis. S23 isolado não demonstra essas classes de Android. Falta de hardware é pendência, nunca aprovação. Reportar regressão relevante e corrigir/retestar antes de aceite.

Instrumentação T049: `PolishPerformanceBuild.BuildWindows` / `BuildAndroid`, somente em cópia isolada sem `.git`, geram players Development IL2CPP com entrada própria. A build normal de PrototypeBuildPipeline não inclui essas cenas. No Windows, passe `-profileScenario benchmark60|stress60|stress30|run60|run30` e `-profileOutput <arquivo-absoluto.csv>`; benchmark30 também é aceito. No Android, grave o nome do cenário em `Application.persistentDataPath/t049-mode.txt` antes de iniciar o app `com.cemggames.quackquack.profile002` (sem arquivo, benchmark60). `run60` dura até 900 segundos de simulação sem acelerar o tempo; a carga é sintética, não um playtest normal. `stress` substitui a produção autoral da onda por reposição 200/400 e usa ledger diagnóstico de 32.768, preservando política e RNG; `run` mantém o ledger autoral. Documentar separadamente as capacidades e a interferência do observador.

Saídas Android ficam em `Application.temporaryCachePath`; no S23 desta rodada isso é `/sdcard/Android/data/com.cemggames.quackquack.profile002/cache`, não o cache interno de `run-as`. Use `adb pull` e valide cabeçalho CSV/JSON: uma mensagem de arquivo ausente recebida por `exec-out` não é captura válida. Benchmark usa `T074-profile.csv` e sufixos `.json`, `.gpu.csv`, `.markers.csv`; cenários LakeRun usam `T049-<cenário>.csv`, `.json` e `.run.csv`. O censo pós-medição acrescenta `.memory.json`, `.types.csv` e `.objects.csv`; não somar contadores de domínios diferentes. `.run.csv` distingue objetos físicos e `batched`; o pool de 272 não é mais o total de recompensas apresentadas. Conferir contagem real de inimigos (alvo não basta), duração, falta de sobrescrita, exceções, foco, `VisualOnly=false` e coerência final das recompensas. Pilotos visuais marcados são excluídos. Os números, hashes, capturas descartadas e limitações da rodada estão em [performance-report](performance-report.md); T049 permanece pendente onde não houve aceite.

Para retestar, aguarde todos os Editors/compiladores antes das medições Windows e da instalação Android: o encerramento do Editor pode parar o ADB/Gradle compartilhado. Não faça builds Android simultâneas. Deixe o S23 desbloqueado antes de abrir o player (ele mantém a tela ligada durante a captura) e sem outros apps em uso. A referência provisória aprovada de 400 MiB vale somente para Total Used Memory amostrado no Windows/S23, incluindo buffers de diagnóstico, preservando a arte; não aprova RSS completo nem Android intermediário/de entrada.

Rodada com pelo menos cinco participantes conforme spec SC-007 e [formulário existente](../001-prototipo-lago/playtest-form.md), estendido aos MEL e critérios 1–15: identificação sem explicação, ações do controle, cura/coleta, alcance real, percepção de Bolhas, justiça sob pressão e vontade de repetir. Cobrir cada arma/evolução ao longo da rodada; registrar falhas e retestar. O novo relatório não encerra T075 antiga automaticamente.

Relatórios disponíveis: [baseline](baseline.md), [diagnóstico](arena-diagnosis.md),
[US1](validation-us1.md), [US2](validation-us2.md), [US3](validation-us3.md),
[US4](validation-us4.md), [US5](validation-us5.md), [US6](validation-us6.md),
[desempenho](performance-report.md), [playtest](playtest-report.md) e
[validação consolidada](validation-report.md). Screenshots/logs/XML são anexos locais
regeneráveis referenciados por execução/commit, não assets do produto.

## Artefatos identificados e reteste P02

Os pacotes remotos R1 de 11/11 estão documentados em
[distribuição](playtest-distribution/README.md); preservar os ZIPs usados pelos
participantes. Não misturar seus relatos com um APK novo.

APK normal Android **R2** corrigido, compilado em 06/12:
`Builds/T051/P02InvestigationProject/Builds/P02-R2/Android/QuackQuack-T051-P02-R2.apk`.
Pacote `com.cemggames.quackquack.playtest002`, versão 1.0.1/code 2, ARM64 IL2CPP,
SDK mínimo 25/target 36, sem laboratório; SHA-256
`b24aa0e83a21385241df6b211126113f01686ea8814bcc638e42bdae6aaaaf83`.
Mesma assinatura pública R1, permitindo atualização preservando dados; não apagar
save para comparar sem registrar a condição. O helper privado P02 não faz parte
do clone e não é necessário ao pipeline normal. Os caminhos Builds são locais,
ignorados e podem não existir após um clone novo; usar o pipeline acima para
compilar produção, identificando novo hash/versão/commit antes de retestar.

Quando houver aparelho autorizado, conferir hash antes de instalar, desbloquear
e manter em primeiro plano. Exemplo com ADB do módulo Android da Unity:

```powershell
$adb = 'C:/Program Files/Unity/Hub/Editor/6000.4.3f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
$apk = Join-Path $repo 'Builds/T051/P02InvestigationProject/Builds/P02-R2/Android/QuackQuack-T051-P02-R2.apk'
if ((Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash -ne 'B24AA0E83A21385241DF6B211126113F01686EA8814BCC638E42BDAE6AAAAF83') { throw 'APK diferente da R2 registrada.' }
& $adb devices
# Prosseguir somente com um aparelho autorizado; não publicar o serial.
& $adb install -r $apk
if ($LASTEXITCODE -ne 0) { throw 'Instalação falhou.' }
```

Abrir QuackQuack Playtest 002 pelo launcher; retestar spawn junto de pedras/cantos,
perseguição e aranha com obstáculo, preservando a pressão. Registrar modelo/OS,
entrada, versão, relógio de simulação e passos/posição de qualquer bloqueio.
Rever Quack, melhoria, pausa, Relíquias e resultado/reinício, além de coletar log
do processo. APK compilado não aprova execução física: esse reteste **não foi
executado** após a correção, por decisão de continuar sem aparelho. Objetos azuis,
ritmo/dificuldade e duração percebida ainda requerem esclarecimento. Detalhes em
[investigação P02](investigation-p02.md); não alterar balanceamento neste roteiro.

Hardware das evidências: Windows 11/Ryzen 7 5800X3D/RTX 4070 Ti e S23 Ultra
SM-S918B/Android 17/API 37. Xbox Series/DualSense Bluetooth nos dois sistemas,
8BitDo Ultimate C 2,4 GHz/XInput somente Windows; aparelho de P02 desconhecido.
T049 final: memória máxima Unity 355,84 MiB Windows / 367,77 MiB S23 e zero
recompensas pendentes nas seis capturas. P02 R2 Windows 65 s: 200/400 a ~60 FPS,
356,57 MiB máximo, duas perdas de foco e GC não zero. Esses dados não substituem
intermediário/entrada ou a medição Android da R2. Consultar os relatórios antes
de interpretar orçamento, latência ou comparação entre revisões.


**Revisão T030 (05/11/2026):** chefe final sem XP nem cura; moedas, vitória e registros preservados uma vez. Pickups pendentes são cancelados no término, sem coleta automática. Esta decisão substitui referências anteriores a XP do chefe; ver [decisions.md](decisions.md) e o relatório T030.
