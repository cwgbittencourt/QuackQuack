# T021 — Snapshot do principal e da build

30/12/2026, base `074e83a`, Unity **6000.4.3f1**. Escopo exclusivo T021,
contratos C1/C2/C6. **T021 concluída.**

## Estado preservado

PrimaryBuildSnapshotAdapter implementa ISessionSnapshotParticipant no estágio
Actors. Exporta o principal, build/progressão, RNG de ofertas, relíquias e agenda
do WeaponRunner. Em uma captura viva vinculada ao coordenador, exige a fronteira
congelada. O chamador fornece o envelope destacado, descritores/counters de
identidade e o mapeamento de IDs de runtime para identidades duráveis.

- Principal: contador diagnóstico, lock, tick do lock/simulação, cooldown exato,
  último facing/onda, saldo negativo, capacidade e clock local/nextQuack.
- Jogador: vida/máximo, invulnerabilidade restante, terreno, slow vigente, pose,
  escala e movimento físico salvo. Não reaplica dano/cura ou recursos para
  reconstruir esses valores.
- Build: principal reservado, ordem/níveis de armas/passivas, vínculos de evolução,
  histórico BuildChange completo e recursos de banimento/rerrolagem.
- Progressão: inicialização/curva de XP, XP/nível, níveis pendentes, próximo ordinal,
  candidatos do último sorteio e dos próximos níveis, oferta atual aberta **ou
  fechada**, ofertas fechadas e ordem das cartas, banidos e escolhas confirmadas.
  Oferta vazia continua PULAR pendente. Resolver banindo a última carta é registrado
  separadamente de um PULAR explícito, sem inventar uso do contador de skips.
- Relíquias: desbloqueadas/equipadas e versão exata; sem replay de Unlock/Equip.
- Scheduler: clock/tick/correlação, facing, capacidade, versão do cache e índice,
  definição, nível e próximo ataque absoluto de cada slot. Preserva cache ainda
  desatualizado por uma melhoria, para atualizar no mesmo próximo tick que a origem.

BuildState, ExperienceState, PrimaryAttackState, PlayerState e RelicLoadout têm
entradas explícitas de restauração. UpgradeSystem atribui coleções/contadores
destacados; não chama GenerateOffer, TryConfirm, TryAdd XP ou replay de melhorias.
O RNG `offers` é importado integralmente, sem draws. A recomposição de atributos
parte das definições/passivas/relíquias e conserva a reserva/capacidade vigente;
uma escolha de Pulmão entre ticks não concede refill nem limpa o lock na carga.

## Identidade, preparação e rollback

O snapshot da onda guarda valores de QuackHit e os conjuntos de acerto, projétil,
colisão e notificações resolvidas por TargetEntityId. Não serializa instanceId ou
lease como identidade. SessionRestoreContext vincula identidades conhecidas a
objetos de runtime novos, rejeita aliases e resolve callbacks de relacionamento
depois que todos os participantes criaram seus objetos, antes da validação final.
Assim, a ordem de criação entre o principal e os alvos não exige reutilizar IDs.

A factory de restauração deve entregar um ator novo e inativo de uma cena válida,
com a física/arte autoradas. Referências a assets ou atores já inicializados não
são adotadas/destruídas. O adapter cria sua build/serviços no grafo privado, mantém
o ator inativo e registra os recursos no contexto. Só fica PausedReady após a
validação de todos. Falhas desfazem o grafo privado; uma tentativa posterior não
pode descartar uma sessão já preparada por outra transação. Dispose desativa o
grafo imediatamente e libera seus objetos/serviços. O input fornecido continua
sob responsabilidade do chamador.

A posição também é aplicada ao Transform: escrever apenas Rigidbody2D.position
num objeto inativo perdia a pose. Velocidades são retidas logicamente durante a
carga pausada e reaplicadas uma vez na retomada explícita; uma captura intermediária
continua exportando esses valores. Nenhum movimento de dispositivo ou botão
segurado é reativado: PlayerController aguarda comando neutro e mantém acesso ao
UnifiedPlayerInput original para contexto, rótulos, pausa/foco e apresentação touch.

Foi corrigida uma lacuna comprovada no caminho de dano vinculado ao backend:
após processar esse acerto, QuackSystem agora marca suas notificações como
resolvidas, sem emiti-las novamente. Isso preserva a deduplicação ao restaurar
essa onda; dano/controle seguem sendo aplicados uma vez pelo resolver existente.

O export não sobrescreve metadados do jogador pertencentes aos participantes de
terreno/efeitos que já tenham preenchido o envelope (região, fontes de atributos,
modificadores/efeitos, knockback e ordinal de dano). Não há fallback para NewGame.

