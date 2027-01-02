using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Vitral.Ui.Barra;

/// Painel de volume (spec v2 §3.3): controle deslizante, mudo e troca da saída.
/// O valor que chega da fonte não volta para ela como "definir" (sem eco ao arrastar).
public sealed partial class PainelVolumeViewModel : ObservableObject, IDisposable
{
    private readonly IFonteVolume _fonteVolume;
    private readonly IFonteDispositivosAudio _fonteDispositivos;
    private bool _lendo;

    [ObservableProperty] private int _volume;
    [ObservableProperty] private bool _mudo;
    [ObservableProperty] private bool _disponivel;
    [ObservableProperty] private bool _mostrarSaidas;
    [ObservableProperty] private bool _microfoneMudo;
    [ObservableProperty] private bool _mostrarMicrofone;
    [ObservableProperty] private bool _mostrarEntradas;

    public ObservableCollection<DispositivoAudio> Saidas { get; } = [];

    /// Os microfones (spec dos controles §4.5).
    public ObservableCollection<DispositivoAudio> Entradas { get; } = [];

    private readonly IFonteMicrofone? _microfone;

    /// Os apps com som desde que o painel abriu (spec do volume por app §4).
    public ObservableCollection<AppSomViewModel> Apps { get; } = [];

    [ObservableProperty] private bool _mostrarApps;

    /// O mouse está sobre as saídas ou o microfone: uma linha nova as empurraria debaixo dele, então espera.
    [ObservableProperty] private bool _segurarEntradas;

    private readonly IFonteVolumeApps? _fonteApps;
    private bool _aberto;

    public PainelVolumeViewModel(IFonteVolume volume, IFonteDispositivosAudio dispositivos, IFonteMicrofone? microfone = null,
        IFonteVolumeApps? apps = null)
    {
        _fonteApps = apps;
        _fonteVolume = volume;
        _fonteDispositivos = dispositivos;
        _microfone = microfone;
        if (_microfone is not null) _microfone.Mudou += LerMicrofone;
        LerMicrofone();
        _fonteVolume.Mudou += LerVolume;
        _fonteDispositivos.Mudou += LerSaidas;
        LerVolume();
        LerSaidas();
    }

    partial void OnVolumeChanged(int value)
    {
        if (!_lendo) _fonteVolume.Definir(Math.Clamp(value, 0, 100));
    }

    [RelayCommand]
    private void AlternarMudo()
    {
        if (_fonteVolume.Mudo is null) return;
        _fonteVolume.AlternarMudo();
    }

    [RelayCommand]
    private void Escolher(DispositivoAudio? dispositivo)
    {
        if (dispositivo is null || dispositivo.Padrao || !_fonteDispositivos.PodeTrocar) return;
        _fonteDispositivos.TornarPadrao(dispositivo.Id);
    }

    private void LerVolume()
    {
        _lendo = true;
        try
        {
            Disponivel = _fonteVolume.Volume is not null;
            Volume = _fonteVolume.Volume ?? 0;
            Mudo = _fonteVolume.Mudo ?? false;
        }
        finally { _lendo = false; }
    }

    private void LerSaidas()
    {
        Saidas.Clear();
        foreach (var s in _fonteDispositivos.Saidas) Saidas.Add(s);
        MostrarSaidas = _fonteDispositivos.PodeTrocar && Saidas.Count > 0;
        Entradas.Clear();
        foreach (var e in _fonteDispositivos.Entradas) Entradas.Add(e);
        MostrarEntradas = _fonteDispositivos.PodeTrocar && Entradas.Count > 0; // sem a troca, o clique não faria nada
    }

    private void LerMicrofone()
    {
        MostrarMicrofone = _microfone?.Mudo is not null;
        MicrofoneMudo = _microfone?.Mudo ?? false;
    }

    [RelayCommand]
    private void AlternarMicrofone() => _microfone?.AlternarMudo();

    [RelayCommand]
    private void EscolherEntrada(DispositivoAudio? entrada)
    {
        if (entrada is null || entrada.Padrao || !_fonteDispositivos.PodeTrocar) return;
        _fonteDispositivos.TornarEntradaPadrao(entrada.Id);
    }

    /// O painel abriu: começa a acompanhar os apps.
    public void Abrir()
    {
        if (_aberto || _fonteApps is null) return;
        _aberto = true;
        _fonteApps.Mudou += LerApps;
        _fonteApps.Abrir();
        if (_aberto) LerApps(); // a fonte espera um pouco ao abrir, e o painel pode ter fechado nesse meio
    }

    /// O painel fechou: solta os apps; a próxima abertura começa do zero.
    public void Fechar()
    {
        if (!_aberto || _fonteApps is null) return;
        _aberto = false;
        _fonteApps.Mudou -= LerApps;
        _fonteApps.Fechar();
        SegurarEntradas = false;
        Apps.Clear();
        MostrarApps = false;
    }

    partial void OnSegurarEntradasChanged(bool value)
    {
        if (!value && _aberto) LerApps();
    }

    /// As linhas que já estão seguem no lugar; quem começou a tocar entra no fim.
    private void LerApps()
    {
        var apps = _fonteApps!.Sessoes.GroupBy(s => s.Chave).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var linha in Apps) linha.Ler(apps.Remove(linha.Chave, out var sessoes) ? sessoes : []);
        if (!SegurarEntradas)
            foreach (var sessoes in apps.Values.Where(s => s.Any(x => x.Tocando)).OrderBy(s => s[0].Nome, StringComparer.CurrentCultureIgnoreCase))
                Apps.Add(new AppSomViewModel(_fonteApps, sessoes));
        MostrarApps = Apps.Count > 0;
    }

    public void Dispose()
    {
        Fechar();
        _fonteVolume.Mudou -= LerVolume;
        _fonteDispositivos.Mudou -= LerSaidas;
        if (_microfone is not null) _microfone.Mudou -= LerMicrofone;
    }
}
