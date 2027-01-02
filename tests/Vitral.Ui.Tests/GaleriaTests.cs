using System.Runtime.CompilerServices;
using Vitral.Core.Perfis;

namespace Vitral.Ui.Tests;

/// A galeria dos visuais prontos (spec de 01/01/2027 §5 e §6).
public sealed class GaleriaTests : IDisposable
{
    private readonly Ambiente _a = new();
    private readonly DialogosFalsos _d = new();
    private readonly PrincipalViewModel _vm;

    public GaleriaTests()
    {
        _a.Perfis.Salvar(new Perfil(4, "Meu", null, new(null, Modo.Escuro, null, null, null, null, null, null)));
        _a.Config.Atualizar(c => c with { BarraTopo = new(true, IlhasBarra.Todas), BarraBaixo = new(true) });
        _vm = new PrincipalViewModel(_a.Servico, _a.Perfis, _d, new RelogioFalso()) { PastaVisuais = PastaReal() };
    }

    public void Dispose() => _a.Dispose();

    private static string PastaReal([CallerFilePath] string aqui = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "src", "Vitral.App", "Visuais"));

    public static TheoryData<string> Nomes => ["Aurora", "Ônix", "Rosácea", "Neblina", "Maré", "Dunas"];

    private GaleriaViewModel Abrir(string? nome = null)
    {
        _vm.AbrirGaleriaCommand.Execute(null);
        if (nome is not null) _vm.Galeria!.Selecionado = _vm.Galeria.Cartoes.Single(c => c.Nome == nome);
        return _vm.Galeria!;
    }

    private void Usar(string nome) { Abrir(nome); _vm.UsarVisualCommand.Execute(null); }

    [Fact]
    public void Abre_com_os_seis_e_o_primeiro_escolhido()
    {
        Assert.False(_vm.GaleriaAberta);
        var g = Abrir();
        Assert.True(_vm.GaleriaAberta);
        Assert.Equal(["Aurora", "Ônix", "Rosácea", "Neblina", "Maré", "Dunas"], g.Cartoes.Select(c => c.Nome));
        Assert.Equal("Maré, claro e colorido", g.Cartoes[4].NomeAcessivel);
        Assert.Same(g.Cartoes[0], g.Selecionado);
        Assert.True(g.TrocarPapel);
        Assert.False(g.Vazia);
    }

    [Fact]
    public void Abrir_escolher_e_sair_nao_muda_nada()
    {
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        uint? antes = _a.Apps();
        Abrir("Dunas");
        _vm.FecharGaleriaCommand.Execute(null);
        Assert.False(_vm.GaleriaAberta);
        Assert.Equal(["Meu"], _a.Perfis.Nomes());
        Assert.Equal(antes, _a.Apps());
        Assert.True(_vm.TemAlteracoes);
        Assert.Empty(_d.PerguntasDeSalvar);
    }

    [Theory, MemberData(nameof(Nomes))]
    public void Usar_cria_o_perfil_abre_e_ele_segue_igual_depois_de_salvo(string nome)
    {
        uint? antes = _a.Apps();
        Usar(nome);
        Assert.False(_vm.GaleriaAberta);
        Assert.Equal(nome, _vm.Selecionado);
        Assert.Contains(nome, _vm.Perfis);
        Assert.False(_vm.TemAlteracoes);
        Assert.Equal($"Perfil “{nome}” criado. Teste por 20 s ou aplique quando quiser.", _vm.Mensagem);
        Assert.Equal(antes, _a.Apps()); // o Windows só muda em Testar ou Aplicar

        _vm.SalvarPerfilCommand.Execute(null);
        _vm.Selecionado = "Meu";
        Usar(nome);
        Assert.Equal(nome, _vm.Selecionado);
        Assert.Equal($"Você já tem o perfil “{nome}”, sem mudanças: abri esse.", _vm.Mensagem);
        Assert.Equal(2, _a.Perfis.Nomes().Count);
    }

    [Fact]
    public void Mudado_vira_outro_e_o_mudado_fica()
    {
        Usar("Maré");
        _vm.Editor.ModoApps = ModoOpcional.Escuro;
        _d.RespostaPendente = RespostaPendente.Salvar;
        Usar("Maré");
        Assert.Equal("Maré 2", _vm.Selecionado);
        Assert.Equal(Modo.Escuro, _a.Perfis.Carregar("Maré").Nativo!.ModoApps);
    }

    [Fact]
    public void Cancelar_na_alteracao_pendente_nao_cria()
    {
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Usar("Maré");
        Assert.Equal(["Meu"], _d.PerguntasDeSalvar);
        Assert.Equal(["Meu"], _a.Perfis.Nomes());
        Assert.True(_vm.GaleriaAberta);
        Assert.True(_vm.TemAlteracoes);

        _d.RespostaPendente = RespostaPendente.Descartar;
        _vm.UsarVisualCommand.Execute(null);
        Assert.Equal("Maré", _vm.Selecionado);
        Assert.Equal(2, _d.PerguntasDeSalvar.Count); // uma pergunta por vez
        Assert.Equal(Modo.Escuro, _a.Perfis.Carregar("Meu").Nativo!.ModoApps);
    }

    [Fact]
    public void Clicar_num_perfil_sai_da_galeria()
    {
        _a.Perfis.Salvar(new Perfil(4, "Outro", null, null));
        _vm.AtualizarLista();
        Abrir();
        _vm.Selecionado = "Outro";
        Assert.False(_vm.GaleriaAberta);
    }

    [Fact]
    public void Excluir_nao_fecha_a_galeria()
    {
        _a.Perfis.Salvar(new Perfil(4, "Outro", null, null));
        _vm.AtualizarLista();
        _vm.MandarParaLixeira = p => Directory.Delete(p, recursive: true);
        Abrir();
        _vm.ExcluirPerfilCommand.Execute("Meu"); // o que está aberto por trás
        Assert.Equal("Outro", _vm.Selecionado);
        Assert.True(_vm.GaleriaAberta);
    }

    [Fact]
    public void Durante_um_teste_espera()
    {
        _vm.TestarCommand.Execute(null);
        Usar("Maré");
        Assert.Contains("teste em andamento", _vm.Mensagem);
        Assert.Equal(["Meu"], _a.Perfis.Nomes());
        Assert.True(_vm.GaleriaAberta);
    }

    [Fact]
    public void Sem_trocar_o_papel_a_miniatura_usa_o_de_agora()
    {
        var g = Abrir("Maré");
        Assert.All(g.Cartoes, c => Assert.True(File.Exists(c.Papel)));
        g.TrocarPapel = false;
        Assert.All(g.Cartoes, c => Assert.Null(c.Papel));
        _vm.UsarVisualCommand.Execute(null);
        Assert.Null(_a.Perfis.Carregar("Maré").Papel);
        Assert.True(Abrir().TrocarPapel); // volta marcada a cada abertura
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Fala_do_Wallpaper_Engine_so_com_ele_aberto(bool aberto)
    {
        _vm.EditorPapel.LerMotorAberto = () => aberto;
        Assert.Equal(aberto, Abrir().MotorAberto);
    }

    [Theory]
    [InlineData(true, true, null)]
    [InlineData(false, true, "Ligar também a barra do topo")]
    [InlineData(true, false, "Ligar também a doca")]
    [InlineData(false, false, "Ligar também a doca e a barra do topo")]
    public void Oferece_ligar_so_o_que_esta_desligado(bool barra, bool doca, string? texto)
    {
        _a.Config.Atualizar(c => c with { BarraTopo = new(barra), BarraBaixo = new(doca) });
        var g = Abrir("Maré");
        Assert.Equal(texto, g.TextoLigar);
        Assert.Equal(texto is not null, g.MostrarLigar);
        Assert.True(g.LigarTambem);
        _vm.UsarVisualCommand.Execute(null);
        var p = _a.Perfis.Carregar("Maré");
        Assert.Equal(barra ? null : new BarraTopoPerfil(true, IlhasBarra.Todas), p.BarraTopo);
        Assert.Equal(doca ? null : new BarraBaixoPerfil(true), p.BarraBaixo);
        Assert.False(_vm.TemAlteracoes);
    }

    [Fact]
    public void Desmarcada_nao_liga_nada()
    {
        _a.Config.Atualizar(c => c with { BarraTopo = null, BarraBaixo = null });
        Abrir("Maré").LigarTambem = false;
        _vm.UsarVisualCommand.Execute(null);
        Assert.Null(_a.Perfis.Carregar("Maré").BarraTopo);
        Assert.Null(_a.Perfis.Carregar("Maré").BarraBaixo);
    }

    [Fact]
    public void Sem_os_arquivos_avisa_e_nao_deixa_usar()
    {
        _vm.PastaVisuais = Path.Combine(_a.Raiz, "nada");
        Assert.True(Abrir().Vazia);
        Assert.False(_vm.UsarVisualCommand.CanExecute(null));
    }

    [Fact]
    public void Falha_ao_criar_avisa_e_fica_na_galeria()
    {
        var g = Abrir("Maré");
        Directory.CreateDirectory(Path.Combine(_a.Perfis.Pasta, "Maré"));
        File.WriteAllText(Path.Combine(_a.Perfis.Pasta, "Maré", "papel"), "no lugar da pasta");
        _vm.UsarVisualCommand.Execute(null);
        Assert.Single(_d.Avisos);
        Assert.Same(g, _vm.Galeria);
        Assert.Equal("Meu", _vm.Selecionado);
    }

    [Theory, InlineData(0, 3), InlineData(520, 2), InlineData(740, 3)]
    public void Colunas_pela_largura(double largura, int colunas) => Assert.Equal(colunas, Opcoes.ColunasDeVisuais(largura));
}
