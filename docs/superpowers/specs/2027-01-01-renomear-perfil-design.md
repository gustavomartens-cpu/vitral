# Renomear perfil

Data: 01/01/2027. Aprovado pelo Gustavo em 01/01/2027 ("pode seguir"), com a correção do nome ao criar.

## 1. Objetivo

Trocar o nome de um perfil, inclusive do que está em uso, sem mudar nada na tela.

**Não pode acontecer:** perder o perfil, a edição aberta ou a imagem; gravar por cima de outro perfil; o próximo login não
achar o perfil ativo; quebrar "Desfazer" ou "Voltar ao Windows original".

**Fora:** renomear pela bandeja ou pela linha de comando.

## 2. Caminhos avaliados

| Decisão | Opções | Escolha |
|---|---|---|
| Onde digitar | no próprio nome da lista; na caixa de nome que já existe | **na caixa**: um clique fora não salva nem perde, e funciona com teclado e leitor de tela |
| Pasta do perfil | manter a antiga e mudar só o nome; mudar junto | **mudar junto**: o resto do Vitral acha a pasta pelo nome |
| Imagem na tela | apontar o Windows para o lugar novo; deixar uma cópia no antigo | **deixar a cópia**, como na exclusão: a tela não é tocada |

## 3. Tela

- "Renomear…" no botão direito do perfil e no menu "⋯" (age no selecionado), acima de "Excluir perfil…"; F2 com o foco na
  lista. O botão direito age no perfil clicado sem abri-lo.
- Caixa: `Novo nome para "X":`, com o nome atual selecionado. Vazio ou igual: nada muda.
- Nome de outro perfil: avisa e a caixa volta com o que foi digitado. Vale a **pasta**, não só o nome: "a/b" e "a_b" são a
  mesma. A mesma regra passa a valer em "Novo perfil".
- Mudar só maiúsculas, acento ou sinais é permitido.
- Durante a contagem de um teste, espera, como as outras ações.
- A edição não salva continua aberta e não salva. A galeria aberta não fecha. Mensagem: "“X” agora se chama “Y”."

## 4. Regras

1. O `config.json` ganha a marca `renomeando` (de, para) antes de qualquer mudança. Ela sai na mesma gravação que troca o
   `PerfilAtivo`.
2. O `perfil.json` recebe o nome novo e a pasta muda de nome. Um arquivo preso por um instante é tentado de novo;
   se não der, tudo volta e o motivo aparece. Se nem a volta der, a marca fica e o aviso diz que termina ao abrir.
3. Com a marca ainda lá ao abrir (queda no meio), a troca é terminada antes de o login aplicar o perfil, com as
   cópias das imagens em uso. A marca só sai quando o perfil abre pelo nome que a configuração diz, ou não existe mais.
4. As imagens em uso ganham cópia no caminho antigo; `LimparSobras` a tira depois. Se no nome novo houver uma dessas sobras
   (renomear e voltar atrás), ela dá lugar à pasta do perfil, com as imagens em uso preservadas.
5. Uma pasta com o nome novo que não seja sobra do Vitral impede a troca.
6. Retratos não mudam: têm cópia própria das imagens.

## 5. Testes

Core e Ui com pastas falsas, para cada linha acima. Na tela, só com perfis criados para o teste.
