# Decisões para fechar o planejamento

21/12/2026. **Nenhuma alternativa abaixo está aprovada.** Os pedidos do material
estão preservados; propostas resolvem ambiguidades antes de tasks/implementação.

## D1 — Acionamento e três usos do principal

Confirmado pelo material: remover Quack circular, principal frontal com empurrão,
três usos no máximo por sequência e bloqueio de exaustão até 75% de Fôlego.
Não definido: ataque manual/automático, intervalo que encerra sequência e interação
entre custo, regeneração, Pulmão/Amuleto e Quack aprimorado/evolução.

- **A — proposta recomendada:** principal manual, mantendo botão/tecla de Quack;
  teto de três usos desde o último repouso completo da sequência. O terceiro uso
  encerra a sequência e entra no mesmo bloqueio de recuperação de exaustão; não
  reativa antes de 75%. Após o desbloqueio a contagem zera; Fôlego continua real,
  capacidade/custo podem impedir três usos quando a reserva inicial é parcial.
  Recuperar entre usos não permite um quarto uso na mesma sequência. Custos e
  cooldown são autorados; não prometer sempre três usos a partir de 75%.
- **B:** principal automático com os mesmos limites; exige rever o pilar de
  controle ativo constitucional e definir como o jogador escolhe direção/momento.
- **C:** regra personalizada de acionamento, reset e exaustão fornecida pelo usuário.

A é proposta operacional, não inferência de que “seguidas” significa essa máquina
de estados. No manual, manter botão pressionado não implica repetições extras sem
decisão explícita. Inventariar reflexão, interrupção, aprimorado, Pulmão e relíquias
antes de transferir efeitos. Evolução permanece no mesmo slot; definir se conta
como nível máximo para repulsão sem imunidade total a dano.

## D2 — Mundo contínuo e encerramento

Confirmado: continuar gerando Lago conforme o Pato anda, lagoas irregulares e
rochas variadas. Isso não especifica duração infinita.

- **A — proposta recomendada:** mundo gerado continuamente durante a mesma partida
  finita, minibosses em 5/10 min e chefe aos 15 min simulados; vitória após derrotá-lo.
  Preserva catálogo, bioma e duração planejada. Streaming limita regiões ativas e
  preserva seed/alterações necessárias para retorno/save.
- **B:** modo sem fim/substituição do término atual. Exige aprovar duração,
  escalonamento, reaparição dos encontros, resultado e impacto constitucional.
- **C:** outra duração/encerramento definidos pelo usuário.

A arena de duelo deve ser validada no terreno gerado, sem encerrar regiões com o
Pato dentro. Proposta: uma batalha especial por vez, próximas solicitações em fila
limitada, sem parar o relógio de simulação; cronograma deve testar atraso do chefe.
Spawn externo não pode acumular população/memória ilimitada durante o duelo.

## D3 — Precisão e ponto de salvamento

Confirmado: Salvar pela engrenagem e continuar pelo menu principal. O save de
progressão existente não é suficiente para retomar combate.

- **A — proposta recomendada para primeira entrega:** checkpoint explícito na
  pausa, fora de oferta e fora de duelo/chefe, com retorno a uma condição segura
  documentada. Preserva relógio, recursos, build, relíquias, progressão da sessão,
  seed/alterações do mundo e recompensas registradas segundo contrato revisado;
  informa no botão que se trata de checkpoint. Não alegar retomada exata.
- **B:** snapshot exato ao abrir engrenagem, inclusive durante encontros. Restaurar
  atores, vida/posições/temporizadores, projéteis, teias/áreas, pickups individuais
  e em lote, RNGs, sequência do ataque, arena e agenda de eventos sem duplicação.
  Reconstruir identidades estáveis sem serializar leases/referências Unity antigas.
- **C:** checkpoint com regras diferentes, informadas pelo usuário.

A é mudança semântica visível e precisa de confirmação; não pode ser implementada
silenciosamente no lugar do pedido de salvar estado. Qualquer opção exige escrita
atômica/versionamento, falha recuperável e separação de perfil/progressão/sessão.
Nova partida/abandono precisam de política de substituição/invalidação e resultado
parcial; confirmar não deve apagar carteira ou relíquias permanentes por acidente.

## Propostas locais para revisar antes de cada lote

| Tema | Proposta / gate |
|---|---|
| Cura | Comparar chance comum 5% versus atual 10%, mantendo cura de 15% e miniboss 50%; escolher após playtest |
| Slots/passivas | Principal reservado + três adicionais, evoluções no mesmo slot; preservar seis passivas e ofertas novas elegíveis até fechar seus slots |
| Teia | Somente a aranha dona recebe 2× velocidade efetiva; sem empilhamento; manter debuff atual do Pato até pedido contrário |
| Seleção automática | Opção desligada por padrão, preferência persistente, seleção determinística entre ofertas válidas, sem gastar rerrolagem/banimento; feedback breve e política de fallback explícita |
| Minibosses | Propor três padrões próprios por criatura e medir dano/intervalos; aprovação antes de VFX finais e valores de balanceamento |
| Inventário | Solicitar imagem citada no material antes de implementar sua interface |
| Identidade | Confirmar título/grafia, referências e amostras CEMG Games/logo/ícones antes da integração |
| Áudio | Definir faixas/contextos e licenças; propor master/música/efeitos persistentes; confirmar se vitória em jogo e resultado são faixas distintas |

Estas propostas não criam novos pedidos fora da fonte nem dispensam decisões de
produto. O plano técnico formal permanece bloqueado por D1–D3; os outros gates
serão detalhados antes das tasks de cada lote, evitando definir números sem aceite.
