# T036 — Geometria visual e física das regiões

Base `ac0e57c` (T035), Unity **6000.4.3f1**. Escopo: recursos de apresentação/
colisão, perfil autorável e gerador Editor. Não implementa o streamer T038,
contenção/câmera/spawn T040 nem altera RunBootstrap/LakeRun. T037 não iniciada.

## Entrega

- `Systems/World/RegionGeometryBuilder.cs`: recurso reutilizável com uma Mesh,
  um MeshRenderer, PolygonCollider2D de rochas, CustomCollider2D de água e um
  Rigidbody2D estático. São **4 GameObjects por região**, não um por célula.
- `Content/World/RegionGeometryDefinition.cs` e `LakeRegionGeometry.asset`:
  material, paleta, limites de geometria, precisão e medidas de acabamento.
- `Editor/RegionGeometrySetup.cs`: autoria idempotente de material/perfil/prefab
  e captura de amostras em preview isolado, com fechamento em finally e preservação
  da cena ativa. Autoria durante Play é recusada. Não salva uma cena de jogo nova.
- `Art/LakeCartoon/Environment/ProceduralRegions/RegionGeometry.prefab` e
  `RegionSurface.mat`: template inativo, material compartilhado, nenhum mesh
  temporário serializado no prefab. Mesh runtime é propriedade exclusiva da view.

API de composição futura: instanciar template inativo, Configure(perfil),
Prepare(região, origem local de render), Publish(habilitar física). Retire desliga
colliders e desativa a view, sem apagar o modelo nem alterar WorldState. Recursos
são reutilizados no Prepare seguinte; Mesh própria é liberada em OnDestroy,
material compartilhado não é destruído. Não há Update reconstruindo geometria.
O compositor futuro deve autorizar a retirada respeitando os pins do WorldState;
esta view não é proprietária do histórico nem decide eviction.

## Correspondência de footprint

Uma base opaca cobre terra. Água é decomposta em retângulos mesclados a partir
de sequências horizontais das mesmas células usadas para desenhar os quads e
criar as caixas físicas. Não há mesclagem vertical que fragmente linhas posteriores.
As margens de areia (0,08 unidade) ficam **dentro da terra**, sem deslocar a
fronteira de água. Cada rocha tem base visível opaca exatamente 1×1, coincidente
com o footprint lógico e o path físico; sombreado/chanfro de 0,045 ficam dentro.
Não se geram colliders automaticamente a partir de transparência de sprites.

Visual atual é uma **base técnica derivada da grade**, com margens angulares e
pedras em blocos. Reaproveita a paleta terra/água/areia do gerador cartoon da 002;
não é nova aprovação da direção artística nem substitui os sprites aprovados
das cenas atuais. As capturas não contêm partida, HUD ou atores jogáveis.
Fonte/proveniência em [manifesto](art-audio-manifest.md).

Rochas usam layer 8, não trigger; água usa layer 0 como trigger para não bloquear
as consultas de obstáculos. TryResolveTerrain retorna o mesmo tipo da célula e
recusa pontos fora da região, em vez de afirmar que terreno desconhecido é terra.
Não substitui ainda TerrainZone.Resolve nem a histerese da integração futura.
As bordas da região não ganham collider sólido. Não usar a view como clamp global.

Prepare exige objeto inativo, escala mundial unitária e rotação identidade.
Não publica geometria parcial em uma região viva. Valores de posição são locais
à origem de render do mundo; coordenadas precisam caber em ±4.096 com a região
inteira. Rebase/composição dessas origens permanece em T040/T041. Histórico,
seed, deltas, atores, ataques, drops e RNG não são modificados pelo builder.

## Defeitos reproduzidos e corrigidos durante a task

1. Primeira execução: 14/14 EditMode, 6/9 PlayMode. A água em múltiplos paths de
   PolygonCollider2D incluía terra em três seeds: (4,1), (5,3), (16,1). Uma sonda
   confirmou que os retângulos fornecidos não continham esses pontos, mas a consulta
   nativa retornava true. XMLs `directed-PlayMode.xml` e `water-probe.xml` preservados.
