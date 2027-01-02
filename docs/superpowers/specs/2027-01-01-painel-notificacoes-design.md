# Painel de notificações em cartões

Data: 2027-01-01 · Aprovado pelo Gustavo em cima de maquetes ("pode seguir com os cartões, e a barra de rolagem nos
três") · Substitui o §6 (aparência do painel) de `2026-11-02-notificacoes-design.md`

## 1. Por quê

Pedido: "acho essa parte das notificações aqui muito feia". Causas achadas:
- **"Limpar" cortado:** o tema Fluent do WPF desenha a barra de rolagem por cima do conteúdo.
- **Ícone minúsculo:** `GetLogo` devolve 150×150 com o desenho no terço do meio.
- **Ícone ausente:** quem avisa no Alienware é um auxiliar sem logo de pacote; o Windows guarda o ícone dele em
  `Software\Classes\AppUserModelId\<id>\IconUri`.

## 2. Caminhos considerados

- **Cartões por app (escolhido):** o texto das mensagens fica à vista.
- **Lista, uma linha por app:** cabem mais apps, mas o texto só aparece depois do clique.

## 3. O painel

- Largura 400. Topo: "NOTIFICAÇÕES · N" (todos os avisos) e "Limpar tudo". Pé: "Abrir a central do Windows…".
- Um cartão por app, o mais recente em cima: ícone e nome; "Limpar" se o app tem mais de um aviso.
- Linha: título (uma linha), texto apagado (até duas), hora à direita. Clicar abre o app, como antes.
- **Iguais juntos:** mesmo app, título e texto (sem contar espaços nas pontas) viram uma linha, com a hora do mais
  recente e a contagem. A contagem abre os outros horários.
- **Até 3 linhas por app;** "Mais N" mostra o resto e "Mostrar menos" volta.
- O que está aberto continua aberto quando chega outro aviso.
- **Limpar:** o × da linha limpa todos os iguais que ela mostrava (um que chegue no meio fica); "Limpar" limpa o app
  inteiro, com o que está escondido em "Mais N". Os dois aparecem com o mouse em cima ou com o foco do teclado, e existem
  sempre para o Tab e o leitor de tela. Depois de limpar pelo teclado, o foco vai para o botão vizinho.
- Vazio: sino e "Nenhuma notificação". Sem permissão ou sem identidade: o texto de antes.

## 4. Ícones

Na ordem: o do menu Iniciar (`shell:AppsFolder`), o `IconUri` do registro (só arquivo deste PC), o logo do pacote. A sobra
transparente em volta é cortada. Sem nenhum: a inicial do app. Desenho muito escuro no tema escuro (ou muito claro no
claro) ganha um fundo contrário. Os avisos que descem no notch usam o mesmo ícone.

## 5. Barra de rolagem

Estilo `RolagemPainel`: fina, arredondada, sem setas, numa faixa só dela. Notificações, Wi-Fi e pendências do Claude.

## 6. Fora

Botões próprios das notificações, silenciar app, outras janelas do Vitral.
