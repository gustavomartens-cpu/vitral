using Vitral.Core.Perfis;

namespace Vitral.Core.Tests;

/// Excluir perfil (spec de 01/01/2027), com uma Lixeira falsa: uma pasta ao lado.
public sealed class ExcluirPerfilTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private readonly RepositorioPerfis _perfis;
    private string Lixo => Path.Combine(_pasta, "lixeira");

    public ExcluirPerfilTests()
    {
        Directory.CreateDirectory(Lixo);
        _perfis = new RepositorioPerfis(Path.Combine(_pasta, "perfis"));
    }

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private void ParaLixeira(string pasta) => Directory.Move(pasta, Path.Combine(Lixo, Path.GetFileName(pasta)));

    /// Um perfil com duas imagens; devolve os caminhos delas.
    private (string A, string B) Criar(string nome)
    {
        string G(byte semente)
        {
            string f = Path.Combine(_pasta, $"o{semente}.jpg");
            File.WriteAllBytes(f, [0xFF, 0xD8, 0xFF, semente]);
            return _perfis.GuardarImagem(nome, f);
        }
        var (a, b) = (G(1), G(2));
        _perfis.Salvar(new Perfil(4, nome, null, null, Papel: new PapelPerfil(a, [new("m", b)])));
        return (_perfis.CaminhoDaImagem(nome, a)!, _perfis.CaminhoDaImagem(nome, b)!);
    }

    private string[] Pastas() => [.. Directory.GetDirectories(_perfis.Pasta).Select(d => Path.GetFileName(d)!)];

    [Fact]
    public void A_pasta_inteira_vai_para_a_lixeira_e_restaurar_traz_o_perfil()
    {
        Criar("Um");
        Criar("Outro");
        _perfis.Excluir("UM", ParaLixeira, []);
        Assert.Equal(["Outro"], _perfis.Nomes());
        Assert.Equal(["Outro"], Pastas());
        string noLixo = Directory.GetDirectories(Lixo).Single();
        Assert.Equal(2, Directory.GetFiles(Path.Combine(noLixo, "papel")).Length);
        Directory.Move(noLixo, Path.Combine(_perfis.Pasta, "Um"));
        Assert.Equal(["Outro", "Um"], _perfis.Nomes());
    }

    [Fact]
    public void Diz_se_o_perfil_tem_imagem()
    {
        Criar("Um");
        _perfis.Salvar(new Perfil(4, "Sem", null, null));
        Assert.True(_perfis.TemImagens("Um"));
        Assert.False(_perfis.TemImagens("Sem"));
    }

    [Fact]
    public void Lixeira_que_falha_nao_apaga_nada_nem_deixa_sobra()
    {
        var (a, b) = Criar("Um");
        Assert.Throws<IOException>(() => _perfis.Excluir("Um", _ => throw new IOException("sem Lixeira"), [a]));
        Assert.Equal(["Um"], _perfis.Nomes());
        Assert.Equal(["Um"], Pastas());
        Assert.True(File.Exists(a) && File.Exists(b));
    }

    /// O Windows disse que mandou, mas a pasta continua no lugar.
    [Fact]
    public void Lixeira_que_nao_leva_e_erro()
    {
        Criar("Um");
        Assert.Throws<IOException>(() => _perfis.Excluir("Um", _ => { }, []));
        Assert.Equal(["Um"], _perfis.Nomes());
    }

    [Fact]
    public void Perfil_que_ja_sumiu_e_erro()
    {
        bool mandou = false;
        Assert.Throws<FileNotFoundException>(() => _perfis.Excluir("Nada", _ => mandou = true, []));
        Assert.False(mandou);
    }

    [Fact]
    public void Imagem_na_tela_continua_no_mesmo_caminho_e_sai_depois()
    {
        var (a, b) = Criar("Um");
        _perfis.Excluir("Um", ParaLixeira, [a.ToUpperInvariant()]);
        Assert.Empty(_perfis.Nomes());
        Assert.False(_perfis.Existe("Um"));
        Assert.Equal(["Um"], Pastas());
        Assert.Equal([0xFF, 0xD8, 0xFF, 1], File.ReadAllBytes(a));
        Assert.False(File.Exists(b));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(Lixo, "Um", "papel")).Length); // na Lixeira, o perfil está inteiro

        _perfis.LimparSobras([a]);
        Assert.True(File.Exists(a));
        _perfis.LimparSobras([]);
        Assert.Empty(Pastas());
    }

    [Fact]
    public void Sem_guardar_a_imagem_na_tela_nao_comeca()
    {
        var (a, _) = Criar("Um");
        bool mandou = false;
        using (File.Open(a, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => _perfis.Excluir("Um", _ => mandou = true, [a]));
        Assert.False(mandou);
        Assert.Equal(["Um"], Pastas());
    }

    /// Nome feito só de pontos é caminho para o Windows: ".." seria a pasta do Vitral inteira.
    [Theory, InlineData("."), InlineData(".."), InlineData(" .. "), InlineData("...")]
    public void Nome_so_de_pontos_fica_na_propria_pasta(string nome)
    {
        Criar("Outro");
        _perfis.Salvar(new Perfil(4, nome, null, null));
        Assert.Equal(2, _perfis.Nomes().Count);
        string? mandada = null;
        _perfis.Excluir(nome, p => { mandada = Path.GetFullPath(p); ParaLixeira(p); }, []);
        Assert.Equal(Path.GetFullPath(_perfis.Pasta), Path.GetDirectoryName(mandada));
        Assert.Equal(["Outro"], _perfis.Nomes());
    }

    /// O Windows cria a pasta "Teste", mas o caminho guardado continua com o ponto.
    [Fact]
    public void Ponto_no_fim_do_nome_nao_perde_a_imagem_na_tela()
    {
        var (a, b) = Criar("Teste.");
        Assert.Contains("Teste.", a);
        _perfis.Excluir("Teste.", p => ParaLixeira(Path.GetFullPath(p)), [a]);
        _perfis.LimparSobras([a]);
        Assert.True(File.Exists(a));
        Assert.False(File.Exists(b));
    }

    [Fact]
    public void Recriar_com_o_mesmo_nome_aproveita_a_sobra()
    {
        var (a, _) = Criar("Um");
        _perfis.Excluir("Um", ParaLixeira, [a]);
        _perfis.Salvar(new Perfil(4, "Um", null, null));
        _perfis.LimparSobras([]);
        Assert.Equal(["Um"], _perfis.Nomes());
    }

    [Fact]
    public void A_limpeza_so_toca_no_que_e_do_Vitral()
    {
        string Pasta(params string[] arquivos)
        {
            string p = Path.Combine(_perfis.Pasta, Guid.NewGuid().ToString("N"));
            foreach (string f in arquivos)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(p, f))!);
                File.WriteAllText(Path.Combine(p, f), "");
            }
            return p;
        }
        string sobra = Pasta(@"papel\0123456789abcdef.jpg");
        string[] ficam =
        [
            Pasta(@"papel\0123456789abcdef.jpg", "anotações.txt"), Pasta(@"papel\foto.jpg"), Pasta("solto.txt"),
            Pasta(@"papel\0123456789abcdef.jpg", @"papel\sub\0123456789abcdef.jpg"), Pasta(@"papel\0123456789abcdef.jpg", "perfil.json"),
            Pasta(@"papel\0123456789abcdef.jpg", @"outra\x.txt"),
        ];
        _perfis.LimparSobras([]);
        Assert.False(Directory.Exists(sobra));
        Assert.All(ficam, p => Assert.True(Directory.Exists(p)));
        new RepositorioPerfis(Path.Combine(_pasta, "nenhuma")).LimparSobras([]);
    }
}
