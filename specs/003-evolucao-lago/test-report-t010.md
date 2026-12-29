# T010 — Contratos da fronteira estável de captura

29/12/2026, referência `9dc30d3`, Unity **6000.4.3f1**.
**T010 concluída como etapa de testes; implementação T011 pendente.**
Registro histórico da etapa vermelha. A execução posterior da barreira e suas
regressões está documentada na [T011](test-report-t011.md).
Referências: [C6](contracts/gameplay-contracts.md), [modelo §8](data-model.md),
[interleavings/S06/tolerâncias T003](validation-matrix.md),
[inventário de clocks](state-inventory.md) e [DTOs T009](test-report-t009.md).

## Cobertura criada

[StableCaptureBoundaryTests.cs](../../Assets/QuackQuack/Tests/PlayMode/StableCaptureBoundaryTests.cs),
assembly PlayMode existente, **28 casos descobertos**. Inclui dois observadores
MonoBehaviour de ordem anterior/posterior e um produtor controlado, somente
nos testes. Não contém coordenador/barreira de substituição, nem registry de
produção ou restaurador. `.meta` gerado pelo Unity, GUID
`afb54cc4e0dd95c4e8c861b9130a93a2`.

| Caso | Expectativa para T011 |
|---|---|
| Captura ociosa | Exportar uma vez, congelar run/contador físico/RNG; chamadas de Advance enquanto congelado não iniciam passos; snapshot mínimo passa preflight T009 |
| Mutação aninhada | Pedido não exporta no meio do produtor; fechar escopo interno duas vezes não libera o externo; esperar inclusive vários frames artificiais de produtor ocupado |
| Comandos/acumulador | Preservar ordem de comandos aceitos e fração de clock sem executar/esvaziar fila; cópia exportada não acompanha alterações posteriores do produtor |
| Dano/eventos | Terminar mutação de HP e todos os callbacks síncronos/reentrantes antes de exportar; não produzir snapshot intermediário entre subscribers |
| Claim | RewardLedger real dentro de escopo do produtor de teste: callback com InFlight=1 pede captura; export só após finally do claim, estado Claimed e uma única concessão |
| Oferta existente | Mesma offerId/cartas/histórico/RNG; capturar/fechar pausa de captura não confirma, pula, rerrola nem retoma escolha obrigatória |
| Dono da pausa | Capturar uma run já pausada não autoriza retomá-la ao liberar a pausa de captura |
| Pedido pendente/congelado | Recusar pedido duplicado/reentrante; bloquear novos passos/Quack/movimento enquanto espera produtor; PausePressed não contorna captura e entrada rejeitada não reaparece ao liberar |
| Falha de exportação | Conservar último snapshot válido, manter contexto congelado e registrar exceção; nunca publicar o DTO parcialmente preenchido pelo callback que falhou |
| RunDirector real | Pedido durante EncounterStarted não muda a fase no meio de Advance nem exporta antes de seu retorno; completar o único avanço aceito, sem avanço adicional para capturar |
| PlayerController real | Pedido em QuackActivated dentro de FixedUpdate espera os demais subscribers e a conclusão do produtor físico; não dispara novo ataque nem novo tick após congelar |
| PlayerLoop nativo — 12 casos | Pedido em early/late Update e early/late FixedUpdate × deltas 1/60, 1/30 e ciclo [1/120,1/40,1/60]. Observadores com DefaultExecutionOrder ±32000, aquecimento do schedule, passos físicos reais a 0,02 s e trace de ordem/deltas/tick |
| Solver já iniciado | No pedido late-fixed, posição exportada incorpora velocidade×fixedDeltaTime do passo aceito, erro nativo ≤0,001; pausar antes do solver e apagar velocidade não atende |
| RNG — 4 casos | Seeds 0/−1/42/int.MaxValue no produtor fake; conservar estado consumido após prefixo+cauda da mesma transação; próximos 1.024 sorteios iguais em cópias, sem avançar fluxo vivo |

Os 12 casos individuais +12 interleavings +4 seeds totalizam 28. Tempo de captura
é observado no próprio callback exportador por Time.frameCount; sem trabalho
ocupado artificial, exige ≤2 frames apresentados (S06). Espera artificial de
escopo aberto usa prazo separado e não é medida de latência do produto.

O teste nativo usa Time.captureDeltaTime para controlar o schedule, sem alterar
Time.timeScale nem chamar Physics2D.Simulate/FixedUpdate manualmente. Registra os
deltas e ticks realmente observados, não supõe que cada Update tenha exatamente
um FixedUpdate. Trace `T010_LOOP_TRACE` é emitido inclusive se o caso falhar,
quando seu corpo puder executar. Solver/mode e parâmetros globais são restaurados
no teardown; a cena/progresso de teste têm caminho temporário próprio e limpeza
restrita ao diretório com prefixo T010 validado.

## Borda mínima para T011

