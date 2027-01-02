using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// De que app é uma sessão de som, com nome e ícone (spec do volume por app §4.7 a §4.9). As regras ficam no
/// <see cref="DonoDoSom"/>; aqui, só a leitura do Windows. Chamada da thread da fonte, nunca da interface.
internal sealed partial class IdentidadeDoSom
{
    public sealed record App(string Chave, string Nome, object? Icone);

    private const uint ConsultaLimitada = 0x1000; // PROCESS_QUERY_LIMITED_INFORMATION
    private const int MaximoDePais = 8;

    private readonly ConcurrentDictionary<string, ImageSource> _icones = new();

    /// <paramref name="pais"/>: o processo que abriu cada um (ver <see cref="Pais"/>).
    public App Ler(uint processo, string? nomeDaSessao, string idDaSessao, Func<IReadOnlyDictionary<uint, uint>> pais)
    {
        var cadeia = Cadeia(processo, pais);
        // O Windows não deixou ler o processo: o caminho também está no nome da sessão.
        var dono = cadeia.Count > 0 ? cadeia[DonoDoSom.Escolher(cadeia)] : new ProcessoSom(CaminhoDaSessao(idDaSessao), null);
        var chave = DonoDoSom.Chave(dono);
        if (chave.Length == 0) chave = $"processo:{processo}";
        return new App(chave, DonoDoSom.Nome(NomeDaLoja(dono.AppId), nomeDaSessao, Descricao(dono.Caminho), dono.Caminho), Icone(chave, dono));
    }

    private static List<ProcessoSom> Cadeia(uint processo, Func<IReadOnlyDictionary<uint, uint>> pais)
    {
        var cadeia = new List<ProcessoSom>();
        long filhoNasceu = long.MaxValue;
        while (cadeia.Count < MaximoDePais && processo != 0 && LerProcesso(processo) is { } p)
        {
            if (p.Nasceu > filhoNasceu) break; // o número do pai já é de outro processo
            cadeia.Add(p.Processo);
            filhoNasceu = p.Nasceu;
            if (!pais().TryGetValue(processo, out processo)) break;
        }
        return cadeia;
    }

    private static (ProcessoSom Processo, long Nasceu)? LerProcesso(uint id)
    {
        var h = OpenProcess(ConsultaLimitada, false, id);
        if (h == IntPtr.Zero) return null;
        try
        {
            var caminho = new char[1024];
            int tamanho = caminho.Length;
            if (!QueryFullProcessImageName(h, 0, caminho, ref tamanho)) return null;
            GetProcessTimes(h, out long nasceu, out _, out _, out _);
            var appId = new char[256];
            int tamanhoId = appId.Length;
            bool daLoja = GetApplicationUserModelId(h, ref tamanhoId, appId) == 0;
            return (new ProcessoSom(new string(caminho, 0, tamanho), daLoja ? new string(appId, 0, Math.Max(0, tamanhoId - 1)) : null), nasceu);
        }
        finally { CloseHandle(h); }
    }

    /// Quem abriu cada processo agora.
    public static IReadOnlyDictionary<uint, uint> Pais()
    {
        var pais = new Dictionary<uint, uint>();
        var foto = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
        if (foto == new IntPtr(-1)) return pais;
        try
        {
            var p = new EntradaProcesso { Tamanho = Marshal.SizeOf<EntradaProcesso>() };
            for (bool ha = Process32First(foto, ref p); ha; ha = Process32Next(foto, ref p)) pais[p.Id] = p.Pai;
        }
        finally { CloseHandle(foto); }
        return pais;
    }

    /// "{aparelho}|\Device\…\app.exe%b{guid}" → o caminho.
    private static string CaminhoDaSessao(string id)
    {
        var caminho = id[(id.IndexOf('|') + 1)..];
        int fim = caminho.IndexOf("%b", StringComparison.Ordinal);
        return fim > 0 && caminho.StartsWith('\\') ? caminho[..fim] : "";
    }

    private static string? NomeDaLoja(string? appId)
    {
        if (appId is null) return null;
        try { return Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(appId)?.DisplayInfo.DisplayName; }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; } // valem as reservas
    }

    private static string? Descricao(string caminho)
    {
        try { return caminho.Length == 0 ? null : FileVersionInfo.GetVersionInfo(caminho).FileDescription; }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    private ImageSource? Icone(string chave, ProcessoSom dono)
    {
        if (_icones.TryGetValue(chave, out var pronto)) return pronto;
        ImageSource? icone = null;
        try
        {
            icone = (dono.AppId is null ? null : IconeDoIniciar(dono.AppId))
                // "\Device\…" (processo que o Windows não deixou ler) não abre: fica o símbolo genérico da tela.
                ?? (dono.Caminho.Length == 0 || dono.Caminho.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase) ? null : IconImageConverter.GetImageFromAssociatedIcon(dono.Caminho, IconSize.Large));
            if (icone is { CanFreeze: true, IsFrozen: false }) icone.Freeze(); // vai para a thread da interface
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("IdentidadeDoSom.Icone", e); }
        if (icone is null || !icone.IsFrozen) return null;
        return _icones[chave] = icone;
    }

    /// O ícone que o Iniciar mostra, pelo shell: o logo do pacote vem com margem demais para este tamanho.
    private static BitmapSource? IconeDoIniciar(string appId)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName($@"shell:AppsFolder\{appId}", IntPtr.Zero, ref iid, out var fabrica) != 0) return null;
        try
        {
            if (fabrica.GetImage(new Medida { Largura = 48, Altura = 48 }, 0x4 /* SIIGBF_ICONONLY */, out var bitmap) != 0) return null;
            try { return Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
            finally { DeleteObject(bitmap); }
        }
        finally { Marshal.ReleaseComObject(fabrica); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Medida { public int Largura, Altura; }

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory { [PreserveSig] int GetImage(Medida medida, int bandeiras, out IntPtr bitmap); }

    /// PROCESSENTRY32W
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct EntradaProcesso
    {
        public int Tamanho;
        public uint Uso, Id;
        public IntPtr Heap;
        public uint Modulo, Threads, Pai;
        public int Prioridade;
        public uint Bandeiras;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Arquivo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string caminho, IntPtr contexto, ref Guid id, out IShellItemImageFactory item);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] private static extern bool Process32First(IntPtr foto, ref EntradaProcesso p);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] private static extern bool Process32Next(IntPtr foto, ref EntradaProcesso p);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeleteObject(IntPtr h);
    [LibraryImport("kernel32.dll")] private static partial IntPtr CreateToolhelp32Snapshot(uint bandeiras, uint processo);
    [LibraryImport("kernel32.dll")] private static partial IntPtr OpenProcess(uint acesso, [MarshalAs(UnmanagedType.Bool)] bool herda, uint id);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(IntPtr h);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetProcessTimes(IntPtr h, out long nasceu, out long saiu, out long nucleo, out long usuario);
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageName(IntPtr h, int bandeiras, [Out] char[] caminho, ref int tamanho);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int GetApplicationUserModelId(IntPtr h, ref int tamanho, [Out] char[] id);
}
