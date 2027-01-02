using System.Net;
using System.Text.Json;

namespace Vitral.Core.Letra;

/// Linhas nulas: não há letra (ou a busca falhou). Esperar: quanto o serviço mandou esperar.
public sealed record ResultadoBusca(IReadOnlyList<LinhaLetra>? Linhas, bool Falhou = false, TimeSpan? Esperar = null);

public interface IBuscaLetra
{
    /// Nunca lança: sem rede, resposta estranha ou limite de pedidos viram Falhou.
    Task<ResultadoBusca> BuscarAsync(PedidoLetra pedido, CancellationToken cancelar);
}

/// Busca no LRCLIB (spec da letra §3): primeiro a música exata; sem letra com tempo nela, a busca.
public sealed class BuscadorLrclib(HttpClient http, string versao) : IBuscaLetra
{
    private const string Base = "https://lrclib.net/api/";

    private sealed class Recusado(HttpStatusCode codigo, TimeSpan? esperar) : Exception($"LRCLIB: {(int)codigo}")
    {
        public TimeSpan? Esperar => esperar;
    }

    public async Task<ResultadoBusca> BuscarAsync(PedidoLetra p, CancellationToken cancelar)
    {
        try
        {
            var exata = $"get?track_name={E(p.Titulo)}&artist_name={E(p.Artista)}"
                + (string.IsNullOrWhiteSpace(p.Album) ? "" : $"&album_name={E(p.Album)}") + $"&duration={p.Segundos}";
            using (var json = await Pedir(exata, cancelar).ConfigureAwait(false))
                if (json is not null)
                {
                    var c = Ler(json.RootElement);
                    if (c.Instrumental && MusicaCerta.Mesma(c, p)) return new(null);
                    if (MusicaCerta.Escolher([c], p) is { } linhas) return new(linhas);
                }
            var busca = $"search?track_name={E(MusicaCerta.Limpo(p.Titulo))}&artist_name={E(MusicaCerta.PrimeiroArtista(p.Artista))}";
            using var lista = await Pedir(busca, cancelar).ConfigureAwait(false);
            return new(lista is null ? null : MusicaCerta.Escolher([.. lista.RootElement.EnumerateArray().Select(Ler)], p));
        }
        catch (Recusado r) { return new(null, Falhou: true, r.Esperar); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException
            or IOException or FormatException) { return new(null, Falhou: true); }
    }

    private static string E(string s) => Uri.EscapeDataString(s);

    /// Null no 404 (não existe) e no 400 (o serviço não aceitou este título; não é queda dele).
    private async Task<JsonDocument?> Pedir(string caminho, CancellationToken cancelar)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, Base + caminho);
        pedido.Headers.UserAgent.ParseAdd($"Vitral/{versao} (https://github.com/gustavomartens-cpu/vitral)"); // o serviço pede que o app se identifique
        using var r = await http.SendAsync(pedido, cancelar).ConfigureAwait(false);
        if (r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return null;
        if (!r.IsSuccessStatusCode)
            throw new Recusado(r.StatusCode, r.Headers.RetryAfter is { } e ? e.Delta ?? e.Date - DateTimeOffset.UtcNow : null);
        return JsonDocument.Parse(await r.Content.ReadAsByteArrayAsync(cancelar).ConfigureAwait(false));
    }

    private static CandidatoLetra Ler(JsonElement e) => new(
        Texto(e, "trackName") ?? "", Texto(e, "artistName") ?? "",
        e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0,
        e.TryGetProperty("instrumental", out var i) && i.ValueKind == JsonValueKind.True, Texto(e, "syncedLyrics"));

    private static string? Texto(JsonElement e, string nome) => e.TryGetProperty(nome, out var v) ? v.GetString() : null;
}
