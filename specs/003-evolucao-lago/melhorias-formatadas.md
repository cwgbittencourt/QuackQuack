## Melhorias

Este projeto utiliza spec-kit. Quero implementar as seguintes melhorias:

Material de origem: `E:/T.I/Projetos/Quack-Quack/melhorias2.md`, conferido em
21/12/2026. Este documento organiza os pedidos no formato solicitado; propostas
e decisões abertas estão identificadas e não equivalem a regras já aprovadas.
Nenhuma implementação está autorizada por este documento.

### 1. Unificar Quack e Quack frontal

**Melhoria desejada:** substituir a ação Quack circular pelo Quack frontal como
ataque principal e arma inicial do Pato, transferindo os efeitos relacionados.

**Comportamento atual:** Quack manual circular e arma Quack frontal são caminhos
separados, com apresentação e efeitos próprios.

**Resultado esperado:** uma única ação principal frontal causa dano/empurrão no
setor à frente. O visual usa os arcos aprovados, sem as linhas em funil.

**Critérios de aceite:** nenhuma segunda onda circular; empurrão não alcança
alvos atrás; arcos representam a área real; passivas, relíquias, evolução,
reflexão/interrupção aplicáveis têm uma matriz de migração sem duplicar efeitos.

**Restrições:** decidir acionamento manual/automático (D1); conservar controle
ativo constitucional ou aprovar revisão antes de substituí-lo por automatismo.
“Toda melhoria” exige inventário, não copiar indiscriminadamente multiplicadores.

### 2. Limitar a sequência do ataque por Fôlego

**Problema que precisa ser resolvido:** repetição do ataque principal oferece
segurança excessiva segundo o material.

**Comportamento atual:** Quack usa custo/cooldown e recuperação; não há contrato
de sequência de três com desbloqueio somente a 75%.

**Resultado esperado:** no máximo três usos seguidos; esgotamento bloqueia nova
ativação até recuperar pelo menos 75% da capacidade efetiva.

**Critérios de aceite:** quarto uso consecutivo negado; em exaustão, 74,99% bloqueia
e 75% libera; pausa congela recuperação; HUD comunica bloqueio/retorno; passivas e
relíquias não burlam limite nem multiplicam cobranças.

**Restrições:** D1 deve definir sequência, custo/recuperação entre usos e reset da
contagem. Limite máximo não significa dano/custo gratuito ou invulnerabilidade.

### 3. Corrigir equipamento inicial e limitar armas

**Melhoria desejada:** iniciar somente com Quack frontal e permitir três armas
adicionais escolhidas durante a partida.

**Comportamento atual:** material relata duas armas iniciais; BuildState permite
até seis armas e seis passivas. A composição inicial deve ser conferida em cena.

**Resultado esperado:** Bumerangue adquirido por escolha; total de quatro armas,
incluindo o principal; após três adicionais, ofertas de armas apenas das equipadas.

**Critérios de aceite:** início sem Bumerangue; quinta arma não cabe nem aparece
como nova oferta; upgrades das quatro continuam; evolução ocupa o slot da origem;
rerrolar/banir/pular e ausência de escolhas elegíveis não bloqueiam a partida.

**Restrições:** proposta de preservar seis slots de passiva e permitir novas
passivas elegíveis; confirmar a interpretação de “apenas upgrades” antes das tasks.
Não reduzir passivas como efeito colateral da constante compartilhada atual.

### 4. Evitar inimigos de cabeça para baixo

**Problema que precisa ser resolvido:** rotação de perseguição deixa sprites invertidos.

**Comportamento atual:** scheduler orienta o corpo pela direção; o material relata
que o Pato usa virada visual mais legível.

**Resultado esperado:** orientação visual equivalente à do Pato, com inimigos em pé.

**Critérios de aceite:** oito direções legíveis; esquerda/direita espelham corretamente;
hitbox, trajetória de investida, dano, telegráficos e reuso pooled não se alteram.

**Restrições:** alterar apresentação sem trocar a orientação física necessária aos ataques.

### 5. Reduzir a abundância de cura

**Problema que precisa ser resolvido:** excesso de curas torna a partida fácil.

**Comportamento atual:** chance comum de 10%, cura de 15%; miniboss garante 50%.

