using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vitral.Core.Papel;
using Vitral.Core.Perfis;

namespace Vitral.Ui;

public enum ModoPapel { NaoMexer, Todos, PorMonitor }

/// Uma linha da aba: um monitor, ou todos (<see cref="Monitor"/> nulo).
public sealed partial class LinhaPapel(MonitorDaTela? monitor, string titulo) : ObservableObject
{
    public MonitorDaTela? Monitor { get; } = monitor;
    public string Titulo { get; } = titulo;

    /// O arquivo da imagem escolhida; nulo = não mexer.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TemImagem), nameof(Estado))] private string? _caminho;

    public bool TemImagem => Caminho is not null;
    public string Estado => TemImagem ? "Imagem escolhida" : Monitor is null ? "Escolha uma imagem" : "Não mexer";
}

/// Um monitor desenhado na posição dele, na escala do desenho.
public sealed partial class TelaPapel(MonitorDaTela monitor, string numero, double x, double y, double largura, double altura) : ObservableObject
{
    public MonitorDaTela Monitor { get; } = monitor;
    public string Numero { get; } = numero;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Largura { get; } = largura;
    public double Altura { get; } = altura;
    [ObservableProperty] private string? _caminho;
}

/// Editor do papel de parede do perfil (spec de 29/12/2026 §8). A imagem escolhida é copiada na hora para a pasta do
/// perfil; as que ficarem sem uso saem ao salvar.
public sealed partial class EditorPapelViewModel(IDialogos dialogos, RepositorioPerfis perfis) : ObservableObject
{
    public const double LarguraDesenho = 420, AlturaDesenho = 170;
    private const string FiltroImagens = "Imagens (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp";

    private string? _perfil;
    private string? _imagem;
    private List<PapelMonitor> _entradas = [];
    private IReadOnlyList<MonitorDaTela> _monitores = [];
    private bool _carregando;

    [ObservableProperty] private ModoPapel _modo;
    [ObservableProperty] private AjustePapel _ajuste;
    [ObservableProperty] private IReadOnlyList<LinhaPapel> _linhas = [];
    [ObservableProperty] private IReadOnlyList<TelaPapel> _telas = [];

    /// O Wallpaper Engine está aberto: a aba avisa o que acontece com ele.
    [ObservableProperty] private bool _motorAberto;

    /// O App liga o Windows de verdade.
    public Func<IReadOnlyList<MonitorDaTela>> LerMonitores { get; set; } = () => [];
    public Func<EstadoPapel?> LerTela { get; set; } = () => null;
    public Func<bool> LerMotorAberto { get; set; } = () => false;

    public bool Mexe => Modo != ModoPapel.NaoMexer;

    /// A imagem que o perfil põe no monitor principal, para a prévia e as cores da aba Aparência; nula = a que está na tela.
    public string? ImagemDoPrincipal =>
        ParaPerfil() is { } p && _monitores.FirstOrDefault(m => m.Principal) is { } m ? Caminho(EscolhaDoPapel.Para(p, m, _monitores))
        : Modo == ModoPapel.Todos ? Caminho(_imagem) : null;

    public void Carregar(string? perfil, PapelPerfil? p)
    {
        _carregando = true;
        try
        {
            _perfil = perfil;
            _imagem = p?.Imagem;
            _entradas = [.. p?.PorMonitor ?? []];
            Ajuste = p?.Ajuste ?? AjustePapel.Preencher;
            Modo = p is null ? ModoPapel.NaoMexer : _entradas.Count > 0 ? ModoPapel.PorMonitor : ModoPapel.Todos;
        }
        finally { _carregando = false; }
        AtualizarMonitores();
    }

    /// O perfil mudou de nome, e as imagens, de pasta: a escolha, salva ou não, continua.
    public void Renomear(string perfil)
    {
        _perfil = perfil;
        Mudou();
    }

    /// Nulo é "não mexer", e também um modo sem nenhuma imagem escolhida.
    public PapelPerfil? ParaPerfil() => Modo switch
    {
        ModoPapel.Todos when _imagem is not null => new PapelPerfil(_imagem, null, Ajuste),
        ModoPapel.PorMonitor when _entradas.Any(e => e.Imagem is not null) => new PapelPerfil(null, [.. _entradas], Ajuste),
        _ => null,
    };

    /// Depois de salvar: o que era de outro modo saiu do perfil, e a imagem dele, do disco.
    public void EsquecerOutroModo()
    {
        if (Modo != ModoPapel.Todos) _imagem = null;
        if (Modo != ModoPapel.PorMonitor) _entradas.Clear();
    }

    /// Relê os monitores (a janela abriu, um monitor foi ligado) sem mudar o que o perfil escolheu.
    public void AtualizarMonitores()
    {
        try { _monitores = [.. LerMonitores().Where(m => m.Conectado).OrderByDescending(m => m.Principal).ThenBy(m => m.X)]; }
        catch (Exception e) when (e is not OutOfMemoryException) { _monitores = []; }
        MotorAberto = LerMotorAberto();
        // Um arquivo com as duas coisas: os monitores sem imagem própria mostram (e passam a ter) a geral.
        if (Modo == ModoPapel.PorMonitor && _imagem is not null) SemearComAGeral();
        Montar();
    }

