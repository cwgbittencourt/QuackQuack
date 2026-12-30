# Guia de validação — Evolução do Lago

Planejamento em 21/12/2026. **Comandos e cenários para execução futura após as
tasks correspondentes; não há resultado Unity/build/hardware novo nesta etapa.**
Ler [spec](spec.md), [decisões](decisions.md), [modelo](data-model.md),
[contratos](contracts/gameplay-contracts.md) e [plano](plan.md).

## Seleção e preparação

Na raiz do repositório, em PowerShell 7:

```powershell
$env:SPECIFY_FEATURE_DIRECTORY = 'specs/003-evolucao-lago'
pwsh -NoProfile -File .specify/scripts/powershell/check-prerequisites.ps1 -Json
```

Conferir FEATURE_DIR absoluto da 003. Antes de tasks.md existir, não usar
`-RequireTasks`; este plano não gerou nem executou tasks. FeatureDirectory e Git
branch são independentes. Arquivo `C:/Users/lucas/Desktop/Melhorias2.md` permanece
fora dos commits; não copiá-lo como asset ou entrada de build.

Unity **6000.4.3f1**, módulos Windows IL2CPP/Android ARM64 e sessão licenciada.
Preparar **cópia isolada nova** de Assets/Packages/ProjectSettings (inclusive UPM
incorporado), sem Library/.git/saves/helpers de outra revisão. A [preparação002](../002-polimento-lago/quickstart.md)
é referência operacional, não transfere seus aceites. Não reaproveitar a cópia
diagnóstica T049 com capacidade/catalogo modificado para construir jogo normal.

```powershell
$repo = 'C:/Users/lucas/source/repos/QuackQuack'
$copy = Join-Path $repo 'Builds/Validation003'
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.4.3f1/Editor/Unity.exe'
$results = Join-Path $repo 'TestResults/003'
$logs = Join-Path $repo 'Logs/003'
foreach ($required in @($unity, (Join-Path $copy 'Assets'), (Join-Path $copy 'Packages/manifest.json'), (Join-Path $copy 'ProjectSettings/ProjectVersion.txt'))) {
    if (!(Test-Path -LiteralPath $required)) { throw "Prepare a cópia isolada; falta: $required" }
}
New-Item -ItemType Directory -Force -Path $results, $logs | Out-Null
function Invoke-Unity003 {
    param([string[]]$UnityArguments)
    $quoted = @($UnityArguments | ForEach-Object {
        if ($_.Contains('"')) { throw 'Argumento contém aspas embutidas.' }
        '"' + $_ + '"'
    })
    $process = Start-Process -FilePath $unity -ArgumentList $quoted -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Unity falhou: $($process.ExitCode). Consulte o log." }
}
```

Configurar identidade de validação003 pela API do Editor na cópia, com caminhos
de perfil/progressão/sessão separados. Não limpar saves habituais. Para ensaiar
carga em processo novo, usar a **mesma identidade de validação** entre salvar e
carregar; outra identidade não prova persistência da sessão original.

## Regras, integração, conteúdo e produtos

```powershell
foreach ($suite in @('EditMode', 'PlayMode')) {
    Invoke-Unity003 @('-batchmode', '-projectPath', $copy, '-buildTarget', 'Win64', '-runTests', '-testPlatform', $suite, '-testFilter', 'QuackQuack.Tests', '-testResults', (Join-Path $results "$suite.xml"), '-logFile', (Join-Path $logs "$suite.log"))
    [xml]$xml = Get-Content -Raw -LiteralPath (Join-Path $results "$suite.xml")
    $run = $xml.'test-run'
    if ($run.result -ne 'Passed' -or [int]$run.total -le 0 -or [int]$run.failed -ne 0 -or [int]$run.skipped -ne 0) { throw "Suíte não aprovada: $suite" }
}
Invoke-Unity003 @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Win64', '-executeMethod', 'QuackQuack.Editor.ContentValidationWindow.ValidateForCI', '-logFile', (Join-Path $logs 'content.log'))
if (!(Select-String -LiteralPath (Join-Path $logs 'content.log') -Pattern 'T073_CONTENT_VALIDATION_OK' -Quiet)) { throw 'Conteúdo sem sucesso.' }
```

