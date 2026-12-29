namespace Vitral.Core.Aparencia;

/// Os dois matizes de uma imagem, em OKLCH (clarear ou escurecer não muda o tom): o que cobre mais área, para o fundo, e o
/// mais vivo, para o destaque (nulo numa imagem quase sem cor). Spec de 29/12/2026 §7.
public sealed record CoresDaImagem(double MatizFundo, double ForcaFundo, double? MatizDestaque, double ForcaDestaque)
{
    private const int Faixas = 24;

    /// Dos pixels BGRA de uma imagem já reduzida. Nulo sem pixels opacos.
    public static CoresDaImagem? Extrair(ReadOnlySpan<byte> bgra)
    {
        // Por faixa de matiz: o peso e a soma do vetor (a, b), para o tom sair da média em volta do pico.
        var area = new (double Peso, double A, double B)[Faixas];
        var viva = new (double Peso, double A, double B)[Faixas];
        double forcaArea = 0, forcaViva = 0;
        int n = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] < 128) continue;
            n++;
            var (l, a, b) = ParaOklab(bgra[i + 2], bgra[i + 1], bgra[i]);
            double c = Math.Sqrt(a * a + b * b);
            if (c < 1e-4) continue;
            int faixa = Math.Min(Faixas - 1, (int)(Graus(a, b) / 360 * Faixas));
            void Somar((double Peso, double A, double B)[] onde, double peso)
            {
                var o = onde[faixa];
                onde[faixa] = (o.Peso + peso, o.A + a / c * peso, o.B + b / c * peso);
            }
            if (l is > 0.12 and < 0.97)
            {
                double peso = Math.Min(c, 0.06);
                Somar(area, peso);
                forcaArea += peso;
            }
            if (c > 0.07 && l is > 0.3 and < 0.975)
            {
                Somar(viva, c * c);
                forcaViva += c * c * c;
            }
        }
        if (n == 0) return null;
        double pesoVivo = viva.Sum(v => v.Peso);
        bool temCor = pesoVivo / n > 0.00015;
        return new CoresDaImagem(Pico(area), Math.Min(0.045, forcaArea / n * 1.1),
            temCor ? Pico(viva) : null, temCor ? Math.Clamp(forcaViva / pesoVivo, 0.1, 0.16) : 0);
    }

    private static double Pico((double Peso, double A, double B)[] faixas)
    {
        (double Peso, double A, double B) F(int i) => faixas[(i + Faixas) % Faixas];
        int k = Enumerable.Range(0, Faixas).MaxBy(i => F(i).Peso + 0.5 * (F(i - 1).Peso + F(i + 1).Peso));
        return Graus(F(k - 1).A + F(k).A + F(k + 1).A, F(k - 1).B + F(k).B + F(k + 1).B);
    }

    /// O fundo da parte: claro ou escuro como o tema, só com o tom da imagem. O notch fica um degrau mais escuro.
    public CorArgb Fundo(bool claro, bool notch) =>
        claro ? DeOklch(0.96, Math.Min(ForcaFundo, 0.018), MatizFundo) : DeOklch(notch ? 0.15 : 0.21, ForcaFundo, MatizFundo);

    /// O destaque legível sobre <paramref name="fundo"/> (4,5:1): clareia no escuro, escurece no claro. Nulo sem cor viva.
    public CorArgb? Destaque(CorArgb fundo)
    {
        if (MatizDestaque is not { } matiz) return null;
        return Legivel(DeOklch(Clara(fundo) ? 0.6 : 0.78, ForcaDestaque, matiz), fundo);
    }

    /// A cor, clareada ou escurecida até contrastar 4,5:1 com o fundo. A que já contrasta volta igual.
    public static CorArgb Legivel(CorArgb cor, CorArgb fundo)
    {
        if (ValoresParte.Contraste(cor, fundo) >= 4.5) return cor;
        var (l, a, b) = ParaOklab(cor.R, cor.G, cor.B);
        double c = Math.Sqrt(a * a + b * b), matiz = Graus(a, b);
        double passo = Clara(fundo) ? -0.01 : 0.01;
        while (ValoresParte.Contraste(cor, fundo) < 4.5 && l is > 0 and <= 1) cor = DeOklch(l += passo, c, matiz);
        return cor;
    }

    /// 0,18 é a luminância em que preto e branco contrastam igual.
    private static bool Clara(CorArgb fundo) => ValoresParte.Luminancia(fundo) > 0.18;

    private static double Graus(double a, double b) => (Math.Atan2(b, a) * 180 / Math.PI + 360) % 360;

    private static (double L, double A, double B) ParaOklab(byte r8, byte g8, byte b8)
    {
        static double Linear(byte v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        double r = Linear(r8), g = Linear(g8), b = Linear(b8);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    private static CorArgb DeOklch(double L, double c, double graus)
    {
        double a = c * Math.Cos(graus * Math.PI / 180), b = c * Math.Sin(graus * Math.PI / 180);
        double l = Math.Pow(L + 0.3963377774 * a + 0.2158037573 * b, 3);
        double m = Math.Pow(L - 0.1055613458 * a - 0.0638541728 * b, 3);
        double s = Math.Pow(L - 0.0894841775 * a - 1.2914855480 * b, 3);
        static byte Gama(double v)
        {
            v = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
        }
        return new CorArgb(255, Gama(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s),
            Gama(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s),
            Gama(-0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s));
    }
}
