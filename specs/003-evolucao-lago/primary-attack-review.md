# Revisão do perfil e matriz de migração do principal

## Perfil vigente — correção de intenção na T017

O playtest Windows da primeira T017 levou o usuário a corrigir a regra:
**somente esgotamento penaliza**, sem limite obrigatório de três usos. Escolha
explícita: **40 unidades fixas**, equivalentes a 40% da capacidade base 100;
Pulmão mantém seu aumento de capacidade e permite mais usos. Terceiro/quarto
ou mais ataques com reserva positiva não bloqueiam. Ataque aceito com reserva
positiva insuficiente paga os 40 inteiros e mantém o saldo negativo. Recuperação
compensa esse saldo e libera apenas a 75% do máximo efetivo, em tick posterior.
Exemplo sem recuperação: capacidade 100 → 60 → 20 → -20/bloqueio; capacidade
140 → 100 → 60 → 20 → -20/bloqueio. Com recuperação suficiente o quarto pode
terminar positivo. Cooldown 0,3 s, recuperação 12/24, dano/alcance/cone, buffs,
reflexão e evolução da matriz abaixo permanecem iguais.

O envelope revisado separa triplas rápidas que esgotam das que não esgotam;
não considera recuperação suficiente um bypass inválido. Saldo negativo e
contador diagnóstico acima de três são estados válidos no schema, sem implementar
os adapters de captura/restauração da T021. Evidências em [T017](test-report-t017.md).

## Histórico T016 — custo/limite abaixo substituídos pela correção T017

29/12/2026, base `587bb76`. **Perfil e matriz aprovados pelo usuário em 29/12/2026**:
“Aprovar perfil e matriz da revisão”. Aprovação recebida antes de vincular o asset.
Fonte: inventário T002, D1, C1 e dados atuais. Esta revisão não aprova gameplay ou
desempenho e não implementa a T017. A T016 exige revisão dos valores antes de integrar.

### Perfil inicialmente aprovado (histórico)

| Parâmetro | Atual | Proposta para o principal/evolução |
|---|---|---|
| Capacidade base | 100 | 100; Pulmão mantém +8%/nível, até 140; sem refill ao aumentar |
| Custo | 35 no circular | **50 fixos por tentativa aceita**, limitado à reserva positiva disponível; custo não cresce com capacidade |
| Cooldown manual base | 0,3 s | **0,3 s**, em todos os níveis/evolução; Pena/Apito reduzem o intervalo uma vez |
| Recuperação | 12/s terra; 24/s água | **12/s e 24/s**; Amuleto/Concha aplicados uma vez |
| Sequência | Sem contador no produto atual | Máximo 3; terceiro ou esgotamento bloqueia; retoma a 75% do máximo efetivo em tick posterior |
| Dano normal N1/N5 | Frontal automático 3/5,4; circular 2 separado | **3/5,4**, apenas o frontal; não somar os 2 do circular |
| Dano aprimorado N1/N5 | Circular usa multiplicador 2 | **6/10,8**, antes de passivas/relíquias; dobro uma vez se a reserva estava cheia |
| Alcance N1→N5 | Frontal 4→4,6 | **4→4,6**, por nível do asset existente; cone 60° |
| Evolução equipada em N5 | Supersônico 18 de dano, alcance 7,6, cone 120°, automático | Manter **18/7,6/120°**; aprimorado 36 antes de bônus; manual, mesmo slot/custo/cooldown/contador |
| Empurrão/interrupção | 2 / 0,6 s; multiplicador cheio 2 | **2 / 0,6 s**, ou 4 / 1,2 s aprimorado, só no setor e com elegibilidade do alvo |
| Reflexão | Leve+refletível; velocidade 7 | Mesmos requisitos e **velocidade 7**, só à frente |

Se a reserva positiva não cobre todo o custo, a semântica atual aceita a tentativa,
consome o restante e entra em bloqueio por esgotamento. Não há exigência de três
usos quando o recurso acaba antes. Botão segurado não cria novas tentativas.

O cooldown automático antigo do frontal (1,6→1,212 s) e o do supersônico
(0,9→0,682 s) não são somados ao manual nem aplicados uma segunda vez. Permanecem
nos assets legados até a migração dos consumidores; a nova política é a fonte do
cooldown manual. Dano/alcance/cone continuam vindos das definições de arma atuais.

## Por que propor custo 50

Pior envelope atual: capacidade 140 com Pulmão N5, recuperação de água 35,28/s
com Amuleto N5+Concha. Se cada uso começar com reserva cheia, o terceiro deixa:

| Custo candidato | Reserva depois do terceiro | Limiar 75% | Recuperação mínima até o limiar | Diferença para cooldown base 0,3 s |
|---:|---:|---:|---:|---:|
| 35 | 105 | 105 | 0 s | O contador não acrescenta espera |
| 40 | 100 | 105 | 0,142 s | Menor que o cooldown |
| 45 | 95 | 105 | 0,283 s | Menor que o cooldown |
| **50** | **90** | **105** | **0,425 s** | **+0,125 s**, antes da discretização por ticks |

