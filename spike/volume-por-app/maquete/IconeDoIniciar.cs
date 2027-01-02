using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

/// O ícone que o Iniciar mostra (sem a margem do logo do pacote), pelo shell.
static class IconeDoIniciar
{
    public static BitmapSource Ler(string aumid, int lado)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName($@"shell:AppsFolder\{aumid}", 0, ref iid, out var fabrica));
        Marshal.ThrowExceptionForHR(fabrica.GetImage(new Tamanho { L = lado, A = lado }, 0x4 /* SIIGBF_ICONONLY */, out var h));
        try { var i = Imaging.CreateBitmapSourceFromHBitmap(h, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); i.Freeze(); return i; }
        finally { DeleteObject(h); Marshal.ReleaseComObject(fabrica); }
    }
    [StructLayout(LayoutKind.Sequential)] struct Tamanho { public int L, A; }
    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(Tamanho t, int f, out nint h); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string c, nint x, ref Guid i, out IShellItemImageFactory o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint h);
}
