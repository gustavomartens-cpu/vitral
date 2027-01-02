using System.Net;
using System.Text;
using Vitral.Core.Letra;

namespace Vitral.Core.Tests;

/// Letra da música (spec de 01/01/2027). Toda letra, música e banda daqui é inventada.
[Collection(ArquivoPreso.Nome)]
public sealed class LetraTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-letra-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true); }

    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    private static readonly PedidoLetra Pedido = new("Janela", "Banda de Mentira", "Sétimo Andar", 200);

    // --- leitura do formato com tempo

    [Fact]
    public void Le_linhas_em_ordem_com_varias_marcas()
    {
        var l = LeitorLrc.Ler("[ar:Banda]\n[00:10.50] um\r\n[01:02.345][00:05]dois\n[00:20.00]\nsem marca\n[xx:10] lixo");
        Assert.Equal([new(S(5), "dois"), new(S(10.5), "um"), new(S(20), ""), new(S(62.345), "dois")], l);
    }

    [Fact]
    public void Offset_adianta_e_marcas_por_palavra_saem()
    {
        var l = LeitorLrc.Ler("[offset:+500]\n[00:10.00]<00:10.00>um <00:10.60>dois");
        Assert.Equal([new(S(9.5), "um dois")], l);
    }

    [Fact]
    public void Sem_letra_ou_so_lixo_da_vazio()
    {
        Assert.Empty(LeitorLrc.Ler(null));
        Assert.Empty(LeitorLrc.Ler("uma linha\noutra"));
        Assert.Empty(LeitorLrc.Ler("[00:10.00]\n[00:20.00]")); // só pausas
    }

    [Fact]
    public void Marca_com_numero_enorme_nao_derruba() =>
        Assert.Single(LeitorLrc.Ler("[99999999999999999999:00]x\n[00:01.00]y\n[offset:99999999999999999999]"));

    // --- música certa

    [Theory]
    [InlineData("Janela - 2011 Remaster", "janela")]
    [InlineData("Janela (Ao Vivo)", "janela")]
    [InlineData("Janela - Ao Vivo | Acústico", "janela")]
    [InlineData("Janela (feat. Fulano)", "janela")]
    [InlineData("Janela [Remastered 2009]", "janela")]
    [InlineData("Tema - Alive", "tema alive")]
    [InlineData("Tema (Inversion)", "tema inversion")]
    [InlineData("Água-Viva", "agua viva")]
    [InlineData("Viver Ao Vivo", "viver ao vivo")]
    public void Titulo_comparavel(string titulo, string esperado) => Assert.Equal(esperado, MusicaCerta.Chave(titulo));

    private static CandidatoLetra C(string titulo = "Janela", string artista = "Banda de Mentira", double duracao = 200,
        string? letra = "[00:10.00]um\n[00:20.00]dois", bool instrumental = false) => new(titulo, artista, duracao, instrumental, letra);

    [Fact]
    public void Escolhe_a_duracao_mais_proxima()
    {
        var certa = MusicaCerta.Escolher([C(duracao: 202.5), C(duracao: 199.5, letra: "[00:11.00]a\n[00:12.00]b"), C(duracao: 260)], Pedido);
        Assert.Equal(S(11), certa![0].Inicio);
    }

    [Fact]
    public void Recusa_o_que_nao_e_a_musica()
    {
        Assert.Null(MusicaCerta.Escolher([C(duracao: 204)], Pedido));
        Assert.Null(MusicaCerta.Escolher([C(titulo: "Janela Aberta")], Pedido));
        Assert.Null(MusicaCerta.Escolher([C(artista: "Outra Banda")], Pedido));
        Assert.Null(MusicaCerta.Escolher([C(artista: "Banda")], Pedido with { Artista = "Abanda" }));
        Assert.Null(MusicaCerta.Escolher([C(letra: "[00:10.00]um\n[03:30.00]passou do fim")], Pedido));
        Assert.Null(MusicaCerta.Escolher([C(letra: null), C(instrumental: true)], Pedido));
    }

    [Fact]
    public void Aceita_varios_artistas_e_alfabeto_nao_latino()
    {
        Assert.NotNull(MusicaCerta.Escolher([C(artista: "Banda de Mentira feat. Fulano")], Pedido));
        Assert.NotNull(MusicaCerta.Escolher([C()], Pedido with { Artista = "Banda de Mentira, Fulano" }));
        Assert.Null(MusicaCerta.Escolher([C("夜", "歌手")], Pedido with { Titulo = "朝", Artista = "歌手" }));
        Assert.NotNull(MusicaCerta.Escolher([C("夜", "歌手")], Pedido with { Titulo = "夜", Artista = "歌手" }));
        Assert.Null(MusicaCerta.Escolher([C("???", "!!!")], Pedido with { Titulo = "...", Artista = "!!!" })); // nada para comparar
    }

    [Fact]
    public void Titulo_com_emoji_cortado_nao_derruba() => Assert.Equal("janela", MusicaCerta.Chave("Janela \uD83D"));

    // --- busca

    private sealed class Servidor(Func<string, (HttpStatusCode Codigo, string Corpo)> responder) : HttpMessageHandler
    {
        public List<string> Pedidos { get; } = [];
        public string? Agente { get; private set; }
        public TimeSpan? Esperar { get; init; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            Pedidos.Add(r.RequestUri!.PathAndQuery);
            Agente = r.Headers.UserAgent.ToString();
            var (codigo, corpo) = responder(r.RequestUri.AbsolutePath);
            var resposta = new HttpResponseMessage(codigo) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
            if (Esperar is { } e) resposta.Headers.RetryAfter = new(e);
            return Task.FromResult(resposta);
        }
    }

    private static string Json(string letra = "\"[00:10.00]um\\n[00:20.00]dois\"", string instrumental = "false", string duracao = "200.1") =>
        $$"""{"id":1,"trackName":"Janela","artistName":"Banda de Mentira","duration":{{duracao}},"instrumental":{{instrumental}},"plainLyrics":"x","syncedLyrics":{{letra}}}""";

    private static BuscadorLrclib Buscador(Servidor s) => new(new HttpClient(s), "9.9.9");

    [Fact]
    public async Task Get_bom_basta_e_se_identifica()
    {
        var s = new Servidor(_ => (HttpStatusCode.OK, Json()));
        var r = await Buscador(s).BuscarAsync(Pedido, default);
        Assert.Equal(2, r.Linhas!.Count);
        Assert.Equal("/api/get?track_name=Janela&artist_name=Banda%20de%20Mentira&album_name=S%C3%A9timo%20Andar&duration=200", Assert.Single(s.Pedidos));
        Assert.Equal("Vitral/9.9.9 (https://github.com/gustavomartens-cpu/vitral)", s.Agente);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "{}")]
    [InlineData(HttpStatusCode.BadRequest, "recusado")]
    [InlineData(HttpStatusCode.OK, null)]
    public async Task Sem_tempo_no_get_procura_na_busca(HttpStatusCode codigo, string? corpo)
    {
        var s = new Servidor(p => p.EndsWith("/get") ? (codigo, corpo ?? Json("null")) : (HttpStatusCode.OK, $"[{Json("null")},{Json()}]"));
        var r = await Buscador(s).BuscarAsync(Pedido with { Titulo = "Janela - Ao Vivo" }, default);
        Assert.Equal(2, r.Linhas!.Count);
        Assert.Equal("/api/search?track_name=Janela&artist_name=Banda%20de%20Mentira", s.Pedidos[1]);
    }

    [Fact]
    public async Task Instrumental_nao_procura_mais()
    {
        var s = new Servidor(_ => (HttpStatusCode.OK, Json("null", "true")));
        var r = await Buscador(s).BuscarAsync(Pedido, default);
        Assert.Null(r.Linhas);
        Assert.False(r.Falhou);
        Assert.Single(s.Pedidos);
    }

    [Fact]
    public async Task Nada_encontrado_nao_e_falha()
    {
        var r = await Buscador(new(p => p.EndsWith("/get") ? (HttpStatusCode.NotFound, "{}") : (HttpStatusCode.OK, "[]"))).BuscarAsync(Pedido, default);
        Assert.Null(r.Linhas);
        Assert.False(r.Falhou);
    }

    [Fact]
    public async Task Limite_de_pedidos_devolve_a_espera()
    {
        var s = new Servidor(_ => (HttpStatusCode.TooManyRequests, "{}")) { Esperar = S(120) };
        var r = await Buscador(s).BuscarAsync(Pedido, default);
        Assert.True(r.Falhou);
        Assert.Equal(S(120), r.Esperar);
        Assert.Single(s.Pedidos);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("[]")]
    [InlineData("""{"trackName":5,"syncedLyrics":{}}""")]
    public async Task Resposta_estragada_e_falha_sem_excecao(string corpo) =>
        Assert.True((await Buscador(new(_ => (HttpStatusCode.OK, corpo))).BuscarAsync(Pedido, default)).Falhou);

    [Fact]
    public async Task Sem_rede_ou_erro_do_servidor_e_falha()
    {
        Assert.True((await Buscador(new(_ => throw new HttpRequestException())).BuscarAsync(Pedido, default)).Falhou);
        Assert.True((await Buscador(new(_ => throw new TaskCanceledException())).BuscarAsync(Pedido, default)).Falhou); // tempo esgotado
        Assert.True((await Buscador(new(_ => (HttpStatusCode.InternalServerError, ""))).BuscarAsync(Pedido, default)).Falhou);
    }

    // --- serviço

    private sealed class Busca : IBuscaLetra
    {
        public List<PedidoLetra> Pedidos { get; } = [];
        public ResultadoBusca Resposta { get; set; } = new([new(S(1), "um"), new(S(2), "dois")]);
        public TaskCompletionSource? Segurar { get; set; }
        public async Task<ResultadoBusca> BuscarAsync(PedidoLetra p, CancellationToken c)
        {
            lock (Pedidos) Pedidos.Add(p);
            if (Segurar is { } s) await s.Task;
            return Resposta;
        }
    }

    private DateTime _agora = new(2027, 1, 1, 12, 0, 0);
    private ServicoLetra Servico(Busca b) => new(_pasta, b, () => _agora);

    [Fact]
    public async Task Vem_desligada_e_desligada_nao_pede()
    {
        var b = new Busca();
        var s = Servico(b);
        Assert.False(s.Ligada);
        Assert.Null(await s.BuscarAsync(Pedido, default));
        Assert.Empty(b.Pedidos);
        s.Ligada = true;
        Assert.NotNull(await s.BuscarAsync(Pedido, default));
        Assert.True(Servico(b).Ligada); // guardada
    }

    [Fact]
    public async Task Guarda_na_memoria_as_ultimas_vinte()
    {
        var b = new Busca();
        var s = Servico(b);
        s.Ligada = true;
        for (int i = 0; i < 21; i++) await s.BuscarAsync(Pedido with { Titulo = "M" + i }, default);
        await s.BuscarAsync(Pedido with { Titulo = "M20" }, default);
        Assert.Equal(21, b.Pedidos.Count);
        await s.BuscarAsync(Pedido with { Titulo = "M0" }, default);
        Assert.Equal(22, b.Pedidos.Count);
        Assert.DoesNotContain("dois", string.Concat(Directory.GetFiles(_pasta).Select(File.ReadAllText))); // letra nunca vai ao disco
    }

    [Fact]
    public async Task Sem_letra_tambem_e_lembrado_mas_falha_espera()
    {
        var b = new Busca { Resposta = new(null) };
        var s = Servico(b);
        s.Ligada = true;
        await s.BuscarAsync(Pedido, default);
        await s.BuscarAsync(Pedido, default);
        Assert.Single(b.Pedidos);

        b.Resposta = new(null, Falhou: true);
        var outra = Pedido with { Titulo = "Outra" };
        await s.BuscarAsync(outra, default);
        await s.BuscarAsync(outra, default);
        Assert.Equal(2, b.Pedidos.Count);
        _agora = _agora.AddSeconds(61);
        b.Resposta = new(null, Falhou: true, Esperar: S(300));
        await s.BuscarAsync(outra, default);
        _agora = _agora.AddSeconds(200);
        await s.BuscarAsync(outra, default);
        Assert.Equal(3, b.Pedidos.Count);
    }

    [Fact]
    public async Task O_x_vale_para_a_musica_ate_religar()
    {
        var b = new Busca();
        var s = Servico(b);
        s.Ligada = true;
        int avisos = 0;
        s.Mudou += () => avisos++;
        s.Esconder(Pedido);
        Assert.Equal(1, avisos);
        var reaberto = Servico(b);
        Assert.Null(await reaberto.BuscarAsync(Pedido with { Album = "Outro", Segundos = 201 }, default));
        Assert.Empty(b.Pedidos);
        reaberto.Ligada = false;
        reaberto.Ligada = true;
        Assert.NotNull(await reaberto.BuscarAsync(Pedido, default));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("desligar")]
    public async Task Tirada_ou_desligada_durante_a_busca_nao_aparece(string como)
    {
        var b = new Busca { Segurar = new() };
        var s = Servico(b);
        s.Ligada = true;
        var busca = s.BuscarAsync(Pedido, default);
        if (como == "x") s.Esconder(Pedido); else s.Ligada = false;
        b.Segurar.SetResult();
        Assert.Null(await busca);
    }

    [Fact]
    public async Task Um_pedido_por_vez_e_a_cancelada_na_fila_nao_sai()
    {
        var b = new Busca { Segurar = new() };
        var s = Servico(b);
        s.Ligada = true;
        using var trocou = new CancellationTokenSource();
        var primeira = s.BuscarAsync(Pedido, default);
        var segunda = s.BuscarAsync(Pedido with { Titulo = "Pulada" }, trocou.Token);
        var terceira = s.BuscarAsync(Pedido with { Titulo = "Última" }, default);
        trocou.Cancel();
        Assert.Null(await segunda);
        b.Segurar.SetResult();
        Assert.NotNull(await primeira);
        Assert.NotNull(await terceira);
        Assert.Equal(["Janela", "Última"], b.Pedidos.Select(p => p.Titulo));
    }

    [Fact]
    public async Task Busca_cancelada_nao_conta_como_falha()
    {
        var b = new Busca { Segurar = new(), Resposta = new(null, Falhou: true) };
        var s = Servico(b);
        s.Ligada = true;
        using var trocou = new CancellationTokenSource();
        var busca = s.BuscarAsync(Pedido, trocou.Token);
        trocou.Cancel();
        b.Segurar.SetResult();
        Assert.Null(await busca);
        b.Resposta = new([new(S(1), "um"), new(S(2), "dois")]);
        Assert.NotNull(await s.BuscarAsync(Pedido with { Titulo = "Outra" }, default));
    }

    // ---- letra.json em uso por outro programa ----

    private string ArquivoLetra => Path.Combine(_pasta, ServicoLetra.Arquivo);
    private FileStream Prender(FileShare deixa = FileShare.None) => new(ArquivoLetra, FileMode.Open, FileAccess.Read, deixa);

    /// Ligada e com uma música tirada, como o usuário deixou da última vez.
    private string LigarETirar()
    {
        var s = Servico(new());
        s.Ligada = true;
        s.Esconder(Pedido);
        return File.ReadAllText(ArquivoLetra);
    }

    [Fact]
    public async Task Preso_ao_abrir_mexer_depois_nao_perde_as_tiradas()
    {
        string original = LigarETirar();
        ServicoLetra s;
        using (Prender())
        {
            s = Servico(new());
            Assert.Null(s.Escolha); // não se sabe: não é "desligada"
            Assert.Null(await s.BuscarAsync(Pedido with { Titulo = "Outra" }, default)); // e nada sai do PC
        }
        s.Ligada = true;
        Assert.Equal(original, File.ReadAllText(ArquivoLetra));
        Assert.Null(await s.BuscarAsync(Pedido, default));
        Assert.NotNull(await s.BuscarAsync(Pedido with { Titulo = "Outra" }, default)); // a escolha dele voltou a valer
    }

    [Fact]
    public async Task Solto_enquanto_a_mudanca_espera_nao_perde_as_tiradas()
    {
        string original = LigarETirar();
        var preso = Prender();
        var s = Servico(new());
        var solta = ArquivoPreso.SoltarDepois(preso);
        s.Ligada = true; // já era a escolha dele
        await solta;
        Assert.Equal(original, File.ReadAllText(ArquivoLetra));
    }

    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Read)] // deixa ler, não trocar
    public void Preso_recusa_a_mudanca_e_tudo_fica_como_estava(FileShare deixa)
    {
        string original = LigarETirar();
        var s = Servico(new());
        int avisos = 0;
        s.Mudou += () => avisos++;
        using (Prender(deixa))
        {
            Assert.ThrowsAny<IOException>(() => s.Ligada = false);
            Assert.ThrowsAny<IOException>(() => s.Esconder(Pedido with { Titulo = "Outra" }));
        }
        Assert.True(s.Ligada);
        Assert.Equal(0, avisos);
        Assert.Equal(original, File.ReadAllText(ArquivoLetra));
        s.Esconder(Pedido with { Titulo = "Outra" }); // solto, a mesma mudança vale
        Assert.Equal(1, avisos);
    }

    [Fact]
    public void Estragado_ganha_copia_antes_de_ser_trocado()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(ArquivoLetra, "{quebrado");
        Servico(new()).Ligada = true;
        Assert.Equal("{quebrado", File.ReadAllText(Assert.Single(Directory.GetFiles(_pasta), f => f != ArquivoLetra)));
    }

    [Fact]
    public void Arquivo_estragado_fica_desligada()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Path.Combine(_pasta, ServicoLetra.Arquivo), "{quebrado");
        Assert.False(Servico(new()).Ligada);
        File.WriteAllText(Path.Combine(_pasta, ServicoLetra.Arquivo), """{"ligada":true,"escondidas":null}""");
        Assert.True(Servico(new()).Ligada);
    }
}