## Verificação

Cópia nova `Builds/003/T021/ValidationProject`, criada somente com
Assets/Packages/ProjectSettings, sem Library/saves/helpers anteriores. Logs,
resultados e binários ficam em Logs/TestResults/Builds e não são versionados.
Novos `.meta` são gerados pelo Unity nessa cópia; metas existentes são preservados.

| Rodada | Resultado |
|---|---|
| Contrato antes da implementação | Falha esperada: não existia participante concreto |
| Primeiro EditMode completo | 1.230/1.230 aprovados |
| Primeiro round-trip dirigido | 86/87: reproduziu notificação de hit ainda não marcada pelo backend |
| Após marcar a notificação resolvida | 87/87 aprovados |
| Ampliação para pose e movimento | Reproduziu perda de pose e depois velocidade em Rigidbody2D inativo |
| Reteste com movimento pendente | 91/91 aprovados |
| EditMode com testes puros novos | 1.237/1.237 aprovados |
| Primeiro PlayMode completo | 794/794 aprovados |
| Regressão com metadados/ownership | 796/796 aprovados |
| EditMode final | 1.237/1.237 aprovados, zero ignorados, saída 0 |
| PlayMode final | 799/799 aprovados, zero ignorados, saída 0 |
| Build Windows IL2CPP final | Aprovada, saída 0; compilação normal sem probe/laboratório |

T015 foi estendida com round-trip do quarto uso com reserva positiva e sem lock.
Os testes de integração usam PlayerController/UpgradeSystem/WeaponRunner reais,
registry e etapa nativa da barreira de captura. Cobrem N1/N5/evolução, cooldown,
lock negativo, manutenção de direção, abertura/ordem/recursos e cadeia de níveis,
RNG idêntico nas escolhas seguintes, slot/agenda e deduplicação com IDs de runtime
novos. Testes puros verificam saldo negativo, 74,99%/75%, tick posterior, capacidade,
histórico destacado e conjuntos de reflexão/colisão/evento. Dados inválidos,
vínculos ausentes e ownership indevido são rejeitados sem alterar a origem.

A revisão final inclui testes com Keyboard/Gamepad virtuais usando os adapters
reais: contexto de gameplay, bloqueio por menu e suspensão da aplicação continuam
funcionando após a restauração. Inclui também Pulmão escolhido durante lock antes
do próximo tick, sem refill e sem desbloqueio antecipado. Esses casos são testes
de integração no Editor, não aceite de dispositivos físicos.

Build em `Builds/003/T021/Windows/QuackQuack T021.exe`, GUID
`f8f56a05415245ba8685d34529bffa47`.
SHA-256 GameAssembly.dll:
`5D91D1A914A588541333F89D05CB1A89604DA0F0C21926741346C471F66A686B`.
XMLs regeneráveis fora do Git:

- EditMode: `1D09129C33A241F53E57747D8AB7ABB2FE8B3CF90B149970166CDF91372B51F2`.
- PlayMode: `F35C09D9C29AFE1188B566CD7093E4AAD4811FA86FB4F17CDC60B0B91218594F`.

Auditoria de fonte/cópia após o build encontrou somente as quatro diferenças
esperadas do pipeline isolado (três assets de render e ProjectSettings.asset),
restauradas na cópia a partir da fonte. Nenhum asset/cena/meta existente mudou
na fonte. A compilação Windows não é execução nativa do round-trip; esse gate
permanece na persistência integrada entre processos.

## Limites

Este é o adapter concreto de US1, não um serviço de arquivo nem uma sessão completa
carregável pela interface. Não há codec, gravação atômica, botão Continuar,
streaming/mundo/ator/inimigo/projétil completo, transações ou retomada em novo processo
implementados nesta task. As tarefas de persistência previstas continuam pendentes.

O dano manual é síncrono e não mantém ondas de gameplay ativas; apenas sua última
identidade/cache de acertos é restaurada aqui. Pulsos/áudio em andamento pertencem
aos adapters de apresentação posteriores. A factory/integração completa deve usar
a física/arte autoradas e vincular HUD/serviços antes de ativar a sessão.

Se havia projéteis de armas ativos, o contexto não pode ficar pronto sem o
participante que os reconstrói: ValidateRestored verifica a quantidade e falha,
com rollback, em vez de descartá-los. T061/T068–T069 e a composição posterior devem
completar essa cobertura. Os limites/validações de conteúdo são explícitos;
não há migração silenciosa de dados legados ou concessão de arma/recompensa.

Não se declara aceite Android, entrada física, desempenho ou save/load entre
processos com base nos testes Editor. T022 e os gates de persistência mantêm
essas verificações próprias.
