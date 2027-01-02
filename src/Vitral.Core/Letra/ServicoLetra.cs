using System.Text.Json;

namespace Vitral.Core.Letra;

/// A letra para o cartão do notch. Usado na thread da interface; nunca lança.
public interface IServicoLetra
{
    bool Ligada { get; }

    /// A opção mudou ou uma letra foi tirada.
    event Action? Mudou;

    /// Null: sem letra (desligada, tirada pelo ×, não achada, sem rede).
    Task<IReadOnlyList<LinhaLetra>?> BuscarAsync(PedidoLetra pedido, CancellationToken cancelar);

    /// O ×: a letra desta música não aparece mais, até desligar e ligar a opção.
    void Esconder(PedidoLetra pedido);
}

/// A opção e as músicas tiradas pelo × vão para letra.json; as letras ficam só na memória (spec da letra §3).
public sealed class ServicoLetra : IServicoLetra
{
    public const string Arquivo = "letra.json";
    private const int NaMemoria = 20, EscondidasMaximo = 500;
    private static readonly TimeSpan EsperaMinima = TimeSpan.FromSeconds(60), EsperaMaxima = TimeSpan.FromDays(7);
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed record Dados(bool Ligada, List<string>? Escondidas);

    private readonly string _pasta;
    private readonly IBuscaLetra _busca;
    private readonly Func<DateTime> _agora;
    private readonly SemaphoreSlim _vez = new(1); // o serviço pede um pedido por vez
    private readonly LinkedList<(PedidoLetra Pedido, IReadOnlyList<LinhaLetra>? Linhas)> _memoria = new();
    private readonly List<string> _escondidas = [];
    private bool _ligada;
    private DateTime _naoAntesDe;

    public event Action? Mudou;

    public ServicoLetra(string pasta, IBuscaLetra busca, Func<DateTime> agora)
    {
        (_pasta, _busca, _agora) = (pasta, busca, agora);
        try
        {
            if (File.Exists(Caminho) && JsonSerializer.Deserialize<Dados>(File.ReadAllText(Caminho), Opcoes) is { } d)
            {
                _ligada = d.Ligada;
                if (d.Escondidas is { } e) _escondidas.AddRange(e);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { } // fica desligada
    }

    private string Caminho => Path.Combine(_pasta, Arquivo);

    /// Vem desligada: a busca manda a música a um serviço de fora. Ligar de novo traz de volta as letras tiradas pelo ×.
    public bool Ligada
    {
        get => _ligada;
        set
        {
            if (_ligada == value) return;
            _ligada = value;
            if (value) _escondidas.Clear();
            Gravar();
            Mudou?.Invoke();
        }
    }

    public void Esconder(PedidoLetra pedido)
    {
        var chave = Chave(pedido);
        if (_escondidas.Contains(chave)) return;
        _escondidas.Add(chave);
        if (_escondidas.Count > EscondidasMaximo) _escondidas.RemoveAt(0);
        Gravar();
        Mudou?.Invoke();
    }

    public async Task<IReadOnlyList<LinhaLetra>?> BuscarAsync(PedidoLetra pedido, CancellationToken cancelar)
    {
        if (!Pode(pedido)) return null;
        if (Lembrada(pedido, out var linhas)) return linhas;
        try { await _vez.WaitAsync(cancelar); }
        catch (OperationCanceledException) { return null; }
        try
        {
            // A espera pode ter sido longa: desligada, tirada, já achada ou com o serviço fora, não pede.
            if (!Pode(pedido)) return null;
            if (Lembrada(pedido, out linhas)) return linhas;
            if (_agora() < _naoAntesDe) return null;
            var r = await Task.Run(() => _busca.BuscarAsync(pedido, cancelar), CancellationToken.None);
            if (cancelar.IsCancellationRequested) return null; // trocou de música: não é falha do serviço
            if (r.Falhou)
            {
                var espera = r.Esperar ?? EsperaMinima;
                _naoAntesDe = _agora() + (espera < EsperaMinima ? EsperaMinima : espera > EsperaMaxima ? EsperaMaxima : espera);
                return null;
            }
            _memoria.AddFirst((pedido, r.Linhas));
            if (_memoria.Count > NaMemoria) _memoria.RemoveLast();
            return Pode(pedido) ? r.Linhas : null;
        }
        finally { _vez.Release(); }
    }

    private bool Pode(PedidoLetra pedido) => _ligada && !_escondidas.Contains(Chave(pedido));

    private bool Lembrada(PedidoLetra pedido, out IReadOnlyList<LinhaLetra>? linhas)
    {
        for (var no = _memoria.First; no is not null; no = no.Next)
            if (no.Value.Pedido == pedido)
            {
                _memoria.Remove(no); // a usada agora é a última a sair
                _memoria.AddFirst(no);
                linhas = no.Value.Linhas;
                return true;
            }
        linhas = null;
        return false;
    }

    private static string Chave(PedidoLetra p) => $"{MusicaCerta.Simples(p.Artista)}|{MusicaCerta.Simples(p.Titulo)}";

    private void Gravar()
    {
        try
        {
            Directory.CreateDirectory(_pasta);
            var tmp = Caminho + ".tmp"; // trocado de uma vez: uma queda no meio não deixa o arquivo truncado
            File.WriteAllText(tmp, JsonSerializer.Serialize(new Dados(_ligada, _escondidas), Opcoes));
            File.Move(tmp, Caminho, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vale até fechar o Vitral
    }
}
