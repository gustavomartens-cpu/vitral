using System.ComponentModel;
using System.Runtime.InteropServices;
using Vitral.Core.Aplicacao;

namespace Vitral.Core.Tests;

public sealed class RegrasErrosTests
{
    private static readonly DateTime Agora = new(2026, 12, 25, 20, 0, 0);
    private static COMException Desenho() => new("UCEERR_RENDERTHREADFAILURE", unchecked((int)0x88980406));

    [Fact]
    public void Avisa_uma_vez_por_tipo_a_cada_hora()
    {
        var f = new FiltroErros();
        Assert.Equal(AcaoErro.Avisar, f.Decidir(new OutOfMemoryException(), Agora));
        Assert.Equal(AcaoErro.SoLog, f.Decidir(new OutOfMemoryException(), Agora.AddMinutes(59)));
        Assert.Equal(AcaoErro.Avisar, f.Decidir(new InvalidOperationException(), Agora.AddMinutes(1)));
        Assert.Equal(AcaoErro.Avisar, f.Decidir(new OutOfMemoryException(), Agora.AddMinutes(60)));
    }

    [Fact]
    public void Fila_de_mensagens_cheia_fica_so_no_log() =>
        Assert.Equal(AcaoErro.SoLog, new FiltroErros().Decidir(new Win32Exception(1816), Agora));

    [Fact]
    public void Falha_do_desenho_reabre_mesmo_dentro_de_outra()
    {
        var f = new FiltroErros();
        Assert.Equal(AcaoErro.Reabrir, f.Decidir(Desenho(), Agora));
        Assert.Equal(AcaoErro.Reabrir, f.Decidir(new InvalidOperationException("fora", Desenho()), Agora));
        Assert.Equal(AcaoErro.Avisar, f.Decidir(new COMException("outra", unchecked((int)0x80004005)), Agora));
    }

    /// Como o WPF avisa primeiro (MediaContext.NotifyPartitionIsZombie): exceções comuns, sem o código do desenho.
    [Theory, InlineData(typeof(InvalidOperationException)), InlineData(typeof(OutOfMemoryException))]
    public void Falha_do_desenho_avisada_pelo_MediaContext_reabre(Type tipo)
    {
        var erro = Record.Exception(() => NotifyPartitionIsZombie(tipo));
        Assert.Equal(AcaoErro.Reabrir, new FiltroErros().Decidir(erro!, Agora));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void NotifyPartitionIsZombie(Type tipo) => throw (Exception)Activator.CreateInstance(tipo)!;

    [Fact]
    public void Reabre_ate_tres_vezes_em_dez_minutos()
    {
        IReadOnlyList<DateTime> feitas = [];
        for (int i = 0; i < 3; i++)
        {
            (bool pode, feitas) = RegrasReabertura.Tentar(feitas, Agora.AddMinutes(i));
            Assert.True(pode);
        }
        Assert.False(RegrasReabertura.Tentar(feitas, Agora.AddMinutes(9)).Pode);
        var (depois, guardar) = RegrasReabertura.Tentar(feitas, Agora.AddMinutes(10)); // a primeira venceu
        Assert.True(depois);
        Assert.Equal(3, guardar.Count);
    }

    [Fact]
    public void Horas_no_futuro_nao_contam() =>
        Assert.True(RegrasReabertura.Tentar([Agora.AddDays(1), Agora.AddDays(1), Agora.AddDays(1)], Agora).Pode);

    [Fact]
    public void Guarda_e_le_as_horas_e_ignora_linhas_ruins()
    {
        Assert.Equal([Agora, Agora.AddMinutes(1)], RegrasReabertura.Ler(RegrasReabertura.Texto([Agora, Agora.AddMinutes(1)])));
        Assert.Equal([Agora], RegrasReabertura.Ler("lixo\n" + RegrasReabertura.Texto([Agora])));
        Assert.Empty(RegrasReabertura.Ler(""));
    }

    [Fact]
    public void Argumento_traz_o_processo_anterior()
    {
        Assert.Equal(42, RegrasReabertura.Anterior([RegrasReabertura.Argumento, "42"]));
        Assert.Null(RegrasReabertura.Anterior([RegrasReabertura.Argumento]));
        Assert.Null(RegrasReabertura.Anterior([RegrasReabertura.Argumento, "x"]));
        Assert.Null(RegrasReabertura.Anterior(["--inicializacao"]));
    }
}
