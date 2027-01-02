using Vitral.Core.Configuracao;
using Vitral.Core.Perfis;

namespace Vitral.Ui.Tests;

/// Renomear perfil pela janela e a marca no config.json (spec de 01/01/2027).
public sealed class RenomearPerfilTests : IDisposable
{
    private readonly Ambiente _a = new();
    private readonly DialogosFalsos _d = new();
    private readonly PrincipalViewModel _vm;

    public RenomearPerfilTests()
    {
        foreach (string n in new[] { "A", "B", "C" }) _a.Perfis.Salvar(new Perfil(4, n, null, new(null, Modo.Escuro, null, null, null, null, null, null)));
        _vm = new PrincipalViewModel(_a.Servico, _a.Perfis, _d, new RelogioFalso());
    }

    public void Dispose() => _a.Dispose();

    private void Renomear(string? nome, params string?[] respostas)
    {
        foreach (string? r in respostas) _d.Respostas.Enqueue(r);
        _vm.RenomearPerfilCommand.Execute(nome);
        Assert.Empty(_d.Respostas);
    }

    private string Imagem(string perfil)
    {
        string f = Path.Combine(_a.Raiz, "x.jpg");
        File.WriteAllBytes(f, [0xFF, 0xD8, 0xFF, 1]);
        string nome = _a.Perfis.GuardarImagem(perfil, f);
        _a.Perfis.Salvar(_a.Perfis.Carregar(perfil) with { Papel = new PapelPerfil(nome) });
        return nome;
    }

    [Fact]
    public void O_aberto_muda_de_nome_e_de_lugar_com_a_edicao()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        var linha = _vm.ItensPerfis[0];
        Renomear(null, " Z ");
        Assert.Equal([("Novo nome para \"A\":", "A")], _d.Textos);
        Assert.Equal(["B", "C", "Z"], _vm.Perfis);
        Assert.Equal(["B", "C", "Z"], _vm.ItensPerfis.Select(i => i.Nome));
        Assert.Same(linha, _vm.ItensPerfis[2]); // trocar a linha soltaria a seleção
        Assert.Equal("Z", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
        Assert.Equal(ModoOpcional.Claro, _vm.Editor.ModoApps);
        Assert.Empty(_d.PerguntasDeSalvar);
        Assert.Equal("“A” agora se chama “Z”.", _vm.Mensagem);
        _vm.SalvarPerfilCommand.Execute(null);
        Assert.Equal(Modo.Claro, _a.Perfis.Carregar("Z").Nativo!.ModoApps);
        Assert.Equal(["B", "C", "Z"], _a.Perfis.Nomes());
    }

    [Fact]
    public void Outro_muda_sem_tocar_no_aberto()
    {
        _vm.Selecionado = "A";
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        Renomear("B", "b2");
        Assert.Equal("A", _vm.Selecionado);
        Assert.True(_vm.TemAlteracoes);
        Assert.Equal(["A", "b2", "C"], _vm.ItensPerfis.Select(i => i.Nome));
    }

    [Fact]
    public void Dois_seguidos_e_so_maiuscula()
    {
        _vm.Selecionado = "A";
        Renomear("A", "a");
        Assert.Equal("a", _vm.Selecionado);
        Assert.Equal(["a", "B", "C"], _vm.ItensPerfis.Select(i => i.Nome));
        Assert.Equal(["a", "B", "C"], _vm.Perfis);
        Renomear("a", "á");
        Assert.Equal("á", _vm.Selecionado);
        Assert.Equal(["á", "B", "C"], _a.Perfis.Nomes());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("A")]
    public void Cancelar_vazio_ou_igual_nao_muda_nada(string? resposta)
    {
        Renomear("A", resposta);
        Assert.Null(_vm.Mensagem);
        Assert.Empty(_d.Avisos);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
    }

    [Fact]
    public void Nome_usado_avisa_e_volta_a_caixa_com_o_que_foi_digitado()
    {
        _a.Perfis.Salvar(new Perfil(4, "a_b", null, null));
        _vm.AtualizarLista();
        Renomear("A", "b", "a/b", null);
        Assert.Equal(["Já existe um perfil \"B\".", "\"a/b\" usa a mesma pasta do perfil \"a_b\". Escolha outro nome."], _d.Avisos);
        Assert.Equal(["A", "b", "a/b"], _d.Textos.Select(t => t.Sugestao));
        Assert.Equal(["A", "a_b", "B", "C"], _a.Perfis.Nomes());
    }

