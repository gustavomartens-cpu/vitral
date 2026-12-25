using Vitral.Core.Arquivos;

namespace Vitral.Core.Tests;

public sealed class LogLimitadoTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("vitral-log").FullName;
    private string Log => Path.Combine(_pasta, "sub", "barra.log");

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    [Fact]
    public void Abaixo_do_limite_soma_no_mesmo_arquivo()
    {
        LogLimitado.Escrever(Log, "um;", 10);
        LogLimitado.Escrever(Log, "dois;", 10);
        Assert.Equal("um;dois;", File.ReadAllText(Log));
        Assert.False(File.Exists(Log + ".1"));
    }

    [Fact]
    public void Passou_do_limite_guarda_uma_copia_so()
    {
        LogLimitado.Escrever(Log, "aaaaaaaaaa", 10);
        LogLimitado.Escrever(Log, "bbbbbbbbbb", 10);
        LogLimitado.Escrever(Log, "c", 10);
        Assert.Equal("c", File.ReadAllText(Log));
        Assert.Equal("bbbbbbbbbb", File.ReadAllText(Log + ".1"));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(Log)!).Length);
    }

    [Fact]
    public void Log_preso_por_outro_programa_na_hora_de_girar_nao_perde_a_linha()
    {
        LogLimitado.Escrever(Log, "aaaaaaaaaa", 10);
        using (new FileStream(Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) // sem FileShare.Delete: não deixa renomear
            LogLimitado.Escrever(Log, "b", 10);
        Assert.Equal("aaaaaaaaaab", File.ReadAllText(Log));
    }

    [Fact]
    public void Vencidos_poupam_os_novos_e_o_do_processo_atual()
    {
        var agora = new DateTime(2026, 12, 25);
        var vencidos = LogLimitado.Vencidos(
            [(@"c:\l\iniciar-1.log", agora.AddDays(-8)), (@"c:\l\iniciar-2.log", agora.AddDays(-6)), (@"c:\l\iniciar-3.log", agora.AddDays(-30)), (@"c:\l\outro.log", agora.AddDays(-30))],
            pidAtual: 3, agora);
        Assert.Equal([@"c:\l\iniciar-1.log"], vencidos);
    }
}
