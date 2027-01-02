using Vitral.Core.Arquivos;

namespace Vitral.Core.Letra;

/// A letra para o cartão do notch. Usado na thread da interface.
public interface IServicoLetra
{
    bool Ligada { get; }

    /// A opção mudou ou uma letra foi tirada.
    event Action? Mudou;

    /// Null: sem letra (desligada, tirada pelo ×, não achada, sem rede).
    Task<IReadOnlyList<LinhaLetra>?> BuscarAsync(PedidoLetra pedido, CancellationToken cancelar);

    /// O ×: a letra desta música não aparece mais, até desligar e ligar a opção. Lança
    /// <see cref="ArquivoIndisponivelException"/>, sem mudar nada, se não der para guardar.
    void Esconder(PedidoLetra pedido);
}

/// A opção e as músicas tiradas pelo × vão para letra.json; as letras ficam só na memória (spec da letra §3). Com o
/// arquivo em uso por outro programa, a escolha guardada é desconhecida até ele ser solto, e nada é gravado por cima.
/// <param name="registrar">O log das falhas: origem e erro. Não pode lançar.</param>
public sealed class ServicoLetra : IServicoLetra
{
    public const string Arquivo = "letra.json";
    private const int NaMemoria = 20, EscondidasMaximo = 500;
    private static readonly TimeSpan EsperaMinima = TimeSpan.FromSeconds(60), EsperaMaxima = TimeSpan.FromDays(7);

    private sealed record Dados(bool Ligada, List<string>? Escondidas);

    private readonly ArquivoJson<Dados> _json;
    private readonly IBuscaLetra _busca;
    private readonly Func<DateTime> _agora;
    private readonly SemaphoreSlim _vez = new(1); // o serviço pede um pedido por vez
    private readonly LinkedList<(PedidoLetra Pedido, IReadOnlyList<LinhaLetra>? Linhas)> _memoria = new();
    private Dados? _dados; // nulo: ainda não deu para ler
    private DateTime _naoAntesDe;

    public event Action? Mudou;

    public ServicoLetra(string pasta, IBuscaLetra busca, Func<DateTime> agora, Action<string, Exception>? registrar = null)
    {
        _json = new(Path.Combine(pasta, Arquivo), "a opção da letra", registrar);
        (_busca, _agora) = (busca, agora);
        _ = Guardados;
    }

    private Dados? Guardados
    {
        get
        {
            if (_dados is null)
                try { _dados = _json.Ler() ?? new Dados(false, null); } // ausente ou estragado: desligada
                catch (ArquivoIndisponivelException) { }
            return _dados;
        }
    }

    /// O que o usuário escolheu; nulo enquanto não der para ler o arquivo.
    public bool? Escolha => Guardados?.Ligada;

    /// Vem desligada: a busca manda a música a um serviço de fora. Sem saber a escolha, também não busca. Ligar de novo traz
    /// de volta as letras tiradas pelo ×. Mudar lança <see cref="ArquivoIndisponivelException"/> se não der para guardar, e
    /// fica como estava.
    public bool Ligada
    {
        get => Escolha == true;
        set
        {
            if (Escolha == value) return;
            // Lido só agora, pode já ser o que se pede: as tiradas pelo × ficam.
            Mudar(d => d.Ligada == value ? d : new Dados(value, value ? null : d.Escondidas));
        }
    }

    public void Esconder(PedidoLetra pedido)
    {
        var chave = Chave(pedido);
        if (Escondida(chave)) return;
        Mudar(d => d with { Escondidas = [.. (d.Escondidas ?? []).Append(chave).TakeLast(EscondidasMaximo)] });
    }

    private void Mudar(Func<Dados, Dados> mudar)
    {
        Dados? novos = null;
        _json.Atualizar(d => novos = mudar(d ?? new Dados(false, null)));
        _dados = novos;
        Mudou?.Invoke();
    }

    private bool Escondida(string chave) => Guardados?.Escondidas?.Contains(chave) == true;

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

    private bool Pode(PedidoLetra pedido) => Ligada && !Escondida(Chave(pedido));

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
}
