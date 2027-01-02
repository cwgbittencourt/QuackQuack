# T035 — Geração determinística de regiões

Base `90ed67f` (T034), Unity **6000.4.3f1**. Implementação somente do domínio de
geração. Não executa streaming, geometria Unity, câmera, spawn ou integração do
mundo nas cenas; T036 em diante continuam responsáveis por essas etapas.

## Entrega e identidade

[ProceduralRegionGenerator](../../Assets/QuackQuack/Core/Run/ProceduralRegionGenerator.cs)
implementa a API definida na T033. Entrada: seed int32, GeneratorVersion=1,
RegionKey inteira (x,y), perfil inicial 32×32/32 células e deltas da região.
Saída ProceduralRegion imutável, com metadados, GetCell e consulta CanOccupy.
Não há cache histórico, objeto Unity, I/O ou estado de sequência no gerador.

O perfil técnico foi acrescentado a
[WorldDefinition](../../Assets/QuackQuack/Content/World/WorldDefinition.cs) e
autorado pelo Unity em LakeWorld. CreateGenerator valida antes de construir.
Versão 1 admite apenas o perfil inicial abaixo; alterar a saída exige revisão
de GeneratorVersion/implementação e conteúdo, não edição silenciosa de uma seed
salva. Não se altera SchemaVersion nesta task. A identidade de conteúdo da
sessão também precisa ser validada pelo compositor/adapter futuros.

| Campo autorado v1 | Valor | Significado |
| --- | ---: | --- |
| waterThreshold | 35 | Limiar de campo inteiro interpolado; **não** cobertura garantida de 35% do mapa |
| rockCandidateChance | 12 | Percentual dos candidatos espaçados; **não** 12% de todas as células, nem alteração de drops |
| featureStride | 4 células | Escala de amostragem e espaçamento dos candidatos a rocha |
| spawnSafeRadius | 2 células | Quadrado de terra 5×5 ao redor do centro, sem rocha |
| traversalRadius | 0,44 unidade | Corpo base 0,42 + margem técnica 0,02 da T032/T033 |

São escolhas técnicas iniciais para a geometria base, não balanceamento ou
direção visual aprovados por playtest. Além do campo variável, cada região tem
uma rocha interior e uma célula de água garantidas, fora do núcleo seguro;
o algoritmo não pode eliminar os dois terrenos táticos por uma seed extrema.
Mudanças desses campos sem nova versão são rejeitadas por validação explícita.

## Bordas, conectividade e deltas

O campo usa mistura de inteiros sem estado por seed/versão/coordenadas/domínio,
sem System.Random, UnityEngine.Random ou consumir RandomStream de terreno,
spawn, drops, ofertas ou autoescolha. Overflow unsigned faz parte da v1;
coordenadas intermediárias são long, incluindo extremos de RegionKey int32.
Não usa hash de string/processo nem floats para decidir Land/Water/Rock.

Cada eixo de amostragem é `regionCoordinate × (N−1) + localCell`. Isso faz as
duas células voltadas para a mesma costura compartilharem uma coordenada
canônica; junções de quatro regiões também coincidem. A unidade física continua
32 e a célula mede 1; N−1 é convenção de amostragem, não redução do terreno.
Divisão floor explícita conserva o mesmo comportamento em coordenadas negativas.
Nenhuma borda recebe rocha; as células correspondentes de água/terra são iguais,
independentemente da ordem de visita. Recursos fixos ficam apenas no interior.

Candidatos isolados a rocha deixam corredores ortogonais completos. Antes de
publicar cada região, uma busca verifica passagem com o disco completo e pontos
intermediários, acesso a terra/água, às quatro bordas e a todas as células sem
rocha. O teste T033 possui seu próprio oráculo de conectividade/footprint e não
depende desse resultado interno para aprovar caminhos. CanOccupy faz círculo
contra AABBs e recusa assumir que vizinhos desconhecidos sejam livres: essa
consulta local **não** pode virar clamp/parede global ao integrar T039/T040.
Travessia de costura deve consultar/compor ambas as regiões prontas.

