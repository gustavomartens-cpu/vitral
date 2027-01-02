using Vitral.Core.Perfis;

namespace Vitral.Ui.Tests;

/// Excluir perfil pela janela (spec de 01/01/2027).
public sealed class ExcluirPerfilTests : IDisposable
{
    private readonly Ambiente _a = new();
    private readonly DialogosFalsos _d = new();
    private readonly RelogioFalso _r = new();
    private readonly List<string> _naLixeira = [];
    private readonly PrincipalViewModel _vm;

    public ExcluirPerfilTests()
    {
        foreach (string n in new[] { "A", "B", "C" }) _a.Perfis.Salvar(new Perfil(4, n, null, new(null, Modo.Escuro, null, null, null, null, null, null)));
        _vm = new PrincipalViewModel(_a.Servico, _a.Perfis, _d, _r) { MandarParaLixeira = p => { _naLixeira.Add(Path.GetFileName(p)); Directory.Move(p, Lixo(p)); } };
        Directory.CreateDirectory(Path.Combine(_a.Raiz, "lixeira"));
    }

    public void Dispose() => _a.Dispose();

    private string Lixo(string pasta) => Path.Combine(_a.Raiz, "lixeira", Path.GetFileName(pasta));
    private void Excluir(string? nome) => _vm.ExcluirPerfilCommand.Execute(nome);

    [Fact]
    public void O_aberto_da_lugar_ao_de_baixo()
    {
        _vm.Selecionado = "B";
        Excluir("B");
        Assert.Equal(["Excluir o perfil \"B\"?\nEle vai para a Lixeira do Windows."], _d.Exclusoes);
        Assert.Equal(["A", "C"], _vm.Perfis);
        Assert.Equal(["A", "C"], _vm.ItensPerfis.Select(i => i.Nome));
        Assert.Equal("C", _vm.Selecionado);
        Assert.Equal("“B” foi para a Lixeira.", _vm.Mensagem);
    }

    [Fact]
    public void O_ultimo_da_lugar_ao_de_cima_e_o_unico_a_nenhum()
    {
        _vm.Selecionado = "C";
        Excluir(null); // o menu "⋯" age no selecionado
        Assert.Equal("B", _vm.Selecionado);
        Excluir("B");
        Excluir("A");
        Assert.Null(_vm.Selecionado);
        Assert.Empty(_vm.Perfis);
        Assert.False(_vm.TemAlteracoes);
        Excluir(null);
        Assert.Equal(["Escolha um perfil primeiro."], _d.Avisos);
    }

    /// Sem ler o config, não dá para saber se ele é o ativo: avisa e não apaga.
    [Fact]
    public void Config_preso_nao_deixa_excluir()
    {
        _a.Config.Gravar(Vitral.Core.Configuracao.ConfigApp.Padrao with { PerfilAtivo = "B" });
        using var outro = new Ambiente(_a.Raiz); // um Vitral recém-aberto, que ainda não leu o config
        var vm = new PrincipalViewModel(outro.Servico, outro.Perfis, _d, _r) { MandarParaLixeira = p => _naLixeira.Add(p) };
        using (File.Open(Path.Combine(_a.Raiz, "config.json"), FileMode.Open, FileAccess.Read, FileShare.None)) vm.ExcluirPerfilCommand.Execute("B");
        Assert.Empty(_naLixeira);
        Assert.Single(_d.Avisos);
    }

    [Fact]
    public void Excluir_outro_nao_toca_na_edicao_aberta()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Excluir("b"); // outra grafia
        Assert.Equal("A", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
        Assert.Equal(ModoOpcional.Claro, _vm.Editor.ModoApps);
        Assert.Empty(_d.PerguntasDeSalvar);
        Assert.DoesNotContain("alterações", _d.Exclusoes.Single());
    }

