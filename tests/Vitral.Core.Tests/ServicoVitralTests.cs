using Vitral.Core.Aplicacao;
using Vitral.Core.Configuracao;
using Vitral.Core.Nativo;
using Vitral.Core.Perfis;
using Vitral.Core.Registro;
using Vitral.Core.Retratos;
using Vitral.Core.Servicos;

namespace Vitral.Core.Tests;

[Collection(ArquivoPreso.Nome)]
public sealed class ServicoVitralTests : IDisposable
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private readonly RegistroEmMemoria _registro = new();

    public ServicoVitralTests()
    {
        _registro.Gravar(new ValorRegistro(Personalize, "AppsUseLightTheme", TipoValor.Dword, 0u));
        Perfis().Salvar(new Perfil(1, "Claro", null, new AjustesNativosPerfil(null, Modo.Claro, null, null, null, null, null, null)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_raiz)) Directory.Delete(_raiz, recursive: true);
    }

    private sealed class NotificadorNulo : INotificador
    {
        public void AvisarMudancaDeTema() { }
        public void AvisarMudancaDaBarra() { }
        public void AvisarOcultarAutomatico(bool ligado) { }
    }

    private RepositorioPerfis Perfis() => new(Path.Combine(_raiz, "perfis"));
    private ServicoConfig Config() => new(Path.Combine(_raiz, "config.json"));

    /// Um serviço "novo" sobre as mesmas pastas simula o app aberto de novo.
    private ServicoVitral NovoServico()
    {
        var retratos = new ServicoRetratos(_registro, Path.Combine(_raiz, "retratos"));
        return new ServicoVitral(new Aplicador(_registro, retratos, new NotificadorNulo()), retratos, Perfis(), Config());
    }

    private uint? Apps() => _registro.Ler(Personalize, "AppsUseLightTheme", TipoValor.Dword).Dado as uint?;

    [Fact]
    public void Testar_e_cancelar_volta_ao_anterior()
    {
        var s = NovoServico();
        s.IniciarTeste("Claro");
        Assert.Equal(1u, Apps());
        Assert.NotNull(Config().Ler().TesteEmAndamento);

        Assert.Empty(s.CancelarTeste());

        Assert.Equal(0u, Apps());
        Assert.Null(Config().Ler().TesteEmAndamento);
    }

    [Fact]
    public void Testar_nao_muda_o_perfil_ativo_ate_confirmar()
    {
        var s = NovoServico();
        s.IniciarTeste("Claro");
        Assert.Null(Config().Ler().PerfilAtivo);
        s.ConfirmarTeste();
        Assert.Equal("Claro", Config().Ler().PerfilAtivo);
        Assert.Null(Config().Ler().TesteEmAndamento);
        Assert.Equal(1u, Apps());
    }

    [Fact]
    public void App_morto_no_meio_do_teste_volta_ao_anterior_ao_abrir()
    {
        NovoServico().IniciarTeste("Claro");

        var estado = NovoServico().AoIniciar(inicializacaoDoWindows: false);

        Assert.True(estado.TesteCancelado);
        Assert.Equal(0u, Apps());
        Assert.Null(Config().Ler().TesteEmAndamento);
    }

    [Fact]
    public void Perfil_ativo_sumido_no_login_avisa_sem_aplicar()
    {
        Config().Gravar(ConfigApp.Padrao with { PerfilAtivo = "sumiu" });

        var estado = NovoServico().AoIniciar(inicializacaoDoWindows: true);

        Assert.NotNull(estado.Aviso);
        Assert.Contains("sumiu", estado.Aviso);
        Assert.Equal(0u, Apps());
    }

    [Fact]
    public void Login_reaplica_o_perfil_ativo()
    {
        Config().Gravar(ConfigApp.Padrao with { PerfilAtivo = "Claro" });
        var estado = NovoServico().AoIniciar(inicializacaoDoWindows: true);
        Assert.Null(estado.Aviso);
        Assert.Equal(1u, Apps());
    }

    [Fact]
    public void Abrir_pelo_atalho_nao_reaplica()
    {
        Config().Gravar(ConfigApp.Padrao with { PerfilAtivo = "Claro" });
        NovoServico().AoIniciar(inicializacaoDoWindows: false);
        Assert.Equal(0u, Apps());
    }

    private FileStream PrenderConfig(FileShare deixa) => new(Path.Combine(_raiz, "config.json"), FileMode.Open, FileAccess.Read, deixa);

    [Theory]
    [InlineData(FileShare.None)] // nem ler
    [InlineData(FileShare.Read)] // ler sim, gravar não
    public void Config_preso_recusa_testar_aplicar_e_desfazer_sem_mudar_o_windows(FileShare deixa)
    {
        NovoServico().Aplicar("Claro");
        Assert.Empty(NovoServico().Desfazer()); // há retratos para desfazer
        uint? antes = Apps();
        int retratos = Directory.GetFiles(Path.Combine(_raiz, "retratos")).Length;
        var s = NovoServico();
        using (PrenderConfig(deixa))
        {
            Assert.ThrowsAny<IOException>(() => s.IniciarTeste("Claro"));
            Assert.ThrowsAny<IOException>(() => s.Aplicar("Claro"));
            Assert.ThrowsAny<IOException>(() => s.Desfazer());
            Assert.ThrowsAny<IOException>(() => s.Original());
        }
        Assert.Equal(antes, Apps());
        Assert.Equal(retratos, Directory.GetFiles(Path.Combine(_raiz, "retratos")).Length);
    }

    private sealed class NotificadorQueFalha : INotificador
    {
        private bool _falhou;
        public Action Antes { get; init; } = () => { };
        public void AvisarMudancaDeTema()
        {
            if (_falhou) return;
            _falhou = true;
            Antes();
            throw new InvalidOperationException("no meio");
        }
        public void AvisarMudancaDaBarra() { }
        public void AvisarOcultarAutomatico(bool ligado) { }
    }

    private ServicoVitral ServicoQueFalha(Action? antes = null)
    {
        var retratos = new ServicoRetratos(_registro, Path.Combine(_raiz, "retratos"));
        return new ServicoVitral(new Aplicador(_registro, retratos, new NotificadorQueFalha { Antes = antes ?? (() => { }) }), retratos, Perfis(), Config());
    }

    [Fact]
    public void Teste_que_falha_no_meio_volta_na_hora()
    {
        Assert.Throws<InvalidOperationException>(() => ServicoQueFalha().IniciarTeste("Claro"));
        Assert.Equal(0u, Apps());
        Assert.Null(Config().Ler().TesteEmAndamento);
    }

    [Fact]
    public void Teste_que_falha_com_o_config_preso_volta_na_proxima_abertura()
    {
        FileStream? preso = null;
        try { Assert.Throws<InvalidOperationException>(() => ServicoQueFalha(() => preso = PrenderConfig(FileShare.Read)).IniciarTeste("Claro")); }
        finally { preso?.Dispose(); }
        Assert.True(NovoServico().AoIniciar(inicializacaoDoWindows: false).TesteCancelado);
        Assert.Equal(0u, Apps());
    }

    [Theory]
    [InlineData(FileShare.None)]
    [InlineData(FileShare.Read)]
    public void Abrir_com_o_config_preso_avisa_e_guarda_a_marca_do_teste(FileShare deixa)
    {
        NovoServico().IniciarTeste("Claro");
        EstadoInicial estado;
        using (PrenderConfig(deixa)) estado = NovoServico().AoIniciar(inicializacaoDoWindows: true);
        Assert.False(estado.TesteCancelado);
        Assert.NotNull(estado.Aviso);
        Assert.NotNull(Config().Ler().TesteEmAndamento);

        Assert.True(NovoServico().AoIniciar(inicializacaoDoWindows: true).TesteCancelado);
        Assert.Equal(0u, Apps());
    }

    [Fact]
    public void Aplicar_marca_o_perfil_ativo()
    {
        NovoServico().Aplicar("Claro");
        Assert.Equal("Claro", Config().Ler().PerfilAtivo);
    }
}
