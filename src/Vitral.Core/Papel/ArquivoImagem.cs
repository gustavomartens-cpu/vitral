using System.Security.Cryptography;

namespace Vitral.Core.Papel;

/// Nomes e tipos dos arquivos de imagem guardados: 16 dígitos do hash do conteúdo e a extensão.
public static class ArquivoImagem
{
    public const long TamanhoMaximo = 60L * 1024 * 1024;

    /// A extensão pelo começo do arquivo; nula se não for JPG, PNG nem BMP.
    public static string? Extensao(ReadOnlySpan<byte> conteudo) =>
        conteudo.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
        : conteudo.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? ".png"
        : conteudo.StartsWith("BM"u8) ? ".bmp" : null;

    public static string Hash(ReadOnlySpan<byte> conteudo) => Convert.ToHexStringLower(SHA256.HashData(conteudo))[..16];

    /// Só o que <see cref="Hash"/> e <see cref="Extensao"/> produzem: nada de pasta, unidade ou outro tipo.
    public static bool NomeValido(string? nome) =>
        nome is { Length: 20 } && nome[..16].All(char.IsAsciiHexDigitLower) && nome[16..] is (".jpg" or ".png" or ".bmp");
}
