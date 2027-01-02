# Excluir perfil

Data: 01/01/2027. Aprovado pelo Gustavo em 01/01/2027 ("pode"). Entra na mesma frente dos visuais prontos, porque mexe na
mesma janela e nos mesmos arquivos.

## 1. Objetivo

Tirar da lista um perfil que não serve mais, com volta pela Lixeira do Windows.

**Não pode acontecer:** apagar de vez sem dizer; mudar o que está na tela; quebrar "Desfazer", "Voltar ao Windows original"
ou o login; perder a edição aberta em outro perfil.

**Fora:** excluir vários de uma vez, pela bandeja ou pela linha de comando; renomear.

## 2. Caminhos avaliados

| Decisão | Opções | Escolha |
|---|---|---|
| Destino | Lixeira; apagar de vez; lixeira própria do Vitral | **Lixeira do Windows**: a pessoa já sabe usar |
| Perfil em uso | impedir; excluir e manter a tela | **impedir**: o login seguinte procuraria um perfil que sumiu |
| Imagem ainda na tela, perfil fora de uso | impedir; apontar o Windows para outra cópia; manter só a imagem no lugar | **manter a imagem**: a tela não é tocada, e impedir poderia não ter saída (o perfil novo em "Não mexer" mantém a imagem) |

## 3. Tela

- **Onde:** botão direito no perfil da lista ("Excluir perfil…"), menu "⋯" ("Excluir perfil…", age no selecionado) e tecla
  Delete com o foco na lista. Não com o foco num campo do editor.
- O botão direito age no perfil clicado sem trocar a seleção: trocar perguntaria pela edição aberta. A tecla de menu do
  teclado age no item com foco.
- **Pergunta,** janela própria, presa à principal, com "Excluir" e "Cancelar". Cancelar é o padrão do Enter e do Esc:
  > Excluir o perfil "Barra teste"?
  > Ele vai para a Lixeira do Windows, junto com a cópia da imagem do papel de parede. Seu arquivo original não é apagado.
  > As alterações não salvas serão perdidas.

  O trecho da imagem só aparece se o perfil tem alguma; o das alterações, só se é o perfil aberto com edição não salva.
  Essa frase substitui a pergunta "Salvar as mudanças?".
- **Em uso** (ativo ou em teste): em vez da pergunta, "Este perfil está em uso. Aplique outro ou use Desfazer antes."
  Durante a contagem de um teste, excluir qualquer perfil espera, como as outras ações.
- **Depois:** se era o aberto, abre o de baixo na lista; sem ele, o de cima; sem nenhum, "Crie seu primeiro perfil".
  Mensagem: "“Barra teste” foi para a Lixeira." A edição em outro perfil e a seleção não mudam.
- **Com a galeria aberta,** excluir não a fecha.
- **Restaurar:** a lista é relida quando a janela volta à frente, sem trocar a seleção nem mexer na edição.

## 4. Regras

1. "Em uso" é conferido na configuração na hora de excluir, e de novo depois da pergunta: `PerfilAtivo` ou o perfil do teste
   em andamento, sem diferenciar maiúsculas.
2. A pasta do perfil vai inteira para a Lixeira. Se o Windows não puder usar a Lixeira (desligada, pasta grande demais,
   arquivo preso), **nada é apagado** e o motivo aparece.
3. Se uma imagem da pasta está na tela ou no papel aplicado (`ServicoPapel.EmUso`), uma cópia dela volta ao mesmo caminho.
   A pasta fica sem `perfil.json`, e por isso fora da lista. Essas sobras saem numa limpeza posterior, ao abrir o Vitral,
   quando nada mais as usa. A limpeza só toca em pasta que tenha apenas `papel/`, com nomes de imagem dados pelo Vitral.
   Se a cópia não puder ser guardada antes, a exclusão não começa.
4. "Nome usado" passa a ser a pasta com `perfil.json`. Criar um perfil com o nome de um excluído aproveita a pasta da sobra.
5. **Retratos:** não mudam; têm cópia própria das imagens. Falta um caso: o papel aplicado que o retrato devolve guarda o
   caminho da pasta do perfil, usado quando um monitor é religado. Ao restaurar, um caminho que não existe mais é trocado
   pela cópia do retrato.
6. O perfil excluído some também do menu da bandeja, que já lê a lista do disco.

## 5. Testes

**Core e Ui,** com uma Lixeira falsa: excluir o aberto, outro, o último e o único; ativo e em teste; outra grafia;
confirmação recusada; cada frase condicional; Lixeira que falha não apaga nada; imagem na tela continua no caminho e a sobra
é limpa depois; a limpeza não toca em pasta com outros arquivos; Desfazer depois de excluir; monitor religado depois disso;
recriar com o mesmo nome; restaurar faz o perfil voltar à lista sem perder a edição.

**Na tela,** só com perfis criados para o teste, nunca os do Gustavo: os três caminhos, teclado, leitor de tela, a Lixeira
de verdade, restaurar e voltar.