    [Fact]
    public void Com_edicao_aberta_diz_que_ela_se_perde_e_nao_pergunta_de_novo()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Excluir("A");
        Assert.EndsWith("\nAs alterações não salvas serão perdidas.", _d.Exclusoes.Single());
        Assert.Empty(_d.PerguntasDeSalvar);
        Assert.Equal("B", _vm.Selecionado);
        Assert.False(_vm.TemAlteracoes);
    }

    [Fact]
    public void Fala_da_imagem_so_se_o_perfil_tem_uma()
    {
        string f = Path.Combine(_a.Raiz, "x.jpg");
        File.WriteAllBytes(f, [0xFF, 0xD8, 0xFF, 1]);
        _a.Perfis.Salvar(_a.Perfis.Carregar("B") with { Papel = new PapelPerfil(_a.Perfis.GuardarImagem("B", f)) });
        Excluir("B");
        Assert.Equal("Excluir o perfil \"B\"?\nEle vai para a Lixeira do Windows, junto com a cópia da imagem do papel de parede. Seu arquivo original não é apagado.", _d.Exclusoes.Single());
    }

    [Fact]
    public void Cancelar_nao_muda_nada()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        _d.RespostaExcluir = false;
        Excluir("A");
        Assert.Empty(_naLixeira);
        Assert.Equal("A", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
    }

    [Fact]
    public void O_ativo_nao_sai()
    {
        _vm.Selecionado = "A";
        _vm.AplicarCommand.Execute(null);
        Excluir("a");
        Assert.Empty(_d.Exclusoes);
        Assert.Equal(["Este perfil está em uso. Aplique outro ou use Desfazer antes."], _d.Avisos);
        _vm.DesfazerCommand.Execute(null);
        Excluir("A");
        Assert.Equal(["A"], _naLixeira);
    }

    [Fact]
    public void Durante_um_teste_nenhum_sai()
    {
        _vm.Selecionado = "A";
        _vm.TestarCommand.Execute(null);
        Excluir("B");
        Assert.Empty(_d.Exclusoes);
        Assert.Contains("teste em andamento", _vm.Mensagem);
    }

    /// Pela bandeja dá para testar ou aplicar com a pergunta aberta.
    [Fact]
    public void Entrou_em_uso_com_a_pergunta_aberta()
    {
        _d.AoPerguntarExcluir = () => _vm.TrocarPelaBandeja("B");
        Excluir("B");
        Assert.Empty(_naLixeira);
        _vm.Contagem!.ManterCommand.Execute(null);
        _d.AoPerguntarExcluir = () => _a.Servico.Aplicar("C");
        Excluir("C");
        Assert.Empty(_naLixeira);
    }

    [Fact]
    public void Lixeira_que_falha_avisa_e_deixa_tudo()
    {
        _vm.MandarParaLixeira = _ => throw new IOException("A Lixeira está desligada.");
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Excluir("A");
        Assert.Equal(["A Lixeira está desligada."], _d.Avisos);
        Assert.Equal(["A", "B", "C"], _vm.Perfis);
        Assert.Equal("A", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
    }

    [Fact]
    public void Excluir_outro_mantem_o_aberto_que_sumiu_por_fora()
    {
        _vm.Selecionado = "B";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Directory.Delete(Path.Combine(_a.Perfis.Pasta, "B"), recursive: true);
        Excluir("C");
        Assert.Equal(["A", "B"], _vm.Perfis);
        Assert.Equal("B", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
    }

    [Fact]
    public void O_que_ja_sumiu_do_disco_so_sai_da_lista()
    {
        _vm.Selecionado = "B";
        Directory.Delete(Path.Combine(_a.Perfis.Pasta, "B"), recursive: true);
        Excluir("B");
        Assert.Equal(["Excluir o perfil \"B\"?\nEle já não está no disco: só sai da lista."], _d.Exclusoes);
        Assert.Empty(_naLixeira);
        Assert.Empty(_d.Avisos);
        Assert.Equal(["A", "C"], _vm.Perfis);
        Assert.Equal("C", _vm.Selecionado);
        Assert.Equal("“B” saiu da lista.", _vm.Mensagem);
    }

    [Fact]
    public void Sem_saber_o_que_esta_na_tela_nao_exclui()
    {
        _vm.PapeisEmUso = () => throw new InvalidOperationException("O Windows não respondeu.");
        Excluir("B");
        Assert.Empty(_naLixeira);
        Assert.Equal(["O Windows não respondeu."], _d.Avisos);
    }

    [Fact]
    public void Restaurado_volta_a_lista_sem_mexer_na_edicao()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Excluir("B");
        string pasta = Path.Combine(_a.Perfis.Pasta, "B");
        Directory.Move(Lixo(pasta), pasta);
        _vm.RelerLista();
        Assert.Equal(["A", "B", "C"], _vm.Perfis);
        Assert.Equal("A", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
    }

    /// Apagado pelo Explorer com edição aberta: reler a lista não pergunta nada nem perde a edição.
    [Fact]
    public void Sumiu_por_fora_com_edicao_aberta_continua_na_lista()
    {
        _vm.Selecionado = "B";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Directory.Delete(Path.Combine(_a.Perfis.Pasta, "B"), recursive: true);
        Directory.Delete(Path.Combine(_a.Perfis.Pasta, "C"), recursive: true);
        _vm.RelerLista();
        Assert.Equal(["A", "B"], _vm.Perfis);
        Assert.Equal("B", _vm.Selecionado);
        Assert.Equal(ModoOpcional.Claro, _vm.Editor.ModoApps);
        Assert.Empty(_d.PerguntasDeSalvar);
    }
}
