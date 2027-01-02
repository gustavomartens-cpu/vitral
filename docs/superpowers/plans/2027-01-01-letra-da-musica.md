# Letra da música: plano

**Spec:** `docs/superpowers/specs/2027-01-01-letra-da-musica-design.md`. Execução na própria sessão, testes primeiro.

**Regras:** letra inventada nos testes; nenhuma chamada de rede nos testes; não mexer em `App.xaml.cs`, captura de som nem
barrinhas (outra frente, `claude/brave-noyce-85be5c`).

**Arquivos**
- `src/Vitral.Core/Letra/LeitorLrc.cs`: `LinhaLetra(TimeSpan Inicio, string Texto)`, `LeitorLrc.Ler(string?)`.
- `src/Vitral.Core/Letra/MusicaCerta.cs`: `PedidoLetra(Titulo, Artista, Album, Segundos)`, `CandidatoLetra`, regras do §4.
- `src/Vitral.Core/Letra/BuscadorLrclib.cs`: HTTP; `BuscarAsync` devolve `ResultadoBusca(Linhas, Falhou, Esperar)`.
- `src/Vitral.Core/Letra/ServicoLetra.cs`: `IServicoLetra`, opção, × e memória; grava `letra.json`.
- `src/Vitral.Ui/Barra/LetraViewModel.cs`: quando pedir, qual linha, o despertador (`IDespertador`).
- `src/Vitral.App/Barra/JanelaNotch.Letra.cs`, `LetraDoApp.cs`; ligações em `ControleBarra`, `JanelaNotch`,
  `JanelaConfiguracoes`; `EstadoMidia.Album`.

- [ ] 1. Leitura do LRC: várias marcas numa linha, `offset`, etiquetas, marcas por palavra, vazia = pausa, lixo.
- [ ] 2. Música certa: títulos limpos, artista, duração, alfabeto não latino, letra além do fim.
- [ ] 3. Busca: `get` bom; 404 ou sem tempo → `search`; instrumental; 429 com `Retry-After`; 500; JSON quebrado; sem rede.
- [ ] 4. Serviço: desligada não pede; × não pede e sobrevive a reabrir; religar limpa; memória de 20; espera após falha.
- [ ] 5. ViewModel: só pede com o mouse em cima; linhas; pausa; avanço; troca; resposta atrasada da música anterior;
  tempo velho; navegador sem álbum; prévia; despertador parado com o mouse fora.
- [ ] 6. Notch e Configurações.
- [ ] 7. Build sem avisos, todos os testes, revisão final (opus), prova na tela, `docs/notas` e `ideias-pendentes.md`.

**Atenção na revisão:** música trocada com a busca em andamento; × durante a busca; notch refeito com o cartão aberto;
relógio do PC ajustado; letra com linha enorme.
