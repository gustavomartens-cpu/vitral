using Vitral.Core.Aparencia;
using Vitral.Core.Perfis;

namespace Vitral.Core.Tests;

/// As cores tiradas do papel de parede (spec de 29/12/2026 §7).
public sealed class CoresDaImagemTests
{
    private static readonly VisualWindows Windows = new(true, "#0078D4", true);

    /// Uma imagem de faixas: cada cor ocupa a parte dada, em porcento.
    private static byte[] Faixas(params (byte R, byte G, byte B, int Parte)[] cores) =>
        [.. cores.SelectMany(c => Enumerable.Repeat(new byte[] { c.B, c.G, c.R, 255 }, c.Parte * 10).SelectMany(p => p))];

    // Azul-acinzentado em quase tudo e um pouco de laranja vivo: o caso da rua com o carro.
    private static readonly CoresDaImagem Rua = CoresDaImagem.Extrair(Faixas((50, 62, 80, 94), (250, 140, 20, 6)))!;

    private static double Contraste(CorArgb a, CorArgb b)
    {
        double x = ValoresParte.Luminancia(a), y = ValoresParte.Luminancia(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static ValoresAparencia Resolver(AparenciaPerfil a, CoresDaImagem? c) => ResolverAparencia.Resolver(a, Windows, c);

    [Fact]
    public void Fundo_vem_da_area_e_destaque_do_que_e_vivo()
    {
        var v = Resolver(new(TemaAparencia.VidroEscuro, CoresDoPapel: CoresDoPapel.DestaqueEFundo), Rua).Doca;
        Assert.True(v.Fundo.B > v.Fundo.R, $"fundo azulado: {v.Fundo}");
        Assert.True(v.Destaque.R > v.Destaque.B + 60, $"destaque laranja: {v.Destaque}");
    }

    [Fact]
    public void So_o_destaque_mantem_o_fundo_do_tema()
    {
        var tema = Resolver(new(TemaAparencia.VidroEscuro), Rua);
        var v = Resolver(new(TemaAparencia.VidroEscuro, CoresDoPapel: CoresDoPapel.Destaque), Rua);
        Assert.Equal((tema.Doca.Fundo, tema.Notch.Fundo), (v.Doca.Fundo, v.Notch.Fundo));
        Assert.NotEqual(tema.Doca.Destaque, v.Doca.Destaque);
    }

    [Fact]
    public void Sem_a_opcao_ou_sem_imagem_vale_o_tema()
    {
        var tema = Resolver(new(TemaAparencia.Claro), null);
        Assert.Equal(tema, Resolver(new(TemaAparencia.Claro), Rua));
        Assert.Equal(tema, Resolver(new(TemaAparencia.Claro, CoresDoPapel: CoresDoPapel.DestaqueEFundo), null));
    }

    [Fact]
    public void Cor_escolhida_a_mao_vale_mais()
    {
        var v = Resolver(new(TemaAparencia.VidroEscuro, new(CorDestaque: "#4CC2FF"), Doca: new(CorFundo: "#783CB4"),
            CoresDoPapel: CoresDoPapel.DestaqueEFundo), Rua);
        Assert.Equal(CorArgb.DeHex("#4CC2FF"), v.Notch.Destaque);
        Assert.Equal(CorArgb.DeHex("#783CB4")!.Value, v.Doca.Fundo.ComAlfa(255));
        Assert.NotEqual(v.Doca.Fundo, v.Ilhas.Fundo);
    }

    [Fact]
    public void Imagem_cinza_usa_o_destaque_do_tema()
    {
        var cinza = CoresDaImagem.Extrair(Faixas((90, 90, 90, 60), (200, 200, 200, 40)));
        var v = Resolver(new(TemaAparencia.VidroEscuro, CoresDoPapel: CoresDoPapel.DestaqueEFundo), cinza);
        Assert.Equal(CorArgb.DeHex("#F2B544"), v.Doca.Destaque);
        Assert.True(Math.Abs(v.Doca.Fundo.R - v.Doca.Fundo.B) <= 3, $"fundo neutro: {v.Doca.Fundo}");
    }

    [Fact]
    public void Sem_pixels_nao_ha_cores() => Assert.Null(CoresDaImagem.Extrair([]));

    public static TheoryData<TemaAparencia, int> TemasEMatizes()
    {
        var d = new TheoryData<TemaAparencia, int>();
        foreach (var t in Enum.GetValues<TemaAparencia>())
            for (int i = 0; i < 12; i++) d.Add(t, i);
        return d;
    }

    /// Qualquer matiz em qualquer tema: texto e destaque legíveis, e o tema claro continua claro.
    [Theory, MemberData(nameof(TemasEMatizes))]
    public void Sempre_legivel(TemaAparencia tema, int matiz)
    {
        (byte R, byte G, byte B)[] roda = [(255, 0, 0), (255, 128, 0), (255, 255, 0), (128, 255, 0), (0, 255, 0), (0, 255, 128),
            (0, 255, 255), (0, 128, 255), (0, 0, 255), (128, 0, 255), (255, 0, 255), (255, 0, 128)];
        var (r, g, b) = roda[matiz];
        var cores = CoresDaImagem.Extrair(Faixas((r, g, b, 100)));
        var v = Resolver(new(tema, CoresDoPapel: CoresDoPapel.DestaqueEFundo), cores);
        var antes = Resolver(new(tema), null);
        foreach (var (p, a) in new[] { (v.Doca, antes.Doca), (v.Notch, antes.Notch), (v.Ilhas, antes.Ilhas) })
        {
            Assert.True(Contraste(p.Texto, p.Fundo) >= 7, $"texto {Contraste(p.Texto, p.Fundo):F1}");
            Assert.True(Contraste(p.Destaque, p.Fundo) >= 4.5, $"destaque {p.Destaque} em {p.Fundo}: {Contraste(p.Destaque, p.Fundo):F1}");
            Assert.Equal(a.Fundo.A, p.Fundo.A);
            Assert.Equal(ValoresParte.Luminancia(a.Fundo) > 0.5, ValoresParte.Luminancia(p.Fundo) > 0.5);
        }
    }
}
