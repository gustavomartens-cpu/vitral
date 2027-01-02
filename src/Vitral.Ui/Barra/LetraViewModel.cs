using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vitral.Core.Letra;

namespace Vitral.Ui.Barra;

/// Chama a ação uma vez, daqui a pouco, na thread da interface; o Dispose desiste.
public interface IDespertador
{
    IDisposable Em(TimeSpan espera, Action acao);
}

/// A letra no cartão da música (spec da letra): só trabalha com o mouse em cima do notch. Pede a letra da música que
/// está tocando e acorda uma vez por linha.
public sealed partial class LetraViewModel : ObservableObject, IDisposable
{
    /// Título, álbum e tempo de uma troca de música chegam em avisos separados: espera pararem de mudar.
    public static readonly TimeSpan Sossego = TimeSpan.FromMilliseconds(400);

    /// Um tempo lido bem antes da troca ainda é o da música anterior.
    private static readonly TimeSpan FolgaDaTroca = TimeSpan.FromSeconds(2);

    private const string SemCanto = "♪";

    private readonly IFonteMidia _midia;
    private readonly IServicoLetra _servico;
    private readonly IRelogioDoSistema _agora;
    private readonly IDespertador _despertador;

    private PedidoLetra? _pedido, _buscando;
    private DateTime _pedidoEm;
    private DateTime? _trocouEm;
    private string? _musica;
    private IReadOnlyList<LinhaLetra>? _linhas;
    private CancellationTokenSource? _busca;
    private IDisposable? _espera;
    private bool _mouse;

    [ObservableProperty] private bool _visivel;
    [ObservableProperty] private string _anterior = "";
    [ObservableProperty] private string _atual = "";
    [ObservableProperty] private string _proxima = "";

    public LetraViewModel(IFonteMidia midia, IServicoLetra servico, IRelogioDoSistema agora, IDespertador despertador)
    {
        (_midia, _servico, _agora, _despertador) = (midia, servico, agora, despertador);
        _pedido = Montar(midia.Atual);
        _musica = Nome(midia.Atual);
        _pedidoEm = agora.Agora;
        midia.Mudou += AoMudarMidia;
        servico.Mudou += AoMudarServico;
    }

    public void MouseEntrou()
    {
        if (_mouse) return;
        _mouse = true;
        if (_busca is null) _buscando = null; // a busca que falhou pode ser tentada de novo (o serviço lembra o que não existe)
        Andar();
    }

    public void MouseSaiu()
    {
        _mouse = false;
        PararEspera();
    }

    [RelayCommand]
    private void Esconder()
    {
        if (_pedido is { } p) _servico.Esconder(p); // o Mudou tira a letra
    }

    private static string? Nome(EstadoMidia? m) => m is null ? null : $"{m.NomeApp}\n{m.Artista}\n{m.Titulo}";

    /// O que vale a pena pedir: música (30 s a 15 min) do Spotify, ou de outro app que informe o álbum. Um vídeo comum do
    /// navegador não tem álbum, e o título dele não sai do PC.
    private static PedidoLetra? Montar(EstadoMidia? m)
    {
        if (m is not { Previa: false, Tempo.Duracao: var duracao } || string.IsNullOrWhiteSpace(m.Titulo) || string.IsNullOrWhiteSpace(m.Artista))
            return null;
        if (duracao < TimeSpan.FromSeconds(30) || duracao > TimeSpan.FromMinutes(15)) return null;
        bool spotify = m.NomeApp == FonteMidiaComPrevia.NomeSpotify, comAlbum = !string.IsNullOrWhiteSpace(m.Album);
        if (spotify ? FonteMidiaComPrevia.EhAnuncio(m) : !comAlbum) return null;
        return new(m.Titulo, m.Artista, comAlbum ? m.Album : null, (int)Math.Round(duracao.TotalSeconds));
    }

    private void AoMudarMidia()
    {
        var m = _midia.Atual;
        if (Nome(m) is var nome && nome != _musica)
        {
            _musica = nome;
            _trocouEm = _agora.Agora;
        }
        var pedido = Montar(m);
        if (pedido != _pedido)
        {
            _pedido = pedido;
            _pedidoEm = _agora.Agora;
            Esquecer();
        }
        if (_mouse) Andar();
    }

    private void AoMudarServico()
    {
        Esquecer();
        if (_mouse) Andar();
    }

    private void Esquecer()
    {
        _linhas = null;
        _buscando = null;
        _busca?.Cancel();
        _busca?.Dispose();
        _busca = null;
        PararEspera();
        Visivel = false;
    }

    /// Com o mouse em cima: mostra a linha de agora, ou pede a letra que falta. Deixa no máximo um despertador.
    private void Andar()
    {
        PararEspera();
        if (_linhas is not null) { Mostrar(); return; }
        if (_pedido is null || _buscando == _pedido || !_servico.Ligada) return;
        var falta = Sossego - (_agora.Agora - _pedidoEm);
        if (falta > TimeSpan.Zero) _espera = _despertador.Em(falta < Sossego ? falta : Sossego, Andar);
        else _ = Buscar(_pedido);
    }

    private async Task Buscar(PedidoLetra pedido)
    {
        _buscando = pedido;
        var busca = _busca = new CancellationTokenSource();
        var linhas = await _servico.BuscarAsync(pedido, busca.Token);
        if (!ReferenceEquals(busca, _busca)) return; // trocou de música no meio
        _busca = null;
        busca.Dispose();
        if (linhas is not { Count: > 0 }) return; // _buscando fica: não insiste enquanto o mouse está em cima
        _linhas = linhas;
        _buscando = null;
        if (_mouse) Andar();
    }

    private void Mostrar()
    {
        if (_linhas is not { } linhas || _midia.Atual is not { Tempo: { } tempo } m || tempo.LidaEm < _trocouEm - FolgaDaTroca)
        {
            Visivel = false;
            return;
        }
        var posicao = tempo.Em(_agora.Agora, m.Tocando);
        int i = LeitorLrc.Indice(linhas, posicao);
        Anterior = linhas.Take(Math.Max(i, 0)).LastOrDefault(l => l.Texto.Length > 0).Texto ?? "";
        Atual = i >= 0 && linhas[i].Texto.Length > 0 ? linhas[i].Texto : SemCanto;
        Proxima = linhas.Skip(i + 1).FirstOrDefault(l => l.Texto.Length > 0).Texto ?? "";
        Visivel = true;
        if (!m.Tocando || i + 1 >= linhas.Count || posicao >= tempo.Duracao) return;
        var falta = linhas[i + 1].Inicio - posicao;
        _espera = _despertador.Em(falta, Andar);
    }

    private void PararEspera()
    {
        _espera?.Dispose();
        _espera = null;
    }

    public void Dispose()
    {
        _mouse = false;
        _midia.Mudou -= AoMudarMidia;
        _servico.Mudou -= AoMudarServico;
        Esquecer();
    }
}
