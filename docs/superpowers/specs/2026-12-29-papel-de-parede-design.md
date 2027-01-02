# Papel de parede por perfil

Data: 29/12/2026. Aprovado pelo Gustavo em 29/12/2026, com o caminho A (parar e retomar o Wallpaper Engine).

## 1. Objetivo

Cada perfil pode trazer o seu papel de parede (um para todos os monitores ou um por monitor), e a doca, o notch e as
ilhas podem tirar as cores dele. Entra em "Testar (20 s)", "Desfazer" e "Voltar ao Windows original".

**Fora:** papel animado, tela de bloqueio, troca automática de perfil, pasta que vai trocando de imagem (segunda etapa).

**Não pode acontecer:** perder o papel anterior; dizer que voltou quando não voltou; mexer na configuração do
Wallpaper Engine.

## 2. Caminhos avaliados

| Caminho | Troca | Decisão |
|---|---|---|
| A. Parar e retomar o Wallpaper Engine (`-control stop` / `play`) | não mexe nas escolhas dele | escolhido |
| B. Só avisar que o papel está coberto | simples, sem efeito visível para quem usa | descartado |
| C. Fechar o papel animado e reabrir | altera a configuração dele | descartado |

## 3. Provas na tela (29/12/2026, Windows 11 build 26200, dois monitores)

- `stop` tira as janelas do Wallpaper Engine de dentro do `Progman`, e o papel do Windows aparece; `play` as recria. O
  `config.json` dele não muda.
- Ao abrir e ao retomar, o Wallpaper Engine grava uma foto do papel dele como papel do Windows, com nome novo a cada vez
  (`WallpaperEngineOverride_random*.jpg`), e apaga a anterior. Guardar só o caminho não basta.
- Imagem por monitor, cor sólida e slides voltam pelo `IDesktopWallpaper`. O `BackgroundType` do registro **não** muda
  quando a troca é pela interface: slides se reconhecem pelo `GetStatus` (2) e cor sólida pelo caminho vazio.
- O modo de ajuste é um só para todos os monitores.
- Gravar a imagem de um monitor desfaz o "Estender" (vira "Preencher"): o ajuste vai depois das imagens, e "Estender" usa
  uma gravação só para todos.
- A troca entre imagem, cor e slides leva uns 0,4 s para valer: o Vitral espera, para o retrato seguinte não ler o antigo.
- Reaplicar no login não cria retrato: senão "Desfazer" devolveria o que já está na tela.
- "Desfazer" e "Voltar ao original" deixam o Vitral sem perfil ativo: senão o login seguinte aplicaria o perfil de novo.
- Uma parada do Wallpaper Engine pedida sem esperar (login) pode chegar depois de um pedido de retomar: quem retoma espera
  por ela antes.
- A linha de comando não muda o papel e avisa disso.
- Não provado na tela: Spotlight, monitor desligado e religado, e o login de verdade.

## 4. Modelo

- `Perfil.Papel` (`PapelPerfil?`, nulo = não mexer): `Imagem` (geral), `PorMonitor` (id do monitor, imagem, se era o
  principal) e `Ajuste`. As imagens são nomes de arquivo, nunca caminhos.
- `AparenciaPerfil.CoresDoPapel` (nulo = não usar, `Destaque`, `DestaqueEFundo`).
- O esquema do perfil continua 4: versões antigas ignoram os campos novos.

**Escolha da imagem de um monitor:** o id exato; depois uma entrada do mesmo modelo cujo monitor não está ligado (troca
de porta); depois, para o principal, a entrada marcada como principal cujo monitor não está ligado (outro computador);
depois a imagem geral; senão, não mexe.

## 5. Onde ficam as imagens

- Do perfil: `perfis\<perfil>\papel\<hash>.<ext>` (jpg, png ou bmp, até 60 MB). Copiadas ao escolher; as sem uso saem
  ao salvar.
- Do retrato: `retratos\imagens\<hash>.<ext>`, copiadas só quando a mudança mexe no papel; saem quando nenhum retrato as
  cita e não estão na tela.
- Pacote `.vitral`: leva `perfis/<perfil>/papel/<hash>.<ext>`. Ao importar, confere nome, tamanho, tipo e hash antes de
  gravar qualquer coisa.

## 6. Aplicar e voltar

1. Retrato (com o papel, se o perfil mexe nele ou se o Wallpaper Engine será retomado).
2. Registro; depois o papel; depois a aparência, que já lê as cores da imagem nova.
3. Papel: ajuste, imagens, e só então para o Wallpaper Engine (sem piscar a imagem antiga).

Perfil em "Não mexer" retoma o Wallpaper Engine se foi o Vitral que o parou ou se, antes do perfil, o papel do Windows era
a foto dele (`WallpaperEngineOverride*`), mesmo com ele já parado (regra de 01/01/2027, aprovada pelo Gustavo). Fechado, não
é aberto. Quem o parou de propósito o verá voltar. Com imagem própria na tela antes do perfil, ele continua parado. Nesse
caso e no de quem não usa o Wallpaper Engine, a imagem do perfil fica em "Não mexer", e Desfazer traz a anterior.

| Antes era | Ao voltar |
|---|---|
| Imagem única ou por monitor | o arquivo original, se ainda é o mesmo; senão a cópia |
| Cor sólida | a cor |
| Slides | as mesmas imagens ou pasta, intervalo e ordem; a foto do momento pode ser outra |
| Windows Spotlight | a última imagem, com aviso e a oferta de abrir a tela do Windows (não há forma oficial de religar) |
| Wallpaper Engine desenhando, ou parado com a foto dele na tela | retoma |

**Windows original:** o papel entra no `original.json` na primeira vez que o Vitral vai trocá-lo. Se ele nunca trocou,
"Voltar ao original" não mexe no papel.

**No login:** o Wallpaper Engine abre depois do Vitral e cobre o perfil. Por 3 minutos, o Vitral confere a cada 3 s: para
o que estiver desenhando e repõe a imagem se ela virou uma foto do Wallpaper Engine. Depois disso, reabri-lo à mão vale.

**Monitor ligado depois:** o monitor que aparece recebe a imagem dele; os outros não são tocados.

Falha no papel não interrompe o resto do perfil: vira "Em parte".

## 7. Cores

- A imagem do monitor principal, reduzida a 128×72, vira dois matizes em OKLCH: o que cobre mais área (fundo) e o mais
  vivo (destaque).
- Fundo: escuro ou claro conforme o tema. Notch um degrau mais escuro. Destaque: contraste de pelo menos 4,5:1 com o
  fundo final. Imagem quase sem cor: destaque do tema.
- Ordem: cor escolhida à mão (parte, depois geral), papel, tema.
- Acompanha a imagem quando ela muda, também com o papel em "Não mexer". A cor de destaque do Windows não muda.

## 8. Tela

- Aba "Papel de parede", a segunda: modo, monitores desenhados na posição real, botões "Escolher imagem…", "Usar a que
  está na tela" e "Não mexer neste monitor", ajuste (os cinco do desenho e "Estender", o que o Gustavo usa hoje), e o aviso do Wallpaper Engine quando ele está aberto.
- Aba Aparência: cartão "Cores do papel de parede", e a prévia sobre a imagem do perfil.

## 9. Testes

Core e Ui: escolha da imagem, aplicar/voltar com um Windows falso (cada linha da tabela), motor falso, original, cópias e
limpeza, pacote (inclusive nome malicioso, hash errado e imagem ausente), cores e contraste, editor. Na tela, com o
Gustavo: aplicar, Testar, Desfazer, Voltar ao original, dois monitores.