2. Substituição por caixas explícitas via CustomCollider2D evitou essa composição,
   mas expôs um erro de referencial: sem corpo próprio as formas não acompanhavam
   a origem local esperada. Rodada de diagnóstico: 6/10 PlayMode, inclusive falha
   de reutilização em outra origem (`directed-final-PlayMode.xml`).
3. Um Rigidbody2D estático por região define o referencial das caixas e dos paths.
   A pose é aplicada antes de atribuir as formas. Reteste: **10/10 PlayMode**,
   zero ignorados, incluindo 3×1.024 consultas nativas, sobreposição com raio do
   corpo, rebase local, deltas, preparação inativa e reutilização de recursos.
   XML `directed-r4-PlayMode.xml`, saída Unity 0.
4. O novo teste com duas views expôs MissingComponentException ao construir uma
   view vazia: coalescência `??` não é apropriada para o null especial dos objetos
   Unity. A criação de componentes passou a testar `== null` explicitamente.
   Registro preservado em `final-PlayMode.xml`; o reteste final inclui essa view
   vazia, independência entre duas regiões e destruição de todas as rochas.

As asserções de correspondência original foram mantidas; não se aceitou divergência
com tolerância extra, mudança de seed/terreno ou descarte de geometria. O diagnóstico
não afirma uma causa universal ou bug geral do motor.

Referências de API consultadas: [formas explícitas no CustomCollider2D](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/customcollider2d/setcustomshapes),
[espaço do grupo de formas e corpo associado](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/physicsshapegroup2d/localtoworldmatrix),
[câmera de preview](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/camera/scene).
As APIs foram compiladas/executadas na versão fixada do projeto; não houve
upgrade de engine/pacotes para contornar os defeitos.

## Tetos e custo: não equivalem a aprovação de desempenho

| Recurso por view | Limite autorado |
| --- | ---: |
| Vértices / índices (UInt16) | 4.608 / 6.912 |
| Caixas de água / paths de rocha | 256 / 64 |
| Mesh / renderers / materiais próprios | 1 / 1 / 0 (um material compartilhado) |
| GameObjects / colliders / corpos estáticos | 4 / 2 / 1 |

Tetos iniciais de 8.192 vértices foram reduzidos. O ensaio de 2.048 foi depois
substituído por um teto conservador deduzido do gerador v1, evitando depender
somente de seeds amostradas. Listas de vértices/cores/índices/retângulos e grupo
temporário de formas são **um workspace compartilhado**, não uma reserva máxima
por view. A API exige thread principal e uma preparação de cada vez, conforme
T032, com guarda de reentrância e liberação em finally. Mesh/colliders/modelos
publicados são independentes; consultas não leem o workspace. Saturação
é detectada em staging, antes de mudar Mesh/colliders/modelo previamente
preparados; o chamador recebe erro, nunca uma região truncada ou sem colisão.
Isso exige gate de admissibilidade do conteúdo ao integrar, não permissão para
falhar silenciosamente quando o Pato chega à borda.

**Limite conservador v1, incluindo deltas:** cada linha/coluna cruza no máximo
nove intervalos do campo bilinear de passo 4. Em cada intervalo o valor amostrado
é monotônico, logo há no máximo nove transições água/terra por linha. Nas 32
linhas são 288; o núcleo seguro 5×5 pode acrescentar 10 e a célula de água
garantida, duas. Somando ambos os eixos há no máximo **600 arestas água/terra**
antes das rochas destruídas. Cada rocha removida pode acrescentar quatro arestas.

Sequências de água por linha somam no máximo `300/2 + 32 + 64 = 246`, incluindo
os até 64 candidatos a rocha que dividem sequências. Rocha destruída vira terra,
não água, portanto não aumenta essa contagem. Com D rochas destruídas, restam
até `64−D`; cada uma usa dois quads (contorno e face com gradiente). Assim:
`quads ≤ 1 + 246 + (600+4D) + 2×(64−D) = 975+2D ≤ 1.103`.
São **4.412 vértices / 6.618 índices**: cabem em 4.608/6.912 e 246 caixas cabem
em 256. A validação recusa também perfis abaixo dessa reserva conservadora.
Esse argumento vale apenas para versão/layout v1 e deltas geométricos suportados;
não é prova de tempo de CPU, RAM, novo gerador ou estética.

