namespace Vitral.Ui.Tests;

/// Os dois acertos que ficaram do acabamento da janela (26/12/2026): nomes dos temas inteiros na janela estreita e
/// campos do "Diferenciar" que dizem de qual parte são.
public sealed class AcertosAcabamentoTests
{
    /// 399 é a grade na largura padrão da janela (1040) e 219, na mínima (860).
    [Theory]
    [InlineData(399, 4)]
    [InlineData(384, 4)]
    [InlineData(383.9, 2)]
    [InlineData(219, 2)]
    public void A_grade_de_temas_usa_as_colunas_que_cabem(double largura, int colunas) =>
        Assert.Equal(colunas, Opcoes.ColunasDeTemas(largura));

    /// Antes da primeira medida a largura é zero: fica nas quatro da janela padrão, sem piscar.
    [Fact]
    public void Sem_largura_ainda_a_grade_fica_em_quatro() => Assert.Equal(4, Opcoes.ColunasDeTemas(0));

    [Fact]
    public void Cada_parte_do_diferenciar_diz_de_quem_e()
    {
        var e = new EditorAparenciaViewModel();
        Assert.Equal(["", " da doca", " do notch", " das ilhas e painéis"], new[] { e.Geral, e.Doca, e.Notch, e.Ilhas }.Select(p => p.DeQuem));
    }
}
