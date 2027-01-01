# Contratos observáveis — Evolução do Lago

Design da 003. Estende [contratos 002](../../002-polimento-lago/contracts/gameplay-contracts.md)
somente nas mudanças explicitadas; decisões em [decisions](../decisions.md), estado
persistente em [modelo](../data-model.md). Execução incremental e evidências em [tasks](../tasks.md).

## C1 — Comando manual, área e sequência (FR-001/002)

Uma borda de QuackPressed corresponde a no máximo uma tentativa. Tentativa aceita
consome Fôlego uma vez, incrementa contador/AttackId e emite uma onda frontal.
Quack antigo e runner automático não podem emitir outra onda. Input segurado,
troca de dispositivo, confirmação de carta, load e fechamento de modal não criam
nova borda. Direção é a última orientação válida do jogador, preservada parado.

Acertos/repulsão/interrupção/reflexão elegíveis só no setor real; visuais em arcos,
sem funil. Migrar efeitos com matriz por dado de origem e não adicionar dano/cadência
duplos ao principal. Pulmão/Amuleto, relíquias e evolução recomputam atributos do
estado base. Agendar o mesmo principal como automático e manual é inválido;
as demais armas mantêm seus ataques automáticos.

Não há contador máximo de usos. Custo fixo 40; somente Fôlego esgotado entra em
RecoveryLocked. Consumo a partir de reserva positiva pode ficar negativo e é
recuperado integralmente. Nenhuma tentativa é aceita enquanto bloqueado. Recuperação >=75% do máximo efetivo,
observada em tick posterior, libera e zera sequência. Pausa não recupera. Alterar
capacidade não deve limpar lock por reconstrução; dados devem impedir bypass da
penalidade. Testar 74,99%/75%, saldo negativo, recuperação entre usos e quarto ataque
com Pulmão, com e sem esgotamento; reserva positiva no terceiro/quarto não bloqueia.
Cada nova borda rejeitada durante o bloqueio aciona um pulso vermelho temporário
na barra/trilho/ícone de Fôlego, inclusive vazia, sem gasto ou ataque. Segurar o
botão não repete o aviso; pausa e modais não produzem tentativas. Ao desativar a
composição, remover a assinatura e restaurar as cores, sem persistir essa entrada.

Evolução do principal preserva acionamento manual, contagem e cooldown; não oferece
um Quack circular oculto. Reflexão de projétil e interrupção mantêm elegibilidade
existente, mas só à frente. Não traduzir resistência de miniboss em invulnerabilidade.

## C2 — Slots, ofertas e automático (FR-003/011)

Inicial=principal N1 apenas. Máximo quatro armas, incluindo principal reservado;
Bumerangue é aquisição oferecida. Seis passivas independentes. Evolução substitui
origem sem liberar espaço para quinta arma ou reapresentar sua origem por engano.
Ofertas excluem armas novas quando os adicionais estão cheios, sem bloquear
upgrades/evoluções/passivas elegíveis. Regras de banir/rerrolar/pular preservadas.

Automático opcional usa candidatos válidos/ordem estável e RNG dedicado exportável,
confirma offerId uma vez e registra escolha. Sem tela e sem consumir recursos
adicionais de rerrolar/banir; processamento de vários níveis tem budget e fila,
sem perder níveis. Nenhuma opção de melhoria: PULAR válido, sem XP/moedas artificiais.
Se dados impedem toda ação, preparação falha e teste exige corrigir conteúdo.
Manual mantém pausa e Cancel não resolve escolha. Não alternar modo no meio de
oferta já aberta; carregar restaura a mesma oferta/recursos/RNG.

## C3 — Apresentação, contato e teia (FR-004–006)

Espelhamento/orientação do sprite não muda collider/heading de investida. Render
de atores acima de XP/cura, incluindo batching; avisos essenciais/áreas/HUD mantêm
ordem funcional. Remover apenas direções redundantes das três espécies pedidas.

Formiga causa contato em instantes elegíveis de AttackInterval com invulnerabilidade
vigente. Permanecer não exige novo OnCollisionEnter; sair suspende aplicação,
sem empilhar múltiplos colliders como dano novo. Reproduzir relato na cena real
e versão normal antes de considerar código NextContact existente como suficiente.

