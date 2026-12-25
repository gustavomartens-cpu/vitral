using System.ComponentModel;
using System.Globalization;

namespace Vitral.Core.Aplicacao;

public enum AcaoErro { SoLog, Avisar, Reabrir }

/// O que fazer com um erro que ninguém tratou (o log é sempre escrito): um aviso por tipo a cada hora, e reabrir quando a
/// thread de desenho do WPF morre, porque ela não volta e o app ficaria sem desenhar.
public sealed class FiltroErros
{
    public static readonly TimeSpan Silencio = TimeSpan.FromHours(1);
    private const int FilaCheia = 1816; // ERROR_NOT_ENOUGH_QUOTA: o WPF se recupera sozinho quando a fila esvazia
    private const int DesenhoMorreu = unchecked((int)0x88980406); // UCEERR_RENDERTHREADFAILURE


    /// Quem conta primeiro que o desenho morreu é este método do WPF, com InvalidOperationException ou
    /// OutOfMemoryException comuns; o código acima só aparece depois, quando uma janela é mostrada ou movida.
    private const string AvisoDoWpf = "NotifyPartitionIsZombie";

    private readonly Dictionary<string, DateTime> _avisados = [];

    public AcaoErro Decidir(Exception erro, DateTime agora)
    {
        for (var e = erro; e is not null; e = e.InnerException)
            if (e.HResult == DesenhoMorreu || e.StackTrace?.Contains(AvisoDoWpf, StringComparison.Ordinal) == true) return AcaoErro.Reabrir;
        if (erro is Win32Exception { NativeErrorCode: FilaCheia }) return AcaoErro.SoLog;
        string tipo = erro.GetType().FullName!;
        if (_avisados.TryGetValue(tipo, out var ultimo) && agora - ultimo < Silencio) return AcaoErro.SoLog;
        _avisados[tipo] = agora;
        return AcaoErro.Avisar;
    }
}

/// Reabrir sozinho com limite: até 3 vezes em 10 minutos. As horas ficam num arquivo, porque cada vez é outro processo.
public static class RegrasReabertura
{
    public const int Maximo = 3;
    public static readonly TimeSpan Janela = TimeSpan.FromMinutes(10);

    /// Seguido do id do processo anterior, que o novo espera sair (a instância única é dele até lá).
    public const string Argumento = "--reaberto-desenho";

    /// <returns>Se pode reabrir, e as horas a guardar (com esta, se pode).</returns>
    public static (bool Pode, IReadOnlyList<DateTime> Guardar) Tentar(IReadOnlyList<DateTime> feitas, DateTime agora)
    {
        var recentes = feitas.Where(f => f <= agora && agora - f < Janela).ToList();
        if (recentes.Count >= Maximo) return (false, recentes);
        recentes.Add(agora);
        return (true, recentes);
    }

    public static string Texto(IEnumerable<DateTime> horas) =>
        string.Join('\n', horas.Select(h => h.ToString("O", CultureInfo.InvariantCulture)));

    public static IReadOnlyList<DateTime> Ler(string texto) =>
        texto.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(l => DateTime.TryParse(l, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var h) ? h : (DateTime?)null)
            .OfType<DateTime>().ToList();

    public static int? Anterior(IReadOnlyList<string> args)
    {
        for (int i = 0; i + 1 < args.Count; i++)
            if (args[i] == Argumento) return int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ? pid : null;
        return null;
    }
}