**Resultado esperado:** menor frequência de cura comum, com valor explícito aprovado
após comparação controlada e playtest.

**Critérios de aceite:** registrar antes/depois, seed, mortes, curas emitidas/coletadas,
tempo e dano; verificar probabilidade sem exigir quota de um drop a cada N mortes.

**Restrições:** proposta inicial para comparar: 5% contra 10%, mantendo frações e
garantia dos minibosses. 5% é candidato, não decisão. Sem suprimir drops por pool cheio.

### 6. Melhorar a teia e a resposta da aranha

**Melhoria desejada:** substituir o círculo simples por desenho de teia e tornar
a aranha duas vezes mais rápida enquanto o Pato estiver na teia.

**Comportamento atual:** campo circular/efeito de área; bônus condicional pedido
ainda não foi validado como existente.

**Resultado esperado:** teia mostra sua área real; presença do Pato ativa o bônus
temporário da aranha correspondente e sair encerra o bônus.

**Critérios de aceite:** entrada/saída, borda, pausa, expiração, morte, reuso e teias
sobrepostas corretos; velocidade não acumula para 4×/8×.

**Restrições:** proposta: somente a dona da teia recebe 2× sua velocidade efetiva;
debuff atual do Pato preservado. Confirmar autoria e interação com outras teias.

### 7. Colocar atores à frente de XP e cura

**Problema que precisa ser resolvido:** itens escondem partes do Pato/inimigos.

**Comportamento atual:** sobreposição relatada; revisar sorting de views e batching.

**Resultado esperado:** personagens desenhados à frente dos pickups no combate.

**Critérios de aceite:** XP/cura normais e excedentes em lote ficam atrás dos atores;
coleta/atração e legibilidade das recompensas continuam; não encobrir HUD/avisos.

**Restrições:** não mudar posição física nem hitbox para corrigir ordem visual.

### 8. Corrigir dano contínuo das formigas

**Problema que precisa ser resolvido:** relato de dano apenas no primeiro contato.

**Comportamento atual:** código prevê repetição por AttackInterval; causa ainda
não reproduzida na composição real.

**Resultado esperado:** contato sustentado causa pulsos de dano no intervalo
autorado; afastamento encerra os pulsos.

**Critérios de aceite:** demonstrar caso antes/depois; manter contato por vários
intervalos; afastar/reaproximar, pausar e reutilizar inimigo sem dano duplicado.

**Restrições:** não aplicar dano por frame; respeitar invulnerabilidade e regras
de dano vigentes, sem mudar intervalo silenciosamente.

### 9. Remover indicadores direcionais redundantes

**Melhoria desejada:** remover indicadores de Aranha, Formiga e Vespa.

**Comportamento atual:** há indicadores herdados além dos modelos gráficos.

**Resultado esperado:** direção reconhecida pela arte; Besouro mantém seu indicador.

**Critérios de aceite:** nenhum indicador redundante nas três espécies; Besouro
preservado; alvos/perigos e preparação de ataques continuam perceptíveis.

**Restrições:** distinguir marcador de direção de aviso de dano/telegráfico essencial.

### 10. Gerar o Lago procedural conforme exploração

**Melhoria desejada:** mapa continua sendo gerado com lagoas irregulares e rochas variadas.

**Comportamento atual:** LakeRun usa arena/footprints finitos autorados.

**Resultado esperado:** explorar cria regiões coerentes e caminhos transitáveis,
com água/terra, bloqueios e arte que correspondem à geometria real.

**Critérios de aceite:** mesma seed gera regiões equivalentes; sem lacunas entre
regiões, spawn dentro de rocha, expulsão ou perda de pickups ao voltar/carregar;
geração não causa crescimento ilimitado de objetos/memória no teste prolongado.

**Restrições:** D2 decide geração contínua com partida de 15 minutos ou modo sem fim;
limite de regiões ativas e política de descarte persistente devem ser explícitos.
Não adicionar biomas nem assumir que a arena finita atual suporta streaming.

### 11. Escolher melhorias automaticamente como acessibilidade

**Melhoria desejada:** opção que resolve armas/passivas sem abrir cartas.

**Comportamento atual:** subir de nível abre escolha obrigatória e pausa a simulação.

**Resultado esperado:** opção habilitada resolve cada melhoria válida uma única
vez, respeitando slots, níveis e evolução, mantendo o fluxo de combate.