Deltas são validados quanto a região, IDs, finitude, coordenadas locais e teto
32.768 antes de retornar resultado. IDs duplicados/regiões estrangeiras falham;
rocha destruída vira Land somente se a célula base era Rock. Aplicações são
comutativas para IDs distintos e não alteram vizinhas, região anterior ou DTOs
do chamador. Regenerar sem deltas reproduz a base. Deltas de encontro/refúgio e
HP não geométrico continuam no WorldState, sem serem consumidos ou apagados pelo
gerador; sua apresentação/continuação pertence aos produtores correspondentes.

## Referências estáveis da versão 1

Checksum de regressão não destinado a segurança: FNV-1a uint32 sobre os 1.024
valores de célula em ordem y/x (Land=0, Water=1, Rock=2), seed 42. Referências
capturadas após os contratos dirigidos verdes e fixadas em testes novos:

| RegionKey | Checksum v1 |
| --- | ---: |
| (0,0) | 2581145955 |
| (−3,2) | 2703647211 |
| (int.MinValue,int.MaxValue) | 1897346797 |

Os checksums não substituem comparação célula a célula, costuras e BFS. Servem
para detectar mudança acidental da saída em revisões futuras. Testes Windows
Editor não comprovam execução IL2CPP/ARM64; isso permanece nas tasks de produto.

## Execução e limites

Primeira rodada dirigida: **117/117 aprovados**, incluindo os **39/39 contratos
da T033**, os testes de estado/definição da T034 e 24 novos casos de segurança.
Logs/XML locais: `Logs/003/T035/directed.log` e
`TestResults/003/T035/directed.xml`. Posteriormente foram acrescentados seis
casos: três referências v1 e três corpus 5×5 com costuras nas duas direções,
incluindo coordenadas negativas. Total de novos casos da T035: **30**.

Cobertura adicional: coordenadas extremas, não consumo do RNG global Unity,
ausência de cursor/RNG mutável no gerador, deltas inválidos/estrangeiros/duplicados,
ordem de aplicação, desconhecidos preservados, consultas fora da região,
metadados/perfil real, layouts inválidos e recusa de mudança não versionada.

Perfil atualizado por AssetDatabase/SerializedObject, GUIDs preservados;
helper local `Logs/003/T035/T035Author.cs.template`, log `author.log`, marcador
`T035_PROFILE_AUTHORED_VALID`, saída 0. Sem edição manual de YAML.

Suítes completas após a autoria do perfil e inclusão das referências/corpus:

| Suíte | Total | Aprovados | Falhas | Ignorados |
| --- | ---: | ---: | ---: | ---: |
| EditMode | 1.371 | 1.371 | 0 | 0 |
| PlayMode | 1.058 | 1.058 | 0 | 0 |

XMLs locais `TestResults/003/T035/full-EditMode.xml` e `full-PlayMode.xml`,
logs correspondentes em `Logs/003/T035`; saídas Unity 0. Auditoria da suíte
completa confirmou ProceduralRegionTests **39/39** e
ProceduralGenerationSafetyTests **30/30**. Os 23 red da T034 foram resolvidos,
sem retirar ou ignorar contratos existentes.

Helper de autoria e seu `.meta` foram movidos para
`Logs/003/T035/archived-validation-helpers`, sem exclusão permanente. Perfis
gráficos reserializados pelo Editor na cópia foram repostos da fonte.
Comparação final de **2.732 arquivos** Assets/Packages/ProjectSettings (incluindo
os novos): nenhuma divergência com a cópia validada. `.meta` novos gerados pelo
Unity e GUIDs existentes preservados. Checklist 16/16, links locais conferidos,
`git diff --check` sem erros e hooks ausentes (`.specify/extensions.yml`).
Logs/XMLs/capturas/caches não integram o commit.

Geração é síncrona em dados nesta API; não foi integrada ao Update. O streamer
futuro precisa fatiar/preparar trabalho conforme T032 e medir custo, alocações e
latência antes da integração. Não há prova de budget 0,5 ms, nova memória/FPS,
colisão Unity ou gameplay. Nenhum estado/recompensa foi descartado para caber
em orçamento; não foi iniciado trabalho das T036–T043.
