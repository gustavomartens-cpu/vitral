using Vitral.Core.Configuracao;
using Vitral.Core.Registro;
using Vitral.Core.Retratos;

namespace Vitral.Core.Tests;

public sealed class ConfigTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private string Arquivo => Path.Combine(_pasta, "config.json");

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    [Fact]
    public void Ler_sem_arquivo_devolve_padrao()
    {
        Assert.Equal(ConfigApp.Padrao, new ServicoConfig(Arquivo).Ler());
    }

    [Fact]
    public void Atualizar_de_varias_threads_nao_perde_nada()
    {
        // O modo avião grava o config fora da thread da interface (revisão dos controles, I4).
        var servico = new ServicoConfig(Arquivo);
        Parallel.For(0, 40, i => new ServicoConfig(Arquivo).Atualizar(c =>
            c with { RadiosAntesDoAviao = new Dictionary<string, bool>(c.RadiosAntesDoAviao ?? new Dictionary<string, bool>()) { [$"r{i}"] = true } }));
        Assert.Equal(40, servico.Ler().RadiosAntesDoAviao!.Count);
    }

    [Fact]
    public void Gravar_e_ler_preserva_tudo()
    {
        var servico = new ServicoConfig(Arquivo);
        var c = new ConfigApp("Vidro escuro", false, new TesteEmAndamento("Vermelho", "20261024-205240586-000.json"));
        servico.Gravar(c);
        Assert.Equal(c, servico.Ler());
    }

    [Fact]
    public void Arquivo_corrompido_devolve_padrao()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Arquivo, "{lixo");
        Assert.Equal(ConfigApp.Padrao, new ServicoConfig(Arquivo).Ler());
    }

    // ---- arquivo em uso por outro programa (antivírus, backup, editor) ----

    private static readonly ConfigApp DeVerdade = new("Ônix", false, null, IconesVisiveis: ["relogio"]);

    /// O config.json com o que o usuário escolheu, gravado por fora do serviço do teste.
    private string GravarDeVerdade()
    {
        new ServicoConfig(Arquivo).Gravar(DeVerdade);
        return File.ReadAllText(Arquivo);
    }

    private FileStream Prender() => new(Arquivo, FileMode.Open, FileAccess.Read, FileShare.None);

    private static Task SoltarDepois(FileStream preso) => Task.Run(async () => { await Task.Delay(150); preso.Dispose(); });

    [Fact]
    public void Preso_na_leitura_e_solto_antes_da_gravacao_nao_vira_o_padrao()
    {
        string original = GravarDeVerdade();
        var preso = Prender();
        try
        {
            Record.Exception(() => new ServicoConfig(Arquivo).Atualizar(c => { preso.Dispose(); return c with { Renomeando = new("a", "b") }; }));
        }
        finally { preso.Dispose(); }
        Assert.Equal(original, File.ReadAllText(Arquivo));
    }

    [Fact]
    public void Preso_o_tempo_todo_abre_com_o_padrao_e_recusa_a_mudanca_sem_demorar()
    {
        string original = GravarDeVerdade();
        var servico = new ServicoConfig(Arquivo);
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        using (Prender())
        {
            Assert.Equal(ConfigApp.Padrao, servico.Ler());
            Assert.ThrowsAny<IOException>(() => servico.Atualizar(c => c with { PerfilAtivo = "x" }));
        }
        Assert.InRange(relogio.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(3));
        Assert.Equal(original, File.ReadAllText(Arquivo));
        Assert.Equal("Ônix", servico.Ler().PerfilAtivo); // solto, volta a ler o de verdade
    }

    [Fact]
    public async Task Solto_no_meio_das_tentativas_le_e_muda_o_de_verdade()
    {
        GravarDeVerdade();
        var solta = SoltarDepois(Prender());
        new ServicoConfig(Arquivo).Atualizar(c => c with { IniciarComWindows = true });
        await solta;
        var lido = new ServicoConfig(Arquivo).Ler();
        Assert.True(lido.IniciarComWindows);
        Assert.Equal("Ônix", lido.PerfilAtivo);
    }

    [Fact]
    public async Task Ler_tambem_espera_o_arquivo_ser_solto()
    {
        GravarDeVerdade();
        var solta = SoltarDepois(Prender());
        Assert.Equal("Ônix", new ServicoConfig(Arquivo).Ler().PerfilAtivo);
        await solta;
    }

    [Fact]
    public void Preso_depois_de_ja_ter_lido_continua_com_o_que_leu()
    {
        GravarDeVerdade();
        var servico = new ServicoConfig(Arquivo);
        servico.Ler();
        using (Prender()) Assert.Equal("Ônix", servico.Ler().PerfilAtivo);
    }

    [Fact]
    public void Destino_preso_so_na_gravacao_deixa_o_arquivo_intacto()
    {
        string original = GravarDeVerdade();
        var servico = new ServicoConfig(Arquivo);
        FileStream? preso = null;
        try { Assert.ThrowsAny<IOException>(() => servico.Atualizar(c => { preso = Prender(); return c with { PerfilAtivo = "x" }; })); }
        finally { preso?.Dispose(); }
        Assert.Equal(original, File.ReadAllText(Arquivo));
        Assert.Equal([Arquivo], Directory.GetFiles(_pasta)); // sem sobra do temporário
        Assert.Equal("Ônix", servico.Ler().PerfilAtivo); // o que não foi gravado não vale
    }

    [Fact]
    public async Task Destino_solto_no_meio_das_tentativas_grava()
    {
        GravarDeVerdade();
        var solta = Task.CompletedTask;
        new ServicoConfig(Arquivo).Atualizar(c => { solta = SoltarDepois(Prender()); return c with { PerfilAtivo = "x" }; });
        await solta;
        Assert.Equal("x", new ServicoConfig(Arquivo).Ler().PerfilAtivo);
    }

    [Fact]
    public void Sem_permissao_de_gravar_tambem_e_erro_de_arquivo()
    {
        string original = GravarDeVerdade();
        File.SetAttributes(Arquivo, FileAttributes.ReadOnly);
        try { Assert.ThrowsAny<IOException>(() => new ServicoConfig(Arquivo).Atualizar(c => c with { PerfilAtivo = "x" })); }
        finally { File.SetAttributes(Arquivo, FileAttributes.Normal); }
        Assert.Equal(original, File.ReadAllText(Arquivo));
    }

    [Fact]
    public void Corrompido_ganha_copia_antes_da_primeira_gravacao()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Arquivo, "{lixo");
        var servico = new ServicoConfig(Arquivo);
        servico.Ler();
        Assert.Equal([Arquivo], Directory.GetFiles(_pasta)); // só ler não cria nada

        servico.Atualizar(c => c with { PerfilAtivo = "x" });
        servico.Atualizar(c => c with { PerfilAtivo = "y" });

        Assert.Equal("y", servico.Ler().PerfilAtivo);
        string copia = Assert.Single(Directory.GetFiles(_pasta), f => f != Arquivo);
        Assert.Equal("{lixo", File.ReadAllText(copia));
    }

    [Fact]
    public void Gravar_direto_tambem_guarda_o_corrompido()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Arquivo, "null"); // JSON válido, mas sem configuração nenhuma
        new ServicoConfig(Arquivo).Gravar(DeVerdade);
        Assert.Equal("null", File.ReadAllText(Assert.Single(Directory.GetFiles(_pasta), f => f != Arquivo)));
    }

    [Fact]
    public void Falhas_vao_para_o_registro_sem_repetir_a_mesma_leitura()
    {
        GravarDeVerdade();
        var log = new List<string>();
        var servico = new ServicoConfig(Arquivo, (onde, _) => log.Add(onde));
        using (Prender()) { servico.Ler(); servico.Ler(); }
        Assert.Equal(["Ler config.json"], log);
        servico.Ler(); // deu certo: a próxima falha é outra
        using (Prender()) servico.Ler();
        Assert.Equal(["Ler config.json", "Ler config.json"], log);

        using (new FileStream(Arquivo, FileMode.Open, FileAccess.Read, FileShare.Read)) // deixa ler, não trocar
            Assert.ThrowsAny<IOException>(() => servico.Atualizar(c => c));
        Assert.Equal("Gravar config.json", log[^1]);
    }

    [Fact]
    public void Ler_ou_falhar_nao_inventa_o_padrao()
    {
        GravarDeVerdade();
        var servico = new ServicoConfig(Arquivo);
        using (Prender()) Assert.ThrowsAny<IOException>(() => servico.LerOuFalhar());
        Assert.Equal("Ônix", servico.LerOuFalhar().PerfilAtivo);
        using (Prender()) Assert.Equal("Ônix", servico.LerOuFalhar().PerfilAtivo);
    }

    [Fact]
    public void Corrompido_depois_de_lido_continua_do_que_estava_valendo()
    {
        GravarDeVerdade();
        var servico = new ServicoConfig(Arquivo);
        servico.Ler();
        File.WriteAllText(Arquivo, "{lixo");
        servico.Atualizar(c => c with { IniciarComWindows = true });
        Assert.Equal("Ônix", new ServicoConfig(Arquivo).Ler().PerfilAtivo);
        Assert.Single(Directory.GetFiles(_pasta), f => f != Arquivo && File.ReadAllText(f) == "{lixo");
    }

    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private sealed class TarefaEmMemoria(bool aceita = true) : ITarefaDeLogin
    {
        public (string Exe, string Args)? Criada { get; private set; }
        public bool Existe() => Criada is not null;
        public bool Criar(string caminhoExe, string argumentos)
        {
            if (aceita) Criada = (caminhoExe, argumentos);
            return aceita;
        }
        public void Apagar() => Criada = null;
    }

    private static string? ValorNoRun(RegistroEmMemoria registro) => registro.Ler(Run, "Vitral", TipoValor.Texto).Dado as string;

    [Fact]
    public void Ativar_inicializacao_cria_a_tarefa_e_tira_o_Run()
    {
        var registro = new RegistroEmMemoria();
        registro.Gravar(new ValorRegistro(Run, "Vitral", TipoValor.Texto, "\"C:\\x\\Vitral.exe\" --inicializacao"));
        var tarefa = new TarefaEmMemoria();
        var ini = new Inicializacao(registro, tarefa);
        ini.Ativar(@"C:\x\Vitral.exe");
        Assert.Equal((@"C:\x\Vitral.exe", "--inicializacao"), tarefa.Criada);
        Assert.Null(ValorNoRun(registro));
        Assert.True(ini.Ativa());
    }

    [Fact]
    public void Tarefa_recusada_cai_no_Run()
    {
        var registro = new RegistroEmMemoria();
        var ini = new Inicializacao(registro, new TarefaEmMemoria(aceita: false));
        ini.Ativar(@"C:\x\Vitral.exe");
        Assert.Equal("\"C:\\x\\Vitral.exe\" --inicializacao", ValorNoRun(registro));
        Assert.True(ini.Ativa());
    }

    [Fact]
    public void Desativar_inicializacao_apaga_tarefa_e_Run()
    {
        var registro = new RegistroEmMemoria();
        registro.Gravar(new ValorRegistro(Run, "Vitral", TipoValor.Texto, "\"C:\\x\\Vitral.exe\" --inicializacao"));
        var ini = new Inicializacao(registro, new TarefaEmMemoria());
        ini.Ativar(@"C:\x\Vitral.exe");
        ini.Desativar();
        Assert.False(ini.Ativa());
        Assert.Null(ValorNoRun(registro));
    }

    [Fact]
    public void Migrar_passa_o_exe_do_Run_para_a_tarefa()
    {
        var registro = new RegistroEmMemoria();
        registro.Gravar(new ValorRegistro(Run, "Vitral", TipoValor.Texto, "\"C:\\Users\\a b\\VitralApp\\current\\Vitral.exe\" --inicializacao"));
        var tarefa = new TarefaEmMemoria();
        new Inicializacao(registro, tarefa).Migrar();
        Assert.Equal((@"C:\Users\a b\VitralApp\current\Vitral.exe", "--inicializacao"), tarefa.Criada);
        Assert.Null(ValorNoRun(registro));
    }

    [Fact]
    public void Migrar_sem_Run_nao_liga_nada()
    {
        var tarefa = new TarefaEmMemoria();
        new Inicializacao(new RegistroEmMemoria(), tarefa).Migrar();
        Assert.Null(tarefa.Criada);
    }

    [Fact]
    public void Salvar_retrato_devolve_nome_que_Carregar_le()
    {
        var servico = new ServicoRetratos(new RegistroEmMemoria(), _pasta);
        var r = servico.Tirar("p");
        string nome = servico.Salvar(r);
        var lido = servico.Carregar(nome);
        Assert.NotNull(lido);
        Assert.Equal(r.Valores, lido!.Valores);
        Assert.Equal("p", lido.PerfilAplicado);
    }

    [Fact]
    public void Carregar_retrato_inexistente_devolve_nulo()
    {
        Assert.Null(new ServicoRetratos(new RegistroEmMemoria(), _pasta).Carregar("nao-existe.json"));
    }
}

