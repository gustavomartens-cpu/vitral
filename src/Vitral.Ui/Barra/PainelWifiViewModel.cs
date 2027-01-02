using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Vitral.Ui.Barra;

/// Uma rede na lista. <paramref name="Detalhe"/>: "Salva", "Aberta", "Conectando…"; null quando não há o que dizer.
public sealed record LinhaRede(RedeWifi Rede, string? Detalhe);

/// Painel de rede (spec dos painéis §4.2): no alto, a conexão de agora (Wi-Fi ou cabo), se ela tem internet e o tráfego;
/// embaixo, as outras redes por perto, com a senha logo depois da rede escolhida.
public sealed partial class PainelWifiViewModel : ObservableObject, IDisposable
{
    public const string ConfiguracoesDeRede = "ms-settings:network-wifi";
    public const string ConfiguracoesDeLocalizacao = "ms-settings:privacy-location";

    private readonly IFonteWifi _fonte;
    private readonly IFonteRede? _rede;
    private readonly IFonteTrafego? _trafego;
    private readonly IRelogioDoSistema? _agora;
    private readonly MedidorTrafego _medidor = new();
    private int _buscas;
    private bool _lendo;

    [ObservableProperty] private bool _temAdaptador;
    [ObservableProperty] private bool _ligado;
    [ObservableProperty] private bool _avisoLocalizacao;
    [ObservableProperty] private string? _mensagem;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private RedeWifi? _pedindoSenha;
    [ObservableProperty] private string _senha = "";

    // O topo.
    [ObservableProperty] private string _titulo = "";
    [ObservableProperty] private string _subtitulo = "";
    [ObservableProperty] private bool _noCabo;
    [ObservableProperty] private bool _conectado;
    [ObservableProperty] private int _sinal;
    [ObservableProperty] private bool _podeDesconectar;
    [ObservableProperty] private IReadOnlyList<string> _etiquetas = [];

    /// O gráfico e as etiquetas à vista; recolhe no topo.
    [ObservableProperty] private bool _detalhesAbertos = true;
    [ObservableProperty] private bool _temDetalhes;

    [ObservableProperty] private bool _mostrarTrafego;
    [ObservableProperty] private string _descida = IlhaStatusViewModel.SemDado;
    [ObservableProperty] private string _subida = IlhaStatusViewModel.SemDado;
    [ObservableProperty] private IReadOnlyList<double> _grafico = [];

    /// "Procurando…", "Nenhuma rede por perto" ou null.
    [ObservableProperty] private string? _situacaoLista;
    [ObservableProperty] private bool _mostrarLista;

    /// A rede que está conectando agora.
    [ObservableProperty] private string? _conectando;

    /// Todas as redes: a conectada primeiro, depois por sinal.
    public ObservableCollection<RedeWifi> Redes { get; } = [];

    /// A lista da tela, sem a rede que já está no topo (no cabo, a do Wi-Fi fica aqui). A senha fica entre as duas partes: <see cref="Antes"/> termina na rede
    /// escolhida. Assim a caixa é uma só, e o texto e o foco sobrevivem quando a lista muda.
    public ObservableCollection<LinhaRede> Antes { get; } = [];
    public ObservableCollection<LinhaRede> Depois { get; } = [];

    public PainelWifiViewModel(IFonteWifi fonte, IFonteRede? rede = null, IFonteTrafego? trafego = null, IRelogioDoSistema? agora = null)
    {
        _fonte = fonte;
        _rede = rede;
        _trafego = trafego;
        _agora = agora;
        _fonte.Mudou += Ler;
        if (_rede is not null) _rede.Mudou += Ler;
        Ler();
    }

    /// Ao abrir o painel: o gráfico recomeça e as redes são procuradas de novo.
    public async Task AbrirAsync()
    {
        Mensagem = null;
        PedindoSenha = null;
        Senha = "";
        _medidor.Recomecar();
        Tique();
        _buscas++;
        MontarLista();
        try { await _fonte.AtualizarAsync(); }
        finally
        {
            _buscas--;
            MontarLista();
        }
    }

    /// Uma vez por segundo com o painel aberto.
    public void Tique()
    {
        if (_trafego is null || _agora is null) return;
        var contador = _trafego.Ler();
        _medidor.Somar(contador, _agora.Agora);
        MostrarTrafego = contador is not null;
        Descida = Texto(_medidor.Descida);
        Subida = Texto(_medidor.Subida);
        Grafico = _medidor.Grafico;
        TemDetalhes = MostrarTrafego || Etiquetas.Count > 0 || PodeDesconectar;

        static string Texto(double? bps) => bps is { } v ? EtiquetasRede.Velocidade(v) : IlhaStatusViewModel.SemDado;
    }

    partial void OnLigadoChanged(bool value)
    {
        if (!_lendo) _ = _fonte.LigarAsync(value);
    }

    partial void OnPedindoSenhaChanged(RedeWifi? value) => MontarLista();
    partial void OnConectandoChanged(string? value) => MontarLista();

