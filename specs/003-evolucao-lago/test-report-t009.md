# T009 — DTOs e validação do snapshot de sessão

28/12/2026, base `8e2dcff`, Unity **6000.4.3f1**. Escopo exclusivo T009.
Referências: [modelo](data-model.md), [inventário](state-inventory.md),
[contrato T008](test-report-t008.md), [C6/C7](contracts/gameplay-contracts.md)
e [limites T003](validation-matrix.md).

## Implementação

- [RunSessionSnapshot.cs](../../Assets/QuackQuack/Core/Run/RunSessionSnapshot.cs):
  SaveEnvelope e DTOs públicos puros de sessão, com construtores inertes,
  campos tipados, coleções vazias e grupos inicializados. Schema inicial **1**.
- [RunSessionSchema.cs](../../Assets/QuackQuack/Core/Run/RunSessionSchema.cs):
  preflight somente de leitura, compatível com as assinaturas da T008.
  Validações inválidas lançam ArgumentException ou derivada; não corrigem,
  truncam, normalizam nem completam dados recebidos silenciosamente.

| Domínio | Estado representado |
|---|---|
| Envelope | SchemaVersion, ContentRevision, GeneratorVersion, BuildVersion, SessionId GUID D não vazio, SaveRevision/Generation/SimulationTick Int64, identificação/bytes de integridade e payload |
| Identidades/RNG | Descritores EntityId/Owner/Target, próximos EntityId/Attack/Event preservados e cinco snapshots completos da T007; origens históricas podem sobreviver sem ator vivo |
| Jogador/principal | Corpo, região, velocidade/heading/velocidade angular/escala, HP/Fôlego/máximos, terreno/invulnerabilidade/slow, bases/atributos efetivos/fontes/modificadores, facing, cooldown, usos/lock/tick de bloqueio e ondas ainda ativas |
| Build/progressão | Principal reservado, armas/passivas/níveis, evoluções origem→resultado, relíquias equipadas e desbloqueadas/versão da sessão, recursos/histórico, XP/curva/fila/nível, modo, candidatos/banidos/confirmações, oferta atual e ofertas fechadas |
| Mundo | Seed/versão/definição, origem local, região do jogador, regiões visitadas/residentes/física, deltas, pins, fila e etapa de geração em curso/ordinais; geometria base é referenciada por conteúdo/versão |
| Atores/ataques | Papéis, vínculos, corpo/vida, timers de contato/ataque, empurrão, efeitos, fase/contadores/habilidades; trajetória/vida/origem/destino/atributos na emissão, flags de reflexão/elegibilidade, hit histories separados ida/volta, áreas/ondas/colisões/eventos já emitidos e teias/donos/limpeza |
| Ledger | Derrotas/origens/ordinais, identidade lógica/valor/posição/estado/atração/emissão/claim de cada obrigação, ordem pendente, próximos ordinais, fechamento e totais; sem leases de pool |
| Encontros | Agenda/clock/pedidos únicos/ordem/expiração/restante/atraso; arena e regiões, participantes, comuns suspensos/externos/deslocados, barreiras/aberturas; chefe/habilidades/alvos/direções/timers/refúgios |
| Fronteira/contexto | Clocks/acumuladores/eventos por produtor, comandos de domínio já aceitos em ordem, estatísticas/outcome/transação pendente, donos da pausa/modal/foco, contexto/clip/sample musical e efeitos de apresentação com idade/dono |

Nenhum DTO contém GameObject, componente, Vector Unity, delegate, System.Random,
InstanceID, lease de pool ou estado opaco. Não contém botões segurados, submit/
ponteiro transitório nem perfis/volumes atuais. PendingCommands representa
comandos de domínio aceitos, não um estado de dispositivo para reativar gestos.
Limpar efetivamente a entrada no load e publicar PausedReady são responsabilidades
dos restauradores/barreira posteriores, não efeitos colaterais de construir DTOs.

O envelope novo é **incompleto e inválido para restore** até receber identidade,
conteúdo, jogador, mundo, build e RNG explícitos. Os defaults não iniciam uma
nova partida nem geram seed, IDs, cartas, recompensa ou entidades. Atributos de
fonte e de emissão têm campos próprios; validar não reaplica bônus ao resultado.

## Preflight e limites

Validate verifica schema/revisão/gerador esperados antes de percorrer o domínio.
Tamanho não comprimido **32 MiB**, profundidade **32**; IDs até **128 bytes UTF-8**,
contadores Int64 sem narrowing e categorias/limites B01–B14/S02 da T008. O tamanho
e a profundidade são os valores **reais fornecidos pelo parser/encoder**, não
campos arbitrários confiados ao arquivo. Codec, checksum, I/O e prova conjunta
de tamanho/memória ainda pertencem à T061; Serializable não é alegação de que
JsonUtility já faz round-trip deste grafo.

