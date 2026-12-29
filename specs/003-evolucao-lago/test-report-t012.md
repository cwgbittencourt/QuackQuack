# T012 — Protocolo de participantes e bootstrap Restore

29/12/2026, base `5639390`, Unity **6000.4.3f1**, escopo exclusivo T012.
Referências: [T011](test-report-t011.md), [modelo](data-model.md),
[C6](contracts/gameplay-contracts.md) e [inventário](state-inventory.md).

## Contrato implementado

[SessionSnapshotRegistry](../../Assets/QuackQuack/Systems/Save/SessionSnapshotRegistry.cs)
recebe participantes tipados (`ISessionSnapshotParticipant`). Registro exige ID
único com até 128 bytes UTF-8 e etapa conhecida. `Seal` compara um manifesto explícito
com todos os participantes registrados: faltas, extras e duplicatas são erros.
Após selar, a composição fica fixa. Ordem: etapa e depois ID ordinal, independente
da ordem de registro. Operações pertencem à thread que criou o registry; callbacks
síncronos não podem iniciar outra captura/restauração no mesmo registry.

O manifesto é fornecido pela futura composição, não inferido dos DTOs. Um manifesto
vazio é permitido para composições sem participantes e testes; não significa que um
mundo jogável completo foi reconstruído.

`TryCapture` agenda o exportador pela barreira real T011. Cada participante exporta
seu grupo para um envelope novo e privado, criado pela fábrica do chamador. A fábrica
também fornece metadados e os campos compartilhados da fotografia. Exportação e
validação não podem publicar eventos Combat/Presentation, consumir os cinco fluxos
de RNG fornecidos ou avançar/mudar a fase do RunState capturado: guards recusam antes
de executar essas operações. A pausa da barreira ocorre antes desses callbacks.
Os guards não substituem o contrato cooperante: participantes não devem modificar
outros objetos vivos, reter DTOs compartilhados nem usar outras fontes de RNG.

`RunSessionSchema.ValidateDomain` valida a captura em memória, sem inventar tamanho
ou profundidade de um arquivo que ainda não foi serializado. `Validate` continua
exigindo tamanho/profundidade reais do futuro leitor limitado, além de toda a
validação de domínio já existente. A barreira só troca LastSnapshot após sucesso;
falha preserva a fotografia anterior e deixa o contexto congelado para tratamento.

## Restauração e reversão

`Restore` recebe propriedade de um DTO privado/destacado e os limites medidos pelo
parser. Primeiro valida envelope/grafo e executa Validate de todos os participantes.
Nenhum Restore ou bootstrap é iniciado se essa fase falhar. Não há serializer,
cópia genérica por reflexão, migração ou I/O nesta entrega.

SessionRestoreContext importa os estados consumidos dos cinco RNGs e o grafo de
identidades/counters sem sorteios ou novas alocações de IDs. Seu RunState é criado
pausado, com seed/tempo/retorno/outcome preservados e sem eventos de criação/fim.
Enquanto se prepara, os participantes não podem retomar/avançar esse RunState.
Uma oferta salva continua pendente; a retomada explícita volta à escolha antes
da fase Playing/Boss. O adapter de progressão real será responsável por restaurar
e resolver a oferta nas tasks correspondentes.

Restore executa Terrain → PoolsAndIds → Actors → Relationships → EffectsAndRewards
→ TimelineAndUI. Depois executa ValidateRestored de todos e revalida o domínio.
Só então ativa o bootstrap opcional e publica PausedReady. Participantes devem
construir recursos privadamente e disponibilizá-los apenas após esse estado.

Em qualquer erro, o contexto fica Failed antes da limpeza. Rollback percorre a
ordem inversa, incluindo o participante cujo Restore falhou parcialmente. Uma
falha de rollback não interrompe as demais limpezas; erros são agregados com a
causa original. Pools do contexto são descartados, o bootstrap preparado permanece
inativo e não há fallback para NewGame. Nenhum arquivo válido é escrito/apagado.

## Bootstrap

GameBootstrap possui os modos NewGame (padrão) e Restore. Restore exige uma raiz
inativa, sem inicialização anterior nem outro singleton ativo. Ela recebe os
mesmos serviços importados do contexto antes de Awake, usa relógio externo e não
carrega a cena Lake, não cria RNG por seed e não transiciona para Playing em Start.

