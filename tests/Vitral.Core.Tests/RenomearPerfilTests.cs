using Vitral.Core.Perfis;

namespace Vitral.Core.Tests;

/// Renomear perfil no disco (spec de 01/01/2027).
public sealed class RenomearPerfilTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private readonly RepositorioPerfis _perfis;

    public RenomearPerfilTests()
    {
        Directory.CreateDirectory(_pasta);
        _perfis = new RepositorioPerfis(Path.Combine(_pasta, "perfis"));
    }

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string Criar(string nome, byte semente = 1)
    {
        string f = Path.Combine(_pasta, $"o{semente}.jpg");
        File.WriteAllBytes(f, [0xFF, 0xD8, 0xFF, semente]);
        string a = _perfis.GuardarImagem(nome, f);
        _perfis.Salvar(new Perfil(4, nome, "build", null, Papel: new PapelPerfil(a)));
        return _perfis.CaminhoDaImagem(nome, a)!;
    }

    private string[] Pastas() => [.. Directory.GetDirectories(_perfis.Pasta).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal)];

    [Fact]
    public void Nome_pasta_e_imagens_mudam_juntos()
    {
        string imagem = Path.GetFileName(Criar("Um"));
        _perfis.Renomear("Um", "Dois", []);
        Assert.Equal(["Dois"], _perfis.Nomes());
        Assert.Equal(["Dois"], Pastas());
        Assert.Equal("build", _perfis.Carregar("Dois").BuildTestada);
        Assert.NotNull(_perfis.CaminhoDaImagem("Dois", imagem));
    }

    [Theory]
    [InlineData("doca", "Doca")]
    [InlineData("mare", "maré")]
    [InlineData("a_b", "a/b")]
    [InlineData("a/b", "a:b")]
    [InlineData("Teste", "Teste.")]
    [InlineData("Teste", "Teste..")]
    [InlineData("Teste", "Teste. .")]
    [InlineData("Teste.", "Teste")]
    [InlineData("Um", "..")]
    [InlineData("Um", "...")]
    public void So_grafia_sinais_ou_pontos(string de, string para)
    {
        string imagem = Path.GetFileName(Criar(de));
        _perfis.Renomear(de, para, []);
        Assert.Equal([para], _perfis.Nomes());
        Assert.Equal(para, _perfis.Carregar(para).Nome);
        Assert.NotNull(_perfis.CaminhoDaImagem(para, imagem));
        Assert.Single(Pastas());
    }

    [Fact]
    public void A_pasta_acompanha_as_maiusculas()
    {
        Criar("doca");
        _perfis.Renomear("doca", "Doca", []);
        Assert.Equal(["Doca"], Pastas());
    }

    /// O perfil.json novo já estava escrito quando o resto falhou.
    [Fact]
    public void Repor_o_nome_antigo_dentro_do_arquivo()
    {
        Criar("Um");
        File.WriteAllText(Path.Combine(_perfis.Pasta, "Um", "perfil.json"), PerfilJson.Escrever(_perfis.Carregar("Um") with { Nome = "Dois" }));
        _perfis.Renomear("Um", "Um", []);
        Assert.Equal(["Um"], _perfis.Nomes());
    }

    [Theory]
    [InlineData("Dois")]
    [InlineData("DOIS")]
    public void Nunca_por_cima_de_outro(string para)
    {
        Criar("Um");
        Criar("Dois", 2);
        Assert.Throws<IOException>(() => _perfis.Renomear("Um", para, []));
        Assert.Equal(["Dois", "Um"], _perfis.Nomes());
        Assert.Equal("Um", _perfis.Carregar("Um").Nome);
    }

    [Fact]
    public void Mesma_pasta_de_outro_perfil_tambem_nao()
    {
        Criar("a_b");
        Criar("Um", 2);
        Assert.Throws<IOException>(() => _perfis.Renomear("Um", "a/b", []));
        Assert.Equal(["a_b", "Um"], _perfis.Nomes());
        Assert.True(RepositorioPerfis.MesmaPasta("a/b", "A_B"));
        Assert.False(RepositorioPerfis.MesmaPasta("ab", "a_b"));
    }

    [Fact]
    public void Imagem_em_uso_fica_no_lugar_antigo_ate_a_limpeza()
    {
        string a = Criar("Um");
        _perfis.Renomear("Um", "Dois", [a]);
        Assert.True(File.Exists(a));
        Assert.Equal(["Dois"], _perfis.Nomes());
        Assert.NotNull(_perfis.CaminhoDaImagem("Dois", Path.GetFileName(a)));
        _perfis.LimparSobras([a]);
        Assert.True(File.Exists(a));
        _perfis.LimparSobras([]);
        Assert.Equal(["Dois"], Pastas());
    }

    /// O nome antigo ainda guarda a cópia da imagem que está na tela.
    [Fact]
    public void Renomear_e_voltar_atras()
    {
        string a = Criar("Um");
        _perfis.Renomear("Um", "Dois", [a]);
        _perfis.Renomear("Dois", "Um", [a]);
        Assert.Equal(["Um"], _perfis.Nomes());
        Assert.True(File.Exists(a));
        Assert.Equal(["Um"], Pastas());
    }

    /// A sobra é de outro perfil, excluído com a imagem na tela.
    [Fact]
    public void Nome_de_um_excluido_com_a_imagem_na_tela()
    {
        string a = Criar("Velho", 1);
        File.Delete(Path.Combine(_perfis.Pasta, "Velho", "perfil.json"));
        string b = Criar("Um", 2);
        _perfis.Renomear("Um", "Velho", [a]);
        Assert.True(File.Exists(a));
        Assert.NotNull(_perfis.CaminhoDaImagem("Velho", Path.GetFileName(b)));
        Assert.Equal(["Velho"], Pastas());
    }

    [Fact]
    public void Pasta_que_nao_e_do_Vitral_impede()
    {
        Criar("Um");
        string minha = Path.Combine(_perfis.Pasta, "Dois");
        Directory.CreateDirectory(minha);
        File.WriteAllText(Path.Combine(minha, "nota.txt"), "x");
        Assert.Throws<IOException>(() => _perfis.Renomear("Um", "Dois", []));
        Assert.Equal("Um", _perfis.Carregar("Um").Nome);
        Assert.True(File.Exists(Path.Combine(minha, "nota.txt")));
        Assert.Equal(["Dois", "Um"], Pastas());
    }

    [Fact]
    public void Arquivo_preso_deixa_tudo_como_estava()
    {
        string a = Criar("Um"), velha = Criar("Dois", 2);
        File.Delete(Path.Combine(_perfis.Pasta, "Dois", "perfil.json")); // uma sobra no nome novo
        using (File.Open(a, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => _perfis.Renomear("Um", "Dois", [a, velha]));
        Assert.Equal(["Um"], _perfis.Nomes());
        Assert.Equal("Um", _perfis.Carregar("Um").Nome);
        Assert.True(File.Exists(a) && File.Exists(velha));
        Assert.Equal(["Dois", "Um"], Pastas());
    }

    [Fact]
    public void Perfil_json_preso_deixa_tudo_como_estava()
    {
        Criar("Um");
        using (File.Open(Path.Combine(_perfis.Pasta, "Um", "perfil.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => _perfis.Renomear("Um", "Dois", []));
        Assert.Equal(["Um"], _perfis.Nomes());
        Assert.Equal(["Um"], Pastas());
        Assert.Empty(Directory.GetFiles(Path.Combine(_perfis.Pasta, "Um"), "*.tmp"));
    }

    /// O Windows guarda o caminho sem o ponto; a pasta do perfil "Um." é a mesma.
    [Fact]
    public void Limpar_depois_de_ganhar_um_ponto_nao_apaga_a_imagem_na_tela()
    {
        string a = Criar("Um");
        _perfis.Renomear("Um", "Um.", [a]);
        _perfis.LimparImagens(_perfis.Carregar("Um.") with { Papel = null }, [a]);
        Assert.True(File.Exists(a));
    }

    [Fact]
    public async Task Preso_so_por_um_instante_nao_impede()
    {
        string a = Criar("Um");
        var preso = File.Open(a, FileMode.Open, FileAccess.Read, FileShare.Read);
        var solta = Task.Run(async () => { await Task.Delay(150); preso.Dispose(); });
        _perfis.Renomear("Um", "Dois", [a]);
        Assert.Equal(["Dois"], _perfis.Nomes());
        await solta;
    }

    [Fact]
    public void Perfil_que_sumiu() => Assert.Throws<FileNotFoundException>(() => _perfis.Renomear("Nada", "Dois", []));
}