    /// Antes, o novo gravava por cima do outro.
    [Fact]
    public void Criar_tambem_recusa_a_pasta_de_outro()
    {
        _a.Perfis.Salvar(new Perfil(4, "a_b", "meu", null));
        _vm.AtualizarLista();
        _d.Respostas.Enqueue("a/b");
        _vm.NovoCommand.Execute(null);
        Assert.Equal(["\"a/b\" usa a mesma pasta do perfil \"a_b\". Escolha outro nome."], _d.Avisos);
        Assert.Equal("meu", _a.Perfis.Carregar("a_b").BuildTestada);
    }

    [Fact]
    public void Nem_a_de_um_perfil_que_nao_abre()
    {
        _a.Perfis.Salvar(new Perfil(4, "Ruim", null, null));
        string arquivo = Path.Combine(_a.Perfis.Pasta, "Ruim", "perfil.json");
        File.WriteAllText(arquivo, "{");
        _d.Respostas.Enqueue("Ruim");
        _vm.NovoCommand.Execute(null);
        Renomear("A", "Ruim", null);
        Assert.Equal(2, _d.Avisos.Count);
        Assert.Equal("{", File.ReadAllText(arquivo));
    }

    [Fact]
    public void O_ativo_segue_ativo_sem_reaplicar()
    {
        _vm.Selecionado = "A";
        _vm.AplicarCommand.Execute(null);
        int retratos = Directory.GetFiles(Path.Combine(_a.Raiz, "retratos")).Length;
        Renomear("A", "Z");
        Assert.Equal("Z", _a.Config.Ler().PerfilAtivo);
        Assert.Null(_a.Config.Ler().Renomeando);
        Assert.Equal("Z", _vm.PerfilAtivo);
        Assert.Equal(["Z"], _vm.ItensPerfis.Where(i => i.Ativo).Select(i => i.Nome));
        Assert.Equal(retratos, Directory.GetFiles(Path.Combine(_a.Raiz, "retratos")).Length);
        Assert.Null(_a.Servico.AoIniciar(true).Aviso); // o login acha o perfil
        _vm.DesfazerCommand.Execute(null);
        Assert.Equal(0u, _a.Apps());
    }

    [Fact]
    public void Outro_nao_mexe_no_ativo()
    {
        _vm.Selecionado = "A";
        _vm.AplicarCommand.Execute(null);
        Renomear("B", "Z");
        Assert.Equal("A", _a.Config.Ler().PerfilAtivo);
    }

    [Fact]
    public void Durante_um_teste_espera()
    {
        _vm.Selecionado = "A";
        _vm.TestarCommand.Execute(null);
        Renomear("B");
        Assert.Empty(_d.Textos);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
    }

    /// Um teste pela bandeja com a caixa aberta.
    [Fact]
    public void Teste_que_comeca_com_a_caixa_aberta()
    {
        _d.AoPedirTexto = () => _vm.TrocarPelaBandeja("B");
        Renomear("B", "Z");
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
        Assert.Equal("B", _a.Config.Ler().TesteEmAndamento!.Perfil);
    }

    [Fact]
    public void Imagem_do_editor_passa_a_vir_da_pasta_nova_e_a_escolhida_sem_salvar_fica()
    {
        string nome = Imagem("A");
        _vm.Selecionado = "B";
        _vm.Selecionado = "A";
        string outra = Path.Combine(_a.Raiz, "y.jpg");
        File.WriteAllBytes(outra, [0xFF, 0xD8, 0xFF, 2]);
        _d.ArquivoParaAbrir = outra;
        _vm.EditorPapel.EscolherCommand.Execute(_vm.EditorPapel.Linhas[0]);
        Assert.True(_vm.TemAlteracoes);
        Renomear("A", "Z");
        Assert.True(_vm.TemAlteracoes);
        Assert.Contains(Path.Combine("perfis", "Z", "papel"), _vm.EditorPapel.Linhas[0].Caminho);
        _vm.SalvarPerfilCommand.Execute(null);
        Assert.NotEqual(nome, _a.Perfis.Carregar("Z").Papel!.Imagem);
        Assert.NotNull(_a.Perfis.CaminhoDaImagem("Z", _a.Perfis.Carregar("Z").Papel!.Imagem!));
    }

