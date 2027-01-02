using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using Vitral.App.Barra;
using Vitral.Core.Aparencia;
using Vitral.Core.Perfis;
using Vitral.Ui.Barra;

static class Maquete
{
    record App(string Nome, int Volume, object? Icone, bool Mudo = false, bool Parado = false);

    static object? Icone(string exe) { try { return File.Exists(exe) ? IconImageConverter.GetImageFromAssociatedIcon(exe, IconSize.Large) : null; } catch { return null; } }

    static object? Loja(string aumid) { try { return IconeDoIniciar.Ler(aumid, 48); } catch (Exception e) { Console.WriteLine($"{aumid}: {e.Message}"); return null; } }

    [STAThread]
    static void Main(string[] args)
    {
        var saida = args[0];
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var d in new[] { "Tema/Tokens", "Tema/Estilos", "Tema/Logo", "Barra/IlhasConteudo" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Vitral;component/{d}.xaml") });

        string pf = @"C:\Program Files\";
        var chrome = new App("Google Chrome", 100, Icone(pf + @"Google\Chrome\Application\chrome.exe"));
        var spotify = new App("Spotify", 62, Loja("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"));
        var whats = new App("WhatsApp", 80, Loja("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App"), Mudo: true);
        var steam = new App("Steam", 45, Icone(@"G:\Steam\steam.exe"), Parado: true);
        var claude = new App("Claude", 100, Loja("Claude_pzs8sxrjxfjjc!Claude"));
        var longo = new App("Um jogo com nome bem comprido que não cabe", 30, null);
        var explorer = new App("Explorador de Arquivos", 75, Icone(@"C:\Windows\explorer.exe"));
        App[] nenhum = [], poucos = [spotify, chrome, whats], muitos = [spotify, chrome, whats, longo, steam, claude, explorer];

        foreach (var (tema, arquivo) in new[] { (TemaAparencia.VidroEscuro, "escuro"), (TemaAparencia.Claro, "claro") })
        {
            Salvar(Folha(tema, ("Nenhum app tocando", nenhum, false), ("Poucos", poucos, false), ("Muitos (rola)", muitos, false)), $"{saida}/volume-{arquivo}.png");
            Salvar(Folha(tema, ("A: só os que tocam", poucos, false), ("B: com a linha dos outros", poucos, true)), $"{saida}/opcoes-{arquivo}.png");
        }
    }

    static FrameworkElement Folha(TemaAparencia tema, params (string Titulo, App[] Apps, bool Outros)[] cenas)
    {
        var v = ResolverAparencia.Resolver(new AparenciaPerfil(tema), new VisualWindows(tema != TemaAparencia.Claro, "#0078D4", true)).Ilhas;
        var cores = new ResourceDictionary();
        typeof(PainelVolume).Assembly.GetType("Vitral.App.Tema.ServicoAparencia")!.GetMethod("Preencher", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [cores, v]);
        var folha = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (titulo, apps, outros) in cenas)
        {
            var painel = new PainelVolume { DataContext = new PainelVolumeViewModel(new Vol(), new Disp(), new Mic()) };
            if (apps.Length > 0)
            {
                var secao = (StackPanel)XamlReader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Apps.xaml")));
                secao.DataContext = new { Apps = apps };
                if (outros) ((Button)secao.FindName("Outros")).Visibility = Visibility.Visible;
                ((StackPanel)painel.Content).Children.Insert(2, secao);
            }
            var casca = new Border
            {
                Width = 280, Padding = new Thickness(16, 14, 16, 14), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = painel,
                Background = new SolidColorBrush(Color.FromArgb(240, v.Fundo.R, v.Fundo.G, v.Fundo.B)), VerticalAlignment = VerticalAlignment.Top, // o vidro real desfoca; aqui é uma cor quase opaca
            };
            casca.Resources.MergedDictionaries.Add(cores);
            casca.SetResourceReference(Border.BorderBrushProperty, "BordaVidro");
            casca.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            TextBlock.SetFontFamily(casca, (FontFamily)Application.Current.Resources["FonteCorpo"]);
            TextBlock.SetFontSize(casca, 12);
            var coluna = new StackPanel { Margin = new Thickness(18) };
            coluna.Children.Add(new TextBlock { Text = titulo, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 10) });
            coluna.Children.Add(casca);
            folha.Children.Add(coluna);
        }
        return new Border { Child = folha, Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x5A, 0x78), Color.FromRgb(0x8A, 0x5A, 0x6E), 45) };
    }

    static void Salvar(FrameworkElement e, string arquivo)
    {
        // Janela fora da tela, sem foco: os modelos e vínculos só se completam dentro de uma.
        var j = new Window { Content = e, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false, Left = -20000, Top = -20000 };
        j.Show();
        j.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var b = new RenderTargetBitmap((int)(e.ActualWidth * 2), (int)(e.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        b.Render(e);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
        using (var f = File.Create(arquivo)) png.Save(f);
        j.Close();
        Console.WriteLine(arquivo);
    }

    class Vol : IFonteVolume { public int? Volume => 54; public bool? Mudo => false; public event Action? Mudou { add { } remove { } } public void Definir(int v) { } public void AlternarMudo() { } }
    class Mic : IFonteMicrofone { public bool? Mudo => false; public event Action? Mudou { add { } remove { } } public void AlternarMudo() { } }
    class Disp : IFonteDispositivosAudio
    {
        public IReadOnlyList<DispositivoAudio> Saidas => [new("1", "Alto-falantes", true), new("2", "Fone de ouvido", false)];
        public IReadOnlyList<DispositivoAudio> Entradas => [new("3", "Microfone", true)];
        public bool PodeTrocar => true; public event Action? Mudou { add { } remove { } } public void TornarPadrao(string i) { } public void TornarEntradaPadrao(string i) { }
    }
}