Revisão T031: Pato em qualquer teia ativa dá fator 2 a todas as Aranhas elegíveis;
outras espécies ficam em 1. Interseção não acumula. Morte da autora não cancela
a teia nem o bônus antes da expiração; autoria/leases continuam distintas e não
são transferidas no reuso/carga. Fora de todas as teias ou após expirar, fator=1.
Slow do Pato permanece conforme dados atuais. Desenho representa raio real.
Revisão do usuário na T029: pequena teia parte da Aranha e viaja ao último local
do Pato no lançamento, sem perseguir ou prever área no chão. Ao chegar, expande
até 1,5; voo não aplica slow/bônus. Pertencimento usa o raio visível da fase.
Na revisão T031 a teia não causa dano, inclusive no impacto; a Aranha continua
perseguindo após lançar e usa apenas dano de contato base 8. Formiga usa dano
base 4 em intervalos de 1,5 s. A invulnerabilidade compartilhada continua vigente.

## C4 — Mundo procedural e limites (FR-007/008)

Gerar terreno por seed/coordenada/versão, independente da ordem de visita. Bordas
conectadas, caminhos e área inicial válidos antes de posicionar Pato/spawns. Câmera
acompanha exploração. Contenção local impede atravessar rocha/área não pronta,
sem parede global invisível herdada do LakeRun finito. Loading/retenção segura
de região deve ser explicado visualmente e não expulsar o jogador.

Há teto explícito de regiões com física/apresentação, budgets de geração e estado
lógico persistente por região. Descarregar view não produz derrota, duplica drop,
cancela recompensa ou muda RNG de combate. Não usar reinicialização de região como
GC de gameplay. Se região/ataque é necessária ao duelo, pin até encerramento seguro.
Não ocultar falha de capacidade descartando dados; dimensionar máximos suportados.

Cronograma usa relógio de simulação e emite 300/600/900 uma vez. Duelo não pausa
relógio; encontro ocupado recebe solicitação em fila limitada. Chefe pode começar
depois de 900 s se duelo anterior ainda ativo, mantendo a solicitação única e motivo
de atraso; vitória depende de derrotá-lo. Registrar tempo pedido/tempo efetivo.

## C5 — Minibosses e arena (FR-009/010)

Cada criatura tem três AbilityIds distintos com preparação/execução/recuperação,
janelas de resposta e tabela autorada. Parâmetros/dano precisam de ensaio e aceite.
N1–N4 do principal não repelem miniboss; N5/evolução podem repelir segundo regras
do ataque. Resistência não remove dano nem todos os outros efeitos por acidente.

Arena temporária passa por preparação atômica: geometria transitável, participantes
válidos, comuns removidos do interior sem derrota/drop e barreira funcional.
Comuns externos aguardam em população global limitada; pedidos expirados não viram
fila infinita. Nenhum invasor atravessa a barreira, incluindo investida ou spawn.
Após vitória, liberar comuns e regiões fixadas; morte/abandono fazem limpeza terminal.
Duelo e chefe não disputam duas arenas simultâneas. Salvar inclui qualquer fase
estável de duelo/boss, sem reiniciar habilidade ou apagar dano/avisos ao carregar.

## C6 — Save exato e fronteira temporal (FR-014/015)

Salvar é permitido pela engrenagem em partida, duelo e chefe. Abertura adquire
pausa; aceitar save aguarda fim do tick transacional atual com comandos, física,
ataques, claims, RNG e eventos consistentes. Fila de apresentação reconstituível
não deve disparar eventos de domínio novamente. Ofertas existentes podem ser
exportadas como estado; não conceder carta para “estabilizar” o save.

Exatidão significa mesmos dados de gameplay no tick salvo, mesmas relações,
fase/cooldown/posições/velocidades, alvos atingidos, obrigações e próximo estado
dos RNGs. Após load, próximos eventos acontecem conforme os tempos restantes,
com tolerâncias físicas explícitas do projeto; nenhuma promessa de solver binário
idêntico entre drivers, plataformas ou versões incompatíveis. Não converter em
checkpoint, limpar projéteis/ondas/teias ou reconstruir onda do zero para simplificar.

