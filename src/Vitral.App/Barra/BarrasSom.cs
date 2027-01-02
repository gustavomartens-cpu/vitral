using System.Windows;
using System.Windows.Media;

namespace Vitral.App.Barra;

/// As 5 barras do som. Só a geometria de cada barra muda: nem medida nem posição de ninguém é refeita (mudar a Height de
/// um elemento refazia o layout do notch a cada envio), e as pontas ficam redondas em qualquer altura.
internal sealed class BarrasSom : FrameworkElement
{
    public const int Quantas = 5;
    public const double Minima = 3, Maxima = 16;
    private const double Espessura = 3, Vao = 2, Raio = 1.5, Diferenca = 0.25;

    private readonly RectangleGeometry[] _formas = new RectangleGeometry[Quantas];
    private Brush _cor = Brushes.Gray;

    public BarrasSom()
    {
        Width = Quantas * Espessura + (Quantas - 1) * Vao;
        Height = Maxima;
        VerticalAlignment = VerticalAlignment.Center;
        for (int i = 0; i < Quantas; i++) _formas[i] = new RectangleGeometry(Area(i, Minima), Raio, Raio);
    }

    public Brush Cor
    {
        get => _cor;
        set { if (!ReferenceEquals(_cor, value)) { _cor = value; InvalidateVisual(); } }
    }

    public void Definir(int barra, double altura)
    {
        if (Math.Abs(_formas[barra].Rect.Height - altura) < Diferenca) return; // ninguém vê: não redesenha
        _formas[barra].Rect = Area(barra, altura);
    }

    public void Todas(double altura)
    {
        for (int i = 0; i < Quantas; i++) Definir(i, altura);
    }

    private static Rect Area(int i, double altura) => new(i * (Espessura + Vao), (Maxima - altura) / 2, Espessura, altura);

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var f in _formas) dc.DrawGeometry(_cor, null, f);
    }
}
