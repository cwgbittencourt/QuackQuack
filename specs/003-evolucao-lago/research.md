# Pesquisa técnica — Evolução do Lago

21/12/2026, inspeção local sobre `b393906` (runtime `1fba7a4`). Decisões críticas
resolvidas em [decisions.md](decisions.md); não há pesquisa matemática/algoritmo
novo nem dependência de documentação externa para presumir compatibilidade.
Foram delegadas duas pesquisas locais somente leitura, conforme Phase0 do
speckit-plan: combate/fluxo e sessão/mundo. As leituras adicionais dos agentes
foram interrompidas sem resultados novos: suas recomendações não contam como
validação independente. As constatações abaixo provêm da inspeção pelo coordenador
dos arquivos identificados; recomendações de arquitetura são design, não resultado
de teste. Nenhum agente modifica produto ou testa gameplay nesta fase.

## R1 — Um único principal ativo

**Constatação:** `Gameplay/Player/PlayerController.cs` recebe QuackPressed,
consome Fôlego e resolve Quack em OverlapCircle. `Gameplay/Weapons/WeaponRunner.cs`
executa armas da build separadamente. `Gameplay/Upgrades/LakeBuildProgression.cs`
cria BuildState e adiciona `catalog.Weapons[0]`, em vez de um principal explícito.
O catálogo atual põe Bumerangue primeiro. Isso explica um Bumerangue inicial mais
a ação manual, mas não prova duas armas de build simultâneas ou toda composição
descrita no relato. Reproduzir a revisão/cena do usuário é parte da fundação.

**Decisão:** principal por ID/configuração explícita, único resolver manual,
perfil frontal compartilhado por gameplay/visual/evolução e mapa de migração
por atributo/efeito/passiva/relíquia. Runner reconhece principal e não o agenda.
**Motivo:** preservar controle ativo e evitar dobro de onda, custo ou bônus.
**Alternativas rejeitadas:** apenas trocar visual do circular; manter os dois
ataques; automatizar principal; aplicar efeitos antigos sem conferir elegibilidade.

## R2 — Sequência e slots

**Constatação:** BuildState usa SlotLimit=6 tanto para armas quanto passivas;
UpgradeSystem usa essa capacidade na elegibilidade. Reduzir a constante afeta
ambos. Quack atual tem custo/cooldown, sem máquina de sequência aprovada agora.

**Decisão:** política de slots separada (4/6), principal reservado, evolução no
slot de origem e contador/lock de principal exportáveis. Limite não é derivado
da quantidade de objetos WeaponRunner. **Motivo:** regras de build e automático
precisam produzir o mesmo resultado; sobreviver a save/load. **Alternativas:**
trocar6→4 globalmente, resetar sequência ao pausar/carregar, deixar evolução automática.

## R3 — Formiga, orientação, sorting e teia

**Constatação:** EnemyUpdateScheduler já guarda NextContact e usa AttackInterval;
relato de dano único exige reprodução com cena, invulnerabilidade e contatos.
Scheduler também rotaciona Body segundo heading; CartoonActorVisual espelha
horizontalmente quando associado ao Player, explicando risco de herdar rotação
nos inimigos. Pickups têm dois caminhos de apresentação após T049: objetos pooled
e excedente em lote. Teia/telegráfico e seu efeito de lentidão precisam manter dono.

**Decisão:** visual de ator independente de orientação física, sorting comum às
duas apresentações de recompensas, direção redundante removida por espécie e
teia/velocidade condicional por OwnerEntityId. **Motivo:** mudança de arte não pode
alterar trajetória, física ou valor de drop. **Alternativas rejeitadas:** dano por
frame, correção só de OnCollisionEnter, elevar ator fisicamente no Z sem analisar
render, aplicar bônus 2× global a todas as aranhas ou empilhar por teia.

## R4 — Geometria procedural com estado limitado

**Constatação:** LakeRunSettings guarda SpawnRegion/CameraBounds finitos,
LakeEncounterCatalog limita ativos a200 e o protótipo autorou terrenos/rochas.
Confinamento atual foi validado para esse domínio. Não basta instanciar mais tiles
fora da câmera: bounds, spawn, terreno, refúgios, encontros e posição segura mudam.

**Decisão:** WorldDefinition/RegionKey/RegionDelta com seed+versão, conectividade
de borda independente da ordem, apresentação/física de regiões limitadas e estado
lógico persistente. Pin para Pato/duelo/ataque relevante; simulação de entidades
fora da view tem política explícita, sem apagar obrigações. Perfil determina
dimensões/budgets antes de integrar geometria final. **Motivo:** exploração e
retomada exata sem memória ilimitada. **Alternativas rejeitadas:** mundo inteiro
em GameObjects, gerar apenas textura visual, descarregar junto os drops/tiros,
usar retângulo global antigo ou transformar jogo em modo infinito.

## R5 — Minibosses e agenda de encontros

**Constatação:** sistema de encontros/fases e comportamentos autorados existe;
três habilidades distintas por cada miniboss e arena isolada exigem novo design
de estado. Não são validados só pelo poder/vida de EnemyDefinition.