Rodar teste específico/red antes de correção quando tarefa pede reprodução.
Conferir descoberta por classe, não somente total positivo. Não usar `-quit` com
`-runTests`, nem `-nographics` em fixtures visuais. Totais725/649 e players167
anteriores são históricos da 002, não alvo fixo da 003 nem resultado desta execução.
Testes de menus/áudio/save/streaming novos só existirão após implementação.

```powershell
Invoke-Unity003 @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Win64', '-executeMethod', 'QuackQuack.Editor.PrototypeBuildPipeline.BuildWindows', '-logFile', (Join-Path $logs 'windows-build.log'))
Invoke-Unity003 @('-batchmode', '-quit', '-projectPath', $copy, '-buildTarget', 'Android', '-executeMethod', 'QuackQuack.Editor.PrototypeBuildPipeline.BuildAndroid', '-logFile', (Join-Path $logs 'android-build.log'))
```

Pipeline existente hoje gera RunBootstrap/LakeRun. A task de menu deverá atualizar
a lista de cenas/startup do pipeline via Unity mantendo contratos/testes; não
alegar que o produto já abre no novo menu por causa destes comandos. Saídas atuais
na cópia: Builds/Windows/QuackQuack.exe e Builds/Android/QuackQuack.apk. Conferir
exit0/PROTOTYPE_BUILD_OK, hash/commit/contentversion e iniciar **produto normal**.
Test player IL2CPP é execução separada, incluindo novas classes portáveis e cenas
de fixture; não construir testes com somente cenas novas se usam arenas legadas.

## Matriz de cenário para cada incremento

| Grupo | Exercício | Resultado esperado |
|---|---|---|
| Principal | Início, alvos frente/atrás, terceiro/quarto com e sem esgotamento, segurar botão, saldo negativo, 74,99%/75%, passivas/relíquias/N5/evolução e pausa | Uma onda manual por borda, custo fixo 40, sem emissão automática/circular; só esgotamento bloqueia; recuperação paga saldo negativo e libera a 75% |
| Ofertas | Principal+três, seis passivas, evolução, banir/rerrolar/pular, vários níveis/sem candidato | Slots separados, elegibilidade/fallback e confirmação única |
| Clareza | Oito direções, inimigos/ator diante de XP/cura físicos e lote, remoção dos três indicadores | Sprites em pé/legíveis sem mudar física/avisos |
| Formiga/teia | Contato por vários AttackIntervals, afastar, invulnerabilidade; teias de duas donas, morte/expiração/reuso | Pulsos elegíveis; bônus 2× só da dona, sem empilhar/estado preso |
| Mundo | Seed fixa, explorar bordas/voltar, lagos/rochas, budgets de região/spawn, câmera fora do retângulo antigo | Conectividade, persistência e corpo válido; limites de memória/filas respeitados |
| Miniboss | Três habilidades de cada, principal N1/N4/N5/evolução, invasores/filas, região/terreno irregular | Resposta legível, imunidade a repulsão por nível, arena/transições corretas |
| Acessibilidade | Manual/automático, alterar preferência fora de oferta, vários níveis e load | Mesma regra, sem modal em automático ou perda/duplicação de escolha |
| Fluxo | Menu/Sobre/resultado, pausa/engrenagem/Opções/Relíquias, substituir save e abandonar/cancelar | Foco, dono da pausa e resultado/transação única |
| Identidade/áudio | Logos aprovadas, penas N1–N5/evolução, contextos/volumes/playhead, pausa e cargas consecutivas | Legibilidade, música/contexto e opções sem duplicação |

## Roteiro obrigatório de save exato em novo processo

1. Identificar versão/schema/contentrevision/seed e preparar uma identidade de
   validação. Gerar sessão normal; laboratório pode preparar cenários separadamente,
   mas não aprova experiência natural. Registrar snapshot observável de campos.
