# Visuais prontos

Data: 01/01/2027. Os seis visuais e a galeria foram aprovados pelo Gustavo em 01/01/2027, vendo as imagens. Este texto
espera a conferência dele.

## 1. Objetivo

Hoje cada perfil é montado do zero. O Vitral passa a trazer seis visuais prontos (papel de parede, cores e formas que
combinam): a pessoa escolhe um numa galeria e recebe um perfil normal, que dá para testar por 20 s, aplicar, desfazer,
editar e exportar.

**Não pode acontecer:** sobrescrever um perfil que já existe; mudar o Windows só por abrir a galeria ou criar o perfil;
perder uma edição aberta; texto difícil de ler sobre o papel; imagem de outro app ou sem licença.

**Fora:** troca automática de perfil, baixar visuais da internet, a pessoa criar visuais para a galeria, e mostrar a
galeria sozinha na primeira abertura. Excluir perfil entra nesta frente, com spec própria (`2027-01-01-excluir-perfil-design.md`).

## 2. Caminhos avaliados

| Decisão | Opções | Escolha |
|---|---|---|
| Onde ficam os visuais | pasta no formato da pasta de perfis; arquivos `.vitral`; tudo no código | **pasta de perfis**: o app já sabe ler, a imagem abre direto na miniatura e não há formato novo. O `.vitral` obrigaria a extrair só para mostrar |
| Quando vira perfil | no clique; em "Usar este visual"; só ao aplicar | **em "Usar este visual"**: no clique, só olhar já deixaria perfis para excluir depois; só ao aplicar, não daria para testar nem editar antes pelo caminho de sempre |
| Imagens | geradas por código; banco de fotos livre; serviço de IA pago | **geradas por código**: são do projeto, sem licença de terceiros nem custo |
| Cores | escolhidas à mão; tiradas do papel | **à mão**: o contraste é conferido em teste, e valem também sem trocar o papel |

## 3. Os visuais

Nesta ordem na galeria. O destaque do Windows vale para o sistema; o outro, para a doca, o notch e as ilhas.

| | Aurora | Ônix | Rosácea | Neblina | Maré | Dunas |
|---|---|---|---|---|---|---|
| Id | `aurora` | `onix` | `rosacea` | `neblina` | `mare` | `dunas` |
| Linha de apoio | Escuro e colorido | Escuro e sóbrio | Escuro e muito colorido | Claro e sóbrio | Claro e colorido | Claro e quente |
| Modo (sistema e apps) | escuro | escuro | escuro | claro | claro | claro |
| Destaque do Windows | `#1E8C78` | `#5A5D66` | `#8A4BC8` | `#3F7480` | `#0E8C9E` | `#C2603F` |
| Tema | vidro escuro | preto sólido | vidro escuro | claro | claro | claro |
| Fundo (geral) | `#071A26` | do tema | `#1D0F38` | `#F3F7F7` | `#FFFFFF` | `#FFF6EA` |
| Transparência (geral) | 32 | do tema | 24 | 12 | 13 | 12 |
| Destaque (geral) | `#4FE3B4` | `#E8E8EC` | `#FFC04D` | `#235A66` | `#075F6E` | `#963C22` |
| Cantos (geral) | do tema | suaves | do tema | do tema | do tema | do tema |
| Notch: fundo | `#030A10` | do tema | `#0B0A10` | `#F3F7F7` | `#FFFFFF` | `#3A1C14` |
| Notch: destaque | geral | geral | geral | geral | geral | `#FFB48A` |
| Doca: formato | flutuante | flutuante | flutuante | corrida | flutuante | flutuante |
| Doca: ícones | médios | pequenos | grandes | médios | grandes | médios |
| Doca: cor dos ícones | originais | preto e branco | originais | originais | originais | originais |
| Notch: formato | encaixado | encaixado | ilha | sem orelhas | ilha | encaixado |
| Notch: tamanho | normal | compacto | normal | normal | grande | normal |
| Ilhas: disposição | separadas | sem fundo | separadas | barra única | separadas | separadas |
| Ilhas: distância | com respiro | com respiro | com respiro | encostadas | com respiro | com respiro |

