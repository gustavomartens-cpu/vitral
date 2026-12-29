using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vitral.Core.Aparencia;

namespace Vitral.App.Papel;

/// Leitura das imagens de papel de parede: reduzidas ao abrir, sem prender o arquivo.
internal static class ImagemDoPapel
{
    private static (string Arquivo, DateTime Quando, CoresDaImagem? Cores)? _ultima;

    public static BitmapImage Abrir(string arquivo, int largura)
    {
        var imagem = new BitmapImage();
        imagem.BeginInit();
        imagem.UriSource = new Uri(arquivo);
        imagem.DecodePixelWidth = largura;
        imagem.CacheOption = BitmapCacheOption.OnLoad;
        // Apresentação e Spotlight gravam cada imagem no mesmo arquivo: sem IgnoreImageCache, o WPF devolve a antiga.
        imagem.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache;
        imagem.EndInit();
        imagem.Freeze();
        return imagem;
    }

    /// As cores da imagem; nulas se ela não existe ou não abre. A última fica guardada.
    public static CoresDaImagem? Cores(string? arquivo)
    {
        if (string.IsNullOrEmpty(arquivo)) return null;
        try
        {
            var quando = File.GetLastWriteTimeUtc(arquivo);
            if (_ultima is { } u && u.Arquivo == arquivo && u.Quando == quando) return u.Cores;
            var bgra = new FormatConvertedBitmap(Abrir(arquivo, 128), PixelFormats.Bgra32, null, 0);
            var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
            bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
            var cores = CoresDaImagem.Extrair(pixels);
            _ultima = (arquivo, quando, cores);
            return cores;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }
}

/// Caminho da imagem → miniatura (aba "Papel de parede").
public sealed class MiniaturaDoPapel : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string arquivo) return null;
        try { return ImagemDoPapel.Abrir(arquivo, 420); }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
