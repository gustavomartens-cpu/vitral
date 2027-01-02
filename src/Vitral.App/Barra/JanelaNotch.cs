using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Vitral.App.Tema;
using Vitral.Core.Formas;
using Vitral.Ui.Tema;
using Shape = System.Windows.Shapes.Shape;
using Vitral.Core.Claude;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O notch vivo (spec do notch vivo §3): janela transparente com o corpo preto sólido e as orelhas, do tamanho máximo
/// do corpo; só o desenho muda de tamanho dentro dela. Mostra o relógio (normal e lembrete), o aviso do Claude, ou as
/// laterais ao passar o mouse (Claude à esquerda, notificações à direita).
internal sealed partial class JanelaNotch : Window, IPedePainel
{
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x80, WsExNoActivate = 0x08000000;
    private const double Folga = 36; // o mesmo respiro de 18 px de cada lado da ilha do relógio de antes

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static partial IntPtr GetLong(IntPtr h, int i);
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static partial IntPtr SetLong(IntPtr h, int i, IntPtr v);

    private static readonly Brush CorClaude = Congelado(new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x57)));

    // Movimento do corpo (pesquisa dos notches V1): uma mola por medida, que guarda a velocidade. Um aviso que chega no
    // meio da abertura de uma ficha muda o rumo da forma sem recomeçar parada. As orelhas (V2) seguem a altura.
    private readonly Mola _largura = new(120), _altura = new(NotchMedidas.AlturaNormal), _raio = new(NotchMedidas.RaioNormal);
    private bool _rodando;
    private TimeSpan? _ultimoQuadro;
    private DateTime _ultimoPulso;

    /// Os painéis à vista (ou entrando): só a troca de visível para escondido, e vice-versa, anima (V3).
    private readonly HashSet<UIElement> _mostrando = [];

    private double LarguraCorpo => _largura.Valor;
    private double AlturaCorpo => _altura.Valor;
    private double RaioCorpo => _raio.Valor;

    /// Área de passar o mouse (V7): o corpo e uma faixa invisível na borda de cima da tela, por cima das orelhas e um
    /// pouco além delas; jogar o mouse para o alto conta como estar em cima do notch. No formato Ilha, a faixa também é
    /// a ponte entre a borda e o corpo solto.
    private readonly Grid _areaMouse = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    private readonly Border _faixaMouse = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
    private const double FaixaAlem = 12, FaixaMinima = 6;

    private readonly Border _topo = new() { Height = PosicaoIlhas.NotchSobra + 1, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Path _forma = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    private readonly Grid _corpo = new();
    // Sobre o corpo opaco, o fundo transparente recebe o clique em qualquer ponto; fora do corpo, o clique atravessa.
    private readonly Grid _conteudo = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, ClipToBounds = true };
    private readonly FrameworkElement _relogio;
    private readonly Border _meio = new() { Background = Brushes.Transparent, Cursor = Cursors.Hand };
    private readonly StackPanel _linhaRelogio = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _ponto;
    private readonly Grid _painelAviso = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 0), Opacity = 0, Visibility = Visibility.Collapsed };

    // Ficha do pedido de permissão (spec das permissões §4.1)
    private readonly StackPanel _painelPedido = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 0), Opacity = 0, Visibility = Visibility.Collapsed };
    private readonly TextBlock _pedidoTitulo = new() { FontWeight = FontWeights.SemiBold, FontSize = 12 };
    private readonly TextBlock _pedidoSessao = new() { FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _pedidoResumo = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _pedidoFila = new() { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
    private readonly StackPanel _botoes = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _confirmacao = new() { FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Height = 28, Visibility = Visibility.Collapsed };
    private readonly ScaleTransform _tempoRestante = new(1, 1);
    private readonly Dictionary<string, TaskCompletionSource<RespostaPedido?>> _esperando = [];
    private string? _pedidoMostrado;
    private Border _botaoSempre = null!;
    private readonly TextBlock _titulo = new() { FontWeight = FontWeights.SemiBold, FontSize = 12 };
    private readonly TextBlock _detalhe = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _abrir = new() { FontSize = 11, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid _simbolo = new() { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Image _logoVitral = new() { Width = 22, Height = 22, Visibility = Visibility.Collapsed };
    private readonly Border _esquerda, _direita;
    private readonly TextBlock _esquerdaTitulo = new() { FontSize = 11, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _esquerdaSessao = new() { FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly EstadoNotch _estado = new(() => DateTime.Now);
    private readonly DispatcherTimer _tique = new() { Interval = TimeSpan.FromMilliseconds(250) };
    // Lembrete da agenda: confere de vez em quando se o compromisso já acabou (o _tique só corre com aviso ou mouse).
    private readonly DispatcherTimer _tiqueAgenda = new() { Interval = TimeSpan.FromSeconds(15) };
    private readonly TextBlock _textoSino = new() { Text = "Notificações", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
    private readonly Image _iconeNotificacao = new() { Width = 22, Height = 22, Visibility = Visibility.Collapsed };
    private readonly TextBlock _iconeAgenda = new() { Text = "", FontSize = 20, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private Border? _entrar;

    public event Action<Painel>? Pediu;

    /// Clique no aviso de atualização: reiniciar para a versão nova (spec da atualização §5.3).
    public event Action? PediuReiniciar;

    /// A largura do corpo no estado normal mudou (o relógio cresceu ou encolheu): as outras ilhas se reposicionam.
    public event Action? LarguraNormalMudou;

    public JanelaNotch(FrameworkElement relogio)
    {
        Title = "Vitral · Relógio";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        Width = NotchMedidas.JanelaLargura;
        Height = NotchMedidas.JanelaAltura;
        // Cores da aparência do notch (spec da aparência §5.2): as chaves do tema redefinidas para esta janela.
        ServicoAparencia.Instancia.Registrar(this, ParteAparencia.Notch);
        SetResourceReference(ForegroundProperty, "Texto");
        FontFamily = (FontFamily)Application.Current.Resources["FonteCorpo"];
        FontSize = 12;

        _relogio = relogio;
        _relogio.IsHitTestVisible = false; // o clique é do notch (decide entre calendário e Claude)
        _ponto = new Ellipse
        {
            Width = 6, Height = 6, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
        };
        _ponto.SetResourceReference(Shape.FillProperty, "Ambar");
        AplicarAparencia();
        Action aoMudar = AplicarAparencia;
        Action aoMudarFormas = AplicarFormas; // spec das formas §4.2: altura, texto, orelhas e raio
        ServicoFormas.Instancia.Mudou += aoMudarFormas;
        Closed += (_, _) => ServicoFormas.Instancia.Mudou -= aoMudarFormas;
        ServicoAparencia.Instancia.Mudou += aoMudar;
        Closed += (_, _) => ServicoAparencia.Instancia.Mudou -= aoMudar;
        AplicarFormasNoRelogio();
        _linhaRelogio.Children.Add(_relogio);
        _linhaRelogio.Children.Add(_ponto);
        MontarLados();
        MontarAviso();
        _esquerda = MontarEsquerda();
        _direita = MontarDireita();

        var miolo = new Grid();
        miolo.Children.Add(_linhaRelogio);
        miolo.Children.Add(_painelAviso);
        MontarPedido();
        miolo.Children.Add(_painelPedido);
        MontarResposta();
        miolo.Children.Add(_painelResposta);
        MontarPergunta();
        miolo.Children.Add(_painelPergunta);
        _meio.Child = miolo;
        _conteudo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _conteudo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _conteudo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_esquerda, 0);
        Grid.SetColumn(_meio, 1);
        Grid.SetColumn(_direita, 2);
        _conteudo.Children.Add(_esquerda);
        _conteudo.Children.Add(_meio);
        _conteudo.Children.Add(_direita);
        MontarMidia();
        MontarLetra();

        // A forma ocupa a largura total (corpo + orelhas) a partir da borda da tela; o pedaço acima da borda (fora da
        // tela) também é pintado, para a costura com a borda não aparecer.
        _forma.Margin = new Thickness(0, Formas.Sobra, 0, 0);
        var raiz = new Grid(); // sem fundo: a parte transparente deixa o clique passar
        _corpo.Children.Add(_topo);
        _corpo.Children.Add(_forma);
        raiz.Children.Add(_corpo);
        _areaMouse.Children.Add(_faixaMouse);
        _areaMouse.Children.Add(_conteudo);
        raiz.Children.Add(_areaMouse);
        Content = raiz;

        _estado.Mudou += AoMudarEstado;
        _estado.Encerrado += (pedido, escolha) =>
        {
            if (_esperando.Remove(pedido.Id, out var espera)) espera.TrySetResult(escolha);
        };
        _tique.Tick += (_, _) => _estado.Tique();
        _tiqueAgenda.Tick += (_, _) => _estado.Tique();
        _areaMouse.MouseEnter += (_, _) => { _estado.MouseEntrou(); _tique.Start(); AvisarMouseALetra(); };
        _areaMouse.MouseLeave += (_, _) => { _estado.MouseSaiu(); AvisarMouseALetra(); if (_estado.Modo is not (ModoNotch.Aviso or ModoNotch.Permissao or ModoNotch.Resposta)) _tique.Stop(); };
        _estado.Pendencias.Mudou += () => { if (_estado.Laterais) AtualizarEsquerda(); };
        _meio.MouseLeftButtonUp += (_, _) => Clicou(ParteNotch.Meio);
        _esquerda.MouseLeftButtonUp += (_, _) => Clicou(ParteNotch.Esquerda);
        _direita.MouseLeftButtonUp += (_, _) => Clicou(ParteNotch.Direita);
        _relogio.SizeChanged += (_, _) => { if (_estado.Modo != ModoNotch.Aviso) Ajustar(animar: false); LarguraNormalMudou?.Invoke(); };
        Loaded += (_, _) => Ajustar(animar: false);
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetLong(h, GwlExStyle, (IntPtr)((long)GetLong(h, GwlExStyle) | WsExToolWindow | WsExNoActivate));
        };
        Closed += (_, _) => { _tique.Stop(); _tiqueAgenda.Stop(); Desligar(); SoltarPedidos(); SoltarRespostas(); };
    }

    /// O símbolo do Claude: o logo do próprio app do Claude instalado na máquina, lido do Windows na hora (nenhuma
    /// imagem da marca vai no repositório); sem o app, o símbolo desenhado em vetor.
    private static readonly ImageSource SimboloClaude = LogoDoAppDoClaude() ?? CriarSimbolo();

    /// O app do Claude para Windows (pacote da Anthropic).
    private const string AppDoClaude = "Claude_pzs8sxrjxfjjc!Claude";

    private static ImageSource? LogoDoAppDoClaude()
    {
        try
        {
            // Fora da thread da interface: a leitura do WinRT é assíncrona e esta chamada acontece na criação do notch.
            var leitura = Task.Run(async () =>
            {
                if (Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(AppDoClaude)?.DisplayInfo?.GetLogo(new Windows.Foundation.Size(96, 96))
                    is not { } logo) return null;
                using var fluxo = await logo.OpenReadAsync();
                using var copia = new System.IO.MemoryStream();
                await System.IO.WindowsRuntimeStreamExtensions.AsStreamForRead(fluxo).CopyToAsync(copia);
                return copia.ToArray();
            });
            if (!leitura.Wait(TimeSpan.FromSeconds(2)) || leitura.Result is not { Length: > 0 } bytes) return null;
            var imagem = new System.Windows.Media.Imaging.BitmapImage();
            imagem.BeginInit();
            imagem.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            imagem.StreamSource = new System.IO.MemoryStream(bytes);
            imagem.EndInit();
            imagem.Freeze();
            return SemMargem(imagem);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            LogBarra.Erro("JanelaNotch.LogoDoClaude", e); // sem o app do Claude: o símbolo desenhado
            return null;
        }
    }

    /// O logo do app vem com margem transparente em volta (o desenho ocupava uns 10 px dos 18): corta a margem para o
    /// símbolo preencher o espaço dele no notch.
    private static System.Windows.Media.Imaging.BitmapSource SemMargem(System.Windows.Media.Imaging.BitmapSource imagem)
    {
        var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(imagem, PixelFormats.Bgra32, null, 0);
        int largura = bgra.PixelWidth, altura = bgra.PixelHeight, passo = largura * 4;
        var pixels = new byte[passo * altura];
        bgra.CopyPixels(pixels, passo, 0);
        int esquerda = largura, topo = altura, direita = -1, baixo = -1;
        for (int y = 0; y < altura; y++)
            for (int x = 0; x < largura; x++)
                if (pixels[y * passo + x * 4 + 3] > 16) // alfa: o que se vê
                {
                    esquerda = Math.Min(esquerda, x); direita = Math.Max(direita, x);
                    topo = Math.Min(topo, y); baixo = Math.Max(baixo, y);
                }
        if (direita < 0) return imagem; // toda transparente: fica como veio
        // Quadrado, centrado no desenho, para o símbolo não esticar.
        int lado = Math.Max(direita - esquerda, baixo - topo) + 1;
        int x0 = Math.Clamp((esquerda + direita + 1 - lado) / 2, 0, Math.Max(0, largura - lado));
        int y0 = Math.Clamp((topo + baixo + 1 - lado) / 2, 0, Math.Max(0, altura - lado));
        var recorte = new System.Windows.Media.Imaging.CroppedBitmap(bgra,
            new Int32Rect(x0, y0, Math.Min(lado, largura - x0), Math.Min(lado, altura - y0)));
        recorte.Freeze();
        return recorte;
    }

    private static DrawingImage CriarSimbolo()
    {
        const string raios = "M0,-12 L0,-44 M0,12 L0,40 M-12,0 L-42,0 M12,0 L44,0 M8,-8 L30,-32 M-8,8 L-28,30 "
                           + "M-8,-8 L-31,-29 M8,8 L32,27 M11,-4 L40,-17 M-11,4 L-39,15 M-4,-11 L-16,-41 M4,11 L15,38";
        var caneta = new Pen(CorClaude, 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var grupo = new DrawingGroup();
        grupo.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-50, -50, 100, 100))));
        grupo.Children.Add(new GeometryDrawing(null, caneta, Geometry.Parse(raios)));
        var imagem = new DrawingImage(grupo);
        imagem.Freeze();
        return imagem;
    }

    /// O brilho do ponto de lembrete no destaque do notch (o efeito não aceita referência dinâmica: é refeito a cada
    /// mudança de aparência).
    /// O corpo na cor da aparência e o brilho do ponto no destaque. O topo e a forma se sobrepõem em 1 px (costura com a
    /// borda da tela): pintados opacos e com a transparência no grupo, a sobreposição não vira uma linha mais escura.
    private void AplicarAparencia()
    {
        var v = ServicoAparencia.Instancia.Valores(ParteAparencia.Notch);
        var corpo = ServicoAparencia.Pincel(v.Fundo.ComAlfa(255));
        _topo.Background = corpo;
        _forma.Fill = corpo;
        _corpo.Opacity = v.Fundo.A / 255.0;
        _ponto.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            Color = ServicoAparencia.Cor(v.Destaque), BlurRadius = 8, ShadowDepth = 0, Opacity = 0.9,
        };
    }

    /// As formas do notch em vigor (spec das formas §4.2).
    private static Core.Formas.ValoresNotch Formas => ServicoFormas.Instancia.Atual.Notch;

    /// Outra forma: o relógio no tamanho do texto, o corpo de novo (altura, orelhas, raio, sobra).
    private void AplicarFormasNoRelogio()
    {
        double escala = Formas.EscalaTexto;
        _relogio.LayoutTransform = escala == 1 ? Transform.Identity : new ScaleTransform(escala, escala);
    }

    private void AplicarFormas()
    {
        AplicarFormasNoRelogio();
        Redesenhar();
        if (IsLoaded) Ajustar(animar: false);
    }

    internal static Image IconeClaude(double tamanho)
    {
        var icone = new Image { Width = tamanho, Height = tamanho, Source = SimboloClaude, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(icone, BitmapScalingMode.HighQuality); // o logo do app, reduzido, sem serrilhado
        return icone;
    }

    private void MontarAviso()
    {
        // O símbolo do Claude, ou o logo do Vitral no aviso de atualização.
        _simbolo.Children.Add(IconeClaude(22));
        _logoVitral.Source = (ImageSource)Application.Current.Resources["Logo"];
        _simbolo.Children.Add(_logoVitral);
        // Aviso da agenda (spec da agenda §5.5): o ícone de calendário e a pílula "Entrar" quando há link de reunião.
        _iconeAgenda.FontFamily = (FontFamily)Application.Current.Resources["FonteIcones"];
        _iconeAgenda.SetResourceReference(TextBlock.ForegroundProperty, "Ambar");
        _simbolo.Children.Add(_iconeAgenda);
        _simbolo.Children.Add(_iconeNotificacao);
        _entrar = Pilula.Criar("Entrar", Pilula.Estilo.Principal, EntrarNaReuniao);
        _entrar.Margin = new Thickness(12, 0, 0, 0);
        _entrar.VerticalAlignment = VerticalAlignment.Center;
        _entrar.Visibility = Visibility.Collapsed;
        _detalhe.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textos.Children.Add(_titulo);
        textos.Children.Add(_detalhe);
        _abrir.SetResourceReference(TextBlock.ForegroundProperty, "Ambar");
        var linha = new DockPanel();
        DockPanel.SetDock(_simbolo, Dock.Left);
        DockPanel.SetDock(_abrir, Dock.Right);
        DockPanel.SetDock(_entrar, Dock.Right);
        linha.Children.Add(_simbolo);
        linha.Children.Add(_entrar);
        linha.Children.Add(_abrir);
        linha.Children.Add(textos);
        _painelAviso.Children.Add(linha);
    }

    /// Lateral esquerda (spec §3.4): o Claude, com o aviso pendente se houver.
    private Border MontarEsquerda()
    {
        var icone = IconeClaude(20);
        icone.Margin = new Thickness(0, 0, 8, 0);
        _esquerdaSessao.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textos.Children.Add(_esquerdaTitulo);
        textos.Children.Add(_esquerdaSessao);
        var linha = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 6, 0) };
        linha.Children.Add(icone);
        linha.Children.Add(textos);
        return Lateral(linha, "Abrir o Claude");
    }

    /// Lateral direita (spec §3.4): atalho para a central de notificações do Windows.
    private Border MontarDireita()
    {
        var linha = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(6, 0, 18, 0) };
        linha.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)Application.Current.Resources["FonteIcones"], FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        linha.Children.Add(_textoSino);
        return Lateral(linha, "Notificações");
    }

    private static Border Lateral(UIElement conteudo, string dica) => new()
    {
        Width = NotchMedidas.LarguraLateral, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = dica,
        Child = conteudo, Opacity = 0, Visibility = Visibility.Collapsed,
    };

    /// Um aviso chegou pelo canal.
    public void Avisar(AvisoClaude aviso) => ComPulso(() => _estado.Chegou(aviso));

    /// Um compromisso entrou na antecedência (spec da agenda §5.5): espera a vez como os outros avisos.
    public void Lembrar(AvisoAgenda aviso) => ComPulso(() => _estado.Lembrou(aviso));

    /// Notificações de outros apps (spec das notificações §5): esperam a vez como os outros avisos.
    public void Notificar(AvisoNotificacao aviso)
    {
        if (NaoPerturbe) _estado.Notificou(aviso); // calada, não chama atenção
        else ComPulso(() => _estado.Notificou(aviso));
    }

    /// Com o "Não perturbe" ligado, as notificações dos apps não descem no notch (o sino continua contando).
    public bool NaoPerturbe
    {
        get => _estado.NaoPerturbe;
        set => _estado.NaoPerturbe = value;
    }

    /// O Vitral lê as notificações (o sino abre o painel dele) e quantas há (o número do sino).
    public void NotificacoesMudaram(bool ligadas, int quantas)
    {
        _estado.NotificacoesLigadas = ligadas;
        _estado.Contador = quantas;
        _textoSino.Text = ligadas && quantas > 0 ? $"Notificações · {quantas}" : "Notificações";
    }

    /// O ícone do app de uma notificação (o App liga o serviço).
    public Func<string, Task<ImageSource?>>? IconeDoApp { get; set; }

    /// O compromisso foi cancelado: sai da fila e do lembrete.
    public void SumiuDaAgenda(string idCompromisso) => _estado.Sumiu(idCompromisso);

    /// O texto do aviso que está na tela: o da agenda ou o do Claude (os da agenda esperam a vez, então o texto é montado
    /// quando o aviso aparece, e não quando chega).
    private void PreencherAviso()
    {
        var notificacao = _estado.AvisoNotificacaoAtual;
        bool agenda = notificacao is null && _estado.AvisoEhDaAgenda && _estado.AvisoAgendaAtual is not null;
        var aviso = _estado.Aviso;
        bool atualizacao = notificacao is null && !agenda && aviso?.Tipo == TipoAviso.Atualizacao;
        _simbolo.Children[0].Visibility = notificacao is null && !agenda && !atualizacao ? Visibility.Visible : Visibility.Collapsed;
        _logoVitral.Visibility = atualizacao ? Visibility.Visible : Visibility.Collapsed;
        _iconeAgenda.Visibility = agenda ? Visibility.Visible : Visibility.Collapsed;
        _iconeNotificacao.Visibility = notificacao is null ? Visibility.Collapsed : Visibility.Visible;
        if (notificacao is not null)
        {
            // Notificação de outro app (spec das notificações §5): ícone e nome do app, título e texto.
            _iconeNotificacao.Source = null;
            if (IconeDoApp is { } icone) _ = PreencherIcone(icone, notificacao.AppId);
            _titulo.Text = notificacao.Linha;
            _detalhe.Text = notificacao.Detalhe;
            _abrir.Text = "abrir ›";
            _abrir.Visibility = Visibility.Visible;
            _entrar!.Visibility = Visibility.Collapsed;
            return;
        }
        if (agenda)
        {
            var c = _estado.AvisoAgendaAtual!.Compromisso;
            int minutos = (int)Math.Ceiling((c.Inicio - DateTimeOffset.Now).TotalMinutes);
            _titulo.Text = $"{c.Titulo} · {(minutos > 0 ? $"em {minutos} min" : "agora")}";
            string onde = c.LinkReuniao?.Host switch
            {
                "meet.google.com" => "Google Meet",
                "teams.microsoft.com" => "Microsoft Teams",
                { } h when h.EndsWith("zoom.us", StringComparison.OrdinalIgnoreCase) => "Zoom",
                _ => c.Local ?? "",
            };
            string horario = $"{c.Inicio.ToLocalTime():HH:mm}–{c.Fim.ToLocalTime():HH:mm}";
            _detalhe.Text = onde.Length > 0 ? $"{horario} · {onde}" : horario;
            _abrir.Text = "agenda ›";
            _abrir.Visibility = c.LinkReuniao is null ? Visibility.Visible : Visibility.Collapsed;
            _entrar!.Visibility = c.LinkReuniao is null ? Visibility.Collapsed : Visibility.Visible;
            return;
        }
        _abrir.Visibility = Visibility.Visible;
        _entrar!.Visibility = Visibility.Collapsed;
        if (aviso is null) return;
        _abrir.Text = atualizacao ? "reiniciar ›" : "abrir ›";
        _titulo.Text = aviso.Tipo switch
        {
            TipoAviso.Terminou => "Claude terminou a tarefa",
            TipoAviso.Atualizacao => $"Vitral {aviso.Texto}",
            _ => "Claude está esperando você",
        };
        _detalhe.Text = atualizacao ? "clique para reiniciar e atualizar"
            : string.IsNullOrEmpty(aviso.Texto) ? aviso.Sessao : $"{aviso.Sessao} · {aviso.Texto}";
    }

    private async Task PreencherIcone(Func<string, Task<ImageSource?>> icone, string appId)
    {
        try
        {
            var imagem = await icone(appId);
            if (_estado.AvisoNotificacaoAtual?.AppId == appId) _iconeNotificacao.Source = imagem; // ainda é a mesma
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("JanelaNotch.Icone", e); }
    }

    /// A pílula "Entrar": abre o link da reunião e encerra o aviso.
    private void EntrarNaReuniao()
    {
        if (_estado.EntrarNaReuniao() is { } link) PainelCalendario.Abrir(link);
    }

    /// O clique no aviso (ou no lembrete) da agenda: o calendário abre no dia do compromisso.
    public event Action<DateOnly>? CalendarioNoDia;

    /// O retângulo visível do corpo no estado normal, em DIPs do monitor de escala dpi (o calendário se apoia nele).
    public Retangulo AreaDoRelogio(uint dpi)
    {
        var janela = PosicaoNativa.Ler(this, dpi);
        return new(janela.X + (janela.Largura - LarguraNormal) / 2, janela.Y + Formas.Afastamento, LarguraNormal, Formas.Sobra + Formas.Altura);
    }

    /// A largura do corpo com o relógio (o que a ilha do relógio ocupava antes).
    public double LarguraNormal
    {
        get
        {
            _relogio.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Ceiling(_relogio.DesiredSize.Width) + Folga;
        }
    }

    /// Centra a janela fixa no lugar do relógio calculado pelas ilhas (DIPs do monitor de escala dpi). No formato Ilha a
    /// janela sobe até a borda da tela, para a faixa do mouse chegar ao topo (V7); o corpo continua no lugar.
    public void Colocar(Retangulo relogio, uint dpi) =>
        PosicaoNativa.Colocar(this, relogio.X + relogio.Largura / 2, relogio.Y - Formas.Afastamento, dpi, ancora: 0.5,
            new Size(NotchMedidas.JanelaLargura, NotchMedidas.JanelaAltura));

    private void Clicou(ParteNotch parte)
    {
        // A conversa do aviso (lido antes do clique, que o limpa); o pedido sem resposta não tem conversa guardada.
        var conversa = _estado.PedidoPerdido ? null : _estado.Aviso?.AppId;
        switch (_estado.Clicou(parte))
        {
            case AcaoNotch.AbrirClaude: Claude.AbrirClaude.Trazer(conversa); break;
            case AcaoNotch.AbrirCalendario:
                Pediu?.Invoke(Painel.Calendario);
                if (_estado.DiaPedido is { } dia) CalendarioNoDia?.Invoke(dia);
                break;
            case AcaoNotch.AbrirNotificacoes: Atalhos.CentralDeNotificacoes(); break;
            case AcaoNotch.Reiniciar: PediuReiniciar?.Invoke(); break;
            case AcaoNotch.AbrirPendencias: Pediu?.Invoke(Painel.Pendencias); break;
            case AcaoNotch.AbrirPainelNotificacoes: Pediu?.Invoke(Painel.Notificacoes); break;
            case AcaoNotch.AbrirApp when _estado.AppPedido is { } app: Notificacoes.ServicoNotificacoes.AbrirApp(app); break;
        }
    }

    private void AoMudarEstado()
    {
        if (_estado.Modo is ModoNotch.Aviso or ModoNotch.Permissao or ModoNotch.Resposta || IsMouseOver) _tique.Start(); else _tique.Stop();
        if (_estado.AvisoAgendaAtual is not null) _tiqueAgenda.Start(); else _tiqueAgenda.Stop();
        Ajustar(animar: true);
    }

    /// Pedido de permissão chegou pelo canal: entra na ficha (ou na fila) e devolve a escolha, ou null sem resposta.
    public Task<RespostaPedido?> Pedir(PedidoPermissao pedido)
    {
        var espera = new TaskCompletionSource<RespostaPedido?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _esperando[pedido.Id] = espera;
        ComPulso(() => _estado.Pediu(pedido));
        return espera.Task;
    }

    /// O Claude largou o pedido ou a ficha de resposta (o mensageiro fechou): sai da ficha ou da fila.
    public void Desistir(string id)
    {
        _estado.Desistiu(id);
        _estado.DesistiuResposta(id);
    }

    /// Ao fechar, os pedidos que esperavam saem sem resposta (o Claude segue o pedido normal dele).
    private void SoltarPedidos()
    {
        foreach (var espera in _esperando.Values) espera.TrySetResult(null);
        _esperando.Clear();
    }

    private void MontarPedido()
    {
        var icone = IconeClaude(22);
        icone.Margin = new Thickness(0, 0, 10, 0);
        _pedidoSessao.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        _pedidoFila.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        _pedidoResumo.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        _pedidoResumo.SetResourceReference(TextBlock.ForegroundProperty, "Ambar"); // o comando no destaque do notch
        var codigo = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Child = _pedidoResumo };
        codigo.SetResourceReference(Border.BackgroundProperty, "Superficie");
        var linhaResumo = new DockPanel { Margin = new Thickness(0, 2, 0, 0), LastChildFill = true };
        DockPanel.SetDock(_pedidoSessao, Dock.Left);
        linhaResumo.Children.Add(_pedidoSessao);
        linhaResumo.Children.Add(codigo);
        var textos = new StackPanel();
        textos.Children.Add(_pedidoTitulo);
        textos.Children.Add(linhaResumo);
        var linha = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(icone, Dock.Left);
        DockPanel.SetDock(_pedidoFila, Dock.Right);
        linha.Children.Add(icone);
        linha.Children.Add(_pedidoFila);
        linha.Children.Add(textos);

        _botoes.Children.Add(BotaoPedido("Permitir", EscolhaPermissao.Permitir, principal: true));
        _botaoSempre = BotaoPedido("Sempre nesta sessão", EscolhaPermissao.SempreNaSessao);
        _botoes.Children.Add(_botaoSempre);
        _botoes.Children.Add(BotaoPedido("Negar", EscolhaPermissao.Negar, perigo: true));

        var trilho = new Border { Height = 2, Margin = new Thickness(0, 9, 0, 0), CornerRadius = new CornerRadius(1) };
        trilho.SetResourceReference(Border.BackgroundProperty, "Linha");
        var barra = new Border { CornerRadius = new CornerRadius(1), RenderTransform = _tempoRestante, RenderTransformOrigin = new Point(0, 0.5) };
        barra.SetResourceReference(Border.BackgroundProperty, "Texto");
        trilho.Child = barra;

        _painelPedido.Children.Add(linha);
        _painelPedido.Children.Add(_botoes);
        _painelPedido.Children.Add(_confirmacao);
        _painelPedido.Children.Add(trilho);
    }

    /// Botão da ficha de permissão. O clique vale para o pedido que está na tela; o estado recusa se outro acabou de
    /// tomar a ficha.
    private Border BotaoPedido(string texto, EscolhaPermissao escolha, bool principal = false, bool perigo = false) =>
        Pilula.Criar(texto, principal ? Pilula.Estilo.Principal : perigo ? Pilula.Estilo.Perigo : Pilula.Estilo.Contorno,
            () => { if (_pedidoMostrado is { } id) _estado.Respondeu(id, escolha); });

    /// Textos e barra do pedido atual; a barra esvazia no tempo que falta dos 30 s.
    private void AtualizarPedido()
    {
        bool confirmando = _estado.Confirmando;
        _botoes.Visibility = confirmando ? Visibility.Collapsed : Visibility.Visible;
        _confirmacao.Visibility = confirmando ? Visibility.Visible : Visibility.Collapsed;
        if (confirmando)
        {
            _confirmacao.Text = _estado.UltimaEscolha switch
            {
                EscolhaPermissao.Permitir => "✓ Permitido",
                EscolhaPermissao.SempreNaSessao => "✓ Sempre nesta sessão",
                _ => "Negado",
            };
            _confirmacao.SetResourceReference(TextBlock.ForegroundProperty, _estado.UltimaEscolha == EscolhaPermissao.Negar ? "Perigo" : "Texto");
        }
        _pedidoFila.Text = _estado.NaFila > 0 ? $"+{_estado.NaFila}" : "";
        if (_estado.PedidoAtual is not { } p || _pedidoMostrado == p.Id) return;
        _pedidoMostrado = p.Id;
        _pedidoTitulo.Text = p.Titulo;
        _pedidoSessao.Text = $"{p.Sessao} · ";
        _pedidoResumo.Text = p.Resumo;
        // A dica traz o pedido inteiro, e a do "Sempre" diz o que ele libera; sem regra segura, o "Sempre" some.
        _pedidoResumo.ToolTip = new TextBlock { Text = p.Completo ?? p.Resumo, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 };
        _botaoSempre.ToolTip = p.AlcanceSempre;
        _botaoSempre.Visibility = p.AlcanceSempre is null ? Visibility.Collapsed : Visibility.Visible;
        double falta = Math.Max(0, EstadoNotch.TempoPedido - (DateTime.Now - (_estado.ChegadaDoAtual ?? DateTime.Now)).TotalSeconds);
        double inicio = falta / EstadoNotch.TempoPedido;
        _tempoRestante.BeginAnimation(ScaleTransform.ScaleXProperty, Movimento.Ligado
            ? new DoubleAnimation(inicio, 0, new Duration(TimeSpan.FromSeconds(falta)))
            : new DoubleAnimation(1, new Duration(TimeSpan.Zero)));
    }

    /// Leva o corpo e o conteúdo ao estado atual.
    private void Ajustar(bool animar)
    {
        var modo = _estado.Modo;
        bool laterais = _estado.Laterais && modo is ModoNotch.Normal or ModoNotch.Lembrete;
        AtualizarLados();
        double largura, altura, raio;
        if (modo == ModoNotch.Permissao) _fichaDePergunta = _estado.PedidoAtual is { } atual ? EhPergunta(atual) : _fichaDePergunta;
        bool pergunta = modo == ModoNotch.Permissao && _fichaDePergunta;
        if (pergunta)
        {
            AtualizarPergunta();
            _painelPergunta.Visibility = Visibility.Visible;
            _painelPergunta.Measure(new Size(LarguraPergunta - 36, double.PositiveInfinity));
            largura = LarguraPergunta;
            altura = Math.Min(NotchMedidas.AlturaMaxResposta, Math.Ceiling(_painelPergunta.DesiredSize.Height) + 22);
            raio = NotchMedidas.RaioPermissao;
        }
        else if (modo == ModoNotch.Permissao)
        {
            AtualizarPedido();
            _painelPedido.Visibility = Visibility.Visible;
            _painelPedido.Measure(new Size(NotchMedidas.LarguraMaxPermissao - 36, double.PositiveInfinity));
            largura = Math.Min(NotchMedidas.LarguraMaxPermissao, Math.Ceiling(_painelPedido.DesiredSize.Width) + 36);
            altura = NotchMedidas.AlturaPermissao;
            raio = NotchMedidas.RaioPermissao;
        }
        else if (modo == ModoNotch.Resposta)
        {
            AtualizarResposta();
            _painelResposta.Visibility = Visibility.Visible;
            _painelResposta.Measure(new Size(NotchMedidas.LarguraResposta, double.PositiveInfinity));
            largura = NotchMedidas.LarguraResposta;
            altura = Math.Min(NotchMedidas.AlturaMaxResposta, Math.Ceiling(_painelResposta.DesiredSize.Height));
            raio = NotchMedidas.RaioPermissao;
        }
        else if (modo == ModoNotch.Aviso)
        {
            PreencherAviso();
            _painelAviso.Visibility = Visibility.Visible;
            _painelAviso.Measure(new Size(NotchMedidas.LarguraMaxAviso, double.PositiveInfinity));
            largura = Math.Min(NotchMedidas.LarguraMaxAviso, Math.Ceiling(_painelAviso.DesiredSize.Width));
            altura = NotchMedidas.AlturaAviso;
            raio = NotchMedidas.RaioAviso;
        }
        else
        {
            largura = LarguraNormal + (modo == ModoNotch.Lembrete ? NotchMedidas.ExtraLembrete : 0)
                + (laterais ? 2 * NotchMedidas.LarguraLateral : 0)
                + (LadosVisiveis ? 2 * LadosNotch.LarguraLado : 0);
            // Com música, o notch desce com ela embaixo das laterais (spec do notch fechado §2.2).
            bool cartao = laterais && CartaoVisivel;
            altura = Formas.Altura + (cartao ? NotchMedidas.AlturaLinhaMidia : 0) + (cartao && LetraVisivel ? NotchMedidas.AlturaLetra : 0);
            raio = cartao ? NotchMedidas.RaioAviso : Formas.Raio;
        }
        largura = Math.Min(largura, NotchMedidas.LarguraMaxCorpo);

        if (laterais) AtualizarEsquerda();
        _ponto.Visibility = modo == ModoNotch.Lembrete ? Visibility.Visible : Visibility.Collapsed;
        if (modo != ModoNotch.Permissao) { _pedidoMostrado = null; _perguntaMostrada = null; }
        if (modo != ModoNotch.Resposta) { _respostaMostrada = null; Desativar(); }
        Trocar(_painelPedido, mostrar: modo == ModoNotch.Permissao && !pergunta, animar);
        Trocar(_painelPergunta, mostrar: pergunta, animar);
        Trocar(_painelResposta, mostrar: modo == ModoNotch.Resposta, animar);
        Trocar(_painelAviso, mostrar: modo == ModoNotch.Aviso, animar);
        Trocar(_linhaRelogio, mostrar: modo is not (ModoNotch.Aviso or ModoNotch.Permissao or ModoNotch.Resposta), animar);
        Trocar(_esquerda, mostrar: laterais, animar);
        Trocar(_direita, mostrar: laterais, animar);
        Trocar(_linhaMidia, mostrar: laterais && CartaoVisivel, animar);

        // Com a letra, a linha do relógio guarda a altura dela enquanto o corpo cresce ou encolhe.
        _conteudo.RowDefinitions[0].MinHeight = _letra?.Visivel == true && modo is ModoNotch.Normal or ModoNotch.Lembrete ? Formas.Altura : 0;
        Mover(largura, altura, raio, animar);
        AvisarMouseALetra();
    }

    private void AtualizarEsquerda()
    {
        if (_estado.PedidoPerdido)
        {
            _esquerdaTitulo.Text = "Pedido sem resposta";
            _esquerdaSessao.Visibility = Visibility.Collapsed;
        }
        else if (_estado.Pendencias.Quantas is > 0 and var n)
        {
            _esquerdaTitulo.Text = $"Pendências · {n}";
            _esquerdaSessao.Text = n == 1 ? "1 sessão esperando" : $"{n} sessões esperando";
            _esquerdaSessao.Visibility = Visibility.Visible;
        }
        else if (_estado is { Pendente: true, Aviso.Tipo: TipoAviso.Atualizacao })
        {
            _esquerdaTitulo.Text = "Atualização pronta";
            _esquerdaSessao.Visibility = Visibility.Collapsed;
        }
        else if (_estado is { Pendente: true, Aviso: { } a })
        {
            _esquerdaTitulo.Text = a.Tipo == TipoAviso.Terminou ? "Terminou" : "Esperando você";
            _esquerdaSessao.Text = a.Sessao;
            _esquerdaSessao.Visibility = Visibility.Visible;
        }
        else
        {
            _esquerdaTitulo.Text = "Claude";
            _esquerdaSessao.Visibility = Visibility.Collapsed;
        }
    }

    /// Leva as molas aos alvos (V1). Crescendo, abre com repique leve; encolhendo, fecha sem repique. Sem animação (ou
    /// com os efeitos do Windows desligados) vai direto, a não ser que a forma já esteja no meio de um movimento: aí só
    /// troca o rumo, para um relógio que mudou de largura não cortar a abertura de uma ficha.
    private void Mover(double largura, double altura, double raio, bool animar)
    {
        bool mover = Movimento.Ligado && (animar || _rodando);
        if (!mover)
        {
            Desligar();
            _largura.Pular(largura);
            _altura.Pular(altura);
            _raio.Pular(raio);
            Redesenhar();
            return;
        }
        var jeito = largura * altura >= _largura.Alvo * _altura.Alvo ? JeitoMola.Abrir : JeitoMola.Fechar;
        _largura.IrPara(largura, jeito);
        _altura.IrPara(altura, jeito);
        _raio.IrPara(raio, jeito);
        Ligar();
    }

    /// Chegou algo novo: com o notch já aberto no mesmo modo (mais um pedido na fila, outro aviso), a forma dá um pulso
    /// curto (V6), no máximo um a cada 0,4 s.
    private void ComPulso(Action chegada)
    {
        var antes = _estado.Modo;
        chegada();
        if (antes is not (ModoNotch.Aviso or ModoNotch.Permissao or ModoNotch.Resposta) || _estado.Modo != antes) return;
        Pulsar();
    }

    /// O pulso curto da forma (V6), no máximo um a cada 0,4 s; também lembra a pergunta esquecida (R7).
    private void Pulsar()
    {
        if (!Movimento.Ligado || !IsLoaded || DateTime.Now - _ultimoPulso < TimeSpan.FromMilliseconds(400)) return;
        _ultimoPulso = DateTime.Now;
        _largura.Pulsar(20);
        _altura.Pulsar(6);
        Ligar();
    }

    /// O laço de quadros só corre com a forma em movimento.
    private void Ligar()
    {
        if (_rodando) return;
        _rodando = true;
        _ultimoQuadro = null;
        CompositionTarget.Rendering += Quadro;
    }

    private void Desligar()
    {
        if (!_rodando) return;
        _rodando = false;
        CompositionTarget.Rendering -= Quadro;
    }

    private void Quadro(object? sender, EventArgs e)
    {
        var agora = e is RenderingEventArgs r ? r.RenderingTime : TimeSpan.Zero;
        double segundos = _ultimoQuadro is { } u ? (agora - u).TotalSeconds : 1.0 / 60;
        if (segundos <= 0) return; // o mesmo quadro avisado duas vezes
        _ultimoQuadro = agora;
        bool movendo = _largura.Avancar(segundos) | _altura.Avancar(segundos) | _raio.Avancar(segundos);
        Redesenhar();
        if (!movendo) Desligar();
    }

    /// Conteúdo que nasce do notch (V3): o que entra cresce de 0,94 a 1 ancorado no topo e aparece um pouco depois da
    /// casca começar a crescer; o que sai some mais rápido do que entra. Só anima a troca de estado: chamado de novo
    /// com o painel já à vista, não faz nada.
    private void Trocar(UIElement e, bool mostrar, bool animar)
    {
        if (mostrar == _mostrando.Contains(e)) return;
        bool mover = animar && Movimento.Ligado;
        var escala = e.RenderTransform as ScaleTransform;
        if (escala is null && e.RenderTransform == Transform.Identity)
        {
            e.RenderTransform = escala = new ScaleTransform(1, 1);
            e.RenderTransformOrigin = new Point(0.5, 0);
        }
        double atual = e.Opacity;
        e.BeginAnimation(OpacityProperty, null);
        escala?.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        escala?.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        if (mostrar)
        {
            _mostrando.Add(e);
            e.Visibility = Visibility.Visible;
            if (!mover)
            {
                e.Opacity = 1;
                if (escala is not null) escala.ScaleX = escala.ScaleY = 1;
                return;
            }
            var atraso = TimeSpan.FromMilliseconds(80);
            e.Opacity = atual;
            e.BeginAnimation(OpacityProperty, new DoubleAnimation(atual, 1, Efeitos.Media) { BeginTime = atraso, EasingFunction = Efeitos.Suave });
            if (escala is null) return;
            double de = atual > 0.5 ? escala.ScaleX : 0.94; // voltando no meio da saída: segue da escala em que está
            escala.ScaleX = escala.ScaleY = de;
            var crescer = new DoubleAnimation(de, 1, Efeitos.Lenta) { BeginTime = atraso, EasingFunction = Efeitos.Suave };
            escala.BeginAnimation(ScaleTransform.ScaleXProperty, crescer);
            escala.BeginAnimation(ScaleTransform.ScaleYProperty, crescer);
            return;
        }
        _mostrando.Remove(e);
        if (escala is not null) escala.ScaleX = escala.ScaleY = 1;
        if (!mover)
        {
            e.Opacity = 0;
            e.Visibility = Visibility.Collapsed;
            return;
        }
        e.Opacity = atual;
        var sumir = new DoubleAnimation(atual, 0, Efeitos.Rapida) { EasingFunction = Efeitos.Suave };
        sumir.Completed += (_, _) => { if (!_mostrando.Contains(e)) e.Visibility = Visibility.Collapsed; };
        e.BeginAnimation(OpacityProperty, sumir);
    }

    /// Desenha o corpo nas medidas de agora. As orelhas acompanham a altura (V2); no formato Ilha, a janela começa na
    /// borda da tela e o corpo, <c>Afastamento</c> abaixo dela (a faixa do mouse faz a ponte).
    private void Redesenhar()
    {
        var f = Formas;
        double orelha = ResolverFormas.OrelhaNaAltura(f, AlturaCorpo);
        double largura = Math.Min(LarguraCorpo, NotchMedidas.JanelaLargura - 2 * orelha), altura = AlturaCorpo;
        double topo = f.Sobra + f.Afastamento;
        _forma.Data = Geometry.Parse(FormaNotch.Caminho(largura, altura, RaioCorpo, orelha, f.CantosDeCima));
        _forma.Margin = new Thickness(0, topo, 0, 0);
        _conteudo.Width = largura;
        _conteudo.Height = altura;
        _conteudo.Margin = new Thickness(0, topo, 0, 0);
        _topo.Width = largura + 2 * orelha;
        _topo.Height = f.Sobra + 1;
        _topo.Visibility = f.Sobra > 0 ? Visibility.Visible : Visibility.Collapsed; // Ilha: nada acima da borda
        _faixaMouse.Width = Math.Min(NotchMedidas.JanelaLargura, largura + 2 * (orelha + FaixaAlem));
        _faixaMouse.Height = f.Afastamento + Math.Max(orelha, FaixaMinima);
        _faixaMouse.Margin = new Thickness(0, f.Sobra, 0, 0);
    }

    private static T Congelado<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
