using System.Runtime.InteropServices;
using System.Windows.Threading;
using Vitral.App.Barra;
using Vitral.Core.Barra;
using Vitral.Core.Nativo;
using Vitral.Core.Registro;

namespace Vitral.App.Doca;

/// A barra de tarefas do Windows vista de fora (spec da doca §4): esconde as do Explorer (a principal e as dos outros
/// monitores, filtradas pelo processo, porque a bandeja do Vitral também tem uma "Shell_TrayWnd"), esconde de novo
/// assim que o Explorer avisa que mostrou uma (com uma conferência a cada 2 s, por garantia) e liga/desliga o "ocultar automaticamente". Nada roda dentro do Explorer.
internal sealed partial class BarraDoWindows : IBarraDoWindows, IDisposable
{
    private const int SwHide = 0, SwShowNa = 8;
    private const uint AbmGetState = 4;
    private const int AbsAutoHide = 1;

    [StructLayout(LayoutKind.Sequential)] private struct Ret { public int Esq, Topo, Dir, Base; }
    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData { public uint Tamanho; public IntPtr Janela; public uint MensagemRetorno; public uint Borda; public Ret Retangulo; public IntPtr Parametro; }

    [LibraryImport("shell32.dll")] private static partial UIntPtr SHAppBarMessage(uint mensagem, ref AppBarData dados);
    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr pai, IntPtr depoisDe, string classe, string? titulo);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(IntPtr janela, out uint pid);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ShowWindow(IntPtr janela, int comando);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(IntPtr janela);

    private const uint EventoExibir = 0x8002, ForaDoProcesso = 0; // EVENT_OBJECT_SHOW, WINEVENT_OUTOFCONTEXT
    private delegate void AoEvento(IntPtr gancho, uint evento, IntPtr janela, int objeto, int filho, uint thread, uint hora);
    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(uint de, uint ate, IntPtr modulo, AoEvento aoEvento, uint pid, uint thread, uint opcoes);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool UnhookWinEvent(IntPtr gancho);

    private readonly IRegistro _registro;
    private readonly INotificador _notificador;
    private readonly DispatcherTimer _vigia = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly AoEvento _aoExibir; // guardado: o Windows chama por ponteiro, e o coletor não sabe disso
    private IntPtr _gancho;
    private uint _pidGancho;
    private bool _escondida;
    private bool _registrouFalha;

    public BarraDoWindows(IRegistro registro, INotificador notificador)
    {
        _registro = registro;
        _notificador = notificador;
        _vigia.Tick += (_, _) => Vigiar();
        _aoExibir = AoExibir;
    }

    /// As barras do Explorer agora (a principal primeiro).
    private static List<IntPtr> Barras()
    {
        uint eu = (uint)Environment.ProcessId;
        var lista = new List<IntPtr>();
        foreach (var classe in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, classe, null)) != IntPtr.Zero)
                if (GetWindowThreadProcessId(h, out uint pid) != 0 && pid != eu) lista.Add(h);
        }
        return lista;
    }

    public bool? OcultarAutomatico()
    {
        try
        {
            var principal = Barras().FirstOrDefault();
            if (principal == IntPtr.Zero) return null;
            var d = new AppBarData { Tamanho = (uint)Marshal.SizeOf<AppBarData>(), Janela = principal };
            return ((ulong)SHAppBarMessage(AbmGetState, ref d) & AbsAutoHide) != 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("BarraDoWindows.Ler", e); return null; }
    }

    /// Grava o StuckRects3 (o Explorer não regrava ao desligar — teste de 25/10) e avisa a barra na hora.
    public void DefinirOcultarAutomatico(bool ligado)
    {
        try
        {
            var atual = _registro.Ler(Core.Nativo.BarraDeTarefas.StuckRects, "Settings", TipoValor.Binario).Dado as byte[];
            var valores = Core.Nativo.BarraDeTarefas.Calcular(new Core.Perfis.BarraTarefasPerfil(OcultarAutomaticamente: ligado), atual);
            foreach (var v in valores) _registro.Gravar(v);
            _notificador.AvisarOcultarAutomatico(ligado);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("BarraDoWindows.Ocultar", e); }
    }

    public void Esconder()
    {
        _escondida = true;
        Aplicar(SwHide);
        LigarGancho();
        _vigia.Start();
    }

    public void Mostrar()
    {
        _escondida = false;
        _vigia.Stop();
        DesligarGancho();
        Aplicar(SwShowNa);
    }

    /// Explorer reiniciou ou monitores mudaram: esconde de novo, se for o caso.
    public void ReaplicarSeEscondida()
    {
        if (!_escondida) return;
        Aplicar(SwHide);
        LigarGancho();
    }

    /// O aviso de janela exibida, só do Explorer que tem a barra; se ele reiniciou, é outro processo e o gancho é refeito.
    private void LigarGancho()
    {
        var barra = Barras().FirstOrDefault();
        if (barra == IntPtr.Zero || GetWindowThreadProcessId(barra, out uint pid) == 0 || (pid == _pidGancho && _gancho != IntPtr.Zero)) return;
        DesligarGancho();
        _gancho = SetWinEventHook(EventoExibir, EventoExibir, IntPtr.Zero, _aoExibir, pid, 0, ForaDoProcesso);
        _pidGancho = pid;
    }

    private void DesligarGancho()
    {
        if (_gancho != IntPtr.Zero) UnhookWinEvent(_gancho);
        _gancho = IntPtr.Zero;
    }

    private void AoExibir(IntPtr gancho, uint evento, IntPtr janela, int objeto, int filho, uint thread, uint hora)
    {
        try
        {
            if (_escondida && objeto == 0 && filho == 0 && Barras().Contains(janela)) ShowWindow(janela, SwHide);
        }
        catch (Exception e) { LogBarra.Erro("BarraDoWindows.AoExibir", e); } // chamado pelo Windows: nada pode sair daqui
    }

    private void Vigiar()
    {
        try
        {
            foreach (var h in Barras())
                if (IsWindowVisible(h)) ShowWindow(h, SwHide);
            LigarGancho();
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("BarraDoWindows.Vigiar", e); }
    }

    private void Aplicar(int comando)
    {
        try
        {
            var barras = Barras();
            if (barras.Count == 0)
            {
                if (!_registrouFalha) LogBarra.Info("Nenhuma barra do Explorer encontrada; tento de novo na vigilância.");
                _registrouFalha = true;
                return;
            }
            _registrouFalha = false;
            foreach (var h in barras) ShowWindow(h, comando);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("BarraDoWindows.Aplicar", e); }
    }

    public void Dispose()
    {
        _vigia.Stop();
        DesligarGancho();
    }
}
