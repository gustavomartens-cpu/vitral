using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Vitral.App.Barra;

namespace Vitral.App.Papel;

/// Avisa quando a imagem na tela muda. A interface nova do Windows (e quem a usa, como o próprio Vitral) troca o papel sem
/// mandar o aviso de sempre (conferido em 29/12/2026): sobra o registro. Chama <paramref name="mudou"/> numa thread própria.
internal sealed partial class ObservadorPapel(Action mudou) : IDisposable
{
    private const uint MudancaDeValor = 0x4;

    [LibraryImport("advapi32.dll")]
    private static partial int RegNotifyChangeKeyValue(SafeRegistryHandle chave, [MarshalAs(UnmanagedType.Bool)] bool subarvore,
        uint filtro, SafeWaitHandle evento, [MarshalAs(UnmanagedType.Bool)] bool assincrono);

    private readonly ManualResetEvent _parar = new(false);
    private Thread? _thread;

    public void Iniciar()
    {
        _thread = new Thread(Observar) { IsBackground = true, Name = "Vitral.ObservadorPapel" };
        _thread.Start();
    }

    private void Observar()
    {
        try
        {
            using var chave = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            if (chave is null) return;
            using var evento = new AutoResetEvent(false);
            string antes = Assinatura(chave);
            while (true)
            {
                int erro = RegNotifyChangeKeyValue(chave.Handle, false, MudancaDeValor, evento.SafeWaitHandle, true);
                if (erro != 0) throw new System.ComponentModel.Win32Exception(erro);
                if (WaitHandle.WaitAny([evento, _parar]) == 1) return;
                if (_parar.WaitOne(300)) return; // o Windows grava um valor por monitor, em sequência
                string agora = Assinatura(chave);
                if (agora == antes) continue; // a chave guarda muita coisa além do papel
                antes = agora;
                mudou();
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("ObservadorPapel", e); }
    }

    /// O caminho e as marcas da imagem de cada monitor (TranscodedImageCache, _000, _001…).
    private static string Assinatura(RegistryKey chave) =>
        string.Join("|", chave.GetValueNames().Where(n => n.StartsWith("TranscodedImageCache", StringComparison.OrdinalIgnoreCase) || n.Equals("WallPaper", StringComparison.OrdinalIgnoreCase))
            .Order().Select(n => chave.GetValue(n) is byte[] b ? Convert.ToHexString(b) : $"{chave.GetValue(n)}"));

    public void Dispose()
    {
        _parar.Set();
        if (_thread?.Join(TimeSpan.FromSeconds(2)) != false) _parar.Dispose();
    }
}
