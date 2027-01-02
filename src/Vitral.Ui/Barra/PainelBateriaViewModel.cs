using CommunityToolkit.Mvvm.ComponentModel;

namespace Vitral.Ui.Barra;

/// Painel de bateria e energia (spec v2 §3.3): porcentagem, tempo restante ou estado da carga, e o modo de energia.
public sealed partial class PainelBateriaViewModel : ObservableObject, IDisposable
{
    private readonly IFonteBateria _fonteBateria;
    private readonly IFonteModoEnergia _fonteModo;
    private bool _lendo;

    [ObservableProperty] private string _porcentagem = IlhaStatusViewModel.SemDado;
    [ObservableProperty] private double _fracao;
    [ObservableProperty] private string _titulo = "";
    [ObservableProperty] private string _detalhe = "";
    [ObservableProperty] private bool _naTomada;

    /// Quanto a bateria guarda hoje perto do que guardava nova; null quando o Windows não diz.
    [ObservableProperty] private string? _saude;
    [ObservableProperty] private ModoEnergia? _modo;
    [ObservableProperty] private bool _mostrarModo;

    public PainelBateriaViewModel(IFonteBateria bateria, IFonteModoEnergia modo)
    {
        _fonteBateria = bateria;
        _fonteModo = modo;
        _fonteBateria.Mudou += LerBateria;
        _fonteModo.Mudou += LerModo;
        LerBateria();
        LerModo();
        LerSaude();
    }

    /// Ao abrir o painel: relê o modo (pode ter sido trocado pelas configurações do Windows).
    public void Abrir()
    {
        _fonteModo.Reler();
        LerModo();
        LerSaude();
    }

    partial void OnModoChanged(ModoEnergia? value)
    {
        if (!_lendo && value is { } modo) _fonteModo.Definir(modo);
    }

    private void LerBateria()
    {
        var b = _fonteBateria.Atual;
        Porcentagem = b is null ? IlhaStatusViewModel.SemDado : $"{b.Porcentagem}%";
        Fracao = (b?.Porcentagem ?? 0) / 100.0;
        NaTomada = b?.Carregando ?? false;
        Titulo = b is null ? "Bateria" : NaTomada ? "Na tomada" : "Na bateria";
        Detalhe = b switch
        {
            null => "",
            { Carregando: true, Porcentagem: >= 100 } => "Carga completa",
            { Carregando: true } => "Carregando",
            { TempoRestante: { } t } => $"Cerca de {Tempo(t)}",
            _ => "Sem estimativa de tempo",
        };
    }

    private void LerSaude()
    {
        // Bateria nova pode guardar um pouco mais que o nominal: 100% é o teto.
        Saude = _fonteBateria.Capacidade() is { Hoje: > 0, Nova: > 0 } c
            ? $"{Math.Min(100, (int)Math.Round(100.0 * c.Hoje / c.Nova))}%" : null;
    }

    private void LerModo()
    {
        _lendo = true;
        try
        {
            Modo = _fonteModo.Atual;
            MostrarModo = _fonteModo.Atual is not null;
        }
        finally { _lendo = false; }
    }

    private static string Tempo(TimeSpan t)
    {
        int horas = (int)t.TotalHours, minutos = t.Minutes;
        if (horas == 0) return $"{minutos} min";
        return minutos == 0 ? $"{horas} h" : $"{horas} h {minutos} min";
    }

    public void Dispose()
    {
        _fonteBateria.Mudou -= LerBateria;
        _fonteModo.Mudou -= LerModo;
    }
}
