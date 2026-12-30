# T019 — Composição inicial e ofertas resolúveis

30/12/2026, base `2d541e6`, Unity **6000.4.3f1**. Escopo exclusivo T019,
[C1/C2](contracts/gameplay-contracts.md), [modelo §2](data-model.md) e
[política T018](test-report-t018.md). **T019 concluída**.

## Implementação

LakeBuildProgression cria a build reservada com o ID explícito da arma na
PrimaryAttackPolicy do personagem. Valida a presença da mesma definição e de
sua evolução no catálogo; configuração incompatível falha na preparação, sem
fallback para a primeira arma. Inicia somente o principal N1, com três vagas
adicionais e seis de passiva. Bumerangue permanece no catálogo, elegível para
aquisição por melhoria, mas não é concedido no início. O runner recebe o ID
manual explicitamente, preservando a exclusão do principal/evolução do scheduler.
O modo Restore continua sem executar o caminho de nova partida.

UpgradeSystem.GenerateOffer publica uma oferta válida mesmo sem candidatos,
mantendo-a resolúvel por PULAR uma única vez. Não confirma melhoria, não inventa
XP/moedas nem usa rerrolagem/banimento. Cada nível pendente mantém sua própria
oferta/ID; PULAR abre a próxima sem retomar combate entre elas. Elegibilidade,
slots, itens banidos/maximizados, receitas, revalidação e recursos continuam nos
caminhos anteriores. Banir o último candidato continua resolvendo a seleção
corrente conforme a regra legada; uma nova oferta sem candidatos oferece PULAR.

UpgradeSelectionView desativa RERROLAR quando não há cartas, apresenta “SEM
MELHORIAS” e mantém PULAR como ação com foco. Usa os comandos/graph existentes;
nenhuma nova entrada de plataforma ou modal paralelo. Nenhum asset/cena/meta foi
substituído; o perfil já autorado é a fonte do principal.

## Reprodução e testes

Cópia nova `Builds/003/T019/ValidationProject`, somente Assets/Packages/
ProjectSettings, sem Library, saves ou helpers anteriores. Logs/XML/builds
regeneráveis em Logs/TestResults/Builds, fora do Git.

| Rodada | Resultado |
|---|---|
| Contratos T014 antes da correção | 31 casos: 29 aprovados e as duas falhas previstas de oferta vazia/PULAR |
| Dois novos casos de cena antes da correção | 0/2: principal reservado null/início legado, e oferta vazia sem interface |
| Primeiro EditMode após implementação | 1.227 casos: 1.221 aprovados e seis expectativas legadas supersedidas |
| EditMode antes do ajuste de schema | 1.228/1.228 aprovados, zero ignorados, saída 0 |
| Primeiro PlayMode completo | 766 casos: 762 aprovados e quatro preparações legadas supersedidas |
| PlayMode completo após migração das fixtures | 766/766 aprovados, zero ignorados, saída 0 |
| Reprodução do schema com oferta PULAR | Uma falha real: Invalid offer candidates |
| EditMode após correção do schema | 1.229/1.229 aprovados, zero ignorados, saída 0 |
| Reteste PlayMode de captura/registry/ofertas/interface após schema | 104/104 aprovados, zero ignorados, saída 0 |
| Build Windows IL2CPP final | Aprovada, saída 0, player normal sem laboratório |
| Smoke físico Windows | Usuário confirmou “tudo funcionando corretamente” |

Os seis testes antigos esperavam null ou consumo automático dos níveis sem
opções. Foram migrados para exigir oferta com Choices vazio e PULAR explícito,
antes de continuar as verificações originais de aquisição/evolução/banimento.
O teste de múltiplos níveis agora exige duas ofertas distintas, pausa mantida
entre elas, cada ID resolvido uma vez e XP/recursos preservados. Nenhuma asserção
de elegibilidade foi removida ou teste ignorado para ocultar essas diferenças.

Novo caso EditMode exige publicação/resolução únicas da oferta vazia e estado
completo do RNG (DrawCount/StateBytes) intacto, além de histórico/recursos sem
mudança. Os dois novos PlayMode usam a composição real e verificam:

- o catálogo ainda começa por Bumerangue, mas a build começa só pelo ID do
  principal; não há projétil automático inicial; adquirir Bumerangue por carta
  ocupa um adicional e habilita seu ataque automático;
- oferta vazia aparece com PULAR em foco, sem rerrolagem inútil; confirmar pelo
  controle retoma sem escolha ou consumo de recursos.

No primeiro PlayMode completo, três testes de card/feedback/evolução ainda
pressupunham Bumerangue inicial. Agora o adquirem explicitamente na preparação e
mantêm verificações de níveis, substituição e emissão única de feedback; a
quantidade de armas passa a contar também o principal reservado. O quarto caso
esperava null após pedir oferta só de item banido; agora exige Choices vazio e
PULAR antes de continuar o teste de rebind/confirmar uma única vez.

Na revisão final, RunSessionSchema ainda exigia pelo menos um candidato numa
oferta aberta. Um novo caso de batalha pausada com PULAR reproduziu a rejeição
por ArgumentException. A validação agora permite zero candidatos, mantendo limite
de três, IDs, duplicidade, banimentos, histórico, fase e exigência de oferta aberta
durante ChoosingUpgrade. O teste exige duas validações sem fechar a oferta,
inventar candidatos ou alterar confirmação/histórico. Não implementa os adapters
da T021. A suíte completa PlayMode acima precede esse ajuste de schema; o reteste
direcionado posterior e o EditMode final são registrados separadamente.

## Build e rastreabilidade

Player x64 normal, BuildOptions.None, cenas RunBootstrap/LakeRun; helper de build
somente Editor na cópia isolada, sem probe ou laboratório de runtime. A compilação
preliminar anterior ao ajuste de schema foi substituída antes de abrir para aceite.
Conferência SHA-256 dos arquivos rastreados de produto/configuração, sem diferenças,
antes da build final; nenhum cache foi transferido do projeto de uma task anterior.

- Executável: `Builds/003/T019/Windows/QuackQuack T019.exe`.
- GUID final: `9bfe7b78a2544a50b4cfb3be81f7b79f`.
- SHA-256 GameAssembly.dll:
  `F8198718DF607FFFBC6346BA2D7E317EE4EF66F0F02EF840DFA435491D92CCAE`.
- SHA-256 EditMode final (`TestResults/003/T019/full-edit-schema.xml`):
  `CB279740B98A46FC7B25C032FEEC7CFB4733DC92D3C22EA0A4BA20D1793D17A4`.
- SHA-256 PlayMode completo (`TestResults/003/T019/full-play-final.xml`):
  `4D6AC66B81C8B9DA2D3C615DEAC423A2A49B5178FF2F7879244F55736A8728BD`.
- SHA-256 reteste pós-schema (`TestResults/003/T019/schema-integration.xml`):
  `AC1382B88E4698E2B6444C1023339CA76A5AA7DD6CA845868697BF61F47C282C`.

Produto `QuackQuack T019` separa os dados locais deste teste dos players anteriores.
Roteiro enviado: início só com principal manual, movimento, Quack, XP, uma melhoria
e aquisição de arma adicional quando ofertada; automático apenas da adicional,
pausa/retomada e nenhum Quack automático na confirmação. O usuário confirmou
**“tudo funcionando corretamente”**, sem apontar etapas não testadas. A entrada
específica não foi informada; não atribuir o aceite a todas as famílias de controle.
Conferência final do log `Logs/003/T019/windows-player.log` sem exceções gerenciadas.

Checklist de requisitos 16/16, sem alterar marcadores; arquivo de extensões
ausente, sem hooks antes/depois da implementação. Somente T019 encerrada;
próxima task T020.

## Limites

Preserva custo fixo 40, saldo negativo, desbloqueio a 75% e aviso vermelho da
T017. Não implementa arcos finais/migração visual restante (T020), snapshots
concretos de principal/build (T021), modo automático de melhorias ou aceite
transversal US1 (T022). O efeito cosmético circular legado ainda será substituído;
a área lógica é frontal. Sem aceite Android ou desempenho novo nesta entrega.