Corpus Editor: **100 regiões** (5×5, seeds 0/42/71/−991), construídas no mesmo
recurso reutilizado, sem exceder limites. Versão final horizontal: **1.548
vértices / 85 caixas de água / 16 paths de rocha**; nove regiões da captura:
1.328/74/16. Marcadores em `author-release.log`. O ensaio intermediário com mesclagem vertical registrou
1.496 vértices/67 caixas/16 paths e não representa o algoritmo final horizontal.
Marcadores `T036_GEOMETRY_SAMPLES_OK`/`T036_GEOMETRY_CORPUS_OK` nos logs de autoria.
São contagens reais desse corpus, não prova para todo int32 de seed/coordenadas.

Cálculo nominal máximo: listas compartilhadas de posições/cores/índices até
≈180.224 bytes considerando crescimento de capacidade; dados de mesh de posição+
cor e índices UInt16 ≈87.552 por cópia. Duas cópias para 29 views mais esse único
workspace somam **≈5.258.240 bytes**, antes dos demais recursos.
Não é medição: exclui cabeçalhos, capacidade interna, listas de retângulos,
formas/colliders, engine/driver e demais subsistemas. Memória/tempo totais precisam
ser medidos em produto Windows/Android. Crescimento de listas pode alocar no
aquecimento; não há declaração de GC zero nem atendimento de 0,5 ms/8 MiB.

## Reprodução e resultados

- Menu `QuackQuack/003/Build T036 region geometry resources`: assets/prefab.
- Menu `QuackQuack/003/Capture T036 geometry samples`: overview de nove regiões,
  detalhe e auditoria do corpus; preview isolado sem fechar cenas abertas.
- Capturas locais `Logs/003/T036/geometry-overview.png` e `geometry-detail.png`,
  inspecionadas visualmente; são renders do Editor, não imagens geradas externamente.
- Builds/capturas nesta task ocorreram na cópia compartilhada `Builds/Validation003`;
  não se criou outro cache de projeto nem um novo executável.

Validação final após as correções e a dedução de limites:

| Execução | Total | Aprovados | Falhas | Ignorados |
| --- | ---: | ---: | ---: | ---: |
| PlayMode dirigido final | 14 | 14 | 0 | 0 |
| EditMode completo final | 1.385 | 1.385 | 0 | 0 |
| PlayMode completo final | 1.072 | 1.072 | 0 | 0 |

XMLs `TestResults/003/T036/release-directed.xml`, `release-EditMode.xml` e
`release-PlayMode.xml`; logs de mesmos nomes em `Logs/003/T036`, todas as saídas
Unity 0. Os 14 casos novos EditMode validam perfil/material/opacidade/limites;
os 14 PlayMode incluem views vazias, isolamento de staging entre duas regiões,
destruição de todas as rochas e preservação da água. Nenhuma asserção de
correspondência foi retirada ou teste ignorado para obter aprovação.

Foram comparados **2.750 arquivos** Assets/Packages/ProjectSettings, incluindo
os novos: nenhuma divergência com a cópia validada. Perfis gráficos reserializados
na cópia foram repostos da fonte. Gerador Editor é parte da entrega versionada;
nenhum helper temporário foi incorporado ao runtime. Logs/XMLs/PNGs/caches ficam
fora do Git. Checklist 16/16 e nenhum hook em `.specify/extensions.yml` (ausente).
Checagem normal de whitespace nos scripts/documentos; arquivos serializados
preservam exclusivamente os espaços finais de campos vazios produzidos pelo
Unity (metadados, m_Name e m_LockedProperties). Esses campos são verificados
separadamente, sem editar YAML/GUIDs nem mudar a configuração global do Git.

Sem aceite físico de gameplay, Android, dificuldade, estética final ou desempenho.
Streaming, colisão sob pressão/travessia, câmera e persistência integral seguem
nos gates das T037–T041 e de desempenho, sem antecipar sua conclusão.
