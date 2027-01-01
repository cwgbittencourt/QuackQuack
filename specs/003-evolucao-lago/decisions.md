# Decisões — Evolução do Lago

21/12/2026. Fonte externa `C:/Users/lucas/Desktop/Melhorias2.md`; não copiar para
repositório, anexar ao commit ou editar. Base Git `b393906`, runtime `1fba7a4`.
SHA-256 da fonte:
`97279959cab365b88c2cc2fc279955c47e1316068700ac81bc8fdf8412797980`.

## Aprovações explícitas do usuário

**D1 — principal manual e esgotamento (revisada durante T017):** Quack frontal
manual, custo fixo **40 unidades** (40% da capacidade base 100), sem limite de
três usos. Somente reserva <=0 após o consumo bloqueia até recuperar 75% do máximo
efetivo, em tick posterior. O ataque com reserva positiva insuficiente paga o
custo inteiro e pode deixar saldo negativo; a recuperação compensa esse saldo.
Intervalos suficientes e Pulmão podem permitir o terceiro, quarto ou mais usos
sem bloqueio. Ao desbloquear, zerar contador diagnóstico. Mantém botão/tecla comum.
Não existe Quack circular paralelo nem disparo automático do principal/evolução.

**D2 — duração e mundo:** proposta aprovada de geração contínua do Lago durante
partida finita, minibosses aos 5/10 min e chefe aos 15 min de simulação, vitória
depois de derrotar o chefe. Não cria modo infinito ou novo bioma.

**D3 — save exato:** escolha explícita de retomar **exatamente o estado salvo,
inclusive durante as batalhas**. Snapshot inclui o estado transitório necessário
para continuar ataques, cooldowns, recompensas, RNGs, regiões e duelos/chefe.
Checkpoint seguro, limpeza de inimigos/tiros ou reinício do encontro não atendem.

Essas decisões substituem o bloqueio anterior de planejamento. Não correspondem
a aceite de implementação ou a aprovação de valores de balanceamento/artes.

## Decisões de design adotadas para tornar o plano executável

Valores abaixo são políticas de design documentadas, não respostas adicionais
atribuídas ao usuário. Caso a revisão de produto queira alterá-las, atualizar
spec/contratos antes da task afetada.

| ID | Decisão e motivação |
|---|---|
| D4 | Quatro slots de arma (principal reservado + três), seis de passiva preservados; evoluções substituem origem. Não reduzir passivas pela constante compartilhada atual |
| D5 | Revisada explicitamente na T031: todas as Aranhas recebem 2× enquanto Pato está em qualquer teia ativa, inclusive após a morte da autora até expirar; nenhuma outra espécie recebe e sobreposição não multiplica. Teia aplica só lentidão, Aranha persegue e causa dano por contato |
| D6 | Uma arena especial ativa por vez; pedidos 300/600/900 são registrados uma vez e aguardam fila ordenada limitada se há duelo. Relógio não reinicia/para por duelo; atraso efetivo registrado, sem fingir spawn pontual quando ocupado |
| D7 | Comuns já dentro do duelo são deslocados a pontos externos válidos ou ficam suspensos com identidade intacta até vaga; nunca contam como mortos. Horda externa respeita limite global, não acumula pedidos ilimitados |
| D8 | Automático desligado por padrão; escolhe entre ofertas válidas com fluxo RNG dedicado persistido e ordem estável, sem consumir rerrolagem/banimento. Mantém seis passivas e evolução elegível. Se nenhuma melhoria existe, usa PULAR válido sem recompensa inventada |
| D9 | Salvar usa tick estável após todos os produtores/claims; engrenagem congela simulação. Restaura pausado, exigindo Continuar. Save preserva também oferta manual/pilha de contexto se existente; perfis/volumes atuais não são revertidos ao carregar sessão |
| D10 | Um slot local de sessão com backup recuperável, separado de progressão/perfis/opções. Nova partida com sessão salva exige confirmação de substituição. Abandono confirma perda, invalida a sessão salva correspondente e concede resultado parcial uma vez conforme regra vigente |
| D11 | Save não é consumido no load; reabrir retoma o mesmo instantâneo. Deduplicação de concessões permanentes usa identidade da sessão/transação de resultado, inclusive entre arquivos. Não prometer migração de sessão entre builds incompatíveis |
| D12 | Regiões geram terreno por seed/versão/coordenada; manter estado lógico e deltas mesmo sem view. Região descarregada não é despawn com recompensa nem remoção de tiros para baratear save. Simulação relevante de combate é preservada por estado lógico |
| D13 | Volumes master/música/efeitos em preferências separadas; uma trilha de contexto ativa. Pausa efetiva suspende música; SFX de interface podem continuar. Posição musical do save e preferência atual de volume são domínios diferentes |

## Gates de autoria/validação por lote

- Custo/cooldown/regen e recuperação devem ser autorados e comparados com os
  efeitos existentes. Não liberar esgotamento no mesmo tick; testar capacidade
  modificada, recuperação de saldo negativo e terceiro/quarto com reserva positiva
  sem bloqueio artificial. O perfil inicial T016 foi revisto explicitamente durante
  o playtest T017, conforme registro abaixo.
- Cura comum precisa ficar menos abundante em playtest, com percentual definido
  na task de balanceamento. Baseline atual 10%/cura15%; miniboss50% e chefe sem
  XP/cura preservados até pedido contrário. Não adotar 5% ou novo dobro do Sabão
  de sugestões anteriores como se estivessem aprovados.
