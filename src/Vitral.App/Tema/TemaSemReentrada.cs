using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace Vitral.App.Tema;

/// Contorna um defeito do WPF (dotnet/wpf#11530). Uma troca de tema manda vários WM_SETTINGCHANGE, e o WPF refaz os estilos
/// dentro de cada um. Com um leitor de tela (ou outro cliente de automação) ligado, o segundo entra no meio do primeiro e
/// estoura "Referência cíclica" no Style. Aqui o aviso que chega no meio espera o primeiro acabar.
internal static partial class TemaSemReentrada
{
    private const uint MudouConfiguracao = 0x001A; // WM_SETTINGCHANGE
    private const int IndiceProcedimento = -4; // GWLP_WNDPROC

    private delegate IntPtr Procedimento(IntPtr janela, uint mensagem, IntPtr w, IntPtr l);
    private delegate bool AoEnumerar(IntPtr janela, IntPtr extra);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static partial IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [LibraryImport("user32.dll", EntryPoint = "CallWindowProcW")] private static partial IntPtr Chamar(IntPtr procedimento, IntPtr h, uint m, IntPtr w, IntPtr l);
    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")] private static partial IntPtr Enviar(IntPtr h, uint m, IntPtr w, IntPtr l);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int Titulo(IntPtr h, [Out] char[] texto, int tamanho);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumThreadWindows(uint thread, IntPtr ao, IntPtr extra);
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();

    private static readonly Dictionary<IntPtr, IntPtr> Originais = [];
    private static readonly Procedimento Guarda = AoReceber; // campo: o Windows guarda só o ponteiro
    private static readonly List<(IntPtr Janela, IntPtr W, string? Area)> Esperando = [];
    private static bool _tratando;
    private static bool _ligado;

    /// Na thread da interface. O WPF cria uma janela de avisos por escala de monitor, conforme as janelas do app aparecem.
    public static void Ligar()
    {
        if (!_ligado)
        {
            _ligado = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((_, _) => Procurar()));
        }
        Procurar();
    }

    private static void Procurar()
    {
        AoEnumerar ao = (janela, _) =>
        {
            if (Originais.ContainsKey(janela)) return true;
            var texto = new char[64];
            int n = Titulo(janela, texto, texto.Length);
            if (new string(texto, 0, n) == "SystemResourceNotifyWindow")
                Originais[janela] = SetLong(janela, IndiceProcedimento, Marshal.GetFunctionPointerForDelegate(Guarda));
            return true;
        };
        EnumThreadWindows(GetCurrentThreadId(), Marshal.GetFunctionPointerForDelegate(ao), IntPtr.Zero);
        GC.KeepAlive(ao);
    }

    private static IntPtr AoReceber(IntPtr janela, uint mensagem, IntPtr w, IntPtr l)
    {
        IntPtr original = Originais[janela];
        if (mensagem != MudouConfiguracao) return Chamar(original, janela, mensagem, w, l);
        if (_tratando)
        {
            // O texto só vale durante a mensagem: guarda uma cópia. Avisos iguais viram um só.
            var aviso = (janela, w, l == IntPtr.Zero ? null : Marshal.PtrToStringUni(l));
            if (!Esperando.Contains(aviso)) Esperando.Add(aviso);
            return IntPtr.Zero;
        }
        _tratando = true;
        try { return Chamar(original, janela, mensagem, w, l); }
        finally
        {
            _tratando = false;
            if (Esperando.Count > 0) Dispatcher.CurrentDispatcher.BeginInvoke(Entregar, DispatcherPriority.Normal);
        }
    }

    private static void Entregar()
    {
        var avisos = Esperando.ToArray();
        Esperando.Clear();
        foreach (var (janela, w, area) in avisos)
        {
            IntPtr texto = area is null ? IntPtr.Zero : Marshal.StringToHGlobalUni(area);
            try { Enviar(janela, MudouConfiguracao, w, texto); }
            finally { Marshal.FreeHGlobal(texto); }
        }
    }
}
