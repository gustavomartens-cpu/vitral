using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vitral.Core.Aparencia;
using Vitral.Core.Papel;
using Vitral.Core.Perfis;

namespace Vitral.Core.Tests;

/// Os visuais prontos (spec de 01/01/2027), com os arquivos que vão no instalador.
public sealed class VisuaisProntosTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private readonly RepositorioPerfis _destino;

    public VisuaisProntosTests() => _destino = new RepositorioPerfis(Path.Combine(_pasta, "perfis"));

    public void Dispose() { if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true); }

    private static string PastaReal([CallerFilePath] string aqui = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "src", "Vitral.App", "Visuais"));

    private static readonly IReadOnlyList<VisualPronto> Todos = new VisuaisProntos(PastaReal()).Ler();
    private static VisualPronto V(string id) => Todos.Single(v => v.Id == id);

    public static TheoryData<string> Ids => [.. VisuaisProntos.Catalogo.Select(c => c.Id)];

    // ---- os arquivos ----

    [Fact]
    public void Sao_seis_nesta_ordem() => Assert.Equal(
        ["Aurora, escuro e colorido", "Ônix, escuro e sóbrio", "Rosácea, escuro e muito colorido", "Neblina, claro e sóbrio", "Maré, claro e colorido", "Dunas, claro e quente"],
        Todos.Select(v => $"{v.Perfil.Nome}, {char.ToLower(v.Apoio[0])}{v.Apoio[1..]}"));

    private static FormasPerfil F(FormatoDoca doca, TamanhoIcones icones, FormatoNotch notch, TamanhoNotch tamanho, DisposicaoIlhas ilhas,
        DistanciaIlhas distancia = DistanciaIlhas.ComRespiro, CorIconesDoca cor = CorIconesDoca.Originais) =>
        new(new(doca, icones, null, cor), new(notch, tamanho), new(ilhas, distancia));

    /// A tabela do §3. O que não está aqui fica nulo ("Não mexer"): a comparação é do perfil inteiro.
    private static readonly Dictionary<string, (Modo Modo, string Destaque, AparenciaPerfil Aparencia, FormasPerfil Formas)> Tabela = new()
    {
        ["aurora"] = (Modo.Escuro, "#1E8C78", new(TemaAparencia.VidroEscuro, new(null, "#071A26", 32, "#4FE3B4"), Notch: new(null, "#030A10")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Medio, FormatoNotch.Encaixado, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
        ["onix"] = (Modo.Escuro, "#5A5D66", new(TemaAparencia.PretoSolido, new(null, null, null, "#E8E8EC", CantosParte.Suaves)),
            F(FormatoDoca.Flutuante, TamanhoIcones.Pequeno, FormatoNotch.Encaixado, TamanhoNotch.Compacto, DisposicaoIlhas.SemFundo, cor: CorIconesDoca.PretoEBranco)),
        ["rosacea"] = (Modo.Escuro, "#8A4BC8", new(TemaAparencia.VidroEscuro, new(null, "#1D0F38", 24, "#FFC04D"), Notch: new(null, "#0B0A10")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Grande, FormatoNotch.Ilha, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
        ["neblina"] = (Modo.Claro, "#3F7480", new(TemaAparencia.Claro, new(null, "#F3F7F7", 12, "#235A66"), Notch: new(null, "#F3F7F7")),
            F(FormatoDoca.Corrida, TamanhoIcones.Medio, FormatoNotch.SemOrelhas, TamanhoNotch.Normal, DisposicaoIlhas.BarraUnica, DistanciaIlhas.Encostadas)),
        ["mare"] = (Modo.Claro, "#0E8C9E", new(TemaAparencia.Claro, new(null, "#FFFFFF", 13, "#075F6E"), Notch: new(null, "#FFFFFF")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Grande, FormatoNotch.Ilha, TamanhoNotch.Grande, DisposicaoIlhas.Separadas)),
        ["dunas"] = (Modo.Claro, "#C2603F", new(TemaAparencia.Claro, new(null, "#FFF6EA", 12, "#963C22"), Notch: new(null, "#3A1C14", null, "#FFB48A")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Medio, FormatoNotch.Encaixado, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
    };

    [Theory, MemberData(nameof(Ids))]
    public void O_perfil_e_o_da_tabela(string id)
    {
        var p = V(id).Perfil;
        var t = Tabela[id];
        var esperado = new Perfil(PerfilJson.EsquemaSuportado, p.Nome, null, new(t.Modo, t.Modo, t.Destaque, null, null, null, null, null),
            Aparencia: t.Aparencia, Formas: t.Formas, Papel: new PapelPerfil(p.Papel!.Imagem, null, AjustePapel.Preencher));
        Assert.Equal(PerfilJson.Escrever(esperado), PerfilJson.Escrever(p));
    }

    [Theory, MemberData(nameof(Ids))]
    public void A_imagem_e_a_do_nome_e_grande_o_bastante(string id)
    {
        var v = V(id);
        Assert.Equal(Path.GetFileName(v.Imagem), ArquivoImagem.Hash(File.ReadAllBytes(v.Imagem)) + ".jpg");
        using var s = File.OpenRead(v.Imagem);
        var q = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        Assert.True(q.PixelWidth >= 3840 && q.PixelHeight >= 2400);
    }

    [Fact]
    public void Nada_sobra_na_pasta_e_ela_e_leve()
    {
        var arquivos = Directory.GetFiles(PastaReal(), "*", SearchOption.AllDirectories);
        Assert.Equal(12, arquivos.Length); // um perfil e uma imagem por visual
        Assert.True(arquivos.Sum(a => new FileInfo(a).Length) <= 5 * 1024 * 1024);
    }

    [Fact]
    public void Um_visual_que_nao_abre_nao_leva_os_outros()
    {
        string copia = Path.Combine(_pasta, "visuais");
        foreach (var a in Directory.GetFiles(PastaReal(), "*", SearchOption.AllDirectories))
        {
            string d = Path.Combine(copia, Path.GetRelativePath(PastaReal(), a));
            Directory.CreateDirectory(Path.GetDirectoryName(d)!);
            File.Copy(a, d);
        }
        File.WriteAllText(Path.Combine(copia, "onix", "perfil.json"), "{");
        File.Delete(Directory.GetFiles(Path.Combine(copia, "mare", "papel"))[0]);
        Assert.Equal(["aurora", "rosacea", "neblina", "dunas"], new VisuaisProntos(copia).Ler().Select(v => v.Id));
        Assert.Empty(new VisuaisProntos(Path.Combine(_pasta, "nenhuma")).Ler());
    }

    // ---- contraste (§7) ----

    private static readonly (int L, int A)[] Telas = [(2560, 1440), (1920, 1080), (1440, 810), (1920, 1200), (3440, 1440), (1440, 2560), (1080, 1920)];

    [Theory, MemberData(nameof(Ids))]
    public void O_texto_se_le_em_qualquer_tela(string id)
    {
        var v = V(id);
        var falhas = new List<string>();
        foreach (bool transparencia in new[] { true, false })
        {
            var cores = ResolverAparencia.Resolver(v.Perfil.Aparencia, new VisualWindows(v.Perfil.Nativo!.ModoSistema == Modo.Escuro, v.Perfil.Nativo.CorDestaque!, transparencia));
            Assert.Equal(255, cores.Notch.Fundo.A); // opaco: o papel não aparece atrás
            Conferir("notch", cores.Notch, cores.Notch.Fundo);
            bool semFundo = v.Perfil.Formas!.Ilhas!.Disposicao == DisposicaoIlhas.SemFundo;
            foreach (var (l, a) in Telas)
            {
                var fosco = new Recorte(v.Imagem, l, a, 0.25).Desfocado(5); // o vidro: desvio de 20 px na tela
                if (semFundo) // nítido, só onde a ilha da direita fica
                    foreach (var q in new Recorte(v.Imagem, l, a, 1).Faixa(6, 40, l - 420, l - 12)) Conferir($"ilha em {l}×{a}", cores.Ilhas, q);
                else
                    foreach (var q in fosco.Faixa(1, 11)) Conferir($"ilha em {l}×{a}", cores.Ilhas, Sobre(cores.Ilhas.Fundo, q));
                foreach (var q in fosco.Faixa(a / 4 - 16, a / 4)) Conferir($"doca em {l}×{a}", cores.Doca, Sobre(cores.Doca.Fundo, q));
            }
        }
        Assert.True(falhas.Count == 0, string.Join("\n", falhas.Distinct().Take(10)));

        void Conferir(string onde, ValoresParte p, CorArgb fundo)
        {
            void Um(string nome, CorArgb cor, double minimo)
            {
                if (ValoresParte.Contraste(Sobre(cor, fundo), fundo) < minimo) falhas.Add($"{onde}: {nome} abaixo de {minimo}");
            }
            Um("texto", p.Texto, 7);
            Um("destaque", p.Destaque, 4.5);
            Um("texto secundário", p.TextoSecundario, 4);
        }
    }

    private static CorArgb Sobre(CorArgb c, CorArgb fundo)
    {
        byte M(byte f, byte q) => (byte)Math.Round(f * (c.A / 255.0) + q * (1 - c.A / 255.0));
        return new(255, M(c.R, fundo.R), M(c.G, fundo.G), M(c.B, fundo.B));
    }

    /// A imagem como o "Preencher" a mostra numa tela, na escala dada.
    private sealed class Recorte
    {
        private readonly int _l, _a;
        private readonly byte[] _px;

        private Recorte(int l, int a, byte[] px) => (_l, _a, _px) = (l, a, px);

        public Recorte(string arquivo, int largura, int altura, double escala)
        {
            (_l, _a) = ((int)(largura * escala), (int)(altura * escala));
            double k = Math.Max(_l / 3840.0, _a / 2400.0);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            img.DecodePixelWidth = (int)Math.Ceiling(3840 * k);
            img.DecodePixelHeight = (int)Math.Ceiling(2400 * k);
            img.UriSource = new Uri(arquivo);
            img.EndInit();
            var bgra = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
            _px = new byte[_l * _a * 4];
            bgra.CopyPixels(new Int32Rect((img.PixelWidth - _l) / 2, (img.PixelHeight - _a) / 2, _l, _a), _px, _l * 4, 0);
        }

        public IEnumerable<CorArgb> Faixa(int y0, int y1, int x0 = 0, int? x1 = null)
        {
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < (x1 ?? _l); x++)
                {
                    int o = (y * _l + x) * 4;
                    yield return new(255, _px[o + 2], _px[o + 1], _px[o]);
                }
        }

        /// Três médias seguidas em cada direção: fica muito perto do desfoque gaussiano.
        public Recorte Desfocado(int raio)
        {
            var px = (byte[])_px.Clone();
            for (int vez = 0; vez < 3; vez++)
            {
                px = Media(px, _a, _l, _l * 4, 4, raio);
                px = Media(px, _l, _a, 4, _l * 4, raio);
            }
            return new(_l, _a, px);
        }

        private static byte[] Media(byte[] de, int linhas, int n, int passoLinha, int passo, int raio)
        {
            var para = new byte[de.Length];
            for (int l = 0; l < linhas; l++)
                for (int c = 0; c < 3; c++)
                {
                    int b = l * passoLinha + c, soma = 0;
                    int Em(int i) => de[b + Math.Clamp(i, 0, n - 1) * passo];
                    for (int i = -raio; i <= raio; i++) soma += Em(i);
                    for (int i = 0; i < n; i++)
                    {
                        para[b + i * passo] = (byte)(soma / (2 * raio + 1));
                        soma += Em(i + raio + 1) - Em(i - raio);
                    }
                }
            return para;
        }
    }

    // ---- do visual ao perfil (§5) ----

    private static readonly OpcoesVisual ComTudoLigado = new(ComPapel: true, LigarBarra: false, LigarDoca: false, new(true, IlhasBarra.Todas), new(true));

    private static string SemNome(Perfil p) => PerfilJson.Escrever(p with { Nome = "x", BuildTestada = null });

    [Theory, MemberData(nameof(Ids))]
    public void Vira_um_perfil_normal_com_a_imagem_na_pasta_dele(string id)
    {
        var v = V(id);
        Assert.Equal((v.Perfil.Nome, true), VisuaisProntos.Criar(v, _destino, ComTudoLigado));
        Assert.Equal([v.Perfil.Nome], _destino.Nomes());
        var p = _destino.Carregar(v.Perfil.Nome);
        Assert.Equal(SemNome(v.Perfil), SemNome(p));
        Assert.Equal(File.ReadAllBytes(v.Imagem), File.ReadAllBytes(_destino.CaminhoDaImagem(p.Nome, p.Papel!.Imagem!)!));
    }

    [Fact]
    public void Sem_trocar_o_papel_nao_leva_imagem()
    {
        VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado with { ComPapel = false });
        Assert.Null(_destino.Carregar("Maré").Papel);
        Assert.False(Directory.Exists(Path.Combine(_destino.Pasta, "Maré", "papel")));
    }

    [Fact]
    public void Repetido_sem_mudancas_abre_o_mesmo()
    {
        VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado);
        _destino.Salvar(_destino.Carregar("Maré") with { BuildTestada = "10.0.1" }); // anotada ao salvar pelo editor
        Assert.Equal(("Maré", false), VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado));
        Assert.Single(_destino.Nomes());
    }

    [Fact]
    public void Repetido_com_outra_grafia_abre_o_mesmo_com_o_nome_dele()
    {
        VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado);
        _destino.Salvar(_destino.Carregar("Maré") with { Nome = "MARÉ" });
        Assert.Equal(("MARÉ", false), VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado));
    }

    [Fact]
    public void Mudado_nunca_e_sobrescrito()
    {
        VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado);
        _destino.Salvar(_destino.Carregar("Maré") with { Formas = null });
        string antes = File.ReadAllText(Path.Combine(_destino.Pasta, "Maré", "perfil.json"));
        Assert.Equal(("Maré 2", true), VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado));
        Assert.Equal(("Maré 2", false), VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado));
        Assert.Equal(("Maré 3", true), VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado with { ComPapel = false }));
        Assert.Equal(antes, File.ReadAllText(Path.Combine(_destino.Pasta, "Maré", "perfil.json")));
    }

    [Fact]
    public void Ilegivel_conta_como_nome_usado()
    {
        string arquivo = Path.Combine(_destino.Pasta, "Dunas", "perfil.json");
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        File.WriteAllText(arquivo, "{");
        Assert.Equal(("Dunas 2", true), VisuaisProntos.Criar(V("dunas"), _destino, ComTudoLigado));
        Assert.Equal("{", File.ReadAllText(arquivo));
    }

    /// A pasta foi renomeada à mão: o perfil de dentro é outro, e abrir "Dunas" não acharia nada na lista.
    [Fact]
    public void Pasta_com_outro_nome_dentro_nao_e_a_mesma()
    {
        VisuaisProntos.Criar(V("dunas"), _destino, ComTudoLigado);
        string arquivo = Path.Combine(_destino.Pasta, "Dunas", "perfil.json");
        File.WriteAllText(arquivo, PerfilJson.Escrever(_destino.Carregar("Dunas") with { Nome = "Outro" }));
        Assert.Equal(("Dunas 2", true), VisuaisProntos.Criar(V("dunas"), _destino, ComTudoLigado));
    }

    [Fact]
    public void Pasta_sem_perfil_e_aproveitada()
    {
        Directory.CreateDirectory(Path.Combine(_destino.Pasta, "Aurora", "papel"));
        Assert.Equal(("Aurora", true), VisuaisProntos.Criar(V("aurora"), _destino, ComTudoLigado));
    }

    [Fact]
    public void Liga_so_o_que_foi_pedido_com_as_ilhas_por_extenso()
    {
        var desligadas = new OpcoesVisual(true, LigarBarra: true, LigarDoca: true, BarraTopoPerfil.Desligada, BarraBaixoPerfil.Desligada);
        VisuaisProntos.Criar(V("aurora"), _destino, desligadas);
        var p = _destino.Carregar("Aurora");
        Assert.Equal(new BarraTopoPerfil(true, IlhasBarra.Todas), p.BarraTopo);
        Assert.Equal(new BarraBaixoPerfil(true), p.BarraBaixo);

        var ilhas = new IlhasBarra(Midia: false);
        VisuaisProntos.Criar(V("mare"), _destino, new(true, LigarBarra: true, LigarDoca: false, new(false, ilhas), new(true)));
        Assert.Equal(new BarraTopoPerfil(true, ilhas), _destino.Carregar("Maré").BarraTopo);
        Assert.Null(_destino.Carregar("Maré").BarraBaixo);
    }

    [Fact]
    public void Criado_ligando_a_doca_e_a_barra_continua_igual_depois_de_aplicado()
    {
        VisuaisProntos.Criar(V("aurora"), _destino, new(true, true, true, BarraTopoPerfil.Desligada, null));
        // Aplicado: agora as duas estão ligadas, e a galeria não pede mais para ligá-las.
        Assert.Equal(("Aurora", false), VisuaisProntos.Criar(V("aurora"), _destino, ComTudoLigado));
        // Com outras ilhas no computador, o perfil mudaria algo que o visual não muda.
        Assert.Equal(("Aurora 2", true), VisuaisProntos.Criar(V("aurora"), _destino, ComTudoLigado with { BarraAtual = new(true, new IlhasBarra(Midia: false)) }));
    }

    [Fact]
    public void Falha_na_copia_nao_deixa_perfil_na_lista()
    {
        var quebrado = V("mare") with { Imagem = Path.Combine(_pasta, "sumiu.jpg") };
        Assert.ThrowsAny<IOException>(() => VisuaisProntos.Criar(quebrado, _destino, ComTudoLigado));
        Assert.Empty(_destino.Nomes());
        Assert.False(_destino.Existe("Maré"));
    }

    /// A imagem foi, o perfil.json não: nada na lista, e a limpeza da abertura tira a imagem.
    [Fact]
    public void Falha_ao_gravar_o_perfil_nao_deixa_perfil_nem_sobra()
    {
        string trava = Path.Combine(_destino.Pasta, "Maré", "perfil.json.tmp");
        Directory.CreateDirectory(trava);
        Assert.ThrowsAny<Exception>(() => VisuaisProntos.Criar(V("mare"), _destino, ComTudoLigado));
        Assert.Empty(_destino.Nomes());
        Assert.Single(Directory.GetFiles(Path.Combine(_destino.Pasta, "Maré", "papel")));
        Directory.Delete(trava);
        _destino.LimparSobras([]);
        Assert.Empty(Directory.GetDirectories(_destino.Pasta));
    }
}