**Decisão:** controlador de encontro/arena e estados por habilidade, mantendo
pedido único aos 300/600/900 s e no máximo um especial ativo; próximos aguardam fila
limitada. Comuns do interior deslocados/suspensos sem derrota, horda externa
limitada pelo orçamento global. **Motivo:** impedir invasão/duplicação e restaurar
exatamente duelo salvo. **Alternativas rejeitadas:** matar comuns para limpar arena,
fila infinita, barrar apenas render, dois duelos sobrepostos ou resetar clock.

**Propostas de protótipo, não repertório aprovado:** Libélula com investida
telegrafada, passagem lateral e rajada dirigida; Cururu com salto/impacto, cone
frontal e pulsos de área. Revisar padrões contra geometria/escape e a restrição
de repulsão antes de autorar parâmetros/VFX. Não aplicar automaticamente ao Rei.

## R6 — Persistência existente não é save de combate

**Constatação:** `Systems/Save/SaveData.cs` contém SchemaVersion, relíquias e
RunProgressProfile. JsonSaveService já tem infraestrutura de integridade de
gravação/recuperação e progresso; não exporta mundo, ataques ou estado de todos
os produtores. RunDirector cria System.Random para drops e controla uma ordem
de Advances; seed não representa o estado consumido. Há clocks/coleções privadas
em schedulers, armas, áreas e progressão. Reusar arquivo de relíquias sem nova
fronteira de domínio perderia estado e poderia repetir concessões.

**Decisão:** RunSessionSnapshot/SessionSnapshotService em camada própria,
adaptadores de captura/restauração por produtor, IDs lógicos e RNG de estado
exportável. Reusar primitivas de I/O existentes após validar a aplicação ao novo
payload, sem mudar o significado de SaveData. **Motivo:** D3 exige tiros,
habilidades, alvo já atingido/lease lógica e RNG iguais ao salvo. **Alternativas
rejeitadas:** gravar apenas transforms/vida/build, só seed, serialização por reflexão
de System.Random, checkpoint ou “restaurar” limpando ondas/cooldowns.

## R7 — Fronteira de captura, restore e transação

**Constatação:** RunDirector avança em Update e PlayerController tem física em
FixedUpdate. Não assumir que “fim do Update de um serviço” é barreira global.
Clock/tick locais, próximos eventos, comandos enfileirados e contatos precisam
ser inventariados antes da primeira adaptação de snapshot.

**Decisão:** coordenador de captura adquire pausa, bloqueia comandos novos e
confirma conclusão de todos os produtores/etapa física corrente antes de exportar;
snapshot inclui clocks/acumuladores locais e agenda. Restaurar em cena-contexto
novo, com bootstrap em modo Restore, sem Start emitir equipamentos/ondas/sorteios
de novo. Reconstituir contatos/caches por consultas sem avançar o gameplay,
preservar velocidade/timers/hit history, publicar pausado só após validação global.
Se mudança da disciplina de tick for necessária, fazê-la na fundação e repetir
regressões físicas antes de world/save, não esconder atrás de tolerância relaxada.

**Motivo:** evitar mistura de frames, dano/concessão em duplicidade e estado
parcial visível. Resultado e sessão usam SessionId/ResultTransactionId para
reconciliação recuperável entre arquivos. **Alternativas rejeitadas:** eventos
de derrota para reidratar recompensa, Start normal + patch tardio de campos,
restaurar leases de Unity literalmente e tratar renames de dois arquivos como
uma transação única. Equivalência de gameplay é obrigatória; solver nativo
bit-a-bit entre plataformas/versões não é promessa deste plano.

## R8 — Autoescolha, menus e áudio

**Constatação:** ofertas e confirmações existentes já fornecem elegibilidade e
idempotência. UI/entrada tem foco e dono da pausa que não podem ser ignorados por
novos menus. Áudio final/menu principal e snapshot de sessão são entregas novas.

**Decisão:** autoescolha usa o mesmo contrato de candidatos, RNG independente,
PULAR válido como fallback e preferência separada. Menu sem sessão pode abrir
Sobre/Opções; novos modais guardam contexto e foco, não somente um boolean de pausa.
MusicDirector por contexto com playhead/pausa, preferências atuais e fontes limitadas.
**Motivo:** não tornar acessibilidade uma build paralela e não resetar comandos/
música/perfis em load. **Alternativas rejeitadas:** selecionar item arbitrário fora
da oferta, gastar recursos implicitamente, modal obrigatório no automático,
persistir volume antigo dentro do snapshot ou criar música por cena sem ownership.

## R9 — Plano executável sem fabricar aceites de autoria

**Decisão:** custos, chance de cura, dano/intervalos e padrões finais são entregas
de autoria com baseline/protótipo/aceite; arquitetura define onde vivem e como
testar, não números alegadamente aprovados. O mesmo vale para imagem das penas,
título/logos e músicas/licenças. **Motivo:** fonte pede definir antes de implementar,
não autoriza escolher qualquer valor e chamar de aprovado. **Alternativa rejeitada:**
reaproveitar sugestão de 5%/novoSabão de conversas antigas como decisão vigente.

## Limites da pesquisa

Sem atualização de dependências, algoritmo novo, execução de física/testes,
acesso a aparelhos ou arte/áudio gerados. Pesquisa é base de design, não aceite de
desempenho/gameplay. Falhas relatadas permanecem a reproduzir na baseline003.
Com D1–D3 resolvidas, o plano e Phase1 têm contratos completos; os gates de autoria
não se confundem com lacunas arquiteturais silenciosas.
