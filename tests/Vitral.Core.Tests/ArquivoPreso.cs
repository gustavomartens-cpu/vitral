namespace Vitral.Core.Tests;

/// Testes que prendem um arquivo de verdade: esperam parados, e em paralelo tirariam as threads dos outros testes.
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ArquivoPreso
{
    public const string Nome = "arquivo preso";

    /// Solta daqui a pouco, numa thread própria: a fila do .NET pode atrasar mais do que o código testado espera.
    internal static Task SoltarDepois(FileStream preso)
    {
        var solto = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() => { Thread.Sleep(150); preso.Dispose(); solto.SetResult(); }) { IsBackground = true }.Start();
        return solto.Task;
    }
}
