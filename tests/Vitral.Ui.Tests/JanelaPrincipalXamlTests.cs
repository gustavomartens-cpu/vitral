using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vitral.Ui.Tests;

/// O acabamento das janelas, lido dos próprios XAML (spec do acabamento, 25/12/2026): impede a volta de tamanhos soltos,
/// caixas no visual padrão do Windows e controles sem nome para o leitor de tela.
public sealed class JanelaPrincipalXamlTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string[] Arquivos =
        ["JanelaPrincipal.xaml", "JanelaConfiguracoes.xaml", "JanelaContagem.xaml", "JanelaExcluir.xaml", "Agenda/JanelaContas.xaml", "Agenda/JanelaAgendas.xaml"];

    public static TheoryData<string> Janelas => [.. Arquivos];

    public static TheoryData<string> JanelasEEstilos => [.. Arquivos, "Tema/Estilos.xaml"];

    private static string Caminho(string arquivo, [CallerFilePath] string aqui = "") =>
        Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", "src", "Vitral.App", arquivo);

    private static XElement Ler(string arquivo) => XDocument.Load(Caminho(arquivo)).Root!;
    private static IEnumerable<XElement> Todos(XElement raiz, string nome) => raiz.Descendants().Where(e => e.Name.LocalName == nome);
    private static string? Nome(XElement e) => (string?)e.Attribute("AutomationProperties.Name");
    private static string Estilo(XElement e) => (string?)e.Attribute("Style") ?? "";

    [Theory, MemberData(nameof(JanelasEEstilos))]
    public void Tamanhos_de_letra_vem_da_escala(string arquivo)
    {
        string xaml = File.ReadAllText(Caminho(arquivo));
        Assert.Empty(Regex.Matches(xaml, "FontSize(=\"|\" Value=\")[0-9.]+\"").Select(m => m.Value));
    }

    /// 1, 2 e 9 são meias alturas (sublinhado, trilhos, etiqueta e chave), não cantos da escala.
    [Theory, MemberData(nameof(JanelasEEstilos))]
    public void Cantos_vem_da_escala(string arquivo)
    {
        string xaml = File.ReadAllText(Caminho(arquivo));
        Assert.Empty(Regex.Matches(xaml, "CornerRadius(=\"|\" Value=\")([0-9.]+)\"").Where(m => m.Groups[2].Value is not ("1" or "2" or "9")).Select(m => m.Value));
    }

    [Theory, MemberData(nameof(Janelas))]
    public void Toda_caixa_de_marcar_tem_o_estilo_do_Vitral(string arquivo) =>
        Assert.All(Todos(Ler(arquivo), "CheckBox"), c => Assert.Contains(Estilo(c), new[] { "{StaticResource Caixa}", "{StaticResource Chave}" }));

    [Theory, MemberData(nameof(Janelas))]
    public void Seletores_e_botoes_de_icone_tem_nome_para_o_leitor_de_tela(string arquivo)
    {
        var raiz = Ler(arquivo);
        Assert.All(Todos(raiz, "ListBox").Concat(Todos(raiz, "Slider")).Concat(Todos(raiz, "TextBox")), e => Assert.False(string.IsNullOrWhiteSpace(Nome(e)), e.ToString()));
        Assert.All(Todos(raiz, "Button").Where(b => b.Attribute("Content") is null || Estilo(b).Contains("BotaoIcone")).Where(b => Estilo(b) != "{StaticResource BotaoCor}"),
            e => Assert.False(string.IsNullOrWhiteSpace(Nome(e)), e.ToString()));
    }

    [Fact]
    public void O_estilo_do_quadrado_de_cor_da_o_nome_dele() =>
        Assert.Contains(Todos(Ler("Tema/Estilos.xaml"), "Style").Single(e => (string?)e.Attribute(X + "Key") == "BotaoCor").Elements(),
            e => (string?)e.Attribute("Property") == "AutomationProperties.Name");

    /// Seletor na coluna da direita de uma linha: termina junto da borda do cartão.
    [Theory, MemberData(nameof(Janelas))]
    public void Seletores_das_linhas_terminam_a_direita(string arquivo) =>
        Assert.All(Todos(Ler(arquivo), "ListBox").Where(e => (string?)e.Attribute("Grid.Column") == "1"), e => Assert.Equal("{StaticResource SeletorLinha}", Estilo(e)));

    [Fact]
    public void As_abas_mostram_o_conteudo_ao_leitor_de_tela() =>
        Assert.Contains(Todos(Ler("Tema/Estilos.xaml"), "ContentPresenter"), e => (string?)e.Attribute(X + "Name") == "PART_SelectedContentHost");

    [Fact]
    public void Nao_mexer_aparece_por_extenso() => Assert.DoesNotContain("Value=\"—\"", File.ReadAllText(Caminho("Tema/Estilos.xaml")));

    [Fact]
    public void O_texto_da_barra_do_topo_fala_do_que_existe_hoje() =>
        Assert.DoesNotContain("Três ilhas", File.ReadAllText(Caminho("JanelaPrincipal.xaml")));

    [Fact]
    public void Enter_e_Esc_na_pergunta_de_excluir_cancelam()
    {
        var botoes = Todos(Ler("JanelaExcluir.xaml"), "Button").ToDictionary(b => (string)b.Attribute("Content")!);
        Assert.Equal(("True", "True"), ((string?)botoes["Cancelar"].Attribute("IsDefault"), (string?)botoes["Cancelar"].Attribute("IsCancel")));
        Assert.Null(botoes["Excluir"].Attribute("IsDefault"));
    }

    [Fact]
    public void Excluir_e_renomear_estao_no_menu_dos_tres_pontos_e_no_da_lista()
    {
        foreach (string item in new[] { "Renomear…", "Excluir perfil…" })
            Assert.Equal(2, Todos(Ler("JanelaPrincipal.xaml"), "MenuItem").Count(m => (string?)m.Attribute("Header") == item));
    }

    /// Nome e linha de apoio juntos: só "Maré" não diz como é o visual.
    [Fact]
    public void Os_cartoes_da_galeria_dizem_nome_e_tipo()
    {
        var estilo = Todos(Ler("Tema/Estilos.xaml"), "Style").Single(e => (string?)e.Attribute(X + "Key") == "GradeVisuais");
        Assert.Contains(Todos(estilo, "Setter"), e => (string?)e.Attribute("Property") == "AutomationProperties.Name" && (string?)e.Attribute("Value") == "{Binding NomeAcessivel}");
    }

    /// Os campos do "personalizar" se repetem na doca, no notch e nas ilhas: o nome diz de qual parte é cada um.
    [Fact]
    public void Campos_da_aparencia_dizem_de_qual_parte_sao()
    {
        var campos = Todos(Ler("JanelaPrincipal.xaml"), "DataTemplate").Single(e => (string?)e.Attribute(X + "Key") == "CamposAparencia");
        var controles = campos.Descendants().Where(e => e.Name.LocalName is "ListBox" or "Slider" || (string?)e.Attribute("Click") == "TransparenciaDoTema_Click").ToList();
        Assert.Equal(6, controles.Count);
        Assert.All(controles, e => Assert.Contains("{Binding DeQuem, StringFormat=", Nome(e) ?? ""));
    }

    [Fact]
    public void As_grades_de_temas_e_de_visuais_se_ajustam_a_largura()
    {
        var estilos = Todos(Ler("Tema/Estilos.xaml"), "Style").ToList();
        foreach (var (grade, conversor) in new[] { ("GradeTemas", "ColunasDeTemas"), ("GradeVisuais", "ColunasDeVisuais") })
            Assert.Contains(conversor, (string?)Todos(estilos.Single(e => (string?)e.Attribute(X + "Key") == grade), "UniformGrid").Single().Attribute("Columns"));
    }
}
