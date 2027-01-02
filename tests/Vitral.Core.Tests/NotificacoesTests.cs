using System.Diagnostics;
using Vitral.Core.Notificacoes;

namespace Vitral.Core.Tests;

public sealed class NotificacoesTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 2, 10, 0, 0, TimeSpan.FromHours(-3));

    private static NotificacaoApp N(uint id, string app, double minutosAtras, string nome = "") =>
        new(id, app, nome.Length > 0 ? nome : app, "Título", "Texto", Agora.AddMinutes(-minutosAtras));

    [Fact]
    public void Filtra_o_app_do_Claude()
    {
        var lista = RegrasNotificacoes.Filtrar([N(1, "Chrome", 1), N(2, "Claude_pzs8sxrjxfjjc!Claude", 1)]);
        Assert.Equal([1u], lista.Select(n => n.Id));
    }

    [Fact]
    public void Agrupa_por_app_com_o_mais_recente_em_cima()
    {
        var grupos = RegrasNotificacoes.Agrupar([N(1, "Chrome", 30), N(2, "Email", 5), N(3, "Chrome", 2), N(4, "Email", 50)]);
        Assert.Equal(["Chrome", "Email"], grupos.Select(g => g.AppId));
        Assert.Equal([3u, 1u], grupos[0].Itens.Select(n => n.Id));
        Assert.Equal([2u, 4u], grupos[1].Itens.Select(n => n.Id));
    }

    [Fact]
    public void Diferenca_entre_leituras()
    {
        NotificacaoApp[] antes = [N(1, "Chrome", 10), N(2, "Email", 5)];
        NotificacaoApp[] agora = [N(2, "Email", 5), N(3, "Xbox", 0)];
        var (novas, sumidas) = RegrasNotificacoes.Diferenca(antes, agora);
        Assert.Equal([3u], novas.Select(n => n.Id));
        Assert.Equal([1u], sumidas);
    }

    [Theory]
    [InlineData(0.5, "agora")]
    [InlineData(5, "há 5 min")]
    [InlineData(180, "há 3 h")]
    [InlineData(2 * 24 * 60, "31/10 10:00")]
    public void Ha_quanto_tempo(double minutosAtras, string texto) =>
        Assert.Equal(texto, RegrasNotificacoes.HaQuanto(Agora.AddMinutes(-minutosAtras), Agora));

    [Fact]
    public void Textos_dos_estados()
    {
        Assert.Null(RegrasNotificacoes.Texto(EstadoNotificacoes.Ligado));
        Assert.Equal("Ligue o modo de desenvolvedor do Windows (Configurações > Sistema > Para desenvolvedores) para o Vitral mostrar as notificações.",
            RegrasNotificacoes.Texto(EstadoNotificacoes.SemIdentidade));
        Assert.Equal("O Windows não deixou o Vitral ler as notificações. Permita em Configurações > Privacidade > Notificações.",
            RegrasNotificacoes.Texto(EstadoNotificacoes.SemPermissao));
    }

    [Fact]
    public void Nao_registra_de_novo_com_a_mesma_pasta()
    {
        Assert.False(RegrasNotificacoes.PrecisaRegistrar(@"C:\a\current", @"C:\a\current"));
        Assert.False(RegrasNotificacoes.PrecisaRegistrar(@"C:\A\Current\", @"c:\a\current"));
        Assert.True(RegrasNotificacoes.PrecisaRegistrar(@"C:\a\current", @"G:\dev\vitral\bin"));
        Assert.True(RegrasNotificacoes.PrecisaRegistrar(null, @"C:\a\current"));
    }

    [Fact]
    public void Cala_os_apps_menos_os_ja_calados()
    {
        var cala = RegrasNotificacoes.ParaCalar([("Chrome", null), ("Microsoft.SkyDrive.Desktop", 0), ("Claude_pzs8sxrjxfjjc!Claude", null), ("Email", 1)]);
        // O Claude também: os avisos dele vêm pelos ganchos no notch, e o balão do Windows seria repetição (02/11).
        Assert.Equal(["Chrome", "Claude_pzs8sxrjxfjjc!Claude", "Email"], cala);
    }

    [Fact]
    public void Nao_cala_chamadas_alarmes_sistema_nem_o_proprio_Vitral()
    {
        var cala = RegrasNotificacoes.ParaCalar([
            ("Microsoft.YourPhone_8wekyb3d8bbwe!App", null), ("Microsoft.WindowsAlarms_8wekyb3d8bbwe!App", null),
            ("Windows.SystemToast.AutoPlay", null), ("com.squirrel.Teams.Teams", null), ("MSTeams_8wekyb3d8bbwe!MSTeams", null),
            ("Vitral_de7xjxk7y8pxy!Vitral", null), ("Chrome", null),
        ]);
        Assert.Equal(["Chrome"], cala);
    }

    [Theory]
    [InlineData(EstadoNotificacoes.Ligado, true, true, true)]
    [InlineData(EstadoNotificacoes.Ligado, false, true, false)]
    [InlineData(EstadoNotificacoes.Ligado, true, false, false)]
    [InlineData(EstadoNotificacoes.SemPermissao, true, true, false)]
    public void So_cala_com_a_leitura_funcionando_e_o_notch_na_tela(EstadoNotificacoes estado, bool leu, bool notch, bool cala) =>
        Assert.Equal(cala, RegrasNotificacoes.DeveCalar(estado, leu, notch));

    [Fact]
    public void Restaura_o_que_ficou_ligado()
    {
        Assert.Equal(["A", "B"], RegrasNotificacoes.ParaDevolver(["A", "B"]));
        Assert.Empty(RegrasNotificacoes.ParaDevolver(null));
    }

    private const string Realtek = "RealtekSemiconductorCorp.RealtekAudioControl_dt26b99r8h8gj!App";

    [Fact]
    public void Realtek_nao_e_calado()
    {
        // O "que dispositivo você conectou?" do fone precisa dos botões do balão (Gustavo, 15/11/2026).
        Assert.Empty(RegrasNotificacoes.ParaCalar([(Realtek, null)]));
    }

    [Fact]
    public void Calado_que_virou_excecao_volta_na_hora()
    {
        Assert.Equal([Realtek], RegrasNotificacoes.ExcecoesCaladas([Realtek, "Chrome"]));
        Assert.Empty(RegrasNotificacoes.ExcecoesCaladas(null));
    }

    [Fact]
    public void Devolve_tambem_os_marcados_no_registro()
    {
        // Uma versão antiga regravou o config sem a lista: a marca no registro ainda acha o que foi calado.
        var (devolver, soMarca) = RegrasNotificacoes.ParaDevolver(["A", "B"], [("b", 0), ("C", 0)]);
        Assert.Equal(["A", "B", "C"], devolver);
        Assert.Empty(soMarca);
        Assert.Equal(["C"], RegrasNotificacoes.ParaDevolver(null, [("C", 0)]).Devolver);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void Marca_velha_nao_mexe_no_balao(int? showBanner)
    {
        // A marca ficou de uma rodada que outra versão devolveu; o balão foi religado (ou é o padrão) e o usuário pode
        // tê-lo calado depois por conta própria: só a marca sai (revisão das sobras, I1).
        var (devolver, soMarca) = RegrasNotificacoes.ParaDevolver(null, [("Slack", showBanner)]);
        Assert.Empty(devolver);
        Assert.Equal(["Slack"], soMarca);
    }

    [Fact]
    public void Muitas_e_sem_icone()
    {
        var muitas = Enumerable.Range(1, 150).Select(i => N((uint)i, $"App{i % 20}", i)).ToList();
        muitas.Add(new NotificacaoApp(999, "SemNome", "", null, null, Agora));
        var relogio = Stopwatch.StartNew();
        var grupos = RegrasNotificacoes.Agrupar(muitas);
        Assert.True(relogio.ElapsedMilliseconds < 50, $"{relogio.ElapsedMilliseconds} ms");
        Assert.Equal(21, grupos.Count);
        Assert.Equal("SemNome", grupos.Single(g => g.AppId == "SemNome").NomeApp);
    }
}

public sealed class AvisosIguaisTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 1, 10, 0, 0, TimeSpan.FromHours(-3));
    private static NotificacaoApp N(uint id, string? titulo, string? texto, double min) => new(id, "App", "App", titulo, texto, Agora.AddMinutes(-min));

    [Fact]
    public void Iguais_viram_um_so_mesmo_alternados()
    {
        var juntos = RegrasNotificacoes.JuntarIguais([N(1, "Equilibrado", null, 30), N(2, "Desempenho", null, 20), N(3, "Equilibrado", null, 10), N(4, "Desempenho", null, 40)]);
        Assert.Equal([[3u, 1u], [2u, 4u]], juntos.Select(j => j.Select(n => n.Id).ToArray()));
    }

    [Fact]
    public void Texto_diferente_nao_junta()
    {
        Assert.Equal(2, RegrasNotificacoes.JuntarIguais([N(1, "Ana", "oi", 1), N(2, "Ana", "tudo bem?", 2)]).Count);
        Assert.Equal(2, RegrasNotificacoes.JuntarIguais([N(1, "ana", null, 1), N(2, "Ana", null, 2)]).Count);
    }

    [Fact]
    public void Espaco_nas_pontas_e_texto_vazio_nao_separam() =>
        Assert.Single(RegrasNotificacoes.JuntarIguais([N(1, "Ana ", "", 1), N(2, "Ana", null, 2), N(3, " Ana", "  ", 3)]));

    [Theory]
    [InlineData("Alienware Command Center", "A")]
    [InlineData("  émile", "É")]
    [InlineData("(Beta) 7zip", "B")]
    [InlineData("7zip", "7")]
    [InlineData("", null)]
    [InlineData("…", null)]
    public void Inicial_do_app(string nome, string? inicial) => Assert.Equal(inicial, RegrasNotificacoes.Inicial(nome));
}

