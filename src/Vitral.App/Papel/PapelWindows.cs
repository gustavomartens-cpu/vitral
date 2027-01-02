using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Vitral.Core.Papel;
using Vitral.Core.Windows;

namespace Vitral.App.Papel;

/// O papel de parede pela interface oficial do Windows (IDesktopWallpaper; provada na tela em 29/12/2026).
internal sealed class PapelWindows : IPapelWindows
{
    private const int ComSlides = 2; // DSS_SLIDESHOW

    public IReadOnlyList<MonitorDaTela> Monitores() => Com(d => Monitores(d));

    private static List<MonitorDaTela> Monitores(IDesktopWallpaper d)
    {
        var lista = new List<MonitorDaTela>();
        Conferir(d.GetMonitorDevicePathCount(out uint n));
        for (uint i = 0; i < n; i++)
        {
            if (d.GetMonitorDevicePathAt(i, out string id) != 0 || string.IsNullOrEmpty(id)) continue;
            // S_FALSE: um monitor que já teve imagem e não está ligado agora.
            bool ligado = d.GetMonitorRECT(id, out var r) == 0 && r.Dir > r.Esq;
            lista.Add(new MonitorDaTela(id, ligado, ligado && r is { Esq: 0, Topo: 0 }, r.Esq, r.Topo, r.Dir - r.Esq, r.Base - r.Topo));
        }
        return lista;
    }

    public EstadoPapel Ler() => Com(d =>
    {
        var imagens = new Dictionary<string, string>();
        foreach (var m in Monitores(d).Where(m => m.Conectado))
        {
            Conferir(d.GetWallpaper(m.Id, out string caminho));
            imagens[m.Id] = caminho ?? "";
        }
        Conferir(d.GetPosition(out int posicao));
        Conferir(d.GetBackgroundColor(out uint cor));
        Conferir(d.GetStatus(out int estado));
        if ((estado & ComSlides) != 0) return new EstadoPapel(TipoPapel.Slides, imagens, posicao, cor, Slides(d));
        var tipo = imagens.Values.All(c => c.Length == 0) ? TipoPapel.CorSolida : EhSpotlight(imagens.Values) ? TipoPapel.Spotlight : TipoPapel.Imagem;
        return new EstadoPapel(tipo, imagens, posicao, cor, null);
    });

    public IReadOnlyList<string> ImagensDeDesligados() => Com(d =>
        Monitores(d).Where(m => !m.Conectado)
            .Select(m => d.GetWallpaper(m.Id, out string caminho) == 0 ? caminho : null)
            .Where(c => !string.IsNullOrEmpty(c)).Select(c => c!).ToList());

