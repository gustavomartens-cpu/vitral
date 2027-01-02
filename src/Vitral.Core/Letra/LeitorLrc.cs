using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitral.Core.Letra;

/// Uma linha da letra e quando ela começa. Texto vazio: trecho sem canto.
public readonly record struct LinhaLetra(TimeSpan Inicio, string Texto);

/// Lê a letra com tempo (formato LRC: "[mm:ss.cc] texto"). Nunca lança: o que não entende, pula.
public static partial class LeitorLrc
{
    private const int TextoMaximo = 300;

    [GeneratedRegex(@"\G\s*\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]")] private static partial Regex Marca();
    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>")] private static partial Regex MarcaDePalavra();
    [GeneratedRegex(@"^\s*\[offset:\s*([+-]?\d{1,7})\s*\]", RegexOptions.IgnoreCase)] private static partial Regex Deslocamento();

    /// As linhas em ordem; vazio sem nenhuma linha cantada.
    public static IReadOnlyList<LinhaLetra> Ler(string? lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc)) return [];
        var linhas = new List<LinhaLetra>();
        int deslocamento = 0; // em ms; positivo adianta a letra
        foreach (var bruta in lrc.Split('\n'))
        {
            if (Deslocamento().Match(bruta) is { Success: true } d)
            {
                deslocamento = int.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture);
                continue;
            }
            var inicios = new List<TimeSpan>();
            int fim = 0;
            for (var m = Marca().Match(bruta); m.Success; m = m.NextMatch())
            {
                int ms = m.Groups[3].Success ? int.Parse(m.Groups[3].Value.PadRight(3, '0'), CultureInfo.InvariantCulture) : 0;
                inicios.Add(new TimeSpan(0, 0, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), ms));
                fim = m.Index + m.Length;
            }
            if (inicios.Count == 0) continue;
            var texto = MarcaDePalavra().Replace(bruta[fim..], "").Trim();
            if (texto.Length > TextoMaximo) texto = texto[..TextoMaximo];
            foreach (var i in inicios) linhas.Add(new(i, texto));
        }
        if (linhas.All(l => l.Texto.Length == 0)) return [];
        var ajuste = TimeSpan.FromMilliseconds(deslocamento);
        return [.. linhas.Select(l => l with { Inicio = l.Inicio > ajuste ? l.Inicio - ajuste : TimeSpan.Zero }).OrderBy(l => l.Inicio)];
    }

    /// A linha que vale na posição; -1 antes da primeira.
    public static int Indice(IReadOnlyList<LinhaLetra> linhas, TimeSpan posicao)
    {
        int i = -1;
        while (i + 1 < linhas.Count && linhas[i + 1].Inicio <= posicao) i++;
        return i;
    }
}
