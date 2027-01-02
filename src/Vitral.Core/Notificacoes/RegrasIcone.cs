namespace Vitral.Core.Notificacoes;

/// As contas do ícone de um app no painel de notificações (spec de 01/01/2027 §4). Os pixels são BGRA pré-multiplicado,
/// sem sobra entre as linhas.
public static class RegrasIcone
{
    private const byte Visivel = 16; // abaixo disso é sombra ou borda quase transparente

    /// O quadrado em volta do desenho, sem a sobra transparente (os logos de pacote vêm com o desenho no terço do meio).
    /// Nulo quando não há o que cortar: imagem vazia ou desenho que não cabe num quadrado dentro dela.
    public static (int X, int Y, int Lado)? Desenho(ReadOnlySpan<byte> bgra, int largura, int altura)
    {
        int x0 = largura, y0 = altura, x1 = -1, y1 = -1;
        for (int y = 0; y < altura; y++)
            for (int x = 0; x < largura; x++)
            {
                if (bgra[(y * largura + x) * 4 + 3] <= Visivel) continue;
                (x0, x1) = (Math.Min(x0, x), Math.Max(x1, x));
                (y0, y1) = (Math.Min(y0, y), Math.Max(y1, y));
            }
        if (x1 < 0) return null;
        int l = x1 - x0 + 1, a = y1 - y0 + 1, lado = Math.Max(l, a);
        if (lado > Math.Min(largura, altura)) return null;
        return (Math.Clamp(x0 - (lado - l) / 2, 0, largura - lado), Math.Clamp(y0 - (lado - a) / 2, 0, altura - lado), lado);
    }

    /// Algum pixel visível.
    public static bool TemDesenho(ReadOnlySpan<byte> bgra)
    {
        for (int i = 3; i < bgra.Length; i += 4)
            if (bgra[i] > Visivel) return true;
        return false;
    }

    /// O desenho sumiria no fundo do tema: quase preto no escuro, quase branco no claro.
    public static bool PrecisaFundo(ReadOnlySpan<byte> bgra, bool temaEscuro)
    {
        double luz = 0, alfa = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            luz += 0.0722 * bgra[i] + 0.7152 * bgra[i + 1] + 0.2126 * bgra[i + 2];
            alfa += bgra[i + 3];
        }
        if (alfa == 0) return false;
        return temaEscuro ? luz / alfa < 0.25 : luz / alfa > 0.88;
    }
}
