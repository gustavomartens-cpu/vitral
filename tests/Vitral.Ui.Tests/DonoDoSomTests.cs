using Vitral.Ui.Barra;

namespace Vitral.Ui.Tests;

public sealed class DonoDoSomTests
{
    private static ProcessoSom P(string caminho, string? appId = null) => new(caminho, appId);

    [Fact]
    public void App_comum_e_dono_do_proprio_som() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"C:\VLC\vlc.exe"), P(@"C:\Windows\explorer.exe")]));

    [Fact]
    public void Processo_filho_do_mesmo_executavel_sobe_ate_o_primeiro() =>
        Assert.Equal(2, DonoDoSom.Escolher([P(@"C:\G\chrome.exe"), P(@"C:\G\chrome.exe"), P(@"c:\g\CHROME.exe"), P(@"C:\Windows\explorer.exe")]));

    [Fact]
    public void Ajudante_na_pasta_do_app_com_o_nome_dele_conta_como_o_app() =>
        Assert.Equal(2, DonoDoSom.Escolher([P(@"G:\Steam\bin\cef\steamwebhelper.exe"), P(@"G:\Steam\bin\cef\steamwebhelper.exe"), P(@"G:\Steam\steam.exe")]));

    [Fact]
    public void Jogo_aberto_pela_Steam_continua_sendo_o_jogo() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"G:\Steam\steamapps\common\Jogo\jogo.exe"), P(@"G:\Steam\steam.exe")]));

    [Fact]
    public void Jogo_da_Steam_com_nome_parecido_continua_sendo_o_jogo() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"G:\Steam\steamapps\common\SteamWorld Dig\SteamWorldDig.exe"), P(@"G:\Steam\steam.exe")]));

    [Fact]
    public void Nome_parecido_em_outra_pasta_nao_junta() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"G:\Steam2\steamgame.exe"), P(@"G:\Steam\steam.exe")]));

    [Fact]
    public void Navegador_aberto_por_outro_app_continua_sendo_o_navegador() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"C:\Google\chrome.exe"), P(@"C:\Claude\claude.exe")]));

    [Fact]
    public void WebView2_conta_como_o_app_que_o_abriu() =>
        Assert.Equal(2, DonoDoSom.Escolher([P(@"C:\Edge\msedgewebview2.exe"), P(@"C:\Edge\msedgewebview2.exe"), P(@"C:\Zap\WhatsApp.Root.exe"), P(@"C:\Windows\svchost.exe")]));

    [Fact]
    public void WebView2_sem_pai_fica_com_o_proprio() =>
        Assert.Equal(0, DonoDoSom.Escolher([P(@"C:\Edge\msedgewebview2.exe")]));

    [Fact]
    public void Chave_da_loja_e_o_app_id_e_a_dos_outros_o_caminho_sem_versao()
    {
        Assert.Equal(DonoDoSom.Chave(P(@"C:\x\a.exe", "Fam!App")), DonoDoSom.Chave(P(@"C:\y\b.exe", "fam!app")));
        Assert.Equal(DonoDoSom.Chave(P(@"C:\x\A.exe")), DonoDoSom.Chave(P(@"c:\X\a.exe")));
        Assert.Equal(DonoDoSom.Chave(P(@"C:\P\WindowsApps\N_1.0_x64__ed\a.exe")), DonoDoSom.Chave(P(@"C:\P\WindowsApps\N_2.0_x64__ed\a.exe")));
    }

    [Theory]
    [InlineData("Spotify", "s", "d", @"C:\a.exe", "Spotify")]
    [InlineData(null, "Sessão", "d", @"C:\a.exe", "Sessão")]
    [InlineData(null, "@%SystemRoot%\\x.dll,-2", "Google Chrome", @"C:\a.exe", "Google Chrome")]
    [InlineData(null, " ", "", @"C:\jogos\meuJogo.exe", "MeuJogo")]
    [InlineData(null, null, null, "", "App sem nome")]
    public void Nome_segue_a_ordem_das_reservas(string? loja, string? sessao, string? descricao, string caminho, string esperado) =>
        Assert.Equal(esperado, DonoDoSom.Nome(loja, sessao, descricao, caminho));
}
