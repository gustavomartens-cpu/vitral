using System.Globalization;

namespace Vitral.Core.Arquivos;

/// Logs que não crescem para sempre: ao passar do limite, o arquivo vira a cópia anterior (".1") e outro começa.
public static class LogLimitado
{
    public const long Limite = 1024 * 1024;
    public static readonly TimeSpan Guarda = TimeSpan.FromDays(7);

    public static void Escrever(string caminho, string texto, long limite = Limite)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        var arquivo = new FileInfo(caminho);
        if (arquivo.Exists && arquivo.Length >= limite)
            try { File.Move(caminho, caminho + ".1", overwrite: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // aberto por alguém: gira na próxima
        File.AppendAllText(caminho, texto);
    }

    /// Os logs do Iniciar (iniciar-&lt;pid&gt;.log) sem uso há mais de 7 dias, menos o do processo atual.
    public static IReadOnlyList<string> Vencidos(IEnumerable<(string Caminho, DateTime Escrito)> logs, int? pidAtual, DateTime agora) =>
        logs.Where(l => agora - l.Escrito > Guarda && Pid(l.Caminho) is { } pid && pid != pidAtual).Select(l => l.Caminho).ToList();

    private static int? Pid(string caminho)
    {
        string nome = Path.GetFileNameWithoutExtension(caminho);
        return nome.StartsWith("iniciar-", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(nome.AsSpan(8), NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ? pid : null;
    }
}
