using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Vitral.Ui.Barra;

/// Painel "Ícones" da barra do topo: a bandeja dos apps sem o que o topo já mostra (volume, bateria, rede). Os cliques vão ao app.
public sealed partial class PainelIconesViewModel : ObservableObject, IDisposable
{
    private readonly IFonteBandeja _fonte;

    [ObservableProperty] private bool _disponivel;
    [ObservableProperty] private bool _vazio;

    public ObservableCollection<IconeBandeja> Icones { get; } = [];

    /// Clique direito no ícone do Vitral.
    public event Action? PediuMenuDoVitral;

    public PainelIconesViewModel(IFonteBandeja fonte)
    {
        _fonte = fonte;
        _fonte.Mudou += Ler;
        Ler();
    }

    private void Ler()
    {
        Disponivel = _fonte.Disponivel;
        Icones.Igualar(_fonte.Icones.Where(i => !i.JaNoTopo).ToList()); // só o que mudou: o foco do teclado fica onde está
        Vazio = Icones.Count == 0;
    }

    [RelayCommand] private void ClicarEsquerdo(IconeBandeja? icone) { if (icone is not null) _fonte.Clicar(icone.Id, BotaoMouse.Esquerdo); }
    /// No ícone do próprio Vitral o menu não é repassado: ele abriria dentro deste clique e fecharia na hora; o App abre o
    /// menu dele (o da bandeja) logo depois do clique.
    [RelayCommand]
    private void ClicarDireito(IconeBandeja? icone)
    {
        if (icone is null) return;
        if (icone.DoVitral) PediuMenuDoVitral?.Invoke();
        else _fonte.Clicar(icone.Id, BotaoMouse.Direito);
    }

    public void Dispose() => _fonte.Mudou -= Ler;
}
