using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vitral.App.Iniciar;

/// Um processo seguro pelo handle: saber se ainda roda custa uma chamada, sem varrer os outros, e o Windows não dá o mesmo
/// id a ninguém enquanto o handle existir.
internal sealed partial class ProcessoVivo : IDisposable
{
    private const uint Sincronizar = 0x00100000, AindaRoda = 0x102; // SYNCHRONIZE, WAIT_TIMEOUT

    [LibraryImport("kernel32.dll")] private static partial SafeProcessHandle OpenProcess(uint acesso, [MarshalAs(UnmanagedType.Bool)] bool herdar, int pid);
    [LibraryImport("kernel32.dll")] private static partial uint WaitForSingleObject(SafeProcessHandle processo, uint ms);

    private readonly SafeProcessHandle _handle;
    public int Pid { get; }

    private ProcessoVivo(int pid, SafeProcessHandle handle) => (Pid, _handle) = (pid, handle);

    /// Nulo se o Windows não deixar abrir (ou o processo já saiu).
    public static ProcessoVivo? Abrir(int pid)
    {
        var h = OpenProcess(Sincronizar, false, pid);
        if (!h.IsInvalid) return new(pid, h);
        h.Dispose();
        return null;
    }

    public bool Vivo => !_handle.IsClosed && WaitForSingleObject(_handle, 0) == AindaRoda;

    public void Dispose() => _handle.Dispose();
}
