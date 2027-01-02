# Manifesto de arte e áudio — feature 003

## T029 — teia da Aranha

Fonte: desenho procedural original em
`Assets/QuackQuack/Editor/SpiderWebVisualSetup.cs`, produzido para este projeto.
Não utiliza imagem, modelo ou textura de terceiros. A distribuição desse
conteúdo original segue os direitos e a licença do projeto; não se atribui
licença externa fictícia. O shader transparente existente
`Assets/QuackQuack/Resources/RewardBatch.shader` é reutilizado sem alteração.
Pato e Aranha na prancha são assets locais preexistentes, apenas referências de
escala. Nenhum áudio novo: a referência autorada da Aranha foi preservada.

| Artefato | Função |
| --- | --- |
| `Assets/QuackQuack/Art/LakeCartoon/Combat/spider-web.asset` | Malha compartilhada: oito raios e quatro anéis de seda, contorno escuro e centro transparente |
| `Assets/QuackQuack/Art/LakeCartoon/Combat/spider-web.mat` | Material compartilhado com cores por vértice, sem textura adicional |
| `Assets/QuackQuack/Art/LakeCartoon/Combat/SpiderWebTelegraph.prefab` | Efeito reutilizável pelo pool, com EnemyAreaEffect e filho visual; sem collider ou rigidbody |
| `Assets/QuackQuack/Art/LakeCartoon/Combat/SpiderWebVisual.asset` | Política editável de tamanho inicial e expansão |
| `Assets/QuackQuack/Content/Enemies/Prototype/aranha.asset` | Vínculo exclusivo da Aranha ao novo prefab e à política |

A malha usa raio unitário, multiplicado pelo raio efetivo. Raio final **1,5**
vem de `LakeBehaviorSettings.FieldRadius`, sem duplicá-lo no controlador.
Tamanho inicial **0,18** e abertura em **0,15 s** são escolhas técnicas autoradas
na política, sujeitas à conferência jogável; não foram aprovados como valores de
balanceamento pelo usuário. Voo usa os **0,7 s** de TelegraphSeconds já existentes.
Permanência ativa continua **2,5 s**, lentidão **0,65** e intervalo de ataque
**3 s**. Na revisão explícita da T031, o dano da teia passou de 6 para **0**;
a Aranha persegue o Pato depois do lançamento e causa **8** por contato.

O alvo é a posição do Pato registrada no lançamento. A pequena teia parte da
posição da Aranha, percorre a trajetória fixa, chega e abre até 1,5. Não há
homing, disco preenchido ou anel separado prevendo a área. O antigo aviso de
área no chão foi removido somente para esse ataque. Durante o voo não há slow
ou bônus de velocidade. Na abertura, malha, slow e teste de pertencimento da
teia usam o mesmo raio efetivo. Não há dano na chegada ou na permanência.
Enquanto o Pato estiver dentro de qualquer teia ativa, todas as Aranhas recebem
2× de velocidade, sem acumular por sobreposição. Outras espécies não recebem
o bônus. A zona continua válida após a morte da autora, até expirar.

Sorting da teia: **3**, abaixo do Pato (**5**) e dos inimigos (**10**). O filho
visual se desloca; a raiz preserva o destino fixo. Pausa congela idade, voo e
expansão. Pool limpa autoria, origem, fase, escala e visibilidade. Nenhuma nova
alocação de malha/material ocorre no ataque: a mesma malha/material é reutilizada.

## Revisão e reprodução

A primeira amostra estática foi apresentada e o usuário pediu ajuste antes da
integração: sair pequena da Aranha e expandir ao chegar. Depois esclareceu
explicitamente alvo fixado no lançamento, possibilidade de desvio e remoção do
indicador de área. A implementação segue essa revisão; não se registra aprovação
física de uma versão final que não foi testada pelo usuário. Uma falha de
atualização da malha deixava partes apenas com o contorno escuro na prancha;
a atualização explícita dos buffers corrigiu a captura seguinte.

Unity 6000.4.3f1: menu `QuackQuack/003/Build T029 spider web candidate` gera a
amostra sem mudar vínculos. `Integrate reviewed T029 spider web` aplica os
vínculos na definição da Aranha. `.meta` são criados/preservados pelo Unity.
A prancha local regenerável fica em `Logs/003/T029/spider-web-sample.png` do
projeto usado na geração, fora do Git. É uma sequência ilustrativa de poses,
não captura de uma partida real nem medição de desempenho.

## Continuidade de estado — T030

Nenhum relógio paralelo foi introduzido: voo e expansão derivam de Age/Duration
e da política de conteúdo. O adapter futuro precisa preservar LaunchPosition,
destino fixo, fase Warning, Age/Duration, raio máximo, slow, autoria por EntityId,
relações do slot e deadlines. Raio efetivo e pose visual são derivados da mesma
política, identificada pela revisão de conteúdo. Leases locais não são IDs
duráveis. A T029 não implementa nem declara concluído o salvamento desses efeitos.

Esse capturador de produtor foi implementado na [T030](test-report-t030.md),
incluindo origem/destino, fase/clock e autoria histórica. Persistência de toda a
sessão em arquivo/novo processo continua nos gates próprios; não é aceite da T029.

## T036 — Base visual das regiões procedurais

Fonte original: `Systems/World/RegionGeometryBuilder.cs` e
`Editor/RegionGeometrySetup.cs`. Terra (.59/.69/.29), água (.15/.53/.56) e areia
(.96/.78/.43) reaproveitam os valores de `Editor/PolishArtEnvironment.cs` da 002.
Contornos/faces das rochas são geometria e cores originais, sem textura nova ou
imagem externa. Shader existente `Resources/RewardBatch.shader`, material
compartilhado com textura branca padrão. Nenhum áudio foi produzido/alterado.
Não atribuir licença externa: trata-se de conteúdo original do projeto.

| Artefato | Função |
| --- | --- |
| `Content/World/LakeRegionGeometry.asset` | Paleta opaca, medidas, sorting e limites de recursos |
| `Art/LakeCartoon/Environment/ProceduralRegions/RegionSurface.mat` | Material compartilhado com cores por vértice |
| `Art/LakeCartoon/Environment/ProceduralRegions/RegionGeometry.prefab` | Template inativo com corpo estático, MeshRenderer e dois colliders; sem malha temporária persistida |

Base visual técnica em grade: água/areia seguem a fronteira das células; a base
opaca de cada rocha coincide com seu footprint sólido, com face em gradiente.
Não se presume aprovação de estética final nem substituição dos assets cartoon
aprovados das cenas atuais. Não existe instância/GameObject por célula.
Sorting -6 conserva superfície abaixo de recompensas/personagens. Água é trigger
fora da layer 8; obstáculos sólidos usam layer 8. Medidas visuais/físicas derivam
dos mesmos dados; nenhuma extração automática de collider de sprite divergente.

Menu `QuackQuack/003/Capture T036 geometry samples` gera os renders locais
`Logs/003/T036/geometry-overview.png` e `geometry-detail.png` e audita 100 regiões.
Cena de preview é fechada em finally, mantendo a cena ativa do Editor. Capturas
e logs regeneráveis ficam fora do Git. Recursos serializados e `.meta` foram
gerados pelo Unity. [Resultados, limites e reprodução](test-report-t036.md).