O gerador analisou **76.032 combinações**: níveis 0–5 de Pulmão/Amuleto/Pena,
dois terrenos e 176 subconjuntos de até três relíquias dentre as dez existentes.
Com custo 50, nenhum caso recupera antes de cooldown+um passo de referência 0,02 s.
O pior caso exige 0,425170 s de recuperação, 0,125170 s além do cooldown. Isso é uma
verificação de dados, não um novo temporizador mínimo no estado: D1 continua igual.

Os tempos reais após uma sequência dependem da reserva e da recuperação entre
usos. Partindo do esgotamento, capacidade 100 precisa de 6,25 s na terra ou 3,125 s
na água para chegar a 75%. Capacidade140 **sem** bônus de recuperação precisa de
8,75/4,375 s; com Amuleto N5+Concha, 5,952/2,976 s. Aumentar capacidade também
aumenta o limiar absoluto; a recuperação não passa a escalar com capacidade.
Essa consequência permanece explícito para revisão e posterior playtest da T022.

## Matriz efeito → destino

| Origem | Destino/regra para T017/T020 | Remoção/limite |
|---|---|---|
| Comando Quack do PlayerController | Uma tentativa do principal; mesma tecla/botão/toque | Sem segundo circular ou ativação por input segurado |
| QuackDefinition.damage | Dano dos níveis do frontal/supersônico | Descartar a parcela circular 2; não empilhar duas bases |
| FullMultiplier do Quack | Multiplicar dano/empurrão/interrupção uma vez, observando reserva antes do custo | Não repetir no feedback nem no runner |
| Push/Interruption | Mesmo acerto/setor, respeitando interruptível/resistências do scheduler | Não converter resistência em imunidade a dano; gate de miniboss N5 nas tasks próprias |
| Reflexão | Mesma onda/setor, apenas projétil leve e refletível | Sem dano de arma aplicado ao projétil por consequência do feedback |
| Cone/Facing/alcance do frontal | Preservar última orientação válida e geometria/oclusão do frontal | Nenhum alcance circular residual; Aura continua exceção independente |
| Colisão após empurrão | Reutilizar contenção/elegibilidade vigentes e emitir evento aceito uma vez | Sem segundo dano fabricado por evento visual; confirmar no resolver real |
| Frontal/supersônico no WeaponRunner | Papel manual explícito e sua linhagem excluídos da agenda | Outras armas continuam automáticas |
| Pena aerodinâmica | Cadência do principal, inclusive evolução; dividir por (1+bônus) uma vez | Não reduzir intervalo manual e depois aplicar o mesmo bônus no slot automático |
| Ninho+Óculos | Dano global de armas, somados no atributo antes das relíquias | Não restringir só ao par compatível nem somar ao dano circular removido |
| Pulmão poderoso | Capacidade efetiva do jogador; limiar relativo à capacidade atual | Não alterar dano, conceder refill ou recriar contador/lock |
| Amuleto do lago | Recuperação por terreno, uma vez a partir da base | Pausa não recupera; evitar multiplicação sobre resultado anterior |
| Sabão mágico | Somente raio visual/de acerto de Bolhas, 16%/nível até 80% | Não ampliar cone/principal, aquisição ou velocidade |
| Relíquias Damage/AttackSpeed/Range | Bônus atuais por terreno no dano/cooldown/alcance do principal, uma vez | Até três equipadas; não refazer acúmulo a cada frame |
| Relíquias Movement/BreathRecovery | Atributos do jogador, uma vez | Sem efeito direto adicional na onda |
| Relíquia Area | AreaRadius das habilidades que já o consomem | O frontal usa Range/cone; não inventar bônus de ângulo ou expandir alcance por AreaRadius |
| Evolução | Substituir origem por resultado e preservar estado manual/cooldown/oferta | Nenhum reset gratuito, quinta arma ou disparo automático |
| Eventos/feedback | Correlação única por onda; backend publica dano aceito; arcos em T020 | Apresentação não reaplica regra nem mantém círculo com efeito escondido |

Nenhum valor das seis passivas/dez relíquias, das outras armas/evoluções ou da cura
é alterado nesta proposta. O vínculo compatível de passiva continua sendo receita,
não um filtro implícito para bônus globais que já funcionam assim.

## Entrega técnica

PrimaryAttackPolicyDefinition e PrimaryAttackSetup implementados; 44 testes novos
aprovados na versão final, além dos 1.106 EditMode anteriores; 71 pendências anteriores esperadas.
O asset candidato foi gerado e analisado pelo Unity **somente na cópia isolada**
antes da aprovação. Após a revisão, a integração grava o asset e sua referência
opcional no personagem; o consumo dessa política em combate permanece para T017.
Evidências completas em [relatório T016](test-report-t016.md).
