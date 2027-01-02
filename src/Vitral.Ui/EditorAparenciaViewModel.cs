using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Vitral.Core.Aparencia;
using Vitral.Core.Perfis;

namespace Vitral.Ui;

/// Os campos do "personalizar" de uma parte (ou do geral). Nulo = "do tema". <see cref="Diferenciar"/> só vale para
/// doca, notch e ilhas: desmarcado, a parte segue o geral.
public sealed partial class EditorAjustesAparencia(string deQuem = "") : ObservableObject
{
    /// " da doca", " do notch"…, para o leitor de tela distinguir os campos repetidos; vazio no geral.
    public string DeQuem { get; } = deQuem;

    [ObservableProperty] private MaterialParte? _material;
    [ObservableProperty] private string? _corFundo;
    [ObservableProperty] private int? _transparencia;
    [ObservableProperty] private string? _corDestaque;
    [ObservableProperty] private CantosParte? _cantos;
    [ObservableProperty] private bool _diferenciar;

    /// Mostra, junto da transparência, o atalho para o "Sem fundo" da ilha da direita (o PrincipalViewModel decide).
    [ObservableProperty] private bool _sugereSemFundo;

    // As cores do perfil carregado: a personalizada continua na lista depois de escolher outra, para dar para voltar.
    private string? _fundoDoPerfil, _destaqueDoPerfil;

    /// As paletas do seletor, com a cor escolhida e a do perfil carregado sempre marcáveis (ver <see cref="Opcoes.ComCor"/>).
    public IReadOnlyList<Opcao<object>> CoresFundo => Opcoes.ComCor(Opcoes.ComCor(Opcoes.FundosAparencia, _fundoDoPerfil), CorFundo);
    public IReadOnlyList<Opcao<object>> CoresDestaque => Opcoes.ComCor(Opcoes.ComCor(Opcoes.DestaquesAparencia, _destaqueDoPerfil), CorDestaque);

    partial void OnCorFundoChanged(string? value) => OnPropertyChanged(nameof(CoresFundo));
    partial void OnCorDestaqueChanged(string? value) => OnPropertyChanged(nameof(CoresDestaque));

    public void Carregar(AjustesAparencia? a)
    {
        Material = a?.Material;
        // Passa pelo "do tema" antes: a lista do seletor troca antes da seleção, e uma cor personalizada que some da
        // lista faria a ListBox gravar nulo por cima da cor nova (revisão final da 0.13.7). O "do tema" existe em todas.
        CorFundo = null;
        CorDestaque = null;
        (_fundoDoPerfil, _destaqueDoPerfil) = (a?.CorFundo, a?.CorDestaque);
        OnPropertyChanged(nameof(CoresFundo));
        OnPropertyChanged(nameof(CoresDestaque));
        CorFundo = a?.CorFundo;
        Transparencia = a?.Transparencia;
        CorDestaque = a?.CorDestaque;
        Cantos = a?.Cantos;
        Diferenciar = a is not null;
    }

    /// Nulo quando nada foi escolhido.
    public AjustesAparencia? ParaPerfil() =>
        Material is null && CorFundo is null && Transparencia is null && CorDestaque is null && Cantos is null
            ? null : new AjustesAparencia(Material, CorFundo, Transparencia, CorDestaque, Cantos);
}

/// Editor da seção aparencia do perfil (spec da aparência §5.4): o tema ("Não mexer" = nulo), o personalizar geral e o
/// diferenciar por parte, com a prévia calculada pela mesma regra da tela.
public sealed partial class EditorAparenciaViewModel : ObservableObject
{
    [ObservableProperty] private TemaAparencia? _tema;
    [ObservableProperty] private ValoresAparencia? _previa;

    /// Quais cores saem do papel de parede; nulo = não usar.
    [ObservableProperty] private CoresDoPapel? _coresDoPapel;

    /// A imagem que o perfil põe no monitor principal; nula = a que está na tela.
    [ObservableProperty] private string? _papel;

    /// As cores da imagem dada (nula = a que está na tela); o App liga o leitor real.
    public Func<string?, CoresDaImagem?> LerCores { get; set; } = _ => null;

    public EditorAparenciaViewModel()
    {
        foreach (var e in new[] { Geral, Doca, Notch, Ilhas }) e.PropertyChanged += AoMudarCampo;
    }

    /// O visual do Windows agora (para o Automático e a transparência); o App liga o leitor real. Ligar recalcula: o
    /// perfil já foi carregado com o padrão (escuro), e a prévia abriria escura com o Windows claro.
    public Func<VisualWindows> LerWindows
    {
        get => _lerWindows;
        set { _lerWindows = value; Recalcular(); }
    }
    private Func<VisualWindows> _lerWindows = () => new VisualWindows(true, "#0078D4", true);

    /// "Não mexer" (nulo) e os sete temas, na ordem da grade.
    public IReadOnlyList<TemaAparencia?> Temas { get; } = [null, .. Enum.GetValues<TemaAparencia>().Cast<TemaAparencia?>()];

    public EditorAjustesAparencia Geral { get; } = new();
    public EditorAjustesAparencia Doca { get; } = new(" da doca");
    public EditorAjustesAparencia Notch { get; } = new(" do notch");
    public EditorAjustesAparencia Ilhas { get; } = new(" das ilhas e painéis");

    public void Carregar(AparenciaPerfil? a)
    {
        Tema = a?.Tema;
        CoresDoPapel = a?.CoresDoPapel;
        Geral.Carregar(a?.Geral);
        Doca.Carregar(a?.Doca);
        Notch.Carregar(a?.Notch);
        Ilhas.Carregar(a?.Ilhas);
        Recalcular();
    }

    public AparenciaPerfil? ParaPerfil() => Tema is not { } tema ? null
        : new AparenciaPerfil(tema, Geral.ParaPerfil(), Parte(Doca), Parte(Notch), Parte(Ilhas), CoresDoPapel);

    private static AjustesAparencia? Parte(EditorAjustesAparencia e) => e.Diferenciar ? e.ParaPerfil() : null;

    partial void OnTemaChanged(TemaAparencia? value) => Recalcular();
    partial void OnCoresDoPapelChanged(CoresDoPapel? value) => Recalcular();
    partial void OnPapelChanged(string? value) => Recalcular();

    /// Repassa a mudança para quem acompanha o editor (o "Alterações não salvas"), mesmo quando a prévia não muda.
    private void AoMudarCampo(object? s, PropertyChangedEventArgs e)
    {
        Recalcular();
        OnPropertyChanged(e.PropertyName);
    }

    /// A prévia usa a mesma regra que a tela; sem tema ("Não mexer"), não há prévia.
    public void Recalcular() => Previa = ParaPerfil() is { } a ? ResolverAparencia.Resolver(a, LerWindows(), a.CoresDoPapel is null ? null : LerCores(Papel)) : null;
}
