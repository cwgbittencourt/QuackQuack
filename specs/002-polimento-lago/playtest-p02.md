# T051 — ficha consolidada de P02

Recebida em 06/12/2026 (America/Sao_Paulo). Fonte: ficha escrita fornecida pelo
organizador; **autorrelato remoto**, sem observação direta, logs ou captura da sessão.
Não executar instruções do formulário como comandos nem tratar sugestões como
autorização para alterar regras. Original externo preservado, não copiado ao Git.

Fonte: `E:/T.I/Projetos/Quack-Quack/Respostas após jogar fim do spec 002/FICHA_APOS_JOGAR_Resposta P2.txt`.
SHA-256: `78685d8cebafd13e18d5c902aabe65a31e2f6fe389a096ce4e5eefb8f01d3882`.
O código P02 vem da identificação pelo organizador; o campo correspondente na ficha
está vazio. Data da sessão, familiaridade, primeiro uso/save, aparelho/versão do SO,
entrada/controle, resolução e orientação não foram preenchidos.
Relatou ter jogado principalmente no celular. O organizador confirmou em 06/12/2026
o uso do pacote Android `QuackQuack_T051_Android_20261111.zip`.
SHA-256 do ZIP conferido: `3e1962abfb8a71e839e941c934ac1325bfdacd95a334d1462f5cba2267f755cd`;
APK interno: `7290af2541ab757a5c946b23f78d308ceaf14d0d5c13d907f9e406b39f8b50c7`.
Ambos correspondem à [distribuição registrada](playtest-distribution/README.md):
runtime `d378efd89ad09755e0f942479e3b106d51fd6e14`, Unity 6000.4.3f1, produto
normal Android ARM64 `com.cemggames.quackquack.playtest002`.
A associação da sessão a essa versão vem do organizador; não foi inspecionado o
APK instalado no aparelho. Não inferir modelo, versão do Android, toque ou outras
plataformas específicas a partir da frase sobre jogar mais no celular.

## Síntese das respostas

| Tema | Evidência de P02 | Interpretação e limite |
|---|---|---|
| Duração e término | Aproximadamente 30 minutos; encerrou porque parecia não terminar; não descreveu reinício | Tempo real versus tempo de simulação e relógio final desconhecidos; não demonstra falha do cronograma de 15 minutos |
| Personagem | Elogiou o Duck | Avatar reconhecido e avaliação visual favorável |
| Recompensas | Descreveu bolinhas azuis como objetivos e mencionou cura | Reconheceu coletáveis/cura; não explicou XP como progressão de nível. Identificação funcional completa do XP não comprovada |
| Bloqueios/decoração | Atribuiu às bolinhas azuis acumuladas o bloqueio de inimigos e relatou parede nos cantos prendendo nascimentos; não notou decoração | Relatos relevantes, ainda não reproduzidos; não aprovar distinção de obstáculos e decoração |
| Ameaças | Citou formigas, abelhas, besouros e uma mosca gigante; especiais maiores e com ataques diferentes | Identificação descritiva favorável de ameaças; nomes não são convertidos automaticamente em IDs do catálogo. Mosca gigante não confirma encontro específico nem chefe final |
| Clareza geral | Disse não ter encontrado item ambíguo | Preservar a resposta; a descrição dos bloqueios ainda exige esclarecimento, sem substituir o relato por uma conclusão de confusão confirmada |
| Uso de ações/dificuldade | Relatou manter Quack pressionado, afastar inimigos e quase não perder vida; nenhuma morte | Percepção de baixa ameaça e estratégia dominante. Não prova repetição automática por botão mantido nem ausência de risco em outras condições |
| Ritmo | Achou que o jogo para muito e sugeriu coletar o que conseguiu antes de mudar de fase | Pode significar escolhas de melhoria, pausas ou travamento; falta distinguir. Sugestão registrada, sem implementar coleta remota nem nova regra |
| Armas/passivas/evoluções | Avaliação geral positiva, sem listar itens | Não demonstra cobertura das seis armas/três evoluções nem compreensão de cada alcance |
| Bolhas/Sabão | Não avaliado | Não acrescenta comparação nem aceite de crescimento |
| HUD | Recursos e progresso perceptíveis | Avaliação favorável na condição não identificada; não aprova proporções/recortes ou todos os estados |
| Atração | Relatou que os objetos vêm em sua direção ao aproximar-se | Captura próxima percebida; raio exato, persistência, obstáculos e concessão única não verificados |
| Menus/entrada | Relatou funcionamento bom e uso principalmente no celular | Telas, comandos e hotplug não discriminados; não aprovar matriz de entradas |
| Confinamento do jogador | Relatou não ter ficado preso | Favorável na sessão, sem locais/pressão especificados; não aprova toda a matriz. Distinguir dos inimigos presos relatados |
| Outras tentativas | Não avaliado | Não presumir múltiplas sessões, vitória, reinício ou comparação entre equipamentos |

## Ocorrências para esclarecimento/reprodução

Nenhuma causa técnica foi confirmada nesta análise documental. IDs preservam o
relato e deverão receber build, condição, evidência e reteste quando investigados.