public sealed class RegrasIconeTests
{
    /// Imagem transparente com um retângulo da cor dada (BGRA pré-multiplicado, opaco).
    private static byte[] Imagem(int l, int a, int x0, int y0, int x1, int y1, byte cor)
    {
        var p = new byte[l * a * 4];
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                (p[(y * l + x) * 4], p[(y * l + x) * 4 + 1], p[(y * l + x) * 4 + 2], p[(y * l + x) * 4 + 3]) = (cor, cor, cor, 255);
        return p;
    }

    [Fact]
    public void Corta_a_sobra_e_fica_quadrado()
    {
        Assert.Equal((40, 50, 60), RegrasIcone.Desenho(Imagem(150, 150, 40, 60, 99, 99, 200), 150, 150)); // 60x40 no meio de 60x60
        Assert.Equal((0, 0, 32), RegrasIcone.Desenho(Imagem(32, 32, 0, 0, 31, 31, 200), 32, 32));
    }

    [Fact]
    public void Quadrado_nao_sai_da_imagem() =>
        Assert.Equal((0, 0, 100), RegrasIcone.Desenho(Imagem(100, 100, 0, 0, 99, 9, 200), 100, 100));

    [Fact]
    public void Imagem_vazia_nao_tem_desenho() => Assert.Null(RegrasIcone.Desenho(new byte[16 * 16 * 4], 16, 16));

    [Fact]
    public void Desenho_maior_que_o_lado_menor_fica_inteiro() =>
        Assert.Null(RegrasIcone.Desenho(Imagem(40, 20, 0, 0, 39, 19, 200), 40, 20)); // não cabe num quadrado: sem corte

    [Theory]
    [InlineData(20, true, true)]    // preto no escuro
    [InlineData(20, false, false)]
    [InlineData(250, true, false)]
    [InlineData(250, false, true)]  // branco no claro
    [InlineData(128, true, false)]
    [InlineData(128, false, false)]
    public void Fundo_contrario_so_quando_some(byte cor, bool temaEscuro, bool precisa) =>
        Assert.Equal(precisa, RegrasIcone.PrecisaFundo(Imagem(16, 16, 4, 4, 12, 12, cor), temaEscuro));

    [Fact]
    public void Imagem_toda_transparente_nao_tem_desenho()
    {
        Assert.False(RegrasIcone.TemDesenho(new byte[64]));
        Assert.True(RegrasIcone.TemDesenho(Imagem(16, 16, 4, 4, 4, 4, 0)));
    }

    [Fact]
    public void Transparente_nao_precisa_de_fundo() => Assert.False(RegrasIcone.PrecisaFundo(new byte[64], true));
}