Reutiliza SimulationIdentity para descritores/referências/ciclos de ownership,
sem alocar ordinal, e importa cópias dos RNGs somente para validar versão/estado,
sem consumir sorteios vivos. Registro único de entidades presentes impede duas
apresentações de combate com o mesmo ID. Vínculos de atores/ataques precisam
concordar com os descritores; hit histories podem apontar a origens retidas.
Participantes de duelo precisam ser atores; filas comuns e estado do chefe
exigem o papel correspondente. Recompensa atraída aponta ao jogador da sessão.

Coleções reais são verificadas, não apenas a função de contagem: hostis totais,
projéteis, áreas+teias+ondas do principal somadas, hits, regiões/residência/física,
filas, níveis/histórico, derrotas/recompensas e RNGs. Validar não transforma
capacidade excedida em descarte de dados. Os tetos são critérios da T003, não
prova de admissibilidade/custo para toda combinação futura de conteúdo.

Valida finitude e intervalos dos grupos, enums/flags, unicidade, região existente,
slots/níveis/evolução e relíquias da sessão, recursos, oferta/banimento/idempotência,
origem da derrota/recompensa/ordinais/totais/claims, agenda, arena, clocks,
transação e contexto. Não verifica catálogo concreto nem reconstitui física,
atributos ou contatos; vinculação ao conteúdo e políticas específicas de cada
produtor precisam ser completadas nos adaptadores antes de publicar sessão.

DTOs são mutáveis para captura/decodificação explícita. São dados destacados:
o capturador futuro deve copiar dados vivos e controlar sua propriedade durante
validação/escrita. Este preflight não fornece sincronização ou captura atômica.

## Testes e evidência

Cópia nova `Builds/003/T009/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library/saves/helpers anteriores. Unity gerou os novos
metas, preservando o meta e todos os 197 contratos da fixture T008.

- Primeira execução: **1.075/1.075 EditMode**, incluindo os 197 antes vermelhos.
- Após completar dados do inventário e casos de batalha: **1.099/1.099**.
- Verificação final: **1.103/1.103 EditMode**, **225 casos de schema**, zero
  falhas/ignorados, saída Unity **0**. Duração dos testes 5,50 s, sem incluir
  importação/compilação. Os 878 testes anteriores e os 197 contratos T008
  permanecem aprovados; nenhum contrato anterior foi retirado ou alterado.

Foram acrescentados **28 casos** à fixture, sem remover/afrouxar os anteriores:
um snapshot populado com escolha aberta durante batalha, onda frontal bloqueada,
miniboss/habilidade, projétil em retorno/hits separados/origem retida, área/teia,
refúgio, XP atraído, pendências, arena, relíquias, clocks/comando e playhead musical;
duas validações mantêm esses dados e os RNGs consumidos. Outros 27 casos alteram
isoladamente vínculos/ordinais/hits/duplicação, valores não finitos em novos
grupos, origem/claim/totais da recompensa, claim em voo, filas/membros de arena,
ofertas fechadas, relíquias, identidade de transação, flags, idade de feedback,
papel de chefe, participante já removido, alvo da coleta e XP fracionário.

Casos são de **DTO/preflight**, não uma captura de gameplay real nem save/load
em processo novo. Não equivalem a cumprimento integral de D3 pelo produto.

Comandos usam `-batchmode -projectPath <cópia> --burst-disable-compilation
-buildTarget StandaloneWindows64 -runTests -testPlatform EditMode
-testFilter QuackQuack.Tests -testResults <XML> -logFile <log>`, sem `-quit`;
processos fora do sandbox para acesso à licença. Conferir saída e XML novo,
não apenas o lançamento do Editor. Logs/resultados/manifestos em
`Logs/003/T009` e `TestResults/003/T009`, ignorados pelo Git.

Comparação de **2.655 arquivos de produto/configuração** entre checkout e cópia:
zero divergências. `source-manifest.json` e `hashes.json` locais preservam a
conferência. Metas novos gerados pelo Editor, GUIDs exclusivos:
RunSessionSnapshot `45b8dcec480bb7a4a903fddb5c91f9d0`;
RunSessionSchema `5fb7c1beddc901343bf9a91994bf2cb8`.

| Evidência | SHA-256 |
|---|---|
| RunSessionSnapshot.cs | `90bd28337998d81cf2b25312e888aa33b969c6ed5f865a8d9000de00b8b4bd05` |
| RunSessionSchema.cs | `21cfd34b81e9b1bc58be030d914d97cc344c8f3d59a0c887fac089e0c8e48077` |
| RunSessionSchemaTests.cs | `038d6af1ff2facb4eeb8b09e221398b75a6bc833795bbe700a34040f0f51c815` |
| editmode-verified.xml | `113f3139aad84b45f0b74fc913381835e69bb997a1fb49c27b95233166640cce` |

**T009 concluída.** Checklist requirements16/16 preservado, links locais e
`git diff --check` aprovados. `.specify/extensions.yml` ausente: sem hooks
de antes/depois. A etapa vermelha T008 permanece registrada historicamente;
esta execução fecha seu gate de implementação.

Sem nova build, PlayMode, Android, teste físico ou profiling: os DTOs ainda não
estão conectados à partida e nenhum produtor de gameplay preexistente foi
alterado. T010/T011/T012 e tarefas de persistência continuam pendentes.
