using System.Windows;
using System.Windows.Media;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O último minuto da rede: uma linha com a área embaixo. O ponto mais novo fica na direita e os antigos andam para a esquerda.
internal sealed class GraficoTrafego : FrameworkElement
{
    private static DependencyProperty Prop<T>(string nome) =>
        DependencyProperty.Register(nome, typeof(T), typeof(GraficoTrafego), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PontosProperty = Prop<IReadOnlyList<double>>("Pontos");
    public static readonly DependencyProperty CorProperty = Prop<Brush>("Cor");
    public static readonly DependencyProperty BaseProperty = Prop<Brush>("Base");

    public IReadOnlyList<double>? Pontos { get => (IReadOnlyList<double>?)GetValue(PontosProperty); set => SetValue(PontosProperty, value); }
    public Brush? Cor { get => (Brush?)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    public Brush? Base { get => (Brush?)GetValue(BaseProperty); set => SetValue(BaseProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 2) return;
        dc.DrawRectangle(Base, null, new Rect(0, h - 1, w, 1));
        if (Pontos is not { Count: > 1 } pontos || Cor is null) return;
        double passo = w / (MedidorTrafego.Pontos - 1);
        Point P(int i) => new(w - (pontos.Count - 1 - i) * passo, h - 1 - Math.Clamp(pontos[i], 0, 1) * (h - 3));

        StreamGeometry Desenho(bool area)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(area ? new Point(P(0).X, h) : P(0), isFilled: area, isClosed: area);
                for (int i = area ? 0 : 1; i < pontos.Count; i++) c.LineTo(P(i), true, true);
                if (area) c.LineTo(new Point(w, h), true, false);
            }
            g.Freeze();
            return g;
        }

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        dc.PushOpacity(0.2);
        dc.DrawGeometry(Cor, null, Desenho(area: true));
        dc.Pop();
        dc.DrawGeometry(null, new Pen(Cor, 1.5) { LineJoin = PenLineJoin.Round }, Desenho(area: false));
        dc.Pop();
    }
}
