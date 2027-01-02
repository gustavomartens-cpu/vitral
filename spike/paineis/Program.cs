using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using Vitral.App.Barra;
using Vitral.Core.Agenda;
using Vitral.Core.Aparencia;
using Vitral.Core.Claude;
using Vitral.Core.Controles;
using Vitral.Core.Perfis;
using Vitral.Ui.Barra;

static class Programa
{
    static readonly Assembly App = typeof(PainelVolume).Assembly;
    static object? Icone(string exe) { try { return File.Exists(exe) ? IconImageConverter.GetImageFromAssociatedIcon(exe, IconSize.Large) : null; } catch { return null; } }

    [STAThread]
    static void Main(string[] args)
    {
        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var d in new[] { "Tema/Tokens", "Tema/Estilos", "Tema/Logo", "Barra/IlhasConteudo", "Barra/PaineisEstilos" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Vitral;component/{d}.xaml") });
        if (args[0] == "sonda") { Sonda(); return; }
        if (args[0] == "teclado") { Teclado(); return; }
        double escala = args.Length > 1 ? double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 1.5;
        foreach (var (tema, nome) in new[] { (TemaAparencia.VidroEscuro, "escuro"), (TemaAparencia.Claro, "claro") })
        {
            Salvar(Folha(tema, Som(false, false), Som(true, true), Rede(0), Rede(1)), $"{args[0]}/1-som-e-rede-{nome}.png", escala);
            Salvar(Folha(tema, Rede(2), Bateria(), Controles(false), Controles(true)), $"{args[0]}/2-rede-bateria-controles-{nome}.png", escala);
            Salvar(Folha(tema, Calendario(), Icones(), Pendentes()), $"{args[0]}/3-calendario-icones-pendencias-{nome}.png", escala);
        }
    }

    // ---- Cenas ----

    static (string, double, FrameworkElement) Som(bool aberto, bool mudo)
    {
        var vm = new PainelVolumeViewModel(new Vol(mudo), new Disp(), new Mic(mudo), new Sons(aberto ? 2 : 3), new Nivel());
        vm.Abrir();
        for (int i = 0; i < 3; i++) vm.LerNivel();
        var p = new PainelVolume { DataContext = vm };
        if (aberto) vm.SaidasAbertas = true;
        return (aberto ? "Som: lista aberta e mudo" : "Som", 320, p);
    }

    static (string, double, FrameworkElement) Rede(int cena)
    {
        var fonte = new Wifi(cena);
        var agora = new RelogioFixo();
        var trafego = new Trafego();
        var vm = new PainelWifiViewModel(fonte, new Liga(cena == 2), trafego, agora);
        _ = vm.AbrirAsync();
        for (int i = 0; i < 45; i++) { agora.Agora = agora.Agora.AddSeconds(1); trafego.Passo(i); vm.Tique(); }
        var p = new PainelWifi { DataContext = vm };
        if (cena == 1)
        {
            vm.EscolherCommand.Execute(vm.Redes.First(r => r.Nome == "Apto 302"));
            ((PasswordBox)p.FindName("CaixaSenha")).Password = "12345678";
            vm.ConectarComSenhaCommand.Execute(null);
        }
        return (cena switch { 0 => "Rede", 1 => "Rede: senha incorreta", _ => "Rede: no cabo, sem localização" }, 320, p);
    }

    static (string, double, FrameworkElement) Bateria() =>
        ("Bateria", 320, new PainelBateria { DataContext = new PainelBateriaViewModel(new Bat(), new Modo()) });

    static (string, double, FrameworkElement) Controles(bool lista)
    {
        var vm = new PainelControlesViewModel(new Ctl(), () => DateTime.Now);
        vm.Abrir().GetAwaiter().GetResult();
        vm.MostrarAparelhos = lista;
        return (lista ? "Controles: aparelhos" : "Controles", 320, new PainelControles { DataContext = vm });
    }

    static CalendarioViewModel VmCalendario()
    {
        var fuso = TimeZoneInfo.Local;
        var hoje = new DateTime(2027, 1, 1);
        DateTimeOffset T(int d, int h, int m) { var t = hoje.AddDays(d).AddHours(h).AddMinutes(m); return new(t, fuso.GetUtcOffset(t)); }
        var conta = new ContaAgenda(ProvedorAgenda.Google, "x@x.com", "#4C7DF0");
        var conta2 = new ContaAgenda(ProvedorAgenda.Google, "y@x.com", "#1F9D55");
        var agenda = new ServicoAgenda(() => T(0, 13, 50), fuso);
        agenda.DefinirFontes([
            new Fonte(conta, [new("a", conta, "Reunião de equipe", T(0, 14, 30), T(0, 15, 30), false, null, new Uri("https://meet.google.com/a"), null, false, false), new("c", conta, "Prazo", T(6, 9, 0), T(6, 10, 0), false, null, null, null, false, false)]),
            new Fonte(conta2, [new("b", conta2, "Consulta", T(0, 17, 0), T(0, 17, 45), false, null, null, null, false, false)])]);
        agenda.Atualizar(CancellationToken.None).GetAwaiter().GetResult();
        return new CalendarioViewModel(new RelogioFixo { Agora = hoje.AddHours(13).AddMinutes(50) }, agenda);
    }

    static (string, double, FrameworkElement) Calendario() => ("Calendário", 320, new PainelCalendario { DataContext = VmCalendario() });
    static (string, double, FrameworkElement) Icones() => ("Ícones", 320, new PainelIcones { DataContext = new PainelIconesViewModel(new Band()) });

    static (string, double, FrameworkElement) Pendentes()
    {
        var p = new Pendencias();
        p.Entrou(new("a", "campanhas", default, new DateTime(2027, 1, 1, 13, 40, 0), "Relatório da semana pronto, com os três anúncios que mais trouxeram contatos e a comparação com dezembro."));
        p.Entrou(new("b", "vitral", TipoAviso.Esperando, new DateTime(2027, 1, 1, 14, 2, 0), "As maquetes estão prontas. Qual direção você prefere: A, B ou C?\nPosso seguir com a B, que é a recomendada."));
        var painel = (FrameworkElement)Activator.CreateInstance(App.GetType("Vitral.App.Barra.PainelPendencias")!, p)!;
        var primeiro = Achar<Button>(painel).Last(b => b.Content is StackPanel && System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("vitral"));
        primeiro.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return ("Pendências", 460, painel);
    }

    static IEnumerable<T> Achar<T>(DependencyObject raiz) where T : DependencyObject
    {
        foreach (var f in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
        {
            if (f is T t) yield return t;
            foreach (var n in Achar<T>(f)) yield return n;
        }
    }

    static IEnumerable<T> Visuais<T>(DependencyObject raiz) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var f = VisualTreeHelper.GetChild(raiz, i);
            if (f is T t) yield return t;
            foreach (var n in Visuais<T>(f)) yield return n;
        }
    }