2. Salvar pela engrenagem em cada situação: esgotamento bloqueado com saldo negativo, quarto uso sem esgotamento, ataque em
   preparação/execução, projétil em ida/volta com alvo já atingido, aura/teia,
   XP/cura em atração, batching/pendência, região alterada, duelo e chefe/refúgios.
   Incluir oferta manual aberta quando acessível sem resolver escolha.
3. Encerrar o **processo** depois de confirmação de gravação. Reabrir a mesma
   identidade e Carregar. Deve apresentar estado salvo **pausado**, não novo mapa,
   checkpoint ou inimigos/projéteis limpos.
4. Comparar campos/relacionamentos/IDs e estados de RNG com instantâneo capturado;
   tolerância somente para física/ponto flutuante previamente definida, nunca
   para vida/XP/timers resetados/fases/hits esquecidos. Continuar com sequência de
   comandos gravada e comparar próximos eventos com uma continuação de referência.
5. Contar dano/hits/claims/resultados; nenhum alvo recebe novamente hit já resolvido
   de trecho, nenhuma derrota/drop/carteira é repetida. Último resultado só consulta.
   Carregar/reiniciar/recarregar e encerrar mesmaSessionId não duplica concessões.
6. Injetar falhas de escrita/troca/versão/grafo inválido em cópias de teste;
   preservar save válido/backup e não publicar sessão parcialmente restaurada.
   Simular crash entre gravação do resultado permanente e invalidação da sessão.
7. Alterar volumes/perfil após salvar e carregar de novo: preferências atuais
   continuam; contexto/posição musical da sessão e gestos antigos não vazam.

Não usar `adb shell pm clear` para “corrigir” o teste que deveria provar recuperação.
Não compartilhar arquivos de save pessoais ou serial do dispositivo nos relatórios.

## Entradas, tela, áudio e desempenho

Windows: teclado físico, Xbox/DualSense e genérico disponível. Android: toque,
Xbox/DualSense e genérico suportado quando disponibilizado. Desconectar/reconectar
em partida, pausa, Relíquias, melhoria e resultados, além dos novos menus/save;
registrar modelo/modo, focus/contexto e troca touch. 8BitDo/S23 continua adiado
até pedido/disponibilidade; não converter retestes da 002 em nova evidência da 003.

16:9 1920×1080, 18:9 2160×1080, 19,5:9 2340×1080, 4:3 1440×1080, recortes dos dois
lados e duas paisagens reais com rotação habilitada. Imagem de referência de penas
deve ser recebida/aprovada antes de afirmar fidelidade. Registrar amostras de áudio
por contexto e pausa sem alterar volume/mute do sistema para capturar evidência.

Perfil antes/depois com mesmo hardware/configuração/seed/cenário: 200/400,900 s,
exploração ida/regresso, duelos/ataques/água/recompensas e vários saves/loads.
Registrar FPS/p95/p99, CPU/GPU, GC, memória por domínio, regiões/atores/filas ativas,
tempo/bytes de captura/escrita/leitura/reidratação e latência de geração/drops.
Separar congelamento deliberado de pausa de travada do frame. Limites técnicos
de streaming/save são autorados com baseline; saturação não autoriza perda de dados.

Alvos constitucionais Windows/intermediário60 com opção30, entrada30. S23 sozinho
não aprova as classes ausentes. A referência provisória400 MiB Unity da 002 não é
RAM total nem aceite dessa ampliação. Nenhuma execução de perfil pode ocorrer
junto de compilador/Editor concorrente sem registrar interferência.

## Evidência e conclusão

Após tasks, registrar commit/contentrevision/hashes, classes/casos/ignorados,
modelo/OS/entrada, cenas e comandos. Logs/XML/capturas/builds permanecem ignorados;
relatórios textuais recebem limites, falhas/retestes e pendências por aparelho.
Gameplay/balanceamento com participantes é distinto de teste determinístico;
cobrir principal, seis armas/passivas/três evoluções, duelos e desejo de repetir.
Converge ao final sem apagar os gates históricos da 001/002.
