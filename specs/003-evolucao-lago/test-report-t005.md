# T005 — Identidades lógicas e registro por sessão

28/12/2026, referência `b1b89f1`, Unity **6000.4.3f1**.
**Concluída:** contrato da [T004](test-report-t004.md) implementado em
[SimulationIdentity.cs](../../Assets/QuackQuack/Core/Run/SimulationIdentity.cs).
Escopo limitado à fundação de identidade, conforme [modelo §3](data-model.md),
[C6](contracts/gameplay-contracts.md) e [matriz T003](validation-matrix.md).

## Comportamento implementado

- Registro lógico por `Guid SessionId`, sem contador estático compartilhado,
  dependência de GameObject ou uso de lease/InstanceID como identidade durável.
- `EntityId`, `NextEntityId`, ordinais de ataque/evento em `long`; sequências
  independentes. Desregistrar não reduz contadores nem reutiliza lacunas.
  Overflow falha antes de registrar entidade ou alterar o próximo valor.
- Restauração dos contadores persistidos e IDs esparsos, aceitando referências
  para entradas posteriores. Não deduz NextEntityId do maior ator ainda vivo.
  Arrays são copiados; nulos, comprimentos divergentes, IDs duplicados/não
  positivos, NextEntityId inválido e referências ausentes são rejeitados.
- Relações dono/alvo validadas antes de qualquer atualização. Ownership não
  admite ciclos/auto-posse; alvo próprio é válido. Construção valida grafo de
  donos iterativamente, sem recursão, em O(V+E). Alteração de dono percorre seus
  ancestrais; não altera ordinais nem publica eventos.
- Contagem de referências protege descritores de donos/alvos ainda necessários.
  Retirar um dependente libera suas relações; duas relações para a mesma entidade
  são contadas separadamente. Alvo próprio sozinho não impede a retirada do
  próprio descritor, pois não deixa relação externa pendente.

O registro usa structs no dicionário, sem objeto adicional por descritor; a
restauração aloca estruturas de validação. Isso não é promessa de GC zero ou
perfil de desempenho: expansões do dicionário podem alocar. Uso pertence à thread
da simulação; não há garantia de acesso concorrente ou captura atômica nesta
classe. A barreira de captura e os limites de arquivo/categoria continuam em
T009–T012 e nos adaptadores futuros.

`EntityCount` conta descritores, não população hostil viva. Retirar a view de um
ator não autoriza apagar sua identidade se um ataque ainda depende dela. A
composição atual da partida e os pools não foram modificados para usar esse
registro nesta task; as religações de atores e snapshots pertencem aos seus
incrementos. O arquivo implementa a API exata prevista na T004, sem mudar suas
59 expectativas para fazê-las passar.

## Validação nova

Cópia **nova** `Builds/003/T005/ValidationProject`, criada apenas com Assets,
Packages e ProjectSettings; sem caches/helpers/saves herdados. Unity importou o
novo script e gerou o `.meta`, preservado no checkout com GUID
`f9ee18b551499bb42aa6e102df8835cc`. Nenhum outro `.meta`, pacote, cena ou catálogo
foi alterado. Execuções sequenciais, sem Editor concorrente.

| Execução | Resultado novo |
|---|---|
| EditMode completo, filtro `QuackQuack.Tests` | **789/789**, 44 fixtures; saída 0 |
| Contrato `SimulationIdentityTests` | **64/64**: os 59 da T004 e cinco novos casos |
| Preservação dos anteriores | Todos os 784 fullnames da T004 agora passam, inclusive os 59 antes vermelhos |
| PlayMode dirigido de leases/reuso | **96/96**, cinco fixtures; saída 0 |
| Falhas/ignorados/inconclusivos | **0/0/0** nas duas execuções |

Cinco casos adicionais na fixture existente: liberação de dono/alvo ao retirar
dependente; retirada de identidade com alvo próprio; limpeza de alvo próprio sem
perder referência de outra entidade; e restauração/rejeição de back-edge em
cadeias de 4.096 e 32.768 descritores. São dados lógicos de teste, não milhares
de GameObjects simultâneos nem uma medição da carga de combate.

PlayMode executado: `EnemyUpdateSchedulerTests` 30, `PickupAttractionTests` 15,
`PooledEnemyTests` 12, `PoolServiceTests` 4 e `WeaponRunnerTests` 35. Cobrem guards
de lease antiga, reentrância/reuso, retorno ao pool e identidade do alvo por
passagem. Os arquivos de produção desses sistemas permaneceram idênticos; nenhum
guard foi substituído pela identidade durável. Não se executou a suíte inteira
de 649 PlayMode nem se declarou aceite de save/atores integrados por estes 96.

Comandos usam `-batchmode`, `--burst-disable-compilation`,
`-buildTarget StandaloneWindows64`, `-runTests`, `-testPlatform EditMode/PlayMode`,
filtros acima, `-testResults` e `-logFile`; sem `-quit`. Conferidos processo,
saída e XML novo, não apenas retorno do shell que inicia o Editor.

Artefatos locais regeneráveis, ignorados pelo Git:

- `TestResults/003/T005/editmode.xml`;
- `TestResults/003/T005/playmode-leases.xml`;
- `Logs/003/T005/editmode.log`, `playmode-leases.log`, arquivos `*-exit.txt`
  e `verification.json`.

SHA-256 da implementação:
`fb3dd23769aea648fce38cec9fd71b379a4da03d4fc5052f67acd947edcff10c`.
SHA-256 do XML EditMode:
`57f7713a07b51216e92031b6e76d782ab67305ebe3981c33e704342c3c375964`.
SHA-256 do XML PlayMode dirigido:
`97ca680b001d4352c0b31d705591aab946ea11dfe157b1b552fd0ac4a86192be`.

Comparação com o manifesto original: 2.641 arquivos preexistentes de produto/
configuração intactos. Acréscimos são o novo arquivo Core/meta e os cinco casos
na fixture adicionada pela T004, cujo `.meta` original foi preservado. Fonte e
metas usados na cópia são idênticos aos do checkout. Logs mantêm mensagens de
importação/encerramento do Editor; sucesso de suíte não é alegação de ausência
absoluta de avisos ou prova de ausência de vazamentos.

## Limites e continuidade

Sem build normal/IL2CPP, execução Android, profiling ou aceite físico novos:
esta classe ainda não participa do loop da partida e não muda gameplay. Não
há geração de RNG, schema de sessão, barreira, vínculo de GameObject ou save de
batalha implementados por esta entrega. T006 e seguintes permanecem pendentes.
Os resultados vermelhos da T004 ficam como evidência histórica; esta execução
fecha seu gate de implementação, sem converter casos em skip ou trocar asserts.