- Três habilidades por cada miniboss e parâmetros de dano/intervalo são entregas
  de design autorado: proposta, protótipo, teste de reação, aprovação e só então
  VFX finais. Exemplos de padrões em research.md não são conteúdo aprovado.
- Antes da UI de penas, solicitar a imagem mencionada pelo usuário. Para logos,
  confirmar grafia do título (README atual: Quack-quack Survive) e aprovar amostras.
  Para áudio, definir referências, origem/licença e faixas efetivas por contexto.
- Confirmar fronteiras/capacidades físicas do streaming via teste e profiling;
  se não atender metas GameObjects/pools, registrar evidência antes de considerar
  novas tecnologias. Nenhuma licença/pacote/upgrade de engine presumido.

Nenhum gate acima foi encerrado por autoria deste plano. São dependências locais
antes de integrar valores/assets, não clarificações arquiteturais omitidas.

## Histórico de implementação T016 — 29/12/2026 (custo/limite substituídos na T017)

Após geração/validação do candidato isolado, o usuário respondeu **“Aprovar perfil
e matriz da revisão”**. Revisão recebida antes do vínculo ao personagem. Aprova-se
o [perfil e a matriz T016](primary-attack-review.md): custo fixo50, capacidade 100,
cooldown manual 0,3 s, recuperação 12/24 por segundo, três usos/limiar 75%, dano dos
níveis do frontal/supersônico e multiplicador cheio 2 uma vez, sem somar o circular.

O perfil 50 preservou recuperação adicional ao cooldown no envelope autorado
atual de 76.032 combinações de níveis/terrenos/relíquias. O gerador e a referência
opcional de dados no Pato foram integrados após essa aprovação. O resolver novo
continua na T017; o Quack legado ainda usa os dados antigos até essa migração.

Esta revisão encerra o gate de autoria de valores/matriz da T016. Não aprova
gameplay, arte/áudio, desempenho ou outras tarefas de balanceamento. Evidências
e limites em [relatório T016](test-report-t016.md).

## Correção de intenção do usuário na T017

Após jogar o player inicial, o usuário esclareceu que a penalidade dos três
Quacks deve resultar apenas do esgotamento: se houver recuperação suficiente,
o terceiro não penaliza. Pediu aproximadamente 40% de custo e escolheu
explicitamente **“40 unidades fixas (40% da capacidade base)”**, preservando o
benefício de Pulmão. Essa instrução substitui o limite obrigatório de três e o
custo 50 anteriores, sem mudar dano, cooldown, recuperação, setor ou evolução.
O saldo negativo descrito é retido internamente; a barra permanece vazia até
voltar a valores positivos, e o desbloqueio exige 75% do máximo efetivo.

## Revisão visual solicitada na T020

O usuário confirmou que a primeira build funciona corretamente e pediu arcos
mais bem acabados e um orientador visível no Pato, pois somente apontar o
analógico/WASD não comunica suficientemente a direção mantida do Quack. A
referência enviada tinha um círculo com ponta; depois esclareceu que poderia
ser somente meia-lua, sem círculo completo.

A revisão usa meia-lua frontal com pequena ponta, orientada pelo lastFacing já
usado no ataque. Não acrescenta outro comando nem estado de mira. Os arcos
recebem espessura afilada, pontas suaves e contorno, mantendo o setor efetivo.
O usuário aprovou o acabamento dos arcos na R2 e pediu somente que o orientador
ficasse menor, deixando polimento gráfico adicional para o futuro. Na R3,
raio, ponta e traços do indicador foram reduzidos 25%; os arcos do ataque foram
preservados. A nova proporção não é registrada como outro aceite físico ainda.

## Revisão da teia solicitada na T029

O usuário pediu que a teia comece pequena na Aranha e expanda na chegada até
1,5. Esclareceu que a Aranha se aproxima até alcançar distância de lançamento;
o alvo é o local do Pato naquele instante, permitindo desvio, sem homing e sem
indicador antecipando a área no chão. Esta revisão substitui a primeira amostra
estática apresentada. A integração usa os tempos de ataque já autorados; raio
inicial 0,18 e abertura 0,15 s são escolhas técnicas editáveis, não aprovação de
balanceamento. Área efetiva acompanha o desenho durante abertura; dano de
chegada não usa antecipadamente o raio final. Fonte/direitos e limites de aceite
estão em [manifesto](art-audio-manifest.md) e [relatório T029](test-report-t029.md).

## Revisões explícitas de combate na T031

Após aprovar o contato da Formiga no laboratório (4 a cada 3 s), o usuário pediu
metade do intervalo para elevar a dificuldade: **4 a cada 1,5 s**. Depois informou
que a Aranha não alcançava o Pato e esclareceu o comportamento desejado: teia
**sem dano**, apenas lentidão; Aranha deve perseguir e causar dano por contato.
Pediu contato da Aranha em dobro do da Formiga: **8**, mantendo seu intervalo
autorado de 3 s. A pausa de lançamento preserva o voo de 0,7 s, seguindo-se perseguição.

O usuário esclareceu que **outras Aranhas também recebem o bônus**, sem beneficiar
outras espécies, e escolheu **continuar até a teia expirar após a morte da autora**.
Assim, a autoria continua preservada para identidade/restore, mas não restringe
elegibilidade. Essa decisão substitui a condição de dona viva/exclusiva da T028;
não é uma alteração silenciosa dos testes anteriores. Várias teias continuam
dando somente 2×. Políticas de perseguição/recepção de haste são dados da espécie,
evitando herdar esse comportamento em Cururu apenas por compartilhar WebCaster.
