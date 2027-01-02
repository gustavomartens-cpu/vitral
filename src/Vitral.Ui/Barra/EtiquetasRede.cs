using System.Globalization;

namespace Vitral.Ui.Barra;

/// Os textos da rede (spec dos painéis §4.2). O que o Windows não informou não vira etiqueta.
public static class EtiquetasRede
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<string> De(DetalhesRede? d)
    {
        if (d is null) return [];
        string? banda = Banda(d.FrequenciaKhz);
        return new[]
        {
            banda,
            d.Geracao switch { null => null, 6 when banda == "6 GHz" => "Wi-Fi 6E", { } g => $"Wi-Fi {g}" },
            d.BitsPorSegundo is > 0 and { } bps ? Velocidade(bps) : null,
        }.OfType<string>().ToList();
    }

    private static string? Banda(int? khz) => khz switch
    {
        >= 2_400_000 and < 2_500_000 => "2,4 GHz",
        >= 4_900_000 and < 5_925_000 => "5 GHz",
        >= 5_925_000 and < 7_200_000 => "6 GHz",
        _ => null,
    };

    /// A geração comercial pelo padrão de rádio do Windows (dot11_phy_type).
    public static int? Geracao(int padrao) => padrao switch { 7 => 4, 8 => 5, 10 => 6, 11 => 7, _ => null };

    /// "850 kb/s", "18,4 Mb/s", "780 Mb/s", "1,2 Gb/s".
    public static string Velocidade(double bitsPorSegundo)
    {
        double k = Math.Max(0, bitsPorSegundo) / 1000;
        if (Math.Round(k) < 1000) return $"{Math.Round(k).ToString("0", PtBr)} kb/s";
        double m = k / 1000;
        if (Math.Round(m) < 1000) return $"{m.ToString(m < 99.95 ? "0.#" : "0", PtBr)} Mb/s";
        return $"{(m / 1000).ToString("0.#", PtBr)} Gb/s";
    }

    public static string Conexao(AcessoRede? acesso) => acesso switch
    {
        AcessoRede.Internet => "Conectado, com internet",
        AcessoRede.Portal => "Conectado, falta entrar na rede",
        AcessoRede.SemInternet => "Conectado, sem internet",
        _ => "Conectado",
    };
}