    private void SemearComAGeral()
    {
        foreach (var m in _monitores)
            if (EscolhaDoPapel.Para(new PapelPerfil(null, _entradas), m, _monitores) is null) _entradas.Add(new(m.Id, _imagem!, m.Principal));
        if (_monitores.Count > 0) _imagem = null;
    }

    partial void OnModoChanged(ModoPapel oldValue, ModoPapel newValue)
    {
        OnPropertyChanged(nameof(Mexe));
        if (_carregando) return;
        // A imagem já escolhida acompanha a troca de modo.
        if (newValue == ModoPapel.PorMonitor && _imagem is not null) SemearComAGeral();
        else if (newValue == ModoPapel.Todos && _imagem is null && _monitores.Count > 0)
            _imagem = EscolhaDoPapel.Para(new PapelPerfil(null, _entradas), _monitores[0], _monitores);
        Montar();
    }

    private void Montar()
    {
        Linhas = Modo switch
        {
            ModoPapel.Todos => [new LinhaPapel(null, "Todos os monitores")],
            ModoPapel.PorMonitor => [.. _monitores.Select((m, i) =>
                new LinhaPapel(m, $"Monitor {i + 1}{(m.Principal ? " (principal)" : "")} · {m.Largura} × {m.Altura}"))],
            _ => [],
        };
        Telas = Desenhar(_monitores);
        Mudou();
    }

    /// Os monitores na posição real, encolhidos para caber no desenho.
    public static IReadOnlyList<TelaPapel> Desenhar(IReadOnlyList<MonitorDaTela> monitores)
    {
        if (monitores.Count == 0) return [];
        int esq = monitores.Min(m => m.X), topo = monitores.Min(m => m.Y);
        double largura = Math.Max(1, monitores.Max(m => m.X + m.Largura) - esq), altura = Math.Max(1, monitores.Max(m => m.Y + m.Altura) - topo);
        double k = Math.Min(LarguraDesenho / largura, AlturaDesenho / altura);
        return [.. monitores.Select((m, i) => new TelaPapel(m, $"{i + 1}", (m.X - esq) * k, (m.Y - topo) * k, Math.Max(1, m.Largura * k - 3), Math.Max(1, m.Altura * k - 3)))];
    }

    private void Mudou()
    {
        var porMonitor = new PapelPerfil(null, _entradas);
        string? Da(MonitorDaTela? m) => Modo switch
        {
            ModoPapel.Todos => Caminho(_imagem),
            ModoPapel.PorMonitor when m is not null => Caminho(EscolhaDoPapel.Para(porMonitor, m, _monitores)),
            _ => null,
        };
        foreach (var l in Linhas) l.Caminho = Da(l.Monitor);
        foreach (var t in Telas) t.Caminho = Da(t.Monitor);
        OnPropertyChanged(nameof(ImagemDoPrincipal));
    }

    private string? Caminho(string? nome) => nome is null || _perfil is null ? null : perfis.CaminhoDaImagem(_perfil, nome);

    [RelayCommand]
    private void Escolher(LinhaPapel linha)
    {
        if (dialogos.EscolherArquivoParaAbrir(FiltroImagens) is { } arquivo) Usar(linha, arquivo);
    }

    /// Copia a imagem que o Windows mostra agora (com o Wallpaper Engine, é a foto que ele deixa como papel do Windows).
    [RelayCommand]
    private void UsarDaTela(LinhaPapel linha)
    {
        EstadoPapel? tela = null;
        try { tela = LerTela(); }
        catch (Exception e) when (e is not OutOfMemoryException) { /* sem leitura, o aviso abaixo */ }
        var monitor = linha.Monitor ?? _monitores.FirstOrDefault();
        if (monitor is null || tela?.Imagens.GetValueOrDefault(monitor.Id) is not { Length: > 0 } arquivo)
        {
            dialogos.Avisar("O Windows não está mostrando uma imagem aqui agora.");
            return;
        }
        if (Usar(linha, arquivo) && linha.Monitor is null) Ajuste = EscolhaDoPapel.Ajuste(tela.Posicao);
    }

    [RelayCommand]
    private void Tirar(LinhaPapel linha) => Definir(linha, null);

    private bool Usar(LinhaPapel linha, string arquivo)
    {
        if (_perfil is null) return false;
        try { Definir(linha, perfis.GuardarImagem(_perfil, arquivo)); return true; }
        catch (Exception e) when (e is not OutOfMemoryException) { dialogos.Avisar(e.Message); return false; }
    }

    private void Definir(LinhaPapel linha, string? nome)
    {
        if (linha.Monitor is not { } m) _imagem = nome;
        else
        {
            _entradas.RemoveAll(e => string.Equals(e.Monitor, m.Id, StringComparison.OrdinalIgnoreCase));
            // Sem imagem, uma de outra porta ou de outro computador ainda valeria aqui: a entrada vazia diz "não mexer" sem
            // apagar a do outro monitor.
            if (nome is not null || EscolhaDoPapel.Para(new PapelPerfil(null, _entradas), m, _monitores) is not null)
                _entradas.Add(new PapelMonitor(m.Id, nome, m.Principal));
        }
        Mudou();
    }
}
