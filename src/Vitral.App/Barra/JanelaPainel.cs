using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// Painel que desce de uma ilha (spec v2 §3.2): janela de vidro como as ilhas, mas ativável (recebe Esc e digitação).
/// Fecha quando perde o foco ou com Esc; quem decide é o <see cref="CoordenadorPaineis"/>.
internal sealed partial class JanelaPainel : Window
{
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x80;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static partial IntPtr GetLong(IntPtr h, int i);
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static partial IntPtr SetLong(IntPtr h, int i, IntPtr v);

    /// Abaixo disto a tela é baixa: as listas abrem inteiras e só o painel rola, em vez de uma rolagem dentro da outra.
    private const double TelaBaixa = 720;

    /// A rolagem recorta o conteúdo: ela avança sobre a margem do painel para o realce e o contorno do foco não saírem cortados.
    private const double Folga = 10;

    private readonly Border _casca;
    private readonly ScrollViewer _rolagem;
    private System.Windows.Threading.DispatcherTimer? _vigiaMenu;
    private DateTime _inicioMenu;
    private bool _vistoMenu;

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr pai, IntPtr depois, string? classe, string? titulo);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(IntPtr h);
    [LibraryImport("user32.dll")] private static partial IntPtr GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(IntPtr h, out uint processo);
    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW", StringMarshalling = StringMarshalling.Utf16)] private static partial int GetClassName(IntPtr h, [Out] char[] nome, int tamanho);

    /// A janela perdeu o foco (clique fora): o coordenador decide se fecha.
    public event Action? PerdeuFoco;

    /// Esc dentro do painel.
    public event Action? PediuFechar;

    public JanelaPainel(string nome, double largura)
    {
        Title = $"Vitral · {nome}";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = true;
        Width = largura;
        SizeToContent = SizeToContent.Height;
        Foreground = (Brush)Application.Current.Resources["Texto"];
        FontFamily = (FontFamily)Application.Current.Resources["FonteCorpo"];
        FontSize = 12;

        _casca = new Border
        {
            BorderBrush = (Brush)Application.Current.Resources["BordaVidro"],
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 14, 16, 14),
        };
        // O conteúdo ocupa também a faixa da barra, que só aparece quando o painel não cabe na tela.
        _rolagem = new ScrollViewer { Style = (Style)Application.Current.Resources["RolagemDoPainel"], Margin = new Thickness(-Folga, -Folga, -Folga - 1, -Folga) };
        _casca.Child = _rolagem;
        Content = _casca;
        VidroIlha.Preparar(this, _casca);
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetLong(h, GwlExStyle, (IntPtr)((long)GetLong(h, GwlExStyle) | WsExToolWindow)); // fora do Alt+Tab
        };
        Deactivated += (_, _) => { if (_vigiaMenu is null) PerdeuFoco?.Invoke(); };
        Activated += (_, _) => PararVigia();
        Closed += (_, _) => PararVigia();
        PreviewMouseWheel += AoRodar;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            PediuFechar?.Invoke();
        };
    }

    /// Clique direito num ícone da bandeja: o menu do app tira o foco do painel, que fica aberto enquanto o menu existir.
    public void SegurarDuranteMenu()
    {
        PararVigia();
        _inicioMenu = DateTime.Now;
        _vistoMenu = false;
        _vigiaMenu = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _vigiaMenu.Tick += (_, _) => VigiarMenu();
        _vigiaMenu.Start();
    }

    private void VigiarMenu()
    {
        if (IsActive) { PararVigia(); return; }
        bool menu = MenuVisivel();
        _vistoMenu |= menu;
        switch (MenuDoIcone.Decidir(menu, _vistoMenu, DateTime.Now - _inicioMenu, OutraJanelaNaFrente()))
        {
            case DecisaoMenu.Esperar: return;
            case DecisaoMenu.Reativar:
                PararVigia();
                Activate();
                if (!IsActive) PerdeuFoco?.Invoke(); // o Windows não devolveu o foco: fecha como antes
                return;
            default:
                PararVigia();
                PerdeuFoco?.Invoke();
                return;
        }
    }

    private void PararVigia()
    {
        _vigiaMenu?.Stop();
        _vigiaMenu = null;
    }

    /// Uma lista sem mais o que rolar para aquele lado passa a roda do mouse ao painel; o ScrollViewer do WPF a engoliria.
    private void AoRodar(object sender, MouseWheelEventArgs e)
    {
        var d = e.OriginalSource as DependencyObject;
        while (d is not null and not ScrollViewer) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        if (d is not ScrollViewer lista || lista == _rolagem) return;
        if (e.Delta > 0 ? lista.VerticalOffset > 0 : lista.VerticalOffset < lista.ScrollableHeight) return;
        e.Handled = true;
        _rolagem.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    /// Menu do Windows ("#32768") visível em algum lugar.
    private static bool MenuVisivel()
    {
        for (var h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "#32768", null); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, "#32768", null))
            if (IsWindowVisible(h)) return true;
        return false;
    }

    /// Uma janela visível de outro app está na frente (o app abriu algo pelo menu). A janela escondida que o app usa
    /// para o menu não conta, nem a área de trabalho.
    private static bool OutraJanelaNaFrente()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || !IsWindowVisible(h)) return false;
        GetWindowThreadProcessId(h, out var processo);
        if (processo == (uint)Environment.ProcessId) return false;
        var nome = new char[64];
        var classe = new string(nome, 0, Math.Max(0, GetClassName(h, nome, nome.Length)));
        return classe is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "#32768");
    }

    public object? Conteudo
    {
        get => _rolagem.Content;
        set
        {
            if (value is FrameworkElement e) e.Margin = new Thickness(Folga, Folga, Folga + 1, Folga); // à direita fica a faixa da barra de rolagem
            _rolagem.Content = value;
        }
    }

    /// Mostra em <paramref name="posicao"/> (DIPs do monitor de escala <paramref name="dpi"/>), assentando de cima com o
    /// conteúdo em cascata. Sem <paramref name="ativar"/> (aberto pelo mouse), não tira o foco de onde se está digitando.
    public void Mostrar(Retangulo posicao, uint dpi, double alturaMaxima, bool ativar = true)
    {
        MaxHeight = alturaMaxima;
        if (alturaMaxima < TelaBaixa) Resources["AlturaLista"] = double.PositiveInfinity;
        else Resources.Remove("AlturaLista");
        _rolagem.ScrollToTop();
        PosicaoNativa.Colocar(this, posicao.X, posicao.Y, dpi);
        ShowActivated = ativar;
        Show();
        if (ativar) Activate();
        Tema.Efeitos.Assentar(_casca, Tema.AssentarDe.Cima, cascata: true);
    }
}

/// Conteúdo de ilha que pede um painel (clique no relógio, na rede, no volume, na bateria, na mídia).
internal interface IPedePainel
{
    event Action<Painel>? Pediu;
}
