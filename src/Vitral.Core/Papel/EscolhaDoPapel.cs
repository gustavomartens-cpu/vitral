using Vitral.Core.Perfis;

namespace Vitral.Core.Papel;

/// Qual imagem do perfil vai para um monitor (spec §4). Nula = não mexer nele.
public static class EscolhaDoPapel
{
    public static string? Para(PapelPerfil papel, MonitorDaTela monitor, IReadOnlyList<MonitorDaTela> monitores)
    {
        var entradas = papel.PorMonitor ?? [];
        if (entradas.FirstOrDefault(e => Igual(e.Monitor, monitor.Id)) is { } exata) return exata.Imagem;
        // Só a entrada de um monitor que não está ligado pode ir para outro: dois iguais não trocam de imagem.
        var livres = entradas.Where(e => !monitores.Any(m => m.Conectado && Igual(m.Id, e.Monitor))).ToList();
        if (Modelo(monitor.Id) is { } modelo)
        {
            // Dois monitores iguais que mudaram de porta: o primeiro fica com a primeira imagem, o segundo com a segunda.
            int ordem = monitores.Where(m => m.Conectado && Igual(Modelo(m.Id), modelo) && !entradas.Any(e => Igual(e.Monitor, m.Id)))
                .TakeWhile(m => !Igual(m.Id, monitor.Id)).Count();
            if (livres.Where(e => Igual(Modelo(e.Monitor), modelo)).ElementAtOrDefault(ordem) is { } mesmo) return mesmo.Imagem;
        }
        if (monitor.Principal && livres.FirstOrDefault(e => e.Principal) is { } principal) return principal.Imagem;
        return papel.Imagem;
    }

    /// "\\?\DISPLAY#SAM79A8#5&amp;..." → "SAM79A8"; o resto do id muda com a porta.
    private static string? Modelo(string id) => id.Split('#') is { Length: > 2 } partes ? partes[1] : null;

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// O valor do Windows (DESKTOP_WALLPAPER_POSITION). Estender é uma imagem só por cima de todos: por monitor, preenche.
    public static int Posicao(PapelPerfil papel) => papel.Ajuste switch
    {
        AjustePapel.Centralizar => 0,
        AjustePapel.LadoALado => 1,
        AjustePapel.Esticar => 2,
        AjustePapel.Ajustar => 3,
        AjustePapel.Estender when papel.PorMonitor is not { Count: > 0 } => 5,
        _ => 4,
    };

    /// O caminho contrário, para "Usar a que está na tela".
    public static AjustePapel Ajuste(int posicao) => posicao switch
    {
        0 => AjustePapel.Centralizar,
        1 => AjustePapel.LadoALado,
        2 => AjustePapel.Esticar,
        3 => AjustePapel.Ajustar,
        5 => AjustePapel.Estender,
        _ => AjustePapel.Preencher,
    };
}
