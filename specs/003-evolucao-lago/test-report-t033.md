# T033 — Contratos de teste das regiões procedurais

Base `fbaa454` (T032), Unity **6000.4.3f1**. Escopo exclusivo: fixture EditMode
`Assets/QuackQuack/Tests/EditMode/ProceduralRegionTests.cs` e seus contratos.
T034/T035 não foram implementadas. O mundo procedural ainda não integra o jogo.

## Contrato mínimo para T034/T035

A fixture usa reflexão apenas para atravessar APIs de produção ainda ausentes,
seguindo o padrão dos testes T013/T014. Falta de tipo/membro é falha explícita,
nunca Ignore/Inconclusive, fallback ou gerador de teste. Os tipos ficam em
`QuackQuack.Core.Run` no assembly Core, sem dependência de Unity para as regras.
Se a implementação mudar nomes/assinaturas por motivo arquitetural, adaptar
somente essa ponte, preservando cenários e asserções de domínio.

| API de produção esperada | Contrato observável |
| --- | --- |
| `RegionKey(int x, int y)`; `X/Y` inteiros | Valor imutável, igualdade/hash por ambos os eixos, sem alias por sinal ou ordem |
| `RegionKey.FromWorld(double x, double y, double size)` | Floor e intervalos semiabertos; rejeitar não finitos/overflow com ArgumentOutOfRangeException |
| `ProceduralRegionGenerator(int seed, int version, int cells, double size)` | Perfil T032: versão 1, 32 células/eixo, 32 unidades; rejeitar versões não suportadas sem fallback |
| `Generate(RegionKey key, SessionWorldDelta[] deltas)` | Retorna dados com Key, Seed, GeneratorVersion, Width/Height inteiros, CellSize double; sem depender da ordem de chamadas |
| Resultado: `GetCell(int x, int y)` | Kind representado por Land/Water/Rock, sem acoplar a sprite ou collider |
| Resultado: `SpawnCellX/Y` inteiros | Spawn inicial com acesso corporal a água/terra e às quatro bordas |
| Resultado: `CanOccupy(double localX, double localY, double radius)` | Consulta de footprint circular contra rochas, não apenas célula do centro |
| `WorldState(int seed, int version)`; `RecordDelta(SessionWorldDelta)` | Armazenamento lógico persistente; reaplicar a mesma alteração não duplica |
| `GetDeltas(RegionKey)` retorna SessionWorldDelta[] | Alterações isoladas por região e cópias destacadas do domínio |
| `Export()` retorna SessionWorld; `WorldState(SessionWorld)` | Round-trip lógico sem reusar referências mutáveis de DTO |

Usam-se os DTOs `SessionWorld`/`SessionWorldDelta` já existentes. Esse round-trip
é do estado lógico de regiões, não implementação do adapter da T041, arquivo,
save completo ou carregamento em processo novo. Para a fixture de rocha destruída,
ContentId="rock", posição local no centro da célula, Health=0/Destroyed=true
substituem somente a célula por Land; base seed/versão permanece intacta.

## Cobertura e oráculos

- RegionKeys em ambos os sinais, extremos int32, eixos trocados e hash/igualdade;
  fronteiras exatas e imediatamente antes/depois de zero/±32; não finitos/overflow.
- Seeds 0/42/−1/int.MinValue/int.MaxValue com dois geradores novos e comparação
  célula a célula; seed deve afetar o terreno, não apenas metadados.
- Visita de nove regiões em ordem normal, reversa e intercalada, com revisitas;
  todas as células devem permanecer iguais para cada chave.
- Quatro direções de borda em coordenadas negativas, nas duas ordens de geração;
  bordas canônicas têm células correspondentes iguais e passagem corporal.
- Spawn inicial para quatro seeds, água/terra alcançáveis e ligação às quatro
  bordas. BFS é **oráculo de conectividade**, não geração substituta.
- Rocha presente no conjunto de referência e no início para testar delta;
  círculo de raio 0,42+0,02 contra AABBs das células é oráculo independente de
  CanOccupy. Inclui centro fora da rocha com corpo invadindo-a; travessia verifica
  ponto intermediário e costura de duas regiões, não só centros livres.
- Delta de rocha persiste após regeneração e round-trip, não altera outras
  células/base; regiões diferentes não vazam alterações, reaplicação idempotente
  e mutação dos DTOs exportados/importados não modifica o domínio.

Nenhuma distribuição aleatória exata de terreno foi inventada como golden hash;
o primeiro gerador versionado da T035 deverá fixar suas próprias referências.
Mudança de versão é rejeitada enquanto não houver implementação suportada.
Não se testa equivalência entre duas instâncias do mesmo gerador de teste:
todas as chamadas de geração são direcionadas ao assembly de produção.

## Execução e limites

Execução na cópia compartilhada `Builds/Validation003`, sem novo cache/projeto.
Log local da primeira compilação preservado em
`Logs/003/T033/first-compile-failed.log`: NUnit instalado não suporta Is.AnyOf;
asserção substituída por Does.Contain. Essa tentativa não é uma execução red
válida dos contratos.

Execução dirigida corrigida: **39 descobertos, 0 aprovados, 39 falhas esperadas,
0 ignorados**, saída Unity 2, sem erros de compilação. XML:
`TestResults/003/T033/procedural-red.xml`; log correspondente
`Logs/003/T033/procedural-red.log`. Distribuição auditada das falhas:

| Contrato ausente de produção | Casos red |
| --- | ---: |
| RegionKey | 28 |
| ProceduralRegionGenerator | 10 |
| WorldState | 1 |

Todas contêm `T033_RED_CONTRACT`; a execução falha antes de exercer os métodos
futuros. Isso comprova compilação, descoberta e dependência ausente, **não**
comprova que geração/conectividade/deltas funcionam. T034/T035 devem executar os
mesmos testes novamente e torná-los verdes, sem retirar asserções.

Regressão EditMode completa: **1.287 casos**, **1.248 aprovados**, somente os
**39 red esperados** da nova fixture, **0 ignorados e 0 falhas inesperadas**.
XML `TestResults/003/T033/full-editmode.xml`, log
`Logs/003/T033/full-editmode.log`, saída Unity 2 esperada pelo red. Auditoria
exige que cada falha pertença a ProceduralRegionTests e contenha o marcador
T033_RED_CONTRACT. Não interpretar esse resultado como suíte inteira verde.
Não se repetiu PlayMode: não houve mudança em runtime, dados ou fixture PlayMode;
os 1.058 aprovados da T031 são históricos, não execução nova desta task.

`.meta` da fixture gerado pelo Unity e preservado. Checklist de requisitos
16/16, ignorados/Explicit/Inconclusive ausentes da fixture; hooks de implementação
ausentes (`.specify/extensions.yml` não existe). T033 conclui a escrita/execução
red dos testes, não o sistema procedural nem os aceites de T034 em diante.

Resultados regeneráveis em `TestResults/003/T033` e logs em `Logs/003/T033`,
fora do commit. Sem build de produto, entrada física, profiling ou aceite Android.
Não alterar runtime para tornar verdes antecipadamente as T034/T035.