Tipo esperado no assembly Runtime:
`QuackQuack.Systems.Run.SimulationCaptureCoordinator`.
RunDirector e PlayerController expõem propriedade pública **CaptureCoordinator**
apontando à mesma instância da composição inicializada. Não impõe construtor,
herança MonoBehaviour, tecnologia de hooks do PlayerLoop ou alteração do solver.

Superfície pública de instância fixada pela fixture:

```csharp
bool IsPending { get; }
bool IsFrozen { get; }
SaveEnvelope LastSnapshot { get; }
Exception LastFailure { get; }
RunPhase SourcePhase { get; }
double PhysicsAccumulator { get; }

bool TryRequestCapture(Func<SaveEnvelope> export);
IDisposable EnterMutation(string producerId);
bool TryReleaseCapture();
```

TryRequestCapture aceita uma solicitação, sem export síncrono de um callback/
produtor em andamento e sem abrir outra enquanto pendente/congelada/exportando.
EnterMutation delimita trabalho de domínio já aceito, com nesting e Dispose
idempotente. **Não é suficiente colocar scopes somente no teste:** Advance e
FixedUpdate reais também precisam participar da coordenação, bloquear novos
passos e completar a etapa física em curso antes de congelar. Acumulador físico
não pode ser fabricado por um tick extra. A liberação é explícita e respeita
pausa/oferta preexistente. Erro de callback fica contido em LastFailure; snapshot
anterior não é substituído pelo parcial.

O callback de export é a borda de composição para a futura T012: hoje a fixture
fornece produtor/exportador controlado; um registry real poderá fornecê-lo depois.
O exportador **não é captura completa do jogo**: usa identidade/revisão de fixture,
um DTO mínimo e observações selecionadas do jogador/run, mais clock/comandos/RNG
do produtor fake. Campos privados numéricos já inventariados são somente oráculos
de observação do código atual; não há reflexão de System.Random nem mudança nos
produtores para fazer os testes passarem.

Falha do exportador testa não publicação de dados parciais e preservação do
snapshot anterior. Não equivale a rollback de cada etapa de restauração: protocolo/
registry T012, adaptadores reais, I/O, carga em processo novo e continuação de
1.000 passos continuam nos respectivos gates. Não declarar save em batalha
aprovado por este ensaio.

## Execução e limites observados

Cópia nova `Builds/003/T010/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library/saves/helpers anteriores, Unity6000.4.3f1.
Comando de suíte completa: `-batchmode -projectPath <cópia>
--burst-disable-compilation -buildTarget StandaloneWindows64 -runTests
-testPlatform PlayMode -testFilter QuackQuack.Tests -testResults <XML>
-logFile <log>`, sem `-quit`. Processo fora do sandbox para acesso à licença.

- Suíte completa: **680 casos, 652 anteriores aprovados, 28 novos falhos,
  zero ignorados**, saída **2**.
- Após reforçar bloqueio durante pendência e traces, fixture final recompilada
  com filtro `QuackQuack.Tests.PlayMode.StableCaptureBoundaryTests`:
  **28/28 falhas T011_PENDING, zero ignorados**, saída **2**.
- Todas as falhas das duas execuções são no gate de tipo ausente em UnitySetUp,
  antes de criar cena/produtores ou entrar em asserts de rejeição; **zero falhas
  inesperadas**. Não se usou erro de compilação como prova de contrato.
- Corpos novos ainda **não demonstraram** congelamento, orquestração ou solver:
  param na ausência de SimulationCaptureCoordinator. Traces nativos desses casos
  ainda não foram produzidos. Esses resultados são a etapa vermelha esperada,
  não 28 comportamentos aprovados.
- 2.657 arquivos de produto/configuração comparados entre checkout e cópia final,
  zero divergências. Nenhum produtor, cena, pacote, configuração ou DTO foi alterado.

Os 652 anteriores foram executados na suíte completa; a última recompilação
reexecutou somente a fixture modificada. Não se atribui a ela um novo XML de
680 casos. Nenhuma execução EditMode/build/player físico/Android/perfil nova
nesta task de testes; os aceites históricos permanecem separados.

Artefatos regeneráveis ignorados: `Logs/003/T010`,
`TestResults/003/T010/playmode.xml`, `boundary-final.xml`, manifesto e hashes na
pasta de logs. Conferidos encerramento de processos, códigos e XML novos.

| Evidência | SHA-256 |
|---|---|
| StableCaptureBoundaryTests.cs final | `0814ff65dace3d9a8b76aba687ad05cebc861ff2e0ba5e42d4a3f40175908008` |
| playmode.xml completo | `24dab140e72064807d6135c9cb4beded4cf71faf19383832c6748dd90caa7263` |
| boundary-final.xml | `e75eeaee40fccb552ec2499afaa22b731859e6cd8f08d9cd64773c447dcb27be` |

Checklist requirements16/16 preservado. `.specify/extensions.yml` ausente: sem
hooks de antes/depois. Só T010 marcada; T011 e seguintes continuam pendentes.
