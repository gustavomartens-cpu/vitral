# Volume por app no painel de volume — desenho

Aprovado pelo Gustavo em 01/01/2027, pelas imagens (`spike/volume-por-app/maquete`): opção A, só os apps que estão
tocando.

## 1. Objetivo

O painel de volume mostra os apps com som, cada um com ícone, nome, volume e mudo. Mudar ali tem o mesmo efeito do
misturador do Windows, e uma mudança feita no Windows aparece no painel. Volume geral, saída e microfone não mudam.

Fora de escopo: escolher a saída de cada app, guardar volume por perfil, listar apps parados.

## 2. O que o Windows informa (prova de leitura, `spike/volume-por-app/sonda`)

- Steam, Chrome e Claude mantêm a sessão aberta mesmo parados: a lista usa só as sessões **ativas**.
- Um app pode ter sessões em mais de um processo (`steam` e `steamwebhelper`) e em mais de uma saída.
- O nome da sessão vem quase sempre vazio. O som do sistema vem sem processo, marcado como tal.

## 3. Abordagens

| Abordagem | Prós e contras |
|---|---|
| **Só os que tocam (escolhida)** | Lista curta. Um app pausado precisa tocar para aparecer. |
| Linha "Outros apps abertos" | Acesso a todos, mas quase sempre com Steam, Chrome e Claude parados. |
| Todos, como o misturador | O painel nunca ficaria como hoje. |

## 4. Regras

1. **Lugar:** seção "APPS" entre o volume geral e a saída; some sem nenhuma linha.
2. **Quem entra:** app com sessão ativa em qualquer saída ligada. Sons do sistema e o próprio Vitral, nunca.
3. **Ordem:** por nome ao abrir; quem começa a tocar depois entra no fim. Linhas nunca trocam de lugar.
4. **Quem para** fica apagado até o painel fechar, ainda ajustável. Se o app fechou, a linha fica desligada.
5. **Mouse sobre Saída ou Microfone:** as entradas esperam ele sair, para nada descer debaixo do mouse.
6. **Uma linha por app:** sessões do mesmo app (todos os processos e saídas) juntas. Mostra o maior volume entre as que
   tocam (sem nenhuma tocando, entre todas). Ao mexer, todas ficam iguais. Está mudo só quando todas as que tocam estão.
7. **De quem é o som:** um processo ajudante conta como o app que o abriu quando é o mesmo executável, quando mora na
   pasta do app (ou abaixo) e o nome começa pelo dele (`steamwebhelper` → `steam`), ou quando é o WebView2. Um jogo
   aberto pela Steam continua sendo o jogo.
8. **Nome:** o do app da loja; o da sessão; a descrição do executável; o nome do arquivo; "App sem nome".
9. **Ícone:** loja pelo ícone do Iniciar (o logo do pacote, das notificações, vem com margem demais); os outros pelo
   mesmo caminho da doca; sem ícone, um genérico.
10. **Volume do app** é fração do geral, como no Windows.
11. **Muitos apps:** cerca de cinco e meio à vista; o resto rola, com o estilo `RolagemPainel` do painel de notificações.

## 5. Consumo

Sessões, avisos e a thread que os atende só existem com o painel aberto. Ao fechar, os registros são desfeitos, o COM é
solto e a thread termina. Ficam guardados só os ícones já lidos.

## 6. Erros

Falha numa sessão pula essa sessão; falha geral deixa a lista vazia e o painel como hoje. Tudo vai ao log da barra, sem
exceção para a interface.
