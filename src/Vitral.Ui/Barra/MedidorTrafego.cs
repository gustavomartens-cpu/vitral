namespace Vitral.Ui.Barra;

/// A descida e a subida por segundo, pela diferença entre duas leituras, e o último minuto da descida para o gráfico.
public sealed class MedidorTrafego
{
    public const int Pontos = 60;

    /// O topo mínimo do gráfico: o ruído de uma rede parada não pode parecer um download.
    private const double TopoMinimo = 1_000_000;

    private readonly Queue<double> _descidas = new();
    private (ContadorTrafego Contador, DateTime Quando)? _anterior;

    /// Bits por segundo; null até a segunda leitura.
    public double? Descida { get; private set; }
    public double? Subida { get; private set; }

    /// De 0 a 1, do mais antigo ao mais novo.
    public IReadOnlyList<double> Grafico { get; private set; } = [];

    public void Recomecar()
    {
        _descidas.Clear();
        _anterior = null;
        Descida = Subida = null;
        Grafico = [];
    }

    public void Somar(ContadorTrafego? agora, DateTime quando)
    {
        if (agora is null) { Recomecar(); return; }
        // Outra interface (Wi-Fi para o cabo) ou contador zerado: a diferença não é tráfego.
        if (_anterior is { } a && (a.Contador.Interface != agora.Interface || agora.Recebidos < a.Contador.Recebidos || agora.Enviados < a.Contador.Enviados))
            Recomecar();
        if (_anterior is { } antes)
        {
            double segundos = (quando - antes.Quando).TotalSeconds;
            if (segundos <= 0) return;
            Descida = (agora.Recebidos - antes.Contador.Recebidos) * 8 / segundos;
            Subida = (agora.Enviados - antes.Contador.Enviados) * 8 / segundos;
            _descidas.Enqueue(Descida.Value);
            if (_descidas.Count > Pontos) _descidas.Dequeue();
            double topo = Math.Max(TopoMinimo, _descidas.Max());
            Grafico = _descidas.Select(d => d / topo).ToList();
        }
        _anterior = (agora, quando);
    }
}