| Domínio obrigatório | Dado que não pode ser perdido/reiniciado |
|---|---|
| Relógio/run | SessionId, tick, fase de origem, agenda, pedidos/pendências e ordinais |
| Jogador/build | posição/velocidade, vida/Fôlego/lock/usos, invulnerabilidade, cooldowns, escolhas/recursos/relíquias |
| Inimigos/boss | IDs, definições, vida, movimento/empurrão, fases/avisos, alvos travados e timers de contato/ataque |
| Ataques/áreas | dono, posição/velocidade/tempo restante, outbound/inbound, hits por trecho, próximas aplicações |
| Recompensas | ledger, derrotas já registradas, valores/posições/fases/atração e descartes, inclusive lote/pendências |
| Mundo/duelo | seed/versão, deltas/regiões/streaming, barreira/participantes/comuns suspensos, refúgios |
| Aleatoriedade | estado completo/versionado por fluxo e próximo ID |
| Resultado | estatísticas, outcome e transação permanente ainda pendente/confirmada |
| Contexto | oferta/pausa sem gestos de entrada; contexto/posição musical para restaurar em pausa |

Load valida tudo antes de publicar uma sessão. Reconstituir terreno → pools/IDs →
atores → vínculos → ataques/ledger → agendas/UI; eventos de criação para carregar
não geram recompensa, ataque ou telemetria de derrota fictícia. Injetar RNG restaurado
antes de qualquer operação que possa sorteá-lo. Recalcular caches sem mutar valores.
Novas leases são associadas às identidades lógicas, nunca restauradas literalmente.
Sucesso publica PausedReady; só Continuar avança o tempo. Falha limpa contexto
parcial e volta ao menu com mensagem, sem substituir arquivo válido.

## C7 — Arquivos, progresso e abandono (FR-012/015/016)

Save versionado em slot separado de progressão/preferências, com temporário,
validação, backup e troca atômica no mecanismo já usado/adaptado. Falha de espaço/
escrita preserva arquivo válido e mantém partida pausada. Incompatibilidade é
explícita; não alterar save antigo silenciosamente. Sessão não é consumida por load.

Resultado/recompensa permanente usa SessionId + ResultTransactionId: carregar o
mesmo save e finalizar outra vez não paga duas vezes. Reconciliação entre arquivos
tolera crash entre intenção/commit/invalidação sem perder carteira. Consulta do
último resultado não chama concessão. Nova partida com save exige confirmação
de substituição; abandono também confirma perda da sessão e invalida retomada
correspondente, mantendo progresso permanente e regra de recompensa parcial.

## C8 — Fluxo, pausa e inventário (FR-012/013/017)

Abertura → MenuPrincipal → Nova/Carregar → Sessão; resultado permite consulta,
nova partida e menu. Opções/Sobre são navegáveis sem sessão inicializada.
Pausa e engrenagem têm ícones distintos no topo direito. Pausa mostra informações,
armas/passivas/penas e Relíquias; engrenagem Continuar/Salvar/Opções/Abandonar.
Cada modal guarda foco anterior e dono da pausa; fechar filho não retoma pai.

Cancel durante gravação não interrompe commit deixando arquivo inválido. Não usar
um boolean global de pausa para menus aninhados; nem perder contexto em hotplug.
Perfis de controle e acessibilidade têm acesso focalizável; gráfico de navegação
inclui novas telas. Imagem de referência das penas é solicitada antes de produzir
essa UI; número de penas segue níveis e evolução tem sinal específico.

## C9 — Arte, áudio e metas (FR-018–020)

Referências/samples aprovados antes de integração, incluindo grafia do título.
Registrar fontes/licenças, dimensões/pivôs/importação e metas. Não adicionar espécies
da referência nem comprimir/redesenhar arte por conveniência sem medir. Abertura
CEMG Games respeita o ambiente/licença Unity; não contornar splash obrigatório.

Uma trilha por contexto, com política de transição e pausa efetiva. Pausa suspende
playhead musical; Continuar retoma, e load reconstitui contexto/posição do snapshot
sem voltar o volume atual. Master/música/efeitos persistentes; UI pode emitir SFX
com música congelada. Não duplicar fontes após load/reinício ou atravessar vitória
com música de duelo. Faixas finais e direitos de uso são entregas verificáveis.

Quatro proporções, recortes e duas paisagens reais, Windows/Android IL2CPP e entradas
físicas por modelo. Perfil streaming, save/load, áudio, duelos e 200/400 com mesmas
condições identificadas antes/depois. Ausência de hardware ou desempenho parcial
nunca é aceite automático; gates 001/002 continuam independentes.