    [RelayCommand]
    private async Task Escolher(RedeWifi? rede)
    {
        if (rede is null || Ocupado || rede.Conectada) return; // desconectar tem botão próprio
        Mensagem = null;
        if (rede.Corporativa) { _fonte.AbrirConfiguracoes(ConfiguracoesDeRede); return; }
        if (rede.Protegida && !rede.Salva)
        {
            PedindoSenha = PedindoSenha?.Nome == rede.Nome ? null : rede; // de novo na mesma rede: desiste
            Senha = "";
            return;
        }
        PedindoSenha = null;
        await Conectar(rede.Nome, null);
    }

    [RelayCommand]
    private async Task ConectarComSenha()
    {
        if (PedindoSenha is not { } rede || Ocupado || Senha.Length == 0) return;
        string senha = Senha;
        Senha = "";
        if (await Conectar(rede.Nome, senha)) PedindoSenha = null;
    }

    private async Task<bool> Conectar(string rede, string? senha)
    {
        Ocupado = true;
        Conectando = rede;
        try
        {
            var r = await _fonte.ConectarAsync(rede, senha);
            Mensagem = r.Ok ? null : r.Mensagem ?? "Não foi possível conectar.";
            return r.Ok;
        }
        finally
        {
            Ocupado = false;
            Conectando = null;
        }
    }

    [RelayCommand]
    private void Desconectar()
    {
        if (Ocupado) return;
        Mensagem = null;
        _fonte.Desconectar();
    }

    [RelayCommand] private void AlternarDetalhes() => DetalhesAbertos = !DetalhesAbertos;
    [RelayCommand] private void AbrirMais() => _fonte.AbrirConfiguracoes(ConfiguracoesDeRede);
    [RelayCommand] private void AbrirLocalizacao() => _fonte.AbrirConfiguracoes(ConfiguracoesDeLocalizacao);

    private void Ler()
    {
        _lendo = true;
        try
        {
            var e = _fonte.Atual;
            TemAdaptador = e?.TemAdaptador ?? false;
            Ligado = e?.RadioLigado ?? false;
            AvisoLocalizacao = e is { TemAdaptador: true, PermissaoLocalizacao: false };
            var redes = (e?.Redes ?? []).ToList();
            if (PedindoSenha is { } pedindo)
            {
                // Senha sendo digitada: a rede pode sumir numa busca, e a caixa não some com ela.
                var agora = redes.Find(r => r.Nome == pedindo.Nome);
                if (!Ligado || agora?.Conectada == true) { PedindoSenha = null; Senha = ""; }
                else if (agora is null) redes.Add(pedindo);
                else PedindoSenha = agora;
            }
            Redes.Igualar(redes.OrderByDescending(r => r.Conectada).ThenByDescending(r => r.Sinal)
                .ThenBy(r => r.Nome, StringComparer.CurrentCultureIgnoreCase).ToList());
            MontarTopo(e);
            MontarLista();
        }
        finally { _lendo = false; }
    }

    private void MontarTopo(EstadoWifi? e)
    {
        var rede = Redes.FirstOrDefault(r => r.Conectada);
        NoCabo = _rede?.Atual == TipoRede.Cabo;
        Conectado = NoCabo || rede is not null;
        Sinal = rede?.Sinal ?? 0;
        PodeDesconectar = rede is not null;
        Etiquetas = NoCabo || rede is null ? [] : EtiquetasRede.De(e?.Detalhes);
        (Titulo, Subtitulo) = e switch
        {
            _ when NoCabo => ("Cabo de rede", EtiquetasRede.Conexao(_rede!.Acesso)),
            _ when rede is not null => (rede.Nome, EtiquetasRede.Conexao(e!.Acesso)),
            null => ("Wi-Fi", "Sem informação do Windows"),
            { TemAdaptador: false } => ("Sem conexão", "Este PC não tem Wi-Fi"),
            { RadioLigado: false } => ("Wi-Fi", "Desligado"),
            _ => ("Wi-Fi", "Sem conexão"),
        };
        TemDetalhes = MostrarTrafego || Etiquetas.Count > 0 || PodeDesconectar;
    }

    private void MontarLista()
    {
        MostrarLista = TemAdaptador && Ligado;
        var linhas = Redes.Where(r => NoCabo || !r.Conectada).Select(r => new LinhaRede(r,
            r.Conectada ? "Conectada" : r.Nome == Conectando ? "Conectando…" : r.Salva ? "Salva" : r.Protegida ? null : "Aberta")).ToList();
        int corte = PedindoSenha is { } p ? linhas.FindIndex(l => l.Rede.Nome == p.Nome) + 1 : linhas.Count;
        Antes.Igualar(linhas.Take(corte).ToList());
        Depois.Igualar(linhas.Skip(corte).ToList());
        SituacaoLista = _buscas > 0 ? "Procurando…" : linhas.Count == 0 && !AvisoLocalizacao ? "Nenhuma por perto" : null;
    }

    public void Dispose()
    {
        _fonte.Mudou -= Ler;
        if (_rede is not null) _rede.Mudou -= Ler;
    }
}
