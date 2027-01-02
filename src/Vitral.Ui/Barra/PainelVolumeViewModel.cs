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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoVolume), nameof(IconeVolume))]
    private int _volume;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoVolume), nameof(IconeVolume), nameof(NomeBotaoMudo))]
    private bool _mudo;
    [ObservableProperty] private bool _disponivel;
    [ObservableProperty] private bool _mostrarSaidas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoMicrofone), nameof(IconeMicrofone), nameof(NomeBotaoMicrofone))]
    private bool _microfoneMudo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoMicrofone))]
    private int _volumeMicrofone;

    /// A saída e o microfone em uso, no alto de cada parte; null quando não há nenhum.
    [ObservableProperty] private DispositivoAudio? _saidaAtual;
    [ObservableProperty] private DispositivoAudio? _entradaAtual;

    /// As listas de troca abertas.
    [ObservableProperty] private bool _saidasAbertas;
    [ObservableProperty] private bool _entradasAbertas;

    /// O som de agora, de 0 a 1 (spec dos painéis §4.1).
    [ObservableProperty] private double _nivel;

    [ObservableProperty] private bool _mostrarMicrofone;
    [ObservableProperty] private bool _mostrarEntradas;

    public string TextoVolume => Mudo ? "Mudo" : $"{Volume}";
    public string TextoMicrofone => MicrofoneMudo ? "Mudo" : $"{VolumeMicrofone}";
    public string NomeBotaoMudo => Mudo ? "Tirar do mudo" : "Mudo";
    public string NomeBotaoMicrofone => MicrofoneMudo ? "Ligar o microfone" : "Deixar o microfone mudo";
    public string IconeMicrofone => MicrofoneMudo ? "\uEC54" : "\uE720";
    public string IconeVolume => Mudo ? "\uE74F" : Volume switch { 0 => "\uE992", < 34 => "\uE993", < 67 => "\uE994", _ => "\uE995" };
    public string TextoSaidas => $"{Saidas.Count} saídas";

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
    private readonly IFonteNivelSom? _fonteNivel;
    private bool _aberto;

    public PainelVolumeViewModel(IFonteVolume volume, IFonteDispositivosAudio dispositivos, IFonteMicrofone? microfone = null,
        IFonteVolumeApps? apps = null, IFonteNivelSom? nivel = null)
    {
        _fonteNivel = nivel;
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
        if (_lendo) return;
        bool mudo = Mudo;
        _fonteVolume.Definir(Math.Clamp(value, 0, 100));
        if (!mudo || value <= 0) return;
        Mudo = false; // já aqui: o próximo passo do arrasto chega antes do aviso do Windows
        _fonteVolume.AlternarMudo();
    }

    partial void OnVolumeMicrofoneChanged(int value)
    {
        if (_lendo || _microfone is null) return;
        bool mudo = MicrofoneMudo;
        _microfone.Definir(Math.Clamp(value, 0, 100));
        if (!mudo || value <= 0) return;
        MicrofoneMudo = false;
        _microfone.AlternarMudo();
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
        SaidasAbertas = false;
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
        Saidas.Igualar(_fonteDispositivos.Saidas);
        Entradas.Igualar(_fonteDispositivos.Entradas);
        SaidaAtual = Saidas.FirstOrDefault(s => s.Padrao);
        EntradaAtual = Entradas.FirstOrDefault(e => e.Padrao);
        // Sem a troca do Windows, ou sem outro para escolher, a lista não abre.
        MostrarSaidas = _fonteDispositivos.PodeTrocar && Saidas.Any(s => !s.Padrao);
        MostrarEntradas = _fonteDispositivos.PodeTrocar && Entradas.Any(e => !e.Padrao);
        if (!MostrarSaidas) SaidasAbertas = false;
        if (!MostrarEntradas) EntradasAbertas = false;
        OnPropertyChanged(nameof(TextoSaidas));
        if (_aberto) _fonteNivel?.Abrir(); // o nível é o da saída de agora
    }

    private void LerMicrofone()
    {
        MostrarMicrofone = _microfone?.Mudo is not null;
        _lendo = true;
        try
        {
            MicrofoneMudo = _microfone?.Mudo ?? false;
            VolumeMicrofone = _microfone?.Volume ?? 0;
        }
        finally { _lendo = false; }
    }

    [RelayCommand]
    private void AlternarMicrofone() => _microfone?.AlternarMudo();

    [RelayCommand]
    private void EscolherEntrada(DispositivoAudio? entrada)
    {
        EntradasAbertas = false;
        if (entrada is null || entrada.Padrao || !_fonteDispositivos.PodeTrocar) return;
        _fonteDispositivos.TornarEntradaPadrao(entrada.Id);
    }

    /// O painel abriu: começa a acompanhar os apps.
    public void Abrir()
    {
        if (_aberto) return;
        _aberto = true;
        _fonteNivel?.Abrir();
        if (_fonteApps is null) return;
        _fonteApps.Mudou += LerApps;
        _fonteApps.Abrir();
        if (_aberto) LerApps(); // a fonte espera um pouco ao abrir, e o painel pode ter fechado nesse meio
    }

    /// O painel fechou: solta os apps; a próxima abertura começa do zero.
    public void Fechar()
    {
        if (!_aberto) return;
        _aberto = false;
        _fonteNivel?.Fechar();
        Nivel = 0;
        SaidasAbertas = EntradasAbertas = false;
        if (_fonteApps is null) return;
        _fonteApps.Mudou -= LerApps;
        _fonteApps.Fechar();
        SegurarEntradas = false;
        Apps.Clear();
        MostrarApps = false;
    }

    /// Chamado várias vezes por segundo com o painel aberto: sobe na hora e desce aos poucos.
    public void LerNivel()
    {
        if (!_aberto || _fonteNivel is null) return;
        Nivel = Math.Max(Mudo ? 0 : Math.Clamp(_fonteNivel.Ler() ?? 0, 0, 1), Math.Max(0, Nivel - 0.08));
    }

    partial void OnSegurarEntradasChanged(bool value) => Soltar();
    partial void OnSaidasAbertasChanged(bool value) => Soltar();
    partial void OnEntradasAbertasChanged(bool value) => Soltar();

    private bool Segurando => SegurarEntradas || SaidasAbertas || EntradasAbertas;

    private void Soltar()
    {
        if (!Segurando && _aberto && _fonteApps is not null) LerApps();
    }

    /// As linhas que já estão seguem no lugar; quem começou a tocar entra no fim.
    private void LerApps()
    {
        var apps = _fonteApps!.Sessoes.GroupBy(s => s.Chave).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var linha in Apps) linha.Ler(apps.Remove(linha.Chave, out var sessoes) ? sessoes : []);
        if (!Segurando)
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