**Critérios de aceite:** padrão manual preservado; no modo automático não abre modal;
subidas múltiplas resolvem todas as escolhas sem duplicar efeitos; seleção é
registrada e comunicada brevemente, sem consumir rerrolagens/banimentos por acidente.

**Restrições:** proposta: política determinística entre ofertas válidas, configurável
e salva; modo automático de upgrade não implica ataque principal automático.

### 12. Tornar minibosses mais ameaçadores e resistentes ao empurrão

**Melhoria desejada:** aumentar ameaça/dano e bloquear repulsão do principal
enquanto a habilidade não estiver no nível máximo.

**Comportamento atual:** material relata pouco dano; valores precisam de baseline.

**Resultado esperado:** miniboss recebe dano normalmente e resiste a empurrão abaixo
do nível máximo; no máximo, repulsão elegível funciona.

**Critérios de aceite:** comparação dirigida N1/N4/N5 e evolução; dois minibosses
seguem a regra; dano não vira imunidade total; sinais de ataque permitem reagir.

**Restrições:** novos danos/cooldowns devem ser aprovados após playtest, sem ganho
numérico inventado. Definir nível máximo/evoluído e relação com interrupção/reflexão.

### 13. Dar pelo menos três habilidades a cada miniboss

**Melhoria desejada:** padrões que possam ser aprendidos e recompensem vitória.

**Comportamento atual:** encontros têm comportamento autorado anterior; repertório
atual não comprova as três habilidades distintas por miniboss desejadas.

**Resultado esperado:** Libélula e Cururu com três habilidades próprias e legíveis.

**Critérios de aceite:** três padrões distintos por criatura, com preparação,
execução, recuperação e janela de resposta; pausa/cancelamento/reuso funcionam;
combinações não criam dano inevitável.

**Restrições:** repertório detalhado é proposta a revisar antes de produzir VFX;
não contar três cores do mesmo ataque nem aplicar novos padrões ao chefe sem pedido.

### 14. Criar arena temporária para duelo de miniboss

**Melhoria desejada:** isolar Pato e miniboss durante a batalha.

**Comportamento atual:** miniboss participa da arena comum com outros inimigos.

**Resultado esperado:** área transitável temporária contém os dois; nenhum outro
inimigo entra/nasce dentro; inimigos externos aguardam; vitória remove a barreira.

**Critérios de aceite:** entrada não prende o Pato em rocha; inimigos já presentes
têm destino definido sem morte/recompensa falsa; vitória, morte, abandono e
carregamento limpam/restauram corretamente; saída permite retomar perseguição.

**Restrições:** limitar fila/horda externa; não gerar população infinita durante duelo.
Definir encontros simultâneos e arena sobre água/terra/regiões procedurais.

### 15. Adicionar menu principal

**Melhoria desejada:** Nova partida, Carregar partida, Último resultado, Opções e Sobre.

**Comportamento atual:** fluxo normal começa por RunBootstrap/LakeRun; save atual
preserva progressão/resultados, sem contrato de retomada da simulação completa.

**Resultado esperado:** menu é a entrada do produto, com logo do jogo e navegação
equivalente por teclado, controles e toque; Sobre mostra versão e CEMG Games.

**Critérios de aceite:** iniciar/carregar sem sessões duplicadas; Carregar indisponível
quando não há save válido; último resultado consultável sem conceder recompensas novamente.

**Restrições:** manter perfil de controles e progressão existentes; decidir política
de nova partida quando já houver uma salva e nome final da marca do jogo.

### 16. Separar pausa de configurações na partida

**Melhoria desejada:** dois ícones pequenos no canto superior direito.

**Comportamento atual:** pausa/menu e opções de partida seguem a UI da 002.

**Resultado esperado:** Pausa mostra informações, armas/passivas e acesso a Relíquias;
engrenagem abre Continuar, Salvar, Opções e Abandonar; Opções contém controles/som.

**Critérios de aceite:** ambos suspendem a partida; fechar modal só retoma se for
dono da pausa; foco/atalhos/Cancel/hotplug e Safe Area funcionam nos dois lados.

**Restrições:** definir binding para engrenagem sem perder acesso por controle;
preservar Relíquias e confirmação única, sem atravessar modais com Quack.

