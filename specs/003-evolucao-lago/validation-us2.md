# T031 — Validação jogável de contato, teia e clareza

Rodada iniciada em **01/01/2027**, base de produção `e99a415` (T030), Unity
**6000.4.3f1**. **Concluída no Windows/Xbox Series disponível**. Resultados técnicos anteriores não substituem
este aceite físico. T032 não foi iniciada.

## Disponibilidade

O usuário disponibilizou **somente Windows com controle Xbox Series**.
Android/S23, teclado e demais controles não estão disponíveis nesta rodada.
8BitDo/S23 continua adiado conforme decisão anterior. Não transferir os aceites
históricos da 001/002 nem os da T022 para este runtime.

## Produto normal

- Executável: `Builds/003/T031/Windows/QuackQuack T031.exe`.
- Player Windows x64 IL2CPP, build aprovada com saída 0.
- GUID: `ae1bf45bf6ac4bc5b5a3aa7295f19c95`.
- SHA-256 de GameAssembly.dll:
  `4567CF9F29137AA344CC3232CC3E1F2FE7B2E6CE378A04670642CD7D01B7E9B2`.
- Identidade local: companhia `CEMG Validation`, produto `QuackQuack T031`;
  diretório de progresso separado do jogo habitual.
- Log local: `Logs/003/T031/windows-normal.log`.

O pipeline usa as cenas normais RunBootstrap/LakeRun e conteúdo de produção,
sem código de laboratório. O helper de build é exclusivo da cópia isolada e
não integra o player. A janela foi observada em execução, com Pato acima das
Formigas e com controles de pausa/Relíquias visíveis.

O usuário respondeu **“Todos os passos funcionam”** ao roteiro de movimento,
Quack/A, pausa/Menu, Relíquias/View, XP, melhoria e legibilidade de atores em
movimento/aproximação, com recompensas por baixo. Depois esclareceu
**“não testei a aranha”**. Logo, esse aceite **não inclui** lançamento/desvio,
expansão ou autoria da teia. Esses casos exigem o roteiro dirigido abaixo.

## Laboratório separado

Preparação por helper local, assembly `QuackQuack.T031Lab` e define
`QUACK_T031_LAB`, exclusivos do player de diagnóstico. Fontes reproduzíveis
locais em `Logs/003/T031/*.template`; não são scripts de produção versionados.
Reutiliza `Builds/Validation003`, sem criar outro projeto ou duplicar seu cache.
Não altera definições, colliders, IA, resolver de combate ou regras de teia.

O laboratório suprime pedidos de ondas naturais para isolar cenários, usando
os pools, SpawnDirector, scheduler, player, entrada e efeitos reais. Cenário de
carga registra 300 derrotas sintéticas diretamente no ledger somente para
preparar XP/cura físicos e em lote, e mantém vida cheia nesse cenário. Isso
**não aprova dificuldade, chance de cura, ritmo de progressão ou FPS**. Os demais
cenários mantêm vida/dano/tempos de produção. Mapa e obstáculos são preservados.
O cenário de carga seleciona diretamente a sexta onda autorada (limite 152),
fora do cronograma natural, e prepara 30 inimigos de cada espécie: **150 atores**.
Não é medição da referência de desempenho 200/400 nem valida a progressão natural
até essa onda. A preparação inicial tentou atingir 200 indevidamente: primeiro
ficou no limite 32 da onda inicial, depois abortou ao verificar que nenhuma onda
autorada tem limite 200. Esses resultados não foram usados como aceite de carga;
a revisão R4 usa a capacidade real e passou no smoke completo.

Player diagnóstico aprovado, saída 0: `Builds/003/T031/Lab/QuackQuack T031 Lab.exe`.
GUID `bd6b8c3c71204d3f91539496c05ae3e2`; SHA-256 de GameAssembly.dll
`C13C0600BC8A18E82C80B188FCBF46C555C33B1531EF890C0F0A85226B18FEAC`.
Identidade `CEMG Validation` / `QuackQuack T031 Lab`, distinta também do produto
normal da T031. Log físico em `Logs/003/T031/windows-lab.log`.

Preparação pelo Xbox: **Menu** pausa/retoma; na pausa, **Y** próximo cenário,
**X** reinicia e **RB** remove/repõe a dona nos cenários de teia. **LB** oculta
a faixa de diagnóstico; A/View mantêm as funções de produção. O overlay e os
logs são medição adicional, sem acrescentar números ao HUD normal.

| Caso | Conferência | Estado |
| --- | --- | --- |
| 0 — Formiga | Contato continuado e cadência revisada de 1,5 s; pausa | Aprovado pelo usuário no Windows/Xbox; afastar/voltar e Quack aprovados na rodada anterior |
| 1 — Aranha A | Perseguição, dano por contato, teia somente com lentidão, apresentação/desvio e pausa | Aprovado pelo usuário no Windows/Xbox |
| 2 — Aranhas A+B | Todas as Aranhas recebem 2×, sobreposição sem 4×, remoção da autora e expiração | Aprovado pelo usuário no Windows/Xbox; morte e reuso de lease também cobertos tecnicamente, sem confundir remoção física com morte em combate |
| 3 — Clareza/carga | Pato e cinco espécies em pé, acima de XP/cura físicos e em lote; sinais de ataque preservados, teia abaixo dos atores; registrar contagem efetiva | Aprovado pelo usuário no Windows/Xbox, 150 atores confirmados no log |

## Revisão solicitada durante o aceite T031

