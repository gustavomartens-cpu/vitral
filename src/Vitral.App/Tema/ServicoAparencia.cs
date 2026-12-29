using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Vitral.Core.Aparencia;
using Vitral.Core.Perfis;

namespace Vitral.App.Tema;

public enum ParteAparencia { Doca, Notch, Ilhas }

/// Desenha a doca, o notch e as ilhas com a aparência do perfil (spec da aparência §5.1). Cada janela dessas partes
/// junta aos seus recursos o dicionário da parte, que redefine as chaves do tema do Vitral (Texto, Ambar, Linha...) com
/// os valores da aparência; as telas leem essas chaves por DynamicResource, e a janela principal fica com as de
/// sempre. No tema Automático, acompanha o modo e o destaque do Windows.
internal sealed class ServicoAparencia : IControleAparencia
{
    public static ServicoAparencia Instancia { get; } = new();

    private readonly Dictionary<ParteAparencia, ResourceDictionary> _dicionarios = new()
    {
        [ParteAparencia.Doca] = [], [ParteAparencia.Notch] = [], [ParteAparencia.Ilhas] = [],
    };
    private AparenciaPerfil _perfil = EstadoAparencia.Padrao;

    private readonly VigiaWindows _vigia = new();

    private ServicoAparencia()
    {
        VisualDoWindows = LerWindows();
        _vigia.Mudou(VisualDoWindows);
        Recalcular();
        // Modo, destaque e transparência do Windows: recalcula só quando mudaram (o Automático muda; a transparência vale
        // para todos). O Windows manda o aviso muitas vezes sem mudar nada. Este é o único lugar que escuta: as ilhas,
        // os painéis e a doca se refazem pelo Mudou.
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
                Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    var agora = LerWindows();
                    // Troca de tema do Windows (rara) redesenha sempre: o DWM pode soltar o acrílico mesmo sem mudar valores.
                    if (!_vigia.Mudou(agora) && e.Category != UserPreferenceCategory.VisualStyle) return;
                    VisualDoWindows = agora;
                    Recalcular();
                });
            else if (e.Category is UserPreferenceCategory.Desktop)
                Application.Current?.Dispatcher.BeginInvoke(PapelMudou);
        };
    }

    /// O arquivo que o monitor principal mostra agora; o App liga o Windows de verdade.
    public Func<string?> PapelNaTela { get; set; } = () => null;

    private CoresDaImagem? _cores;

    /// As cores da imagem dada, ou da que está na tela.
    public CoresDaImagem? CoresDe(string? arquivo)
    {
        try { return Papel.ImagemDoPapel.Cores(arquivo ?? PapelNaTela()); }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; } // o Windows não respondeu: valem as do tema
    }

    /// O papel de parede trocou (aviso do Windows ou do ObservadorPapel). Com as cores saindo dele, a doca, o notch e as ilhas acompanham a imagem nova.
    internal void PapelMudou()
    {
        ConferirCores();
        PapelDeParedeMudou?.Invoke();
    }

    /// Refaz as cores se a imagem na tela não é mais a da última conta (no login, o Windows pode ainda não ter respondido).
    internal void ConferirCores()
    {
        if (_perfil.CoresDoPapel is not null && CoresDe(null) != _cores) Recalcular();
    }

    public ValoresAparencia Atual { get; private set; } = null!;

    /// O visual do Windows da última leitura que mudou algo.
    public VisualWindows VisualDoWindows { get; private set; }

    /// Os valores mudaram: o vidro e o que é desenhado em código se refazem.
    public event Action? Mudou;

    /// Aviso de área de trabalho do Windows (troca de papel de parede, entre outros): a prévia relê a imagem.
    public event Action? PapelDeParedeMudou;

    public void Aplicar(AparenciaPerfil aparencia)
    {
        _perfil = aparencia;
        Recalcular();
    }

    public ValoresParte Valores(ParteAparencia parte) => parte switch
    {
        ParteAparencia.Doca => Atual.Doca,
        ParteAparencia.Notch => Atual.Notch,
        _ => Atual.Ilhas,
    };

    /// O elemento (janela, menu) passa a ler as cores da parte.
    public void Registrar(FrameworkElement elemento, ParteAparencia parte)
    {
        var d = _dicionarios[parte];
        if (!elemento.Resources.MergedDictionaries.Contains(d)) elemento.Resources.MergedDictionaries.Add(d);
    }

    private void Recalcular()
    {
        _cores = _perfil.CoresDoPapel is null ? null : CoresDe(null);
        Atual = ResolverAparencia.Resolver(_perfil, VisualDoWindows, _cores);
        foreach (var (parte, d) in _dicionarios) Preencher(d, Valores(parte));
        Mudou?.Invoke();
    }

    /// As chaves do tema do Vitral que as telas dessas partes usam (Tokens.xaml), com os valores da aparência.
    private static void Preencher(ResourceDictionary d, ValoresParte v)
    {
        d["Texto"] = Pincel(v.Texto);
        d["TextoSecundario"] = Pincel(v.TextoSecundario);
        d["CorTextoSecundario"] = Cor(v.TextoSecundario);
        d["Ambar"] = Pincel(v.Destaque);
        d["CorAmbar"] = Cor(v.Destaque);
        d["AmbarGradiente"] = Gradiente(v.Destaque);
        d["TextoSobreAmbar"] = Pincel(Luminancia(v.Destaque) > 0.4 ? new CorArgb(255, 0x1B, 0x14, 0x06) : new CorArgb(255, 255, 255, 255));
        d["Linha"] = Pincel(v.Borda);
        d["Borda"] = Pincel(v.Borda);
        d["BordaVidro"] = Contorno(v);
        d["Superficie"] = Pincel(v.Texto.ComAlfa(15));
        d["SuperficieHover"] = Pincel(v.Texto.ComAlfa(26));
        d["Foco"] = Pincel(v.Texto.ComAlfa(0xB3)); // o contorno de foco segue o texto: some no tema claro se for branco
        d["SuperficieBotao"] = Pincel(v.Texto.ComAlfa(0x17));
        d["SuperficieBotaoHover"] = Pincel(v.Texto.ComAlfa(0x29));
        d["Selecao"] = Pincel(v.Destaque.ComAlfa(64));
        d["NoiteVidro"] = Pincel(v.Fundo);
        d["Noite"] = Pincel(v.Fundo.ComAlfa(255));
        d["FundoMenu"] = Pincel(v.FundoMenu);
        d["HoverMenu"] = Pincel(v.Destaque.ComAlfa(0x29));
        d["SeparadorMenu"] = Pincel(v.Texto.ComAlfa(0x17));
        // Corpo do notch e as pílulas (spec §5.2): a principal inverte as cores do texto; o perigo é vermelho legível.
        bool textoClaro = v.TextoClaro;
        var perigo = textoClaro ? new CorArgb(255, 0xFF, 0x8A, 0x8A) : new CorArgb(255, 0xC6, 0x28, 0x28);
        d["PilulaFundo"] = Pincel(v.Texto);
        d["PilulaFundoHover"] = Pincel(textoClaro ? new CorArgb(255, 255, 255, 255) : new CorArgb(255, 0, 0, 0));
        d["PilulaTexto"] = Pincel(v.TextoInverso);
        d["PilulaBorda"] = Pincel(v.Texto.ComAlfa(0x47));
        d["Perigo"] = Pincel(perigo);
        d["PerigoHover"] = Pincel(perigo.ComAlfa(0x29));
    }

    /// Modo, destaque e transparência do Windows agora.
    public static VisualWindows LerWindows()
    {
        using var personalizar = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        bool escuro = personalizar?.GetValue("SystemUsesLightTheme") is not int claro || claro == 0;
        bool transparencia = personalizar?.GetValue("EnableTransparency") is not int t || t != 0;
        using var dwm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
        // AccentColor é ABGR.
        string destaque = dwm?.GetValue("AccentColor") is int abgr
            ? $"#{abgr & 0xFF:X2}{(abgr >> 8) & 0xFF:X2}{(abgr >> 16) & 0xFF:X2}" : "#0078D4";
        return new VisualWindows(escuro, destaque, transparencia);
    }

    public static Color Cor(CorArgb c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    public static SolidColorBrush Pincel(CorArgb c)
    {
        var p = new SolidColorBrush(Cor(c));
        p.Freeze();
        return p;
    }

    /// O contorno de vidro das ilhas, da doca e dos painéis (pesquisa visual §4, passo B). Escuro: o realce de cima cai
    /// até 40% da altura e o resto fica fraco. Claro: fica fraco até 60% e escurece embaixo.
    private static LinearGradientBrush Contorno(ValoresParte v)
    {
        var (cima, baixo) = (Cor(v.BordaCima), Cor(v.BordaBaixo));
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        g.GradientStops.Add(new GradientStop(cima, 0));
        g.GradientStops.Add(v.TextoClaro ? new GradientStop(baixo, 0.4) : new GradientStop(cima, 0.6));
        g.GradientStops.Add(new GradientStop(baixo, 1));
        g.Freeze();
        return g;
    }

    /// O botão principal das ilhas: um pouco mais claro em cima, mais escuro embaixo (como o âmbar de sempre).
    private static LinearGradientBrush Gradiente(CorArgb c)
    {
        static byte Mais(byte v, double f) => (byte)Math.Clamp(v + (255 - v) * f, 0, 255);
        static byte Menos(byte v, double f) => (byte)Math.Clamp(v * (1 - f), 0, 255);
        var g = new LinearGradientBrush(Color.FromRgb(Mais(c.R, .2), Mais(c.G, .2), Mais(c.B, .2)),
            Color.FromRgb(Menos(c.R, .08), Menos(c.G, .08), Menos(c.B, .08)), new Point(0, 0), new Point(1, 1));
        g.Freeze();
        return g;
    }

    public static double Luminancia(CorArgb c)
    {
        static double Canal(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Canal(c.R) + 0.7152 * Canal(c.G) + 0.0722 * Canal(c.B);
    }
}