Os Starts normais de PlayerController, LakeBuildProgression, LakeRelics e RunDirector
saem em Restore; não concedem build/relíquias, não iniciam spawns e não consomem RNG.
Isso é uma proteção de composição: restauradores reais ainda deverão inicializar
esses produtores com os dados salvos. Não é um fluxo de load jogável já disponível.

## Validação

- Cópia nova `Builds/003/T012/ValidationProject`, inicialmente só Assets/Packages/
  ProjectSettings, sem Library ou helpers anteriores. Comparação de 2.663 arquivos
  rastreados/novos de produto/configuração: zero diferenças antes dos helpers de build.
- Primeira fixture: 25/26. A expectativa de retorno falso para TryResume durante um
  callback foi corrigida para a exceção do guard; não foi um defeito de gameplay.
- Rodada direcionada inicial: 64/64 PlayMode (27 do registry/bootstrap e 37 da fronteira,
  incluindo cinco novos casos com registry e produtor fake). Sem skips.
- Suítes completas iniciais do projeto: 1.103/1.103 EditMode e 716/716 PlayMode,
  sem skips. Rodada sem filtro também executou quatro testes do pacote InputSystem:
  dois passaram e dois estavam Ignored pelo fornecedor (`Unstable due to 1252825`).
- Caso adicional antes da correção: quatro cenários de oferta restaurada, dois
  passaram e os dois com SourcePhase=Paused falharam por voltar a Playing/Boss,
  em vez de ChoosingUpgrade. CreateRestorePaused passou a considerar o OpenOffer
  ainda aberto, além de SourcePhase, preservando nova captura durante a pausa.
  Suítes finais após essa correção: **1.103/1.103 EditMode e 718/718 PlayMode**,
  sem falhas ou skips. A suíte final inclui 29 casos do registry/bootstrap e
  37 da fronteira (66 casos; dois cenários de oferta acrescentados após a rodada
  direcionada inicial). Ambos os processos Unity retornaram zero.
- Metas dos dois scripts novos gerados pelo Unity na cópia e copiados ao projeto;
  metas existentes preservados. Nenhuma cena/asset serializado editado manualmente.

Evidências locais regeneráveis em `Logs/003/T012` e `TestResults/003/T012`, ignoradas
pelo Git. XMLs finais: `final-editmode.xml` e `final-playmode.xml`. Os resultados
intermediários e a reprodução vermelha foram mantidos nesses diretórios.

## Windows IL2CPP

Build final x64 normal com `BuildOptions.None`, sem laboratório/probe de runtime,
retorno zero. Cenas de produção RunBootstrap e LakeRun; helper de build somente
Editor na cópia isolada, fora do repositório/produto.

- Executável: `Builds/003/T012/Windows/QuackQuack T012.exe`.
- GUID final: `126ee1c1d2a245bda358ef75e3054c65`.
- SHA-256 GameAssembly.dll:
  `BEC363A6B4F6E19ED75E5C1492F4816DED2135A5DDDECAA823BB883A8AC44D4A`.
- SHA-256 XML EditMode final:
  `11A01DDFD5E7942DE9F06C64AB0BFC83F2D39D75DF24EE2E09146FDE842E6630`.
- SHA-256 XML PlayMode final:
  `A54A2CA544F6C21E24C3A0D2974A1CCC3F0BD23E58EFDFE4F17A059B96B62CFC`.

A primeira build foi substituída pela final após o caso adicional da oferta
pausada. Somente a final foi iniciada para aceite jogável. No roteiro de movimento,
Quack, coleta de XP, escolha de melhoria/retomada, Relíquias e pausa/retomada, o
usuário confirmou: “Tudo funcionou corretamente sem falhas percebidas”. Aceite
Windows registrado para essa build; log sem exceções gerenciadas na conferência.

Checklist de requisitos: 16/16, sem alteração de marcadores. Arquivo de extensões
ausente, sem hooks antes/depois da implementação. T012 concluída; próxima task T013.

## Limites

Não há aceite Android/desempenho novo. Testes de protocolo não comprovam continuidade
física em novo processo ou restauração de cada produtor. Capturadores/restauradores
reais, catálogos, agenda, bindings, ativação global do mundo, arquivo e UI permanecem
nas tasks próprias. Somente T012 pode ser marcada; T013–T107 continuam pendentes.
