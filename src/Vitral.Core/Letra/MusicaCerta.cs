using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Vitral.Core.Letra;

/// A música como o Windows a informa; é tudo o que sai do PC (spec da letra §3).
public sealed record PedidoLetra(string Titulo, string Artista, string? Album, int Segundos);

/// Um registro do serviço de letras.
public sealed record CandidatoLetra(string Titulo, string Artista, double Segundos, bool Instrumental, string? ComTempo);

/// Qual registro é a música que está tocando (spec da letra §4).
public static partial class MusicaCerta
{
    public const double Folga = 3;

    private const string Versoes = @"feat\b|ft\.|with\b|remaster|live\b|ao vivo|ac[úu]stic|acoustic|vers[ãa]o|version|edit\b|mono\b|stereo\b";
    [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(?:" + Versoes + @")[^\)\]]*[\)\]]", RegexOptions.IgnoreCase)] private static partial Regex EntreParenteses();
    [GeneratedRegex(@"\s+-\s+.*\b(?:" + Versoes + ").*$", RegexOptions.IgnoreCase)] private static partial Regex DepoisDoTraco();

    /// O título sem "Remastered", "Ao Vivo", "feat."...: só entre parênteses ou depois de " - ".
    public static string Limpo(string titulo)
    {
        var limpo = DepoisDoTraco().Replace(EntreParenteses().Replace(titulo, ""), "").Trim();
        return limpo.Length == 0 ? titulo.Trim() : limpo;
    }

    /// O título limpo, sem acento, caixa nem pontuação, para comparar.
    public static string Chave(string titulo) => Simples(Limpo(titulo));

    /// O primeiro dos artistas ("A, B" ou "A; B").
    public static string PrimeiroArtista(string artista) => artista.Split([',', ';'], 2)[0].Trim() is { Length: > 0 } a ? a : artista.Trim();

    public static string Simples(string texto)
    {
        var s = new StringBuilder();
        try { texto = texto.Normalize(NormalizationForm.FormD); }
        catch (ArgumentException) { } // emoji cortado ao meio no título: compara como veio
        foreach (char c in texto)
        {
            if (char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) s.Append(char.ToLowerInvariant(c));
            else if (c is not ('\'' or '’') && s.Length > 0 && s[^1] != ' ') s.Append(' ');
        }
        return s.ToString().Trim();
    }

    public static bool Mesma(CandidatoLetra c, PedidoLetra p)
    {
        string titulo = Chave(p.Titulo), artista = Simples(PrimeiroArtista(p.Artista));
        return titulo.Length > 0 && artista.Length > 0
            && Math.Abs(c.Segundos - p.Segundos) <= Folga
            && Chave(c.Titulo) == titulo
            && (Simples(PrimeiroArtista(c.Artista)) == artista || Contem(Simples(c.Artista), artista));
    }

    /// Palavras inteiras: "banda" não está em "abanda".
    private static bool Contem(string texto, string parte) => $" {texto} ".Contains($" {parte} ", StringComparison.Ordinal);

    /// A letra do registro certo de duração mais próxima; null se nenhum serve.
    public static IReadOnlyList<LinhaLetra>? Escolher(IEnumerable<CandidatoLetra> candidatos, PedidoLetra p)
    {
        foreach (var c in candidatos.Where(c => !c.Instrumental && Mesma(c, p)).OrderBy(c => Math.Abs(c.Segundos - p.Segundos)))
        {
            var linhas = LeitorLrc.Ler(c.ComTempo);
            if (linhas.Count > 1 && linhas[^1].Inicio.TotalSeconds <= p.Segundos + Folga) return linhas;
        }
        return null;
    }
}