O caso Formiga passou fisicamente com Xbox no intervalo anterior de 3 s.
Em seguida, o usuário pediu reduzir o intervalo pela metade: conteúdo autorado
agora usa **4 de dano a cada 1,5 s**; reteste físico aprovado pelo usuário.
No caso Aranha, o usuário relatou ausência de perseguição. Solicitou que a teia
apenas aplique lentidão, a Aranha persiga até contato e cause o dobro da Formiga.
A revisão usa **0 de dano na teia e 8 no contato**, mantendo intervalo de 3 s.

Decisão explícita posterior: **todas as Aranhas**, sem outras espécies, recebem
2× de velocidade enquanto o Pato estiver em qualquer teia ativa. Sobreposição
não acumula. O usuário confirmou **“Continuar até a teia expirar”** após a morte
da autora; procedência/lease continuam preservadas sem transferir autoria.
O usuário confirmou na build revisada: **“A Formiga está atacando a cada 1,5
segundo e a Aranha agora persegue e causa dano por contato. A teia só causa
lentidão e a pausa funciona corretamente. Deixei pausado.”** O log registra
alternância entre slow 1/0,65 e bônus 1×/2×, com relógio congelado em 61,827 s
ao pausar o caso 1. Em seguida, o usuário confirmou: **“A teia está visualmente
correta e permite desviar. As duas Aranhas recebem 2× sem acumular, e o bônus
continua após remover a autora até a teia expirar. Tudo funciona corretamente,
deixei pausado.”** O log do caso 2 registra ambas em 2× com slow 0,65,
retorno de ambas a 1× fora da zona e pausa congelada em 39,485 s.
O usuário concluiu o caso 3: **“os personagens e as recompensas continuam
visíveis, sem sobreposições que dificultem o combate. Os sinais de ataque estão
legíveis e tudo funciona corretamente. Deixei pausado.”** O log físico confirma
Xbox Controller, 150 atores e `actorMin=10`, `rewardMax=2`, dois lotes ativos,
`above=True`. Roteiro encerrado somente para Windows/Xbox disponível.

Testes reproduziram os defeitos antes da correção: 3/3 falhas dirigidas
(Cururu recebia bônus, Aranha não alcançava para contato, teia causava dano).
Após correção: **119/119 dirigidos**, **1.248/1.248 EditMode** e
**1.058/1.058 PlayMode**, sem falhas ou ignorados nas suítes completas.
Resultados locais: `TestResults/003/T031/spider-review-red.xml`,
`spider-review.xml`, `revised-editmode.xml` e `revised-playmode.xml`.
As builds iniciais acima são anteriores à revisão. Ambas foram recompiladas
com sucesso com o conteúdo revisado:

| Player revisado | GUID | SHA-256 de GameAssembly.dll |
| --- | --- | --- |
| Normal | `fcf3db008ec24c688ab426c2e1c1f08e` | `8969E89EF11BD55A17D3A339167D271DFE2FA349987BE6AD6D52436B954CEE5B` |
| Laboratório | `27585dfa2a7140ce8876f590aca0a3e0` | `39C57EBE36BA01CBFBE0F078FB5BE8A30D10B7855A3482154931CFC01C36EF80` |

Smoke nativo revisado visível: **4/4**, `T031_SMOKE_OK`, sem exceções;
log `Logs/003/T031/lab-smoke-visible-revised.log`. Contato da Formiga registrado
com dano 4 e deltas 1,5068/1,5065 s; Aranha causou contato 8. Carga com
150 atores, `actorMin=10`, `rewardMax=2`, dois lotes e `above=True`.
A primeira tentativa oculta gerou erro de ReadPixels na captura e foi repetida
com janela visível; suas imagens não são usadas como evidência visual.
Laboratório revisado aberto e pausado para reteste físico Windows/Xbox.

## Evidência técnica e limites

Baseline técnica da T030: 1.246 EditMode / 1.055 PlayMode aprovados, incluindo
56 casos de teia, 24 de contato e 170 de legibilidade. São resultados da T030,
não uma execução nova nem aceite de player/plataforma na T031. Smoke do laboratório
é conferência da preparação, separado do relato físico do usuário.

Smoke nativo IL2CPP R4: **4/4 cenários preparados**, marcador `T031_SMOKE_OK`,
sem exceções. `lab-smoke-r4.log` registra Formiga com dano recorrente, efeitos
da Aranha e 150 atores na carga. O renderer registrou `actorMin=10`,
`rewardMax=2`, dois lotes ativos e `above=True`, com 256 XP físicos e 16 curas
físicas na captura inicial. Imagens locais `Logs/003/T031/lab-case-0.png` a
`lab-case-3.png` são capturas do player, não novas artes. Isso comprova a
preparação/ordem de renderização; aprovação visual e resposta física vêm do
roteiro manual, ainda registrado por caso acima.

Builds, caches, capturas, logs e XMLs são locais e ficam fora do Git. Somente
documentação/resultado e correções reproduzidas desta task serão versionados.
Balanceamento alterado somente pelas solicitações explícitas descritas acima;
sem emenda da constituição.
Gates de save em processo novo, desempenho, Android e dificuldade global
continuam nas respectivas tarefas; os cenários dirigidos não os encerram.

## Encerramento e higiene

Helpers do laboratório/build foram movidos da cópia de validação para
`Logs/003/T031/archived-validation-helpers`, sem exclusão permanente; templates
locais preservados. Configurações locais de identidade e três assets de perfil
gráfico atualizados pelo Editor foram repostos a partir do projeto fonte na
cópia de validação. Executáveis revisados preservados, laboratório deixado
pausado conforme relato. Nenhum log, cache, captura ou binário integra o commit.
T032 não foi iniciada. Android/S23, teclado e outros controles seguem pendentes;
não há aceite de desempenho ou dificuldade global.
