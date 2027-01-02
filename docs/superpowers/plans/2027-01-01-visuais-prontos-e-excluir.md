# Visuais prontos e excluir perfil: plano

**Objetivo:** uma galeria com seis visuais que viram perfis normais, e a exclusão de perfis pela Lixeira.

**Specs:** `docs/superpowers/specs/2027-01-01-visuais-prontos-design.md` e `2027-01-01-excluir-perfil-design.md`.

**Arquitetura:** as regras ficam em `Vitral.Core` e `Vitral.Ui`, com testes primeiro. Os visuais são uma pasta de perfis
levada com o app e lida pelo `RepositorioPerfis`. O App desenha, abre a Lixeira e liga as pontas.

**Como executar:** nesta sessão, tarefa a tarefa, com uma revisão final nova (opus).

## Limites

- `TreatWarningsAsErrors`; nada de pacote novo. Textos em português simples, como nas specs.
- Não mexer em `Doca/`, `Barra/`, `Iniciar/` nem nos logs; em `App.xaml.cs`, só as ligações.
- Testar e provar só com perfis criados para isso. Nada no Windows do Gustavo sem o ok dele.

## Atenção na revisão (cada item tem teste na tarefa dona)

1. Visual aplicado depois de "Ligar também…" continua igual: escolher de novo abre o mesmo, sem "Maré 2" (tarefa 2).
2. Pasta do perfil com nome diferente do que está no arquivo não conta como igual (tarefa 2).
3. Perfil que sumiu do disco por fora, com edição aberta: a volta da janela não pergunta nem perde a edição (tarefa 4).
4. Lixeira que falha depois de guardada a imagem em uso: nada some e não fica pasta sobrando (tarefa 3).
5. Monitor desligado cuja imagem só está no papel aplicado: o retrato também guarda cópia dela (tarefa 3).

## Tarefas

### 1. Os seis visuais e o gerador

Arquivos: `tools/gerar-visuais/{gerar-visuais.csproj,Arte.cs,Program.cs}`, `src/Vitral.App/Visuais/<id>/`,
`src/Vitral.App/Vitral.App.csproj` (cópia para a saída), `src/Vitral.Core/Perfis/VisuaisProntos.cs`,
`tests/Vitral.Core.Tests/VisuaisProntosTests.cs`, `README.md`.

Entrega: `record VisualPronto(string Id, string Apoio, Perfil Perfil, string Imagem)` e
`class VisuaisProntos(string pasta) { static IReadOnlyList<(string Id, string Apoio)> Catalogo; IReadOnlyList<VisualPronto> Ler(); }`.

- [x] Testes sobre `src/Vitral.App/Visuais`: seis na ordem do §3; cada campo do §3 por extenso; "Não mexer" nulos; sem
  `PorMonitor`; nome = hash; ≥ 3840×2400; soma ≤ 5 MB; visual que não abre sai da lista sem levar os outros.
- [x] Teste de contraste (§7): imagem decodificada, recorte "Preencher" nas sete telas, desfoque próprio do teste; mínimos
  7 / 4,5 / 4, com e sem transparência; Ônix sobre a imagem nítida.
- [x] `Ler()`, o gerador versionado e os arquivos gerados com `PerfilJson.Escrever`.

### 2. Do visual ao perfil (Core)

Em `VisuaisProntos.cs`: `static (string Nome, bool Novo) Criar(VisualPronto v, RepositorioPerfis destino, OpcoesVisual o)`,
`record OpcoesVisual(bool ComPapel, bool LigarBarra, bool LigarDoca, BarraTopoPerfil? BarraAtual, BarraBaixoPerfil? DocaAtual)`;
em `RepositorioPerfis`: `bool Existe(string nome)` (há `perfil.json`).

- [x] Testes do §5: cria com e sem papel; igual abre o mesmo, com outra grafia também; diferente vira "2", "3"; ilegível
  conta como usado; liga barra (ilhas por extenso) e doca; imagem que não copia não deixa perfil na lista.

### 3. Excluir (Core)

`RepositorioPerfis.Excluir(string nome, Action<string> lixeira, IReadOnlyCollection<string> emUso)`, `TemImagens(string nome)`,
`LimparSobras(IReadOnlyCollection<string> emUso)`; `ServicoVitral.EmUso(string perfil)`, `DocaAtual()`;
`ServicoPapel.Retratar/Restaurar` com a cópia no lugar do caminho que sumiu.

- [x] Testes do §5 da spec de excluir que são do Core, mais os itens 4 e 5 de "Atenção".
- [x] Ordem do `Excluir`: copiar as imagens em uso para `<pasta>.guardada\papel`; mandar a pasta; renomear a guardada para o
  nome da pasta. Falhou antes: apaga a guardada e repassa o erro.

### 4. Excluir (Ui)

`PrincipalViewModel.Exclusao.cs`: `ExcluirPerfilCommand(string? nome)` (nulo = selecionado), `Action<string> MandarParaLixeira`,
`RelerLista()`, `LimparSobras()`; `IDialogos.ConfirmarExclusao(string titulo, string texto)`.

- [x] Testes: cada frase condicional; ativo, em teste e contagem; recusa; vizinho de baixo, de cima e nenhum; edição em outro
  perfil intacta; Lixeira que falha; restaurar volta à lista; item 3 de "Atenção".

### 5. Galeria (Ui)

`GaleriaViewModel.cs` (`Cartoes`, `Selecionado`, `TrocarPapel`, `MotorAberto`, `TextoLigar`, `LigarTambem`), `CartaoVisual`, e
`PrincipalViewModel.Galeria.cs`: `Galeria` (nula = fechada), `GaleriaAberta`, `string PastaVisuais`, `AbrirGaleriaCommand`,
`FecharGaleriaCommand`, `UsarVisualCommand`. `Opcoes.ColunasDeVisuais(double)`: 3, ou 2 na janela estreita.

- [x] Testes: abrir e sair não muda nada; clicar num perfil fecha; cancelar na pendência; criar abre o perfil sem alterações;
  salvar pelo editor continua igual (os seis); teste em curso espera; caixas e textos; excluir não fecha a galeria.

### 6. App

`Lixeira.cs` (`IFileOperation`, cancelando o que não puder ser reciclado), `JanelaExcluir.xaml(.cs)`, `DialogosWpf.cs`,
`JanelaPrincipal.xaml(.cs)`, `Tema/Estilos.xaml` (`GradeVisuais`), `Conversores.cs`, `PreviaAparencia.cs`
(ícones em preto e branco; `EmSegundoPlano`, com a imagem presa só à própria prévia), `App.xaml.cs` (duas ligações).

- [x] `JanelaPrincipalXamlTests` cobre a janela nova, o botão, o menu e os nomes para leitor de tela.
- [x] A Lixeira de verdade com uma pasta criada para isso, e fotos da janela fora da tela (sem iniciar o `App`).

### 7. Fechamento

- [x] Build sem avisos, todos os testes, revisão final (opus) e correções. Prova na tela só com o ok do Gustavo.

### Prova na tela (01/01/2027)

Passou: criar, testar 20 s, aplicar, Desfazer, recusar o perfil em uso, excluir com a imagem na tela, restaurar da
Lixeira e aplicar de novo, teclado e nomes acessíveis. Com a imagem ainda na tela, o Windows pergunta sobre o arquivo
repetido ao restaurar. Em aberto: o app saiu sozinho uma vez (o Gustavo não o fechou), sem erro nos logs, e não se
repetiu nas mesmas condições; o barra.log passou a registrar cada abertura, o motivo da saída e o fim do processo.
Não provado: imagem de monitor desligado e leitor de tela com voz.
