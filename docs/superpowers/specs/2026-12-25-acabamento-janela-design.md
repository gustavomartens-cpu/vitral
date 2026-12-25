# Acabamento da janela principal (25/12/2026)

## Por quê

O diagnóstico de 25/12/2026 achou controles fora do visual da janela, opções difíceis de entender e uma janela que o leitor
de tela não lia. O Gustavo aprovou os sete pontos e o extra vendo as imagens de antes e depois ("pode").

## O que muda

1. **Caixa de marcar** própria (estilo `Caixa`): âmbar com o sinal escuro. A `Chave` continua só em Configurações.
2. **Transparência em 100%** mostra um aviso com o botão que liga "Sem fundo" na ilha da direita. O aviso fica nos campos que
   valem para as ilhas: os de "Ilhas e painéis", se diferenciados com transparência própria; senão, os gerais. Some com
   "Sem fundo" escolhido, sem tema ou com a barra do topo desligada. A opção continua também na aba Barra do topo.
3. **"Não mexer" por extenso** no lugar do "—" (muda a §4.3 da spec de 28/10). No Iniciar, as outras opções viram "Igual à
   doca" e "Do Windows", para caber.
4. **Seletores das linhas** terminam à direita (estilo `SeletorLinha`).
5. **Textos**: o notch e a ilha da direita, em vez de "três ilhas"; "O que aparece" em vez de "Ilhas",
   com a nota de que o notch depende do relógio, e CPU e memória, da ilha da direita.
6. **Leitor de tela**: nome nos perfis (e "ativo"), botões de ícone, cores, opções, seletores e deslizante. O modelo das abas
   ganha `PART_SelectedContentHost`: sem esse nome o WPF não expõe nada do conteúdo delas.
7. **Escala**: letras 11, 12, 13, 18 e 22 (`TextoRotulo`, `TextoApoio`, `TextoCorpo`, `TextoSubtitulo`, `TextoTitulo`); cantos
   6, 8 e 12 (`RaioPequeno`, `RaioBotao`, `RaioCartao`). Vale para a janela principal, Configurações, as da agenda e a contagem.
8. **Extra**: a prévia da Aparência deixa de desenhar a ilha de música à esquerda, que não existe mais.

## Abordagens

- Transparência: aviso com atalho (escolhida); mudar a disposição para a aba Aparência (separaria as formas das ilhas);
  fazer 100% virar "Sem fundo" sozinho (mudaria perfis já salvos).
- "Não mexer": por extenso (escolhida); traço com legenda no alto da aba (continua exigindo decifrar).

## Fora do escopo

Notch, ilhas, painéis e doca na tela. Nenhuma mudança no formato dos perfis.