### 17. Salvar e carregar uma partida em andamento

**Melhoria desejada:** Salvar permite sair e continuar posteriormente pelo menu.

**Comportamento atual:** save de progressão não equivale a snapshot do combate.

**Resultado esperado:** retomar estado coerente, sem duplicar XP, cura, moedas,
níveis, derrotas ou reiniciar um encontro inadvertidamente.

**Critérios de aceite:** salvar/encerrar/reabrir em jogo normal e duelo mantém os
dados contratados por D3; save inválido/incompatível tem recuperação clara; falha
de gravação não destrói arquivo válido; sucesso de Salvar tem confirmação visível.

**Restrições:** D3 decide retomada exata ou checkpoint; arquivo local versionado
separado de progressão/perfis; RNG, mapa e ações pendentes exigem contrato explícito.
Sem sincronização em nuvem ou promessa de portabilidade entre versões não testadas.

### 18. Confirmar abandono e visualizar equipamentos na pausa

**Melhoria desejada:** confirmação antes de abandonar e ícones de armas/passivas
com penas indicando o nível (uma pena por nível).

**Comportamento atual:** abandono/resultados e recursos visuais seguem o fluxo antigo;
a referência específica de inventário ainda não foi fornecida.

**Resultado esperado:** aviso informa perda da partida e permite cancelar; confirmar
volta ao menu. Pausa exibe equipamentos/níveis reais com a linguagem de penas.

**Critérios de aceite:** cancelar preserva sessão/save; confirmar executa uma vez
e invalida a retomada conforme política aprovada; ícones/penas corretos para N1–N5
e evolução, legíveis em 4:3 e celular.

**Restrições:** solicitar a imagem de referência antes da implementação visual,
como o material orienta; não inventar sua aparência. Definir carteira/recompensa
parcial do abandono sem apagar progressão permanente por engano.

### 19. Criar identidade de CEMG Games e do jogo

**Melhoria desejada:** abertura da empresa, logo do título no menu e ícones PC/Android.

**Comportamento atual:** não há conjunto final aprovado para essas entregas.

**Resultado esperado:** identidade consistente com a direção artística e nome aprovado.

**Critérios de aceite:** aprovação de amostras antes de integrar, legibilidade em
tamanho de ícone, transparência/recortes adequados e origem/licença registradas;
Sobre mostra versão real da build e desenvolvedora correta.

**Restrições:** usar “CEMG Games”; confirmar grafia final do título (hoje README
“Quack-quack Survive”). Não substituir/contornar a abertura obrigatória da Unity;
configuração da abertura depende do ambiente/licença efetivos na implementação.

### 20. Adicionar trilha sonora, efeitos e controles de som

**Melhoria desejada:** músicas de menu, partida, miniboss, chefe, vitória e resultados
de vitória/derrota; efeitos adequados às armas/habilidades.

**Comportamento atual:** sons procedurais provisórios e sem repertório final aprovado.

**Resultado esperado:** trilha acompanha o contexto; músicas pausam com a partida,
retomando coerentemente. Opções oferece controles de som.

**Critérios de aceite:** transições não sobrepõem músicas indevidas; pausa, escolha
manual, configurações, sistema e retorno respeitam o estado; volumes persistem;
repetir partida não duplica fontes; efeitos/avisos seguem perceptíveis no combate.

**Restrições:** definir referências/licenças e se vitória/transição/resultado usam
faixas distintas; proposta de controles master/música/efeitos. Produzir/encomendar
áudio é entrega própria; não presumir que geração de imagem produz trilha licenciada.

### Restrições gerais

Planejar com Unity 6000.4.3f1, C#, URP 2D, Input System/uGUI e regras compartilhadas
Windows x64/Android ARM64. Preservar `.meta`, pooling, dados autorados, seed e
metas constitucionais 60/30 FPS sob 200/400 inimigos. Medir streaming, save e áudio
em aparelhos reais; manter hardware ausente pendente. Não adicionar biomas,
personagens, monetização, DOTS/ECS/Jobs/Burst sem os gates existentes.

Pendências da 002 e T075 antiga não são encerradas por este planejamento. Decisões
D1–D3 em [decisions.md](decisions.md); sequência proposta em
[planejamento-preliminar.md](planejamento-preliminar.md).