    /// Não há leitura oficial do Spotlight. O valor do registro não muda quando um programa troca a imagem: com uma imagem
    /// do Vitral (ou a foto do Wallpaper Engine) na tela, ele é resto de antes.
    private static bool EhSpotlight(IEnumerable<string> imagens)
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers");
        return k?.GetValue("BackgroundType") is 3 && !imagens.Any(c => c.StartsWith(Pastas.Raiz, StringComparison.OrdinalIgnoreCase)
            || Path.GetFileName(c).StartsWith("WallpaperEngineOverride", StringComparison.OrdinalIgnoreCase));
    }

    private static SlidesPapel? Slides(IDesktopWallpaper d)
    {
        if (d.GetSlideshow(out var itens) != 0 || itens is null) return null;
        try
        {
            Conferir(d.GetSlideshowOptions(out int opcoes, out uint intervalo));
            Conferir(itens.GetCount(out uint n));
            var caminhos = new List<string>();
            for (uint i = 0; i < n; i++)
            {
                Conferir(itens.GetItemAt(i, out var item));
                try { if (item.GetDisplayName(CaminhoDeArquivo, out string caminho) == 0) caminhos.Add(caminho); }
                finally { Marshal.ReleaseComObject(item); }
            }
            return new SlidesPapel(caminhos, opcoes, intervalo);
        }
        finally { Marshal.ReleaseComObject(itens); }
    }

    public void DefinirImagem(string? monitor, string caminho) => Com(d =>
    {
        Conferir(d.SetWallpaper(monitor, caminho));
        return Esperar(() => !TemSlides(d) && d.GetWallpaper(monitor, out string agora) == 0 && string.Equals(agora, caminho, StringComparison.OrdinalIgnoreCase));
    });

    public void DefinirPosicao(int posicao) => Com(d => Conferir(d.SetPosition(posicao)));
    public void DefinirCor(uint cor) => Com(d => Conferir(d.SetBackgroundColor(cor)));

    public void DefinirCorSolida(uint cor) => Com(d =>
    {
        Conferir(d.SetBackgroundColor(cor));
        Conferir(d.SetWallpaper(null, ""));
        return Esperar(() => !TemSlides(d) && d.GetWallpaper(null, out string agora) >= 0 && string.IsNullOrEmpty(agora)
            && Monitores(d).Where(m => m.Conectado).All(m => d.GetWallpaper(m.Id, out string dele) >= 0 && string.IsNullOrEmpty(dele)));
    });

    public void DefinirSlides(SlidesPapel slides) => Com(d =>
    {
        var ids = new List<IntPtr>();
        try
        {
            // Um item que sumiu não leva os outros; sem nenhum, a volta falha e é avisada.
            foreach (var c in slides.Itens)
                if (SHParseDisplayName(c, IntPtr.Zero, out var id, 0, out _) == 0) ids.Add(id);
            if (ids.Count == 0) throw new FileNotFoundException("As imagens da apresentação de slides não existem mais.");
            Conferir(SHCreateShellItemArrayFromIDLists((uint)ids.Count, [.. ids], out var itens));
            try
            {
                Conferir(d.SetSlideshow(itens));
                Conferir(d.SetSlideshowOptions(slides.Opcoes, slides.Intervalo));
                return Esperar(() => TemSlides(d));
            }
            finally { Marshal.ReleaseComObject(itens); }
        }
        finally { foreach (var id in ids) Marshal.FreeCoTaskMem(id); }
    });

    private static bool TemSlides(IDesktopWallpaper d) => Conferir(d.GetStatus(out int estado)) >= 0 && (estado & ComSlides) != 0;

    /// O Windows troca de tipo (imagem, cor, slides) depois de a chamada voltar: uns 0,4 s, medidos em 29/12/2026.
    private static bool Esperar(Func<bool> valendo)
    {
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        while (!valendo())
        {
            if (relogio.ElapsedMilliseconds > 4000) throw new TimeoutException("O Windows não trocou o papel de parede.");
            Thread.Sleep(20);
        }
        return true;
    }

    /// Um objeto por operação: ele mora no Explorer, e um guardado morreria quando o Explorer reiniciasse.
    private static T Com<T>(Func<IDesktopWallpaper, T> usar)
    {
        var d = (IDesktopWallpaper)new DesktopWallpaper();
        try { return usar(d); }
        finally { Marshal.ReleaseComObject(d); }
    }

    private static int Conferir(int hr)
    {
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        return hr;
    }

    private const uint CaminhoDeArquivo = 0x80058000; // SIGDN_FILESYSPATH

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string nome, IntPtr contexto, out IntPtr id, uint pedidos, out uint atributos);

    [DllImport("shell32.dll")]
    private static extern int SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] ids, out IShellItemArray itens);

    [StructLayout(LayoutKind.Sequential)]
    private struct Ret { public int Esq, Topo, Dir, Base; }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaper;

    /// Os métodos na ordem da interface; S_FALSE (1) tem significado, por isso devolvem o código.
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] string caminho);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] out string caminho);
        [PreserveSig] int GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
        [PreserveSig] int GetMonitorDevicePathCount(out uint n);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Ret r);
        [PreserveSig] int SetBackgroundColor(uint cor);
        [PreserveSig] int GetBackgroundColor(out uint cor);
        [PreserveSig] int SetPosition(int posicao);
        [PreserveSig] int GetPosition(out int posicao);
        [PreserveSig] int SetSlideshow(IShellItemArray itens);
        [PreserveSig] int GetSlideshow(out IShellItemArray? itens);
        [PreserveSig] int SetSlideshowOptions(int opcoes, uint intervalo);
        [PreserveSig] int GetSlideshowOptions(out int opcoes, out uint intervalo);
        [PreserveSig] int AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string? monitor, int direcao);
        [PreserveSig] int GetStatus(out int estado);
        [PreserveSig] int Enable([MarshalAs(UnmanagedType.Bool)] bool ligar);
    }

    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArray
    {
        [PreserveSig] int BindToHandler(IntPtr a, IntPtr b, IntPtr c, out IntPtr d);
        [PreserveSig] int GetPropertyStore(int a, IntPtr b, out IntPtr c);
        [PreserveSig] int GetPropertyDescriptionList(IntPtr a, IntPtr b, out IntPtr c);
        [PreserveSig] int GetAttributes(int a, uint b, out uint c);
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetItemAt(uint i, out IShellItem item);
        [PreserveSig] int EnumItems(out IntPtr a);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr a, IntPtr b, IntPtr c, out IntPtr d);
        [PreserveSig] int GetParent(out IntPtr a);
        [PreserveSig] int GetDisplayName(uint tipo, [MarshalAs(UnmanagedType.LPWStr)] out string nome);
        [PreserveSig] int GetAttributes(uint a, out uint b);
        [PreserveSig] int Compare(IntPtr a, uint b, out int c);
    }
}