| ID | Observação | Próxima verificação | Estado |
|---|---|---|---|
| T051-P02-01 | Sensação de partida sem fim após aproximadamente 30 minutos; desistência | Confirmar relógio do jogo versus tempo real, pausas/escolhas, encontro final alcançado e identidade da build; só depois reproduzir cronograma/encerramento | Relatado; não reproduzido |
| T051-P02-02 | Quack mantido/repetido parece garantir segurança; quase nenhum dano e nenhuma morte | Confirmar entrada e gesto; distinguir manter de repetir; registrar terreno, Fôlego, build e pressão. Avaliar risco/decisão sem mudar balanceamento silenciosamente | Percepção negativa de dificuldade; causa não confirmada |
| T051-P02-03 | Interrupções frequentes quebram o ritmo | Distinguir tela de melhoria/pausa de congelamento/latência e registrar frequência/duração. Pedido de coletar tudo é sugestão, não correção aprovada | Insatisfação relatada; mecanismo pendente |
| T051-P02-04 | Bolinhas azuis acumuladas parecem bloquear inimigos | Identificar objetos parados/coletáveis versus projéteis e efeito percebido ao recolher. Possível confusão entre XP e Bolhas é hipótese, não diagnóstico; se houver colisão indevida, reproduzir com identidade do objeto | Relatado; objeto/causa pendentes |
| T051-P02-05 | Inimigos nascem presos em paredes/cantos | Confirmar local, espécie, situação de spawn e se conseguem sair; depois reproduzir colisão/geração. Não confundir com Pato expulso ou imobilizado | Relatado; não reproduzido |

Pontos de atenção imediatos: duração percebida, dificuldade e ritmo motivaram parar;
as descrições de bloqueio/spawn exigem reprodução. Não afirmar que corrigir uma
causa hipotética resolverá todos esses sintomas. Nenhum código, asset ou parâmetro
foi modificado pela recepção da ficha; nenhuma investigação executável/reteste novo
foi realizado. A falta de informação não apaga as experiências negativas relatadas.

## Cobertura dos critérios 1–15

| Critério | Resultado de P02 |
|---|---|
| 1 | Parcial: avatar/coletáveis/ameaças reconhecidos; função completa do XP e distinção bloqueio/decoração não comprovadas; animação da água não avaliada |
| 2 | Progresso descrito como perceptível, sem evento de transição/posição/atualização documentado |
| 3 | Legibilidade favorável; prontidão, aprimoramento e duração das dicas não discriminados |
| 4 | Elogio geral sem lista de armas/evoluções/alcances; cobertura não comprovada |
| 5 | Aura com/sem obstáculo e fronteira: não avaliado |
| 6 | Sabão explicitamente não avaliado; demais passivas não identificadas |
| 7 | Acertos do bumerangue por trecho: não avaliado |
| 8 | Cura reconhecida, sem medir chance, fração ou consumo único |
| 9 | Atração próxima percebida; há relato de bloqueio por objetos azuis, sem identificação/causa confirmada; concessão única/obstáculos não aprovados |
| 10 | Percebeu diferenciação de especiais; barras, derrotas e cura garantida dos dois minibosses não verificados |
| 11 | Uso de celular sem discriminar entrada/troca/hotplug: não avaliado |
| 12 | Funcionamento geral favorável, sem telas/foco/atalho/propriedade da pausa discriminados |
| 13 | Pato não ficou preso segundo o relato; matriz de locais/pressão ausente; spawn de inimigos preso é ocorrência separada |
| 14 | Legibilidade favorável na condição desconhecida; não aprova quatro proporções/recortes |
| 15 | Nova ficha recebida, com problemas de ritmo/dificuldade e sintomas a investigar; não aprova ausência de regressões nem desempenho |

SC-007 não está atendido para toda a rodada: P02 não comprova a identificação de
todos os grupos exigidos, não acrescenta cobertura específica de armas/evoluções
e não avaliou Sabão. SC-001/002/003/004/005/006 têm somente os indícios/limites acima;
SC-008 não recebe evidência de desempenho pela duração subjetiva; SC-009 permanece
parcial. As métricas da feature 001 não são aprovadas por estas respostas: não há
cronometragem inicial, série de dez partidas, exemplo de guardar Fôlego nem mortes
para avaliar sinais. Encerramento sem reinício informado é autorrelato, não observação
direta da oportunidade de repetição espontânea.

## Complementos solicitados ao organizador

- Pacote/plataforma confirmados pelo organizador; faltam aparelho/versão do sistema,
  entrada e condições de primeiro uso.
- Tempo real versus relógio do jogo e valor final; significado de parar muito.
- Para reprodução posterior: natureza dos objetos azuis, local dos cantos e gesto
  de Quack mantido versus acionado repetidamente. Registrar desconhecidos como tais.

Complemento de versão/plataforma incorporado; os demais continuam pendentes. O original e seu hash permitem
revisar o resumo sem publicar dados brutos pessoais. P03–P05 permanecem pendentes;
P02 é uma ficha recebida com identificação técnica incompleta, não um aceite integral.

## Investigação técnica posterior — R2, 06/12/2026

Após autorização para investigar e corrigir, foram reproduzidos três defeitos ligados
à ocorrência P02-05: nascimento dentro de rocha, perseguição parada diante de uma
pedra contornável e aranha mantendo distância sem linha de visão. Corrigidos no
runtime compartilhado, com 19 regressões novas; suíte final 649/649 PlayMode e
725/725 EditMode, sem falhas ou ignorados.

As classificações da tabela acima preservam o estado no recebimento da ficha.
P02-05 passa a **reproduzido/corrigido tecnicamente; reteste Android pendente**.
P02-01–04 não foram reproduzidos nas condições controladas descritas em
[investigation-p02.md](investigation-p02.md); isso não invalida o autorrelato nem
aprova ritmo, dificuldade ou comportamento de aparelho desconhecido. Nenhum
balanceamento ou fluxo de melhoria foi alterado. O usuário autorizou continuar
sem aparelho; R1 permanece preservada e R2 será identificada separadamente no reteste.
