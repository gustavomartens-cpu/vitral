using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Vitral.Ui.Barra;

/// A linha de um app no painel de volume (spec do volume por app §4). Vale por todas as sessões dele.
public sealed partial class AppSomViewModel : ObservableObject
{
    private readonly IFonteVolumeApps _fonte;
    private bool _lendo;

    public string Chave { get; }
    public string Nome { get; }
    public object? Icone { get; }

    [ObservableProperty] private int _volume;
    [ObservableProperty] private bool _mudo;

    /// Parou de tocar com o painel aberto: fica apagado, no mesmo lugar.
    [ObservableProperty] private bool _parado;

    /// Falso quando o app fechou: não há mais o que ajustar.
    [ObservableProperty] private bool _disponivel = true;

    internal AppSomViewModel(IFonteVolumeApps fonte, IReadOnlyList<SessaoSom> sessoes)
    {
        _fonte = fonte;
        (Chave, Nome, Icone) = (sessoes[0].Chave, sessoes[0].Nome, sessoes[0].Icone);
        Ler(sessoes);
    }

    /// As sessões do app agora; vazio = o app fechou.
    internal void Ler(IReadOnlyList<SessaoSom> sessoes)
    {
        Disponivel = sessoes.Count > 0;
        var tocando = sessoes.Where(s => s.Tocando).ToList();
        Parado = tocando.Count == 0;
        if (!Disponivel) return;
        var valem = Parado ? sessoes : tocando;
        _lendo = true;
        try { Volume = valem.Max(s => s.Volume); }
        finally { _lendo = false; }
        Mudo = valem.All(s => s.Mudo);
    }

    partial void OnVolumeChanged(int value)
    {
        if (!_lendo && Disponivel) _fonte.Definir(Chave, Math.Clamp(value, 0, 100));
    }

    [RelayCommand]
    private void AlternarMudo()
    {
        if (Disponivel) _fonte.DefinirMudo(Chave, !Mudo);
    }
}
