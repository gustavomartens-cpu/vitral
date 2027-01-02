using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Vitral.Core.Notificacoes;
using Windows.ApplicationModel;

namespace Vitral.App.Notificacoes;

/// O ícone de quem mandou uma notificação (spec de 01/01/2027 §4), na ordem: o do menu Iniciar, o que o app registrou para
/// as notificações e o logo do pacote, sem a sobra transparente em volta. Roda fora da thread da interface; as imagens
/// saem congeladas.
internal static class IconesDeApp
{
    private const int Tamanho = 64;
    private const int SoIcone = 0x4; // SIIGBF_ICONONLY
    private const int ArquivoNaoExiste = unchecked((int)0x80070002), PastaNaoExiste = unchecked((int)0x80070003), ElementoNaoExiste = unchecked((int)0x80070490);

    /// O ícone (nulo se o Windows não tem) e se algum passo falhou: aí o resultado pode ser pior que o de daqui a pouco, e
    /// não vale guardar.
    public static async Task<(ImageSource? Icone, bool Falhou)> Ler(string appId, AppInfo? info)
    {
        if (string.IsNullOrWhiteSpace(appId)) return (null, false);
        bool falhou = false;
        foreach (var (passo, ler) in new (string, Func<Task<BitmapSource?>>)[]
        {
            ("Iniciar", () => Task.FromResult(DoIniciar(appId))),
            ("Registro do usuário", () => Task.FromResult(DoRegistro(Registry.CurrentUser, appId))),
            ("Registro do Windows", () => Task.FromResult(DoRegistro(Registry.LocalMachine, appId))),
            ("Pacote", () => DoPacote(info)),
        })
        {
            try { if (await ler() is { } icone) return (icone, falhou); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Barra.LogBarra.Erro($"IconesDeApp.{passo}", e);
                falhou = true;
            }
        }
        return (null, falhou);
    }

    /// O desenho some no fundo do tema (preto no escuro, branco no claro).
    public static bool PrecisaFundo(ImageSource icone, bool temaEscuro) =>
        icone is BitmapSource b && RegrasIcone.PrecisaFundo(Pixels(b), temaEscuro);

    private static BitmapSource? DoIniciar(string appId)
    {
        var id = typeof(IShellItemImageFactory).GUID;
        int hr = SHCreateItemFromParsingName($@"shell:AppsFolder\{appId}", 0, ref id, out var item);
        if (hr is ArquivoNaoExiste or PastaNaoExiste or ElementoNaoExiste) return null; // não está no Iniciar
        Marshal.ThrowExceptionForHR(hr);
        nint bitmap = 0;
        try
        {
            Marshal.ThrowExceptionForHR(item.GetImage(new Medida { Largura = Tamanho, Altura = Tamanho }, SoIcone, out bitmap));
            if (bitmap == 0) return null;
            var bruta = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            // O Windows entrega o alfa pré-multiplicado, e o WPF lê como se não fosse (bordas escuras).
            int passo = bruta.PixelWidth * 4;
            var pixels = new byte[passo * bruta.PixelHeight];
            bruta.CopyPixels(pixels, passo, 0);
            return SemSobra(Criar(bruta.PixelWidth, bruta.PixelHeight, pixels));
        }
        finally
        {
            if (bitmap != 0) DeleteObject(bitmap);
            Marshal.FinalReleaseComObject(item);
        }
    }

    /// Programas sem pacote registram o arquivo do ícone. Chave de registro não aceita "\" no nome: o Windows troca por "/".
    private static BitmapSource? DoRegistro(RegistryKey raiz, string appId)
    {
        using var chave = raiz.OpenSubKey($@"Software\Classes\AppUserModelId\{appId.Replace('\\', '/')}");
        if (chave?.GetValue("IconUri") is not string valor) return null;
        var caminho = Environment.ExpandEnvironmentVariables(valor);
        if (!Path.IsPathFullyQualified(caminho)) return null; // ms-resource: e afins
        // Só arquivo deste PC: nem \\servidor (nem //servidor) nem unidade de rede.
        caminho = Path.GetFullPath(caminho);
        if (caminho.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(caminho).DriveType == DriveType.Network || !File.Exists(caminho)) return null;
        using var arquivo = File.OpenRead(caminho);
        return Abrir(arquivo);
    }

    private static async Task<BitmapSource?> DoPacote(AppInfo? info)
    {
        if (info?.DisplayInfo?.GetLogo(new global::Windows.Foundation.Size(Tamanho, Tamanho)) is not { } logo
            || await logo.OpenReadAsync() is not { } aberto) return null;
        using var fluxo = aberto;
        using var copia = new MemoryStream();
        await fluxo.AsStreamForRead().CopyToAsync(copia);
        copia.Position = 0;
        return Abrir(copia);
    }

    /// Um .ico traz vários tamanhos e qualidades: o maior, com mais cores.
    private static BitmapSource? Abrir(Stream fluxo) =>
        BitmapDecoder.Create(fluxo, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames
            .MaxBy(f => (f.PixelWidth, f.Format.BitsPerPixel)) is { } quadro ? SemSobra(quadro) : null;

    /// Pronto para usar (congelado, cortado, no tamanho); nulo se a imagem é toda transparente, para a próxima fonte valer.
    private static BitmapSource? SemSobra(BitmapSource icone)
    {
        int largura = icone.PixelWidth, altura = icone.PixelHeight;
        var pixels = Pixels(icone);
        if (!RegrasIcone.TemDesenho(pixels)) return null;
        BitmapSource pronto = Criar(largura, altura, pixels);
        if (RegrasIcone.Desenho(pixels, largura, altura) is { } d && d.Lado < Math.Min(largura, altura))
            pronto = new CroppedBitmap(pronto, new Int32Rect(d.X, d.Y, d.Lado, d.Lado));
        // Ícone grande (256 px) guardado no tamanho de uso. A cópia solta a imagem original.
        double escala = Math.Min(1, (double)Tamanho / Math.Max(pronto.PixelWidth, pronto.PixelHeight));
        if (escala < 1) pronto = new TransformedBitmap(pronto, new ScaleTransform(escala, escala));
        return Criar(pronto.PixelWidth, pronto.PixelHeight, Pixels(pronto));
    }

    private static byte[] Pixels(BitmapSource b)
    {
        var bgra = b.Format == PixelFormats.Pbgra32 ? b : new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
        var pixels = new byte[bgra.PixelWidth * 4 * bgra.PixelHeight];
        bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
        return pixels;
    }

    private static BitmapSource Criar(int largura, int altura, byte[] pbgra)
    {
        var b = BitmapSource.Create(largura, altura, 96, 96, PixelFormats.Pbgra32, null, pbgra, largura * 4);
        b.Freeze();
        return b;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Medida { public int Largura, Altura; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string caminho, nint contexto, ref Guid id, out IShellItemImageFactory item);

    [DllImport("gdi32.dll")] private static extern int DeleteObject(nint objeto);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(Medida tamanho, int marcas, out nint bitmap);
    }
}
