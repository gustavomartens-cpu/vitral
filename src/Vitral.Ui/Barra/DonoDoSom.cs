using Vitral.Core.Doca;

namespace Vitral.Ui.Barra;

/// Um processo com som, ou um dos que o abriram. Caminho vazio = o Windows não deixou ler.
public sealed record ProcessoSom(string Caminho, string? AppId);

/// De que app é o som, e com que nome ele aparece (spec do volume por app §4.7 e §4.8).
public static class DonoDoSom
{
    public const string SemNome = "App sem nome";

    /// A posição do dono em <paramref name="cadeia"/>: o processo do som, o que o abriu, e assim por diante. Sobe do
    /// ajudante para o app; um programa aberto por outro (um jogo pela Steam, o navegador por um atalho) fica ele mesmo.
    public static int Escolher(IReadOnlyList<ProcessoSom> cadeia)
    {
        int i = 0;
        while (i + 1 < cadeia.Count && Ajudante(cadeia[i].Caminho, cadeia[i + 1].Caminho)) i++;
        return i;
    }

    private static bool Ajudante(string caminho, string pai)
    {
        if (caminho.Length == 0 || pai.Length == 0) return false;
        if (string.Equals(caminho, pai, StringComparison.OrdinalIgnoreCase)) return true;
        var nome = Path.GetFileNameWithoutExtension(caminho);
        if (nome.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase)) return true; // o miolo web de outro app
        if (caminho.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase)) return false; // jogo, mesmo com nome de "Steam…"
        return (Path.GetDirectoryName(caminho) + "\\").StartsWith(Path.GetDirectoryName(pai) + "\\", StringComparison.OrdinalIgnoreCase)
            && nome.StartsWith(Path.GetFileNameWithoutExtension(pai), StringComparison.OrdinalIgnoreCase);
    }

    /// Igual para todas as sessões do mesmo app, inclusive entre versões de um app da loja.
    public static string Chave(ProcessoSom dono) => (dono.AppId ?? PacoteDaLoja.SemVersao(dono.Caminho)).ToLowerInvariant();

    public static string Nome(string? daLoja, string? daSessao, string? descricao, string caminho)
    {
        if (daSessao?.StartsWith('@') == true) daSessao = null; // endereço de um texto dentro de uma DLL
        foreach (var nome in new[] { daLoja, daSessao, descricao })
            if (!string.IsNullOrWhiteSpace(nome)) return nome.Trim();
        var arquivo = Path.GetFileNameWithoutExtension(caminho);
        return arquivo.Length == 0 ? SemNome : char.ToUpperInvariant(arquivo[0]) + arquivo[1..];
    }
}