**Papel:** a imagem geral, com ajuste "Preencher". Nunca por monitor: guardaria a identificação de uma tela.

**Ficam em "Não mexer":** transparência do Windows, destaque na barra e nos títulos, alinhamento, toda a barra de tarefas
(inclusive os ícones perto do relógio), Menu Iniciar, ampliação da doca, esconder a doca, cores do papel de parede. A doca
e a barra do topo, com a escolha das ilhas, também, menos no caso do §5.

Com a transparência do Windows desligada, o app já usa as mesmas cores sem vidro. Não muda.

## 4. Arquivos

- `src/Vitral.App/Visuais/<id>/perfil.json` e `papel/<hash>.jpg`, copiados para junto do programa. É o formato da pasta de
  perfis: `RepositorioPerfis` abre pelo id, e o nome com acento fica dentro do arquivo. Os nomes de pasta não têm acento,
  para não depender de como o instalador os grava.
- Uma lista no código diz a ordem e a linha de apoio. Um visual que não abre some da galeria e não derruba as outras; sem
  nenhum, ela avisa que os visuais não foram encontrados e que reinstalar resolve.
- Imagens em 3840×2400, JPG, uns 3 MB ao todo (instalador de hoje: uns 92 MB). O assunto fica no meio, porque o monitor em
  pé mostra só a faixa central.
- As imagens aprovadas são as de `artifacts/desenho/final` deste worktree, com o alto do Ônix escurecido depois (§7), feitas
  pelo gerador de `artifacts/desenho/gerador`: os dois entram no repositório no primeiro passo.
- O gerador fica em `tools/gerar-visuais/`, fora da solução e do instalador, só com o que o .NET já traz. A imagem que vale
  é a do repositório: o gerador serve para refazer ou ajustar.
- `THIRD-PARTY-NOTICES.md` não muda. O README diz que as imagens são do projeto.

## 5. Do visual ao perfil

"Usar este visual" faz, nesta ordem:

1. Com alteração não salva no perfil aberto, a pergunta de sempre (Salvar, Descartar, Cancelar). Cancelar não cria nada.
2. Monta o perfil: o do visual, sem o papel se a caixa "Trocar também o papel de parede" estiver desmarcada.
3. Se a caixa "Ligar também…" (§6) apareceu e está marcada, liga no perfil só o que está desligado. A barra do topo leva,
   por extenso, a escolha de ilhas guardada no computador; sem nenhuma guardada (desligar por um perfil a apaga), todas.
4. Nome: o do visual. Se já há perfil com esse nome (sem diferenciar maiúsculas), compara: **igual** ao que seria criado,
   abre esse; **diferente**, tenta "Maré 2", "Maré 3"…, com a mesma comparação em cada um. A comparação ignora o nome e a
   versão do Windows anotada ao salvar. Doca ou barra ligada no perfil e já ligada no computador, com as mesmas ilhas,
   também conta como igual: é o que sobra de um visual criado com "Ligar também…" e depois aplicado. Perfil ilegível (pasta com `perfil.json`) conta como nome usado: nunca se grava por cima.
5. Copia a imagem para a pasta do perfil e salva o `perfil.json` por último. Uma falha no meio não deixa perfil pela metade
   na lista, e o erro aparece como nos outros comandos.
6. Fecha a galeria e abre o perfil, com a mensagem "Perfil “Maré” criado. Teste por 20 s ou aplique quando quiser." ou, se
   já existia, "Você já tem o perfil “Maré”, sem mudanças: abri esse."

Testar ou aplicar salva o que está no editor. Um perfil que passou por isso sem edição precisa continuar "igual" ao visual; por isso o ajuste do papel e as ilhas vão
escritos por extenso no arquivo.

Durante a contagem de um teste, "Usar este visual" espera, com o aviso das outras ações: o que está ligado e na tela ainda
pode voltar. Daqui em diante é um perfil comum, sem ligação com o
visual: uma versão nova do Vitral não altera perfis já criados.

## 6. Tela

