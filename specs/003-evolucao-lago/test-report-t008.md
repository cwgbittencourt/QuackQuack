# T008 — Contratos do schema de sessão

28/12/2026, base `16dfe1b`, Unity **6000.4.3f1**.
**T008 concluída como etapa de testes; implementação T009 pendente.**
Registro histórico da etapa vermelha. A implementação posterior e a suíte
verde estão documentadas na [T009](test-report-t009.md).
A suíte está vermelha pelos contratos novos, sem regressão dos 878 testes
anteriores. Fontes: [modelo §§1–9](data-model.md), [C6/C7](contracts/gameplay-contracts.md),
[limites B01–B14/S01–S03](validation-matrix.md) e [tasks](tasks.md).

## Cobertura executável

Fixture [RunSessionSchemaTests](../../Assets/QuackQuack/Tests/EditMode/RunSessionSchemaTests.cs),
assembly EditMode existente, **197 casos descobertos**. Sem Ignore, Explicit,
Inconclusive, DTO/validator substituto ou implementação de produção escondida
na fixture. `.meta` gerado pelo Unity: `8852b6f63c701cd4da9954b288a779cc`.

| Grupo | Contrato registrado |
|---|---|
| Campos obrigatórios | Envelope com schema/revisão/gerador/build/identidade/revisões/tick/generation/integridade/payload; payload com jogador/principal/build/progressão/mundo/atores/teias/projéteis/áreas/recompensas/agenda/duelo/chefe/clocks/comandos/resultado/contexto/música |
| Estado em batalha | Presença de fases/tempos/heading/velocidades/HP, dono/alvo, hit histories separados por passagem, ledger/pendências/atração, ordinais, barreira/participantes/suspensos, refúgios e oferta aberta; campos adicionais do inventário continuam obrigatórios nos capturadores próprios |
| DTO puro | Grafo público em Core, sem UnityEngine, delegates, System.Random ou object opaco para esconder estado; construtores sem iniciar sessão/objetos Unity |
| Defaults | Envelope novo tem schema 1 e payload/arrays inicializados, vazios e sem atores; ainda é inválido para restore sem identidade/conteúdo/RNG explícitos. Não tratar ausência de dados como pedido de nova partida |
| Fixture preparada | Dados mínimos estruturais com jogador/descritor 1, região (0,0), principal N1 e cinco RNGs; duas validações não mudam tick, fase, RNG nem bootstrap/quantidade de GameObjects |
| Compatibilidade | Rejeitar SchemaVersion −1/0/2/int.MaxValue; revisão de conteúdo ausente/vazia/diferente; GeneratorVersion −1/0/2/int.MaxValue e divergência mundo/envelope; não reescrever versão incompatível |
| Identidade/grafo | SessionId GUID não vazio com hífens; contadores positivos Int64; tick zero permitido, negativo recusado; EntityId acima de int.MaxValue sem truncamento; rejeitar ID zero/negativo/sem próximo alocável, duplicados, jogador não registrado, Owner/Target inexistentes e atores vivos duplicados |
| Identidades retidas | Aceitar referências futuras no array e descritor de origem sem ator vivo; NextEntityId maior que o conjunto atual é preservado, não recalculado pelo maior ator presente |
| Finitude | NaN/+Infinity/−Infinity em 21 caminhos: tempos/acumuladores, posição/velocidade/heading, vida/fôlego/máximos, direções, cooldown, origem do mundo e timers de agenda/chefe; não converter dados inválidos em zero |
| Invariantes simples | Tempos restantes negativos, valores acima do máximo/máximos não positivos, UsesInSequence fora de 0..3 e fases enum desconhecidas recusados; estado válido de lock/usos não é resetado pela validação |
| RNG embutido | Cinco fluxos obrigatórios únicos da T007; rejeitar omissão/duplicação e algoritmo não suportado dentro de envelope válido |
| Strings | Revisão de conteúdo até 128 bytes UTF-8 (127/128 aceitos); 64 caracteres é=128 bytes aceitos, byte excedente recusado; ContentId com 129 bytes recusado |
| Tamanho/profundidade | Comprimento serializado zero/negativo/>32 MiB/long.MaxValue e profundidade ≤0/>32 recusados; limite−1/limite aceitos. Preflight de metadados, sem alegar arquivo realmente serializado de 32 MiB |
| Quantidades | Para 18 categorias, validar 0/limite−1/limite; recusar −1/limite+1/long.MaxValue e categoria desconhecida. Arrays reais de atores 0/399/400/401 com registry coerente; regiões 0/4.095/4.096/4.097, conservando o array e exigindo região do jogador |
| Contexto sem gestos | Snapshot/contexto/jogador/música não contêm os membros de input segurado/submit/ponteiro ou overrides de volume/perfil enumerados pelo contrato; preferências atuais ficam separadas |
| Ausência explícita | Rejeitar envelope nulo e grupos/arrays obrigatórios nulos, sem preencher silenciosamente uma nova sessão |