    // ---- Imagem ----

    static FrameworkElement Folha(TemaAparencia tema, params (string Titulo, double Largura, FrameworkElement Painel)[] cenas)
    {
        var v = ResolverAparencia.Resolver(new AparenciaPerfil(tema), new VisualWindows(tema != TemaAparencia.Claro, "#0078D4", true)).Ilhas;
        var cores = new ResourceDictionary();
        App.GetType("Vitral.App.Tema.ServicoAparencia")!.GetMethod("Preencher", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [cores, v]);
        var folha = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (titulo, largura, painel) in cenas)
        {
            var casca = new Border
            {
                Width = largura, Padding = new Thickness(16, 14, 16, 14), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = painel,
                Background = new SolidColorBrush(Color.FromArgb(240, v.Fundo.R, v.Fundo.G, v.Fundo.B)), VerticalAlignment = VerticalAlignment.Top, // o vidro real desfoca
            };
            casca.Resources.MergedDictionaries.Add(cores);
            casca.SetResourceReference(Border.BorderBrushProperty, "BordaVidro");
            casca.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            TextBlock.SetFontFamily(casca, (FontFamily)Application.Current.Resources["FonteCorpo"]);
            TextBlock.SetFontSize(casca, 12);
            var coluna = new StackPanel { Margin = new Thickness(14) };
            coluna.Children.Add(new TextBlock { Text = titulo, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 10) });
            coluna.Children.Add(casca);
            folha.Children.Add(coluna);
        }
        return new Border { Child = folha, Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x5A, 0x78), Color.FromRgb(0x8A, 0x5A, 0x6E), 45) };
    }

    static Window Janela(FrameworkElement e)
    {
        // Fora da tela e sem foco: os modelos e vínculos só se completam dentro de uma janela.
        var j = new Window { Content = e, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false, Left = -20000, Top = -20000 };
        j.Show();
        Esperar(400);
        return j;
    }

    static void Esperar(int ms)
    {
        var quadro = new DispatcherFrame();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { t.Stop(); quadro.Continue = false; };
        t.Start();
        Dispatcher.PushFrame(quadro);
    }

    static void Salvar(FrameworkElement e, string arquivo, double escala)
    {
        var j = Janela(e);
        var b = new RenderTargetBitmap((int)(e.ActualWidth * escala), (int)(e.ActualHeight * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        b.Render(e);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
        using (var f = File.Create(arquivo)) png.Save(f);
        j.Close();
        Console.WriteLine(arquivo);
    }

    // ---- Conferências ----

    /// O foco lógico sobrevive a escolher um dia e a barra responde ao teclado. Não ativa janela nenhuma.
    static void Teclado()
    {
        var vm = VmCalendario();
        var painel = new PainelCalendario { DataContext = vm };
        var j = Janela(painel);
        var dia = Visuais<Button>(painel).First(b => b.DataContext is DiaCalendario { DoMes: true, Numero: 7 });
        dia.Command.Execute(dia.CommandParameter);
        Esperar(100);
        var depois = Visuais<Button>(painel).First(b => b.DataContext is DiaCalendario { DoMes: true, Numero: 7 });
        Console.WriteLine($"dia escolhido: {vm.DiaEscolhido}; o botão do dia é o mesmo depois de escolher: {ReferenceEquals(dia, depois)}; marcado: {((DiaCalendario)depois.DataContext).Escolhido}");
        j.Close();

        var fonte = new Vol(true);
        var som = new PainelVolumeViewModel(fonte, new Disp(), new Mic(false));
        var volume = new PainelVolume { DataContext = som };
        j = Janela(volume);
        var barra = Visuais<Slider>(volume).First();
        Slider.IncreaseSmall.Execute(null, barra);
        Console.WriteLine($"seta na barra: volume {som.Volume}, mudo {som.Mudo}; definidos {string.Join(',', fonte.Definidos)}");
        Baixa(som);
        double antes = volume.ActualHeight;
        som.SaidasAbertas = true; Esperar(500); double aberto = volume.ActualHeight;
        som.SaidasAbertas = false; Esperar(500);
        Console.WriteLine($"altura: {antes:0} fechada, {aberto:0} com a lista, {volume.ActualHeight:0} fechada de novo");
        foreach (var b in Visuais<Control>(volume).Where(c => c.Focusable && c.IsTabStop && c.IsVisible && c is ButtonBase or Slider))
            Console.WriteLine($"  tab: {b.GetType().Name} '{System.Windows.Automation.AutomationProperties.GetName(b)}'");
        j.Close();
    }

    /// A JanelaPainel de verdade, fora da tela e sem foco, com pouco espaço: não passa do limite e rola.
    static void Baixa(PainelVolumeViewModel som)
    {
        som.SaidasAbertas = true;
        foreach (double limite in new[] { 900.0, 260.0 })
        {
            var tipo = App.GetType("Vitral.App.Barra.JanelaPainel")!;
            var j = (Window)Activator.CreateInstance(tipo, "Teste", 320.0)!;
            j.DataContext = som;
            tipo.GetProperty("Conteudo")!.SetValue(j, new PainelVolume());
            tipo.GetMethod("Mostrar")!.Invoke(j, [new Retangulo(-20000, -20000, 320, 0), 96u, limite, false]);
            Esperar(600);
            var r = Visuais<ScrollViewer>(j).First();
            Console.WriteLine($"limite {limite}: janela {j.ActualHeight:0}, sobra para rolar {r.ScrollableHeight:0}, largura do conteúdo {Visuais<PainelVolume>(j).First().ActualWidth:0}");
            j.Close();
        }
        som.SaidasAbertas = false;
    }

    static void Sonda()
    {
        object Nova(string tipo, params object[] a) => Activator.CreateInstance(App.GetType("Vitral.App.Barra." + tipo)!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.OptionalParamBinding, null, a, null)!;
        var ui = Dispatcher.CurrentDispatcher;
        var disp = (IFonteDispositivosAudio)Nova("FonteDispositivosAudioWindows", ui);
        foreach (var d in disp.Saidas.Concat(disp.Entradas)) Console.WriteLine($"{(d.Padrao ? "*" : " ")} {d.Tipo,-12} {d.Titulo} | {d.Detalhe}");
        var rede = Nova("FonteRedeWindows", ui);
        Console.WriteLine($"rede: {((IFonteRede)rede).Atual} {((IFonteRede)rede).Acesso}");
        var trafego = (IFonteTrafego)Nova("FonteTrafegoWindows", (Func<Guid?>)(() => (Guid?)rede.GetType().GetProperty("Placa")!.GetValue(rede)));
        var m = new MedidorTrafego();
        var crono = System.Diagnostics.Stopwatch.StartNew();
        m.Somar(trafego.Ler(), DateTime.Now);
        long primeira = crono.ElapsedMilliseconds;
        var bat = (IFonteBateria)Nova("FonteBateriaWindows", ui);
        Console.WriteLine($"bateria: {bat.Atual} {bat.Capacidade()}");
        var wifi = (IFonteWifi)Nova("FonteWifiWindows", ui);
        var nivel = (IFonteNivelSom)Nova("FonteNivelSomWindows");
        nivel.Abrir();
        Esperar(2500);
        crono.Restart();
        m.Somar(trafego.Ler(), DateTime.Now);
        Console.WriteLine($"trafego: desce {m.Descida:0} sobe {m.Subida:0} bit/s; leituras em {primeira} e {crono.ElapsedMilliseconds} ms; nivel {nivel.Ler()}");
        var w = wifi.Atual;
        Console.WriteLine($"wifi: ligado {w?.RadioLigado}, {w?.Redes.Count} redes, {w?.Acesso}, {w?.Detalhes} -> {string.Join(" / ", EtiquetasRede.De(w?.Detalhes))}");
        nivel.Fechar();
    }

    // ---- Dados de mentira ----

    class RelogioFixo : IRelogioDoSistema { public DateTime Agora { get; set; } = new(2027, 1, 1, 13, 50, 0); }
    class Vol(bool mudo) : IFonteVolume
    {
        public List<int> Definidos { get; } = [];
        public int? Volume { get; private set; } = 64; public bool? Mudo { get; private set; } = mudo; public event Action? Mudou;
        public void Definir(int v) { Definidos.Add(v); Volume = v; Mudou?.Invoke(); } public void AlternarMudo() { Mudo = !Mudo; Mudou?.Invoke(); }
    }
    class Mic(bool mudo) : IFonteMicrofone { public bool? Mudo => mudo; public int? Volume => 75; public event Action? Mudou { add { } remove { } } public void Definir(int v) { } public void AlternarMudo() { } }
    class Nivel : IFonteNivelSom { public void Abrir() { } public void Fechar() { } public double? Ler() => 0.68; }
    class Disp : IFonteDispositivosAudio
    {
        public IReadOnlyList<DispositivoAudio> Saidas => [new("1", "Alto-falantes (HyperX DuoCast)", true, TipoSom.AltoFalante, "HyperX DuoCast"), new("2", "Alto-falantes (Realtek(R) Audio)", false, TipoSom.AltoFalante, "Realtek(R) Audio"),
            new("3", "Odyssey G50SF (NVIDIA High Definition Audio)", false, TipoSom.Tela, "NVIDIA High Definition Audio"), new("4", "Fones de ouvido com um nome comprido que não cabe", false, TipoSom.Fone)];
        public IReadOnlyList<DispositivoAudio> Entradas => [new("5", "Microfone (HyperX DuoCast)", true, TipoSom.Microfone, "HyperX DuoCast"), new("6", "Grupo de microfones (Realtek(R) Audio)", false, TipoSom.Microfone, "Realtek(R) Audio")];
        public bool PodeTrocar => true; public event Action? Mudou { add { } remove { } } public void TornarPadrao(string i) { } public void TornarEntradaPadrao(string i) { }
    }
    class Liga(bool cabo) : IFonteRede { public TipoRede? Atual => cabo ? TipoRede.Cabo : TipoRede.Wifi; public AcessoRede? Acesso => AcessoRede.Internet; public event Action? Mudou { add { } remove { } } }
    class Trafego : IFonteTrafego
    {
        long _r, _e;
        public void Passo(int i) { _r += (long)(2_300_000 * (0.55 + 0.45 * Math.Sin(i * 0.5)) * (0.5 + i / 90.0)); _e += 262_500; }
        public ContadorTrafego? Ler() => new("x", _r, _e);
    }
    class Wifi(int cena) : IFonteWifi
    {
        public EstadoWifi? Atual => new(true, true, cena != 2, cena == 2 ? [new("Casa 5G", 4, true, true, true, false)] :
            [new("Casa 5G", 4, true, true, true, false), new("Casa 2G", 3, true, true, false, false), new("Apto 302", 3, true, false, false, false), new("Padaria Central", 2, false, false, false, false),
             new("Vivo-7C10", 1, true, false, false, false), new("Uma rede com nome comprido demais", 1, true, false, false, false), new("Outra", 1, true, false, false, false)],
            AcessoRede.Internet, new(5_200_000, 5, 780_000_000));
        public event Action? Mudou { add { } remove { } }
        public Task AtualizarAsync() => cena == 0 ? new TaskCompletionSource().Task : Task.CompletedTask;
        public Task<ResultadoConexao> ConectarAsync(string r, string? s) => Task.FromResult(new ResultadoConexao(false, "Senha incorreta."));
        public void Desconectar() { } public Task LigarAsync(bool l) => Task.CompletedTask; public void AbrirConfiguracoes(string u) { }
    }
    class Bat : IFonteBateria { public EstadoBateria? Atual => new(64, false, new TimeSpan(3, 20, 0)); public (int Hoje, int Nova)? Capacidade() => (41439, 54891); public event Action? Mudou { add { } remove { } } }
    class Modo : IFonteModoEnergia { public ModoEnergia? Atual => ModoEnergia.Equilibrado; public event Action? Mudou { add { } remove { } } public void Definir(ModoEnergia m) { } public void Reler() { } }
    class Ctl : IFonteControles
    {
        public Task<EstadoControles> Ler() => Task.FromResult(new EstadoControles(true, false, false, true, [new("1", "Tela do notebook", 70), new("2", "Odyssey G50SF", 45)],
            [new("1", "JBL Tune", TipoAparelho.Audio, true, true), new("2", "Teclado", TipoAparelho.Teclado, true, false), new("3", "Celular", TipoAparelho.Celular, false, false)]));
        public Task<bool> Bluetooth(bool l) => Task.FromResult(true); public Task<bool> Aviao(bool l) => Task.FromResult(true); public Task<bool> NaoPerturbe(bool l) => Task.FromResult(true);
        public Task<bool> LuzNoturna(bool l) => Task.FromResult(true); public void Brilho(string t, int v) { } public Task<bool> Aparelho(AparelhoBluetooth a) => Task.FromResult(true);
    }
    class Band : IFonteBandeja
    {
        public IReadOnlyList<IconeBandeja> Icones => [new("1", "Steam", Icone(@"G:\Steam\steam.exe"), false), new("2", "Google Chrome\nTrabalhando", Icone(@"C:\Program Files\Google\Chrome\Application\chrome.exe"), false),
            new("3", "OneDrive - Pessoal", Icone(@"C:\Windows\explorer.exe"), false), new("4", "Gerenciador", Icone(@"C:\Windows\System32\Taskmgr.exe"), false), new("5", "Bloco de notas", Icone(@"C:\Windows\notepad.exe"), false)];
        public bool Disponivel => true; public event Action? Mudou { add { } remove { } } public void Clicar(string id, BotaoMouse b) { }
    }
    class Fonte(ContaAgenda conta, IReadOnlyList<Compromisso> lista) : IFonteAgenda { public ContaAgenda Conta => conta; public Task<IReadOnlyList<Compromisso>> Ler(DateTimeOffset de, DateTimeOffset ate, CancellationToken c) => Task.FromResult(lista); }
    class Sons(int quantos) : IFonteVolumeApps 
    {
        public IReadOnlyList<SessaoSom> Sessoes => new SessaoSom[] { new("a", "Google Chrome", Icone(@"C:\Program Files\Google\Chrome\Application\chrome.exe"), 82, false, true), new("b", "Spotify", null, 46, true, true),
            new("c", "Um jogo com nome bem comprido que não cabe", Icone(@"G:\Steam\steam.exe"), 100, false, true) }.Take(quantos).ToList();
        public event Action? Mudou { add { } remove { } } public void Abrir() { } public void Fechar() { } public void Definir(string c, int v) { } public void DefinirMudo(string c, bool m) { }
    }
}
