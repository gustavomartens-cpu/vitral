using System.Windows;
using System.Windows.Media.Animation;
using Vitral.App.Tema;

namespace Vitral.App.Barra;

/// As listas que abrem dentro de um painel: a altura cresce em 180 ms e o painel acompanha. Com as animações do Windows
/// desligadas, ou com o painel fechado, vai direto.
internal static class Gaveta
{
    // bool? para o primeiro valor, mesmo False, passar pelo Mudou.
    public static readonly DependencyProperty AbertaProperty =
        DependencyProperty.RegisterAttached("Aberta", typeof(bool?), typeof(Gaveta), new PropertyMetadata(null, Mudou));

    public static bool? GetAberta(DependencyObject o) => (bool?)o.GetValue(AbertaProperty);
    public static void SetAberta(DependencyObject o, bool? v) => o.SetValue(AbertaProperty, v);

    private static void Mudou(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not FrameworkElement alvo) return;
        bool abrir = e.NewValue is true;
        if (e.OldValue is null || alvo.Parent is not FrameworkElement { IsVisible: true } pai || !Movimento.Ligado)
        {
            alvo.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
            alvo.ClipToBounds = false;
            alvo.Visibility = abrir ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        double de = alvo.IsVisible ? alvo.ActualHeight : 0, para = 0;
        alvo.ClipToBounds = true;
        alvo.Visibility = Visibility.Visible;
        if (abrir)
        {
            alvo.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
            alvo.Measure(new Size(pai.ActualWidth, double.PositiveInfinity));
            para = Math.Max(0, alvo.DesiredSize.Height - alvo.Margin.Top - alvo.Margin.Bottom);
        }
        var a = new DoubleAnimation(de, para, (Duration)Application.Current.Resources["DuracaoMedia"])
        {
            EasingFunction = (IEasingFunction)Application.Current.Resources["CurvaSuave"],
        };
        a.Completed += (_, _) =>
        {
            if (GetAberta(alvo) != abrir) return; // mudou de ideia no meio: vale a animação mais nova
            if (!abrir) alvo.Visibility = Visibility.Collapsed;
            alvo.ClipToBounds = false; // o realce das linhas passa da margem
            alvo.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
        };
        alvo.BeginAnimation(FrameworkElement.MaxHeightProperty, a);
    }
}