    [Fact]
    public void Imagem_na_tela_fica_onde_o_Windows_a_procura()
    {
        string caminho = _a.Perfis.CaminhoDaImagem("A", Imagem("A"))!;
        _vm.PapeisEmUso = () => [caminho];
        Renomear("A", "Z");
        Assert.True(File.Exists(caminho));
        Assert.Equal(["B", "C", "Z"], _vm.Perfis);
    }

    [Fact]
    public void Falha_avisa_e_nao_deixa_marca()
    {
        _vm.Selecionado = "A";
        _vm.AplicarCommand.Execute(null);
        using (File.Open(Path.Combine(_a.Perfis.Pasta, "A", "perfil.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Renomear("A", "Z");
        Assert.Single(_d.Avisos);
        Assert.Equal("A", _vm.Selecionado);
        Assert.Equal(["A", "B", "C"], _vm.ItensPerfis.Select(i => i.Nome));
        Assert.Equal(("A", null), (_a.Config.Ler().PerfilAtivo, _a.Config.Ler().Renomeando));
    }

    [Fact]
    public void Perfil_que_sumiu_do_disco_avisa()
    {
        Directory.Delete(Path.Combine(_a.Perfis.Pasta, "B"), true);
        Renomear("B");
        Assert.Equal(["O perfil \"B\" não está mais no disco."], _d.Avisos);
    }

    [Fact]
    public void A_galeria_aberta_continua()
    {
        _vm.Selecionado = "A";
        _vm.AbrirGaleriaCommand.Execute(null);
        Renomear("A", "Z");
        Assert.True(_vm.GaleriaAberta);
    }

    // ---- queda no meio ----

    private void Marcar(string de, string para) => _a.Config.Atualizar(c => c with { PerfilAtivo = de, Renomeando = new Renomeacao(de, para) });

    private void Conferir()
    {
        _a.Servico.TerminarRenomeacao(() => []);
        Assert.Equal(["B", "C", "Z"], _a.Perfis.Nomes());
        Assert.Equal("Z", _a.Perfis.Carregar("Z").Nome);
        Assert.Equal(("Z", null), (_a.Config.Ler().PerfilAtivo, _a.Config.Ler().Renomeando));
    }

    [Fact]
    public void Queda_logo_depois_da_marca() { Marcar("A", "Z"); Conferir(); }

    [Fact]
    public void Queda_com_o_nome_trocado_e_a_pasta_nao()
    {
        Marcar("A", "Z");
        string arquivo = Path.Combine(_a.Perfis.Pasta, "A", "perfil.json");
        File.WriteAllText(arquivo, PerfilJson.Escrever(_a.Perfis.Carregar("A") with { Nome = "Z" }));
        Conferir();
    }

    [Fact]
    public void Queda_antes_de_gravar_o_ativo() { _a.Perfis.Renomear("A", "Z", []); Marcar("A", "Z"); Conferir(); }

    [Fact]
    public void Queda_sem_como_terminar_tira_a_marca()
    {
        Marcar("Nada", "Z");
        _a.Servico.TerminarRenomeacao(() => []);
        Assert.Null(_a.Config.Ler().Renomeando);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
    }

    /// Não terminou, mas o nome já tinha mudado dentro da pasta antiga: volta, para o perfil abrir.
    [Fact]
    public void Queda_com_o_nome_novo_ocupado_volta_ao_antigo()
    {
        Queda_meio("A", "B");
        _a.Servico.TerminarRenomeacao(() => []);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
        Assert.Equal(("A", null), (_a.Config.Ler().PerfilAtivo, _a.Config.Ler().Renomeando));
    }

    /// A lista de imagens em uso é lida no meio da troca: serve para prender um arquivo naquele ponto.
    private sealed class Gancho(string caminho, Action ao) : IReadOnlyCollection<string>
    {
        public int Count => 1;
        public IEnumerator<string> GetEnumerator() { ao(); yield return caminho; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static FileStream Prender(string arquivo) => File.Open(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read);
    private string Config => Path.Combine(_a.Raiz, "config.json");

    [Fact]
    public void Perfil_json_preso_ao_abrir_deixa_para_a_proxima()
    {
        Queda_meio("A", "Z");
        using (Prender(Path.Combine(_a.Perfis.Pasta, "A", "perfil.json"))) _a.Servico.TerminarRenomeacao(() => []);
        Assert.NotNull(_a.Config.Ler().Renomeando);
        Conferir();
    }

    [Fact]
    public void Config_preso_ao_abrir_deixa_para_a_proxima()
    {
        _a.Perfis.Renomear("A", "Z", []);
        Marcar("A", "Z");
        using (Prender(Config)) _a.Servico.TerminarRenomeacao(() => []);
        Assert.NotNull(_a.Config.Ler().Renomeando);
        Conferir();
    }

    [Fact]
    public void Queda_antes_da_copia_da_imagem_na_tela_a_repoe()
    {
        string caminho = _a.Perfis.CaminhoDaImagem("A", Imagem("A"))!;
        _a.Perfis.Renomear("A", "Z", []);
        Marcar("A", "Z");
        Assert.False(File.Exists(caminho));
        _a.Servico.TerminarRenomeacao(() => [caminho]);
        Assert.True(File.Exists(caminho));
        Assert.Equal("Z", _a.Config.Ler().PerfilAtivo);
    }

    /// A pasta já mudou quando a configuração não grava: volta tudo, e a marca que não saiu é avisada.
    [Fact]
    public void Config_preso_no_meio_volta_e_avisa_que_termina_depois()
    {
        string caminho = _a.Perfis.CaminhoDaImagem("A", Imagem("A"))!;
        _a.Config.Atualizar(c => c with { PerfilAtivo = "A" });
        FileStream? preso = null;
        var emUso = new Gancho(caminho, () => preso ??= Prender(Config));
        var e = Assert.Throws<IOException>(() => _a.Servico.Renomear("A", "Z", emUso));
        preso!.Dispose();
        Assert.Contains("termina quando for aberto de novo", e.Message);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
        Assert.True(File.Exists(caminho));
        Assert.Equal("A", _a.Config.Ler().PerfilAtivo);
        Conferir();
    }

    /// A volta também falha: a pasta antiga fica com o nome novo dentro, e a marca não pode sair.
    [Fact]
    public async Task Volta_que_falha_guarda_a_marca()
    {
        string z = Path.Combine(_a.Perfis.Pasta, "Z");
        string caminho = Path.Combine(z, "papel", Imagem("A"));
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, [0xFF, 0xD8, 0xFF, 1]); // sobra no nome novo
        _a.Config.Atualizar(c => c with { PerfilAtivo = "A" });
        string arquivo = Path.Combine(_a.Perfis.Pasta, "A", "perfil.json");
        FileStream? preso = null;
        // Prende o perfil.json assim que o nome novo aparece nele.
        using var parar = new CancellationTokenSource();
        var vigia = Task.Run(() =>
        {
            while (!parar.IsCancellationRequested)
                try
                {
                    var f = Prender(arquivo);
                    if (new StreamReader(f, leaveOpen: true).ReadToEnd().Contains("\"Z\"")) { preso = f; return; }
                    f.Dispose();
                    Thread.Sleep(1);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        });
        using var prendeZ = Prender(caminho); // segura a troca até o vigia pegar o arquivo
        var erro = Record.Exception(() => _a.Servico.Renomear("A", "Z", []));
        await parar.CancelAsync();
        await vigia;
        prendeZ.Dispose();
        Assert.NotNull(preso);
        preso.Dispose();
        Assert.Contains("termina quando for aberto de novo", erro!.Message);
        Assert.NotNull(_a.Config.Ler().Renomeando);
        Conferir();
    }

    [Fact]
    public void Salvar_com_o_nome_trocado_dentro_do_arquivo_nao_cria_outro_perfil()
    {
        _vm.Selecionado = "A";
        Queda_meio("A", "Z");
        _vm.Editor.ModoApps = ModoOpcional.Claro;
        _vm.SalvarPerfilCommand.Execute(null);
        Assert.Equal(["A", "B", "C"], _a.Perfis.Nomes());
        Assert.Equal(Modo.Claro, _a.Perfis.Carregar("A").Nativo!.ModoApps);
    }

    private void Queda_meio(string de, string para)
    {
        Marcar(de, para);
        File.WriteAllText(Path.Combine(_a.Perfis.Pasta, de, "perfil.json"), PerfilJson.Escrever(_a.Perfis.Carregar(de) with { Nome = para }));
    }
}