Fixture usa valores locais de teste, não novos valores de balanceamento.
Os limites individuais não provam que seu máximo simultaneamente válido cabe
no arquivo: formato real, leitura da profundidade/tamanho a partir dos bytes,
integridade, custo de memória e prova conjunta permanecem no gate T061.
Presença de campo não comprova captura/restauração pelo produtor. Os testes
de fronteira, reidratação e comparação em processo novo continuam nas tasks
próprias; não serializar apenas os caminhos amostrados por esta fixture.

## Superfície mínima fixada para T009

O planejamento definia responsabilidades, não assinaturas. A fixture estabelece
três tipos em `QuackQuack.Core.Run`, no assembly Core existente:

```csharp
SaveEnvelope();        // DTO público, construtor sem parâmetros
RunSessionSnapshot(); // DTO público, construtor sem parâmetros

public static class RunSessionSchema
{
    public static void Validate(SaveEnvelope envelope, string expectedContentRevision,
        int expectedGeneratorVersion, long serializedBytes, int structuralDepth);
    public static void ValidateCollectionCount(string category, long count);
}
```

Métodos públicos/static, retorno void. Sucesso não muda o DTO; recusa usa
ArgumentException ou derivada, sem iniciar atores ou sessão. Nomes/caminhos e
tipos de array estão na fixture; DTOs podem usar campos públicos ou propriedades
públicas graváveis. Tipos aninhados não têm nomes de classe impostos. DTOs
construídos precisam inicializar grupos obrigatórios e coleções; oferta aberta
é opcional e seu tipo precisa expor o estado correspondente. `IntegrityAlgorithm`
e `IntegrityBytes` reservam o dado de envelope, sem definir serializer/checksum
ou atribuir verificação de integridade aos testes desta etapa.

Validate compara com revisão/gerador esperados fornecidos pelo chamador; não
escolhe um conteúdo compatível por conta própria. Contagem é long para que a
rejeição de excesso não dependa de narrowing para int. Categorias/limites:
Actors400, Projectiles128, Areas128, HitIds512, PendingSpawns32,
PendingSpecials3, ResidentRegions29, PhysicsRegions16, StreamingQueue64,
Regions4.096, WorldDeltas32.768, PendingCommands256, PendingLevels1.024,
ChoiceHistory1.024, Defeats32.768, RewardEntries65.536, RandomStreams8 e
RandomStateBytes256. O limite de capacidade RNG não dispensa os cinco fluxos
obrigatórios nem aceita algoritmo desconhecido.

Reflexão existe somente na borda com tipos ainda ausentes, como nas etapas
vermelhas T004/T006. SetUp exige produção **antes** de asserts Throws, evitando
que ausência de tipo seja confundida com rejeição válida de entrada. Depois
de T009, os mesmos casos exercitam os DTOs e o validator reais. Nenhum resultado
atual demonstra que os asserts de validação passaram: hoje param no gate de
tipo ausente. Não enfraquecer esses contratos para obter suíte verde.

## Execução e rastreabilidade

Cópia nova `Builds/003/T008/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library/saves/helpers anteriores. Primeira execução:
1.045 casos, 878 passes e 167 falhas T009_PENDING, saída 2. Após completar a
fixture com fases/vínculos/finitude adicionais, versão final compilada:

- **1.075 casos: 878 aprovados, 197 falhas T009_PENDING, zero ignorados**;
- todas as falhas pertencem a RunSessionSchemaTests e registram ausência de
  `QuackQuack.Core.Run.SaveEnvelope`; zero falhas inesperadas;
- saída Unity **2**, esperada pela etapa vermelha; não foi falha de compilação
  usada como prova de teste;
- 2.651 arquivos de produto/configuração comparados entre checkout e cópia,
  zero divergências; fontes preexistentes de produção não foram alteradas.

Comando: Unity6000.4.3f1 `-batchmode -projectPath <cópia>
--burst-disable-compilation -buildTarget StandaloneWindows64 -runTests
-testPlatform EditMode -testFilter QuackQuack.Tests -testResults <XML>
-logFile <log>`, sem `-quit`. Executado fora do sandbox para acesso à licença.
Conferidos encerramento do processo, saída, XML novo e motivo de cada falha.
Mensagens transitórias de importação de pacotes não foram tratadas como resultado
da fixture. Não houve mudança de engine ou pacotes para obter descoberta.

Artefatos locais regeneráveis, ignorados: `Logs/003/T008`,
`TestResults/003/T008/editmode-final.xml`, `source-manifest.json` e `hashes.json`
na pasta de logs. Não versionar XML/log/cache/binários.

| Evidência | SHA-256 |
|---|---|
| RunSessionSchemaTests.cs | `1ec1bfcf4e75c1b724987685656501f347a6b01ec9d0bd47c7fecba11d9acd4d` |
| editmode-final.xml | `a2924fd89827fc68352e782b84043100a3dddbfbbeadc7dbc5bb612f3c0807c4` |

Checklist requirements16/16 preservado; sem hooks em `.specify/extensions.yml`
(arquivo ausente). Sem nova build, PlayMode, Android, entrada física, profiling,
save em disco ou aceite de retomada de batalha. Esta task só acrescenta testes
e documentação; T009 e seguintes continuam pendentes.
