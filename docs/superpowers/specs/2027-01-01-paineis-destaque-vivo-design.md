# Painéis da barra do topo: destaque vivo

Data: 2027-01-01 · Direção B escolhida pelo Gustavo pelas maquetes (`mockups/2027-01-01-paineis-da-barra.html`) · Este
texto espera o ok dele

## 1. Por quê

Pedido: "repaginar também os menus de som, de internet, os demais ali. Eu sinto eles meio pobres". Causas achadas: nada se
destaca, são listas de texto cru, as trocas raras ocupam mais espaço que o uso diário, faltam respostas (procurando,
conectando) e dados que o Windows já dá, e nada se move.

Sete painéis: som, Wi-Fi, bateria, controles, calendário, ícones e pendências. Não mudam: notificações, cartão da música,
ilhas, notch, e o modo de abrir e fechar.

## 2. Caminhos considerados

- **A, cartões:** tudo à vista, como nas notificações. Seguro, mas o som continua alto.
- **B, destaque vivo (escolhida):** o principal grande no topo; as trocas raras abrem com um clique.
- **C, blocos:** volumes em pé. Cabem poucos apps e os nomes cortam.

## 3. A linguagem

- **Topo de cada painel:** ícone num círculo, o que é (13, seminegrito), o detalhe embaixo (11, apagado).
- **Barra cheia:** o controle principal, com 42 px, ícone à esquerda e número à direita. O texto troca de cor onde o
  preenchimento passa. Só existe onde dá para arrastar: volume, microfone (30 px, neutra) e brilho. A bateria usa uma
  barra fina, para não parecer arrastável.
- **Linha de escolha:** ícone no círculo, nome, detalhe. A atual tem o círculo na cor de destaque e um visto.
- **Cor de destaque** só para o que está ligado, escolhido ou é o valor principal. Sem títulos em maiúsculas.
- Largura 320 (pendências 460, como hoje). Cores e cantos sempre pelas chaves do perfil, nunca fixos.
- Os estilos ficam num arquivo só (`PaineisEstilos.xaml`), e os sete painéis usam os mesmos.

## 4. Os painéis

1. **Som.** Topo: a saída atual e "4 saídas"; clicar abre a lista. Barra cheia com o volume; o ícone dela é o mudo. Uma
   linha fina no pé da barra acompanha o som de verdade. Apps como hoje. Microfone: aparelho atual (clicar abre a lista),
   barra com o volume dele e o mudo no ícone.
   - Mudo: barra apagada, ícone de mudo e "Mudo" no lugar do número. Mexer na barra tira do mudo.
   - Nome em duas partes: "Alto-falantes" e, embaixo, "HyperX DuoCast". Tela por HDMI ou DisplayPort: "Monitor".
   - Ícone pelo tipo que o Windows informa: alto-falante, fone, headset, monitor.
   - Sem a troca disponível, o topo não abre. Com uma lista aberta, nenhum app entra e empurra as linhas debaixo do mouse.
2. **Wi-Fi.** Topo: a rede, "Conectado, com internet" ou "Conectado, sem internet", e a chave. Abaixo: gráfico do
   último minuto, descida e subida agora, e etiquetas (5 GHz, Wi-Fi 5, 780 Mb/s). Recolhe no topo.
   - **Desconectar** vira botão. Clicar na rede conectada não desconecta mais.
   - "Procurando…" durante a busca; "Conectando…" na linha da rede. A senha abre embaixo da rede escolhida.
   - Lista: rede salva e rede aberta ditas por escrito; cadeado nas protegidas.
   - No cabo: "Cabo de rede", a internet e o tráfego, também em PC sem Wi-Fi. Desligado ou sem rede: dito no topo.
   - A etiqueta que o Windows não informar some. Nunca um palpite: duas antenas com o mesmo nome podem ter bandas diferentes.
3. **Bateria.** Topo: estado, tempo restante e a porcentagem grande. Barra fina. Saúde da bateria: quanto ela guarda hoje
   perto do que guardava nova. Modo de energia na largura toda.
4. **Controles.** Quatro blocos com o ícone no círculo; o do Bluetooth diz quantos aparelhos estão conectados e a seta abre a lista.
   Brilho com a barra cheia, uma por tela.
5. **Calendário.** Topo: o dia de hoje em número grande, com o dia da semana e o mês mostrado. Grade e compromissos como
   hoje, com "em 40 min" no próximo de hoje. "Hoje" só aparece fora do mês ou do dia de hoje.
6. **Ícones dos apps.** Quatro por linha, com o nome embaixo. Vazio: "Nenhum app em segundo plano".
7. **Pendências.** Topo: quantas sessões e a hora da mais recente. Um cartão por sessão; clicar mostra a mensagem inteira e
   os botões, como hoje.

## 5. Regras gerais

- **Teclado e leitor de tela:** tudo que se clica recebe Tab, Enter e Espaço, com nome falado. Hoje faltam os dias e
  compromissos do calendário, os ícones e as pendências. Esc fecha, como antes. No ícone do app, a tecla de menu faz o clique direito.
- **Telas pequenas:** o painel nunca passa do fim do monitor; o que não couber rola com a `RolagemPainel`. Ao abrir uma lista,
  ele cresce para baixo.
- **Movimento:** listas abrem em 180 ms, e o nível do som e o gráfico se movem. Com as animações do Windows desligadas,
  tudo aparece direto e o nível do som não é mostrado.
- **Consumo:** nível do som (20 vezes por segundo) e tráfego (1 vez por segundo) só são lidos com o painel aberto. Nada é
  guardado depois de fechar. O gráfico começa vazio a cada abertura.
- **Microfone:** só o volume. O Windows mostra o nível só quando algum app já está usando o microfone, e o Vitral não o abre.
- **Falha:** um dado que não vem some da tela; o resto do painel continua. O erro vai para o log da barra.

## 6. Conferido neste PC

Lidos: banda, geração e velocidade da rede, internet, tráfego, tipo e nome das saídas, volume do microfone e saúde da
bateria (75%). O leitor do nível do som responde; com som tocando, confere-se na prova na tela.

## 7. Testes e fora

Com testes: nomes e ícones dos aparelhos, mudo ao mexer, estados do Wi-Fi e do cabo, desconectar, etiquetas, tráfego e gráfico,
saúde da bateria, próximo compromisso, altura máxima. O visual se confere com imagens dos painéis, nos temas e em 125%.

Fora: mostrar a senha do Wi-Fi, ponto de acesso, VPN, bateria dos fones, saída por app, e as partes de outras sessões
(`PainelIcones.xaml.cs`, `ControleBarra.cs` no clique direito, `Bandeja.cs`, gravação do config e da letra). Nos ícones, o
teclado entra depois que aquela correção chegar ao `main`.