- **Entrada:** botão "Visuais prontos" na barra lateral, acima de "PERFIS", destacado enquanto a galeria está aberta.
- **Galeria:** ocupa o lugar do editor na mesma janela. Título, uma linha de explicação e seis cartões (três por linha; dois
  na janela estreita, com rolagem), cada um com miniatura, nome e linha de apoio. Com a galeria aberta, "Testar" e
  "Aplicar" não aparecem, e nenhum perfil fica destacado na lista.
- **Escolher:** clique ou setas selecionam, com contorno âmbar; duplo clique não faz nada a mais. Abre com o primeiro
  selecionado.
- **Rodapé,** sempre visível: as caixas e o botão "Usar este visual".
  - "Trocar também o papel de parede": marcada sempre que a galeria abre. Só com o Wallpaper Engine aberto, embaixo: "O
    Wallpaper Engine fica parado enquanto este perfil estiver em uso. Desmarque para manter o seu."
  - "Ligar também a doca e a barra do topo" (ou só a que falta): aparece apenas se alguma está desligada, marcada.
- **Sair sem escolher:** clicar em qualquer perfil da lista, inclusive no que já estava aberto, ou Esc. As alterações não
  salvas continuam no editor.
- **Miniatura:** a prévia que o app já desenha (`PreviaAparencia`), com a imagem, as cores e as formas do visual. Com a
  caixa do papel desmarcada, usa o papel atual. A prévia precisa mudar: hoje ela lê e
  desfoca a imagem na linha da tela, guarda uma só e desenha os ícones sempre coloridos (o Ônix pede preto e branco). Abrir a galeria não pode travar a janela: as imagens são lidas reduzidas e
  fora da linha da tela, e soltas ao sair.
- **Acabamento:** escala de letras e cantos da spec de 25/12; nome para leitor de tela nos cartões ("Maré, claro e
  colorido"), nas caixas e no botão.

Não mexer em `App.xaml.cs` além das ligações necessárias, nem na doca e na barra: a frente de estabilidade mexe neles.

## 7. Testes

**Os seis visuais, com os arquivos de verdade:** abrem; a imagem existe, com nome igual ao hash e pelo menos 3840×2400; os
campos do §3 batem e os de "Não mexer" estão nulos; não há papel por monitor; ao todo, até 5 MB.

**Contraste,** com o fundo da peça sobre o papel desfocado, no pior ponto da faixa de cada uma, em tela deitada e em pé,
com e sem a transparência do Windows:

| | Mínimo |
|---|---|
| Texto principal (doca, notch, ilha) | 7:1 |
| Destaque | 4,5:1 |
| Texto secundário | 4:1 |

A ilha do Ônix não tem fundo: mede-se sobre a imagem nítida, sem contar a sombra do texto, em 2560×1440, 1920×1080,
1440×810, 1920×1200, 3440×1440, 1440×2560 e 1080×1920. Por isso o alto da imagem é mais escuro.

O secundário dos claros mede 4,3 a 4,5. Ele é o texto do tema a 62%, regra do app inteiro, que esta frente não muda.
Na tela, o desfoque do Windows pode dar um tom diferente: a prova confirma.

**Regras:** criar; nome repetido igual e diferente, em sequência e com outra grafia; pasta ocupada por perfil ilegível; com
e sem papel; doca e barra ligadas ou não; falha na cópia; continuar "igual" depois de salvar pelo editor; cancelar com
alteração pendente; sair sem escolher mantém a edição.

**Na tela,** no Vitral de desenvolvimento e com o ok do Gustavo antes: galeria, cada visual em "Testar" e de volta, um
aplicado e desfeito, os dois monitores, o Wallpaper Engine parando e voltando, leitor de tela e teclado. Com cópia antes de
perfis, retratos e configuração, e o Vitral instalado reaberto em 'Doca teste' no fim.

## 8. Pronto

Build sem avisos, todos os testes passando (eram 1.284), revisão final e prova na tela. O branch
`claude/visuais-prontos-318823` fica pronto, sem juntar ao main nem publicar.

## 9. Decisões de quem implementa

Nomes de classes e comandos, quanto reduzir as imagens das miniaturas, e se a prévia desenha os textos nos cartões ou só as
formas, pelo que ficar melhor na tela.
