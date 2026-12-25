using Vitral.Core.Perfis;

namespace Vitral.Ui.Tests;

/// Transparência em 100% não tira o fundo da ilha: a aba Aparência oferece o "Sem fundo" (spec do acabamento, ponto 2).
public sealed class SugestaoSemFundoTests : IDisposable
{
    private readonly Ambiente _amb = new();
    private readonly PrincipalViewModel _vm;
    private EditorAparenciaViewModel Ap => _vm.EditorAparencia;

    public SugestaoSemFundoTests()
    {
        _amb.Perfis.Salvar(new Perfil(1, "Liso", null, null));
        _vm = new PrincipalViewModel(_amb.Servico, _amb.Perfis, new DialogosFalsos(), new RelogioFalso());
        Ap.Tema = TemaAparencia.VidroEscuro;
    }

    public void Dispose() => _amb.Dispose();

    [Theory]
    [InlineData(null, false)]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void Aparece_nos_campos_gerais_so_em_100(int? transparencia, bool esperado)
    {
        Ap.Geral.Transparencia = transparencia;
        Assert.Equal(esperado, Ap.Geral.SugereSemFundo);
        Assert.False(Ap.Doca.SugereSemFundo || Ap.Notch.SugereSemFundo || Ap.Ilhas.SugereSemFundo);
    }

    [Fact]
    public void Com_transparencia_propria_nas_ilhas_vale_a_delas()
    {
        Ap.Geral.Transparencia = 100;
        Ap.Ilhas.Diferenciar = true;
        Assert.True(Ap.Geral.SugereSemFundo); // sem valor próprio, as ilhas seguem o geral
        Ap.Ilhas.Transparencia = 40;
        Assert.False(Ap.Geral.SugereSemFundo);
        Ap.Ilhas.Transparencia = 100;
        Assert.True(Ap.Ilhas.SugereSemFundo);
        Assert.False(Ap.Geral.SugereSemFundo);
        Ap.Ilhas.Diferenciar = false;
        Assert.True(Ap.Geral.SugereSemFundo);
        Assert.False(Ap.Ilhas.SugereSemFundo);
    }

    [Fact]
    public void O_atalho_escolhe_sem_fundo_e_o_aviso_some()
    {
        Ap.Geral.Transparencia = 100;
        _vm.UsarSemFundoCommand.Execute(null);
        Assert.Equal(DisposicaoIlhas.SemFundo, _vm.EditorFormas.DisposicaoIlhas);
        Assert.False(Ap.Geral.SugereSemFundo);
        _vm.EditorFormas.DisposicaoIlhas = DisposicaoIlhas.Separadas;
        Assert.True(Ap.Geral.SugereSemFundo);
    }

    [Fact]
    public void Na_barra_unica_tambem_aparece_e_com_a_barra_do_topo_desligada_nao()
    {
        Ap.Geral.Transparencia = 100;
        _vm.EditorFormas.DisposicaoIlhas = DisposicaoIlhas.BarraUnica;
        Assert.True(Ap.Geral.SugereSemFundo);
        _vm.EditorBarra.Barra = Escolha.Nao;
        Assert.False(Ap.Geral.SugereSemFundo);
        _vm.EditorBarra.Barra = Escolha.NaoMexer;
        Assert.True(Ap.Geral.SugereSemFundo);
    }

    [Fact]
    public void Trocando_de_perfil_o_aviso_acompanha_o_novo()
    {
        var cheia = new AparenciaPerfil(TemaAparencia.VidroEscuro, new AjustesAparencia(Transparencia: 100));
        _amb.Perfis.Salvar(new Perfil(1, "Com fundo", null, null, Aparencia: cheia));
        _amb.Perfis.Salvar(new Perfil(1, "So texto", null, null, Aparencia: cheia,
            Formas: new FormasPerfil(Ilhas: new FormasIlhas(Disposicao: DisposicaoIlhas.SemFundo))));
        var vm = new PrincipalViewModel(_amb.Servico, _amb.Perfis, new DialogosFalsos(), new RelogioFalso());
        foreach (var (perfil, esperado) in new[] { ("Com fundo", true), ("So texto", false), ("Com fundo", true), ("Liso", false) })
        {
            vm.Selecionado = perfil;
            Assert.Equal(esperado, vm.EditorAparencia.Geral.SugereSemFundo);
            Assert.False(vm.TemAlteracoes);
        }
    }

    [Fact]
    public void Sem_tema_ou_descartando_o_aviso_some()
    {
        Ap.Geral.Transparencia = 100;
        Ap.Tema = null;
        Assert.False(Ap.Geral.SugereSemFundo);
        Ap.Tema = TemaAparencia.Claro;
        Assert.True(Ap.Geral.SugereSemFundo);
        _vm.DescartarCommand.Execute(null);
        Assert.False(Ap.Geral.SugereSemFundo);
        Assert.False(_vm.TemAlteracoes);
    }
}
