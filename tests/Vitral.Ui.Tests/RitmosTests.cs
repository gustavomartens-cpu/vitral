using Vitral.Ui.Barra;
using Vitral.Ui.Doca;

namespace Vitral.Ui.Tests;

public sealed class RitmosTests
{
    private static double? Ms(bool visivel, bool telaCheia, double distancia) =>
        RitmoMouse.Intervalo(visivel, telaCheia, distancia)?.TotalMilliseconds;

    [Fact]
    public void Mouse_rapido_perto_da_borda_ou_com_a_doca_visivel()
    {
        Assert.Equal(50, Ms(visivel: true, telaCheia: false, 900));
        Assert.Equal(50, Ms(visivel: false, telaCheia: false, 200));
        Assert.Equal(50, Ms(visivel: false, telaCheia: false, -5));
        Assert.Equal(150, Ms(visivel: false, telaCheia: false, 201));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Mouse_parado_em_tela_cheia(bool visivel) => Assert.Null(Ms(visivel, telaCheia: true, 0));

    [Fact]
    public void Envio_fica_em_vinte_por_segundo_na_media()
    {
        var ritmo = new RitmoEnvio();
        int envios = 0;
        for (long t = 0; t < 10_000; t += 20) if (ritmo.Deve(t)) envios++; // as janelas de som vêm a cada 20 ms
        Assert.InRange(envios, 198, 202);
    }

    [Fact]
    public void Envio_nao_dispara_em_rajada_depois_de_uma_pausa()
    {
        var ritmo = new RitmoEnvio();
        Assert.True(ritmo.Deve(0));
        Assert.True(ritmo.Deve(5000));
        Assert.False(ritmo.Deve(5020));
    }
}
