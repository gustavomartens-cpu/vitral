using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Vitral.App.Barra;

/// A barra cheia dos painéis (spec dos painéis §3): arrasta-se em qualquer ponto, o ícone à esquerda pode ser um botão e o
/// texto troca de cor onde o preenchimento passa. São duas camadas iguais; a da frente é recortada na largura do valor.
internal sealed class BarraCheia : Slider
{
    private static DependencyProperty Prop<T>(string nome, T padrao, bool desenha = false) =>
        DependencyProperty.Register(nome, typeof(T), typeof(BarraCheia), new PropertyMetadata(padrao, desenha ? (d, _) => ((BarraCheia)d).Recortar() : null));

    public static readonly DependencyProperty IconeProperty = Prop("Icone", "");
    public static readonly DependencyProperty TextoProperty = Prop("Texto", "");
    public static readonly DependencyProperty ComandoIconeProperty = Prop<ICommand?>("ComandoIcone", null);
    public static readonly DependencyProperty NomeIconeProperty = Prop("NomeIcone", "");
    public static readonly DependencyProperty ApagadaProperty = Prop("Apagada", false);
    public static readonly DependencyProperty NeutraProperty = Prop("Neutra", false);
    public static readonly DependencyProperty NivelProperty = Prop("Nivel", 0.0, desenha: true);

    /// Segoe Fluent Icons.
    public string Icone { get => (string)GetValue(IconeProperty); set => SetValue(IconeProperty, value); }
    public string Texto { get => (string)GetValue(TextoProperty); set => SetValue(TextoProperty, value); }
    /// Null: o ícone é só desenho, e arrasta como o resto.
    public ICommand? ComandoIcone { get => (ICommand?)GetValue(ComandoIconeProperty); set => SetValue(ComandoIconeProperty, value); }
    public string NomeIcone { get => (string)GetValue(NomeIconeProperty); set => SetValue(NomeIconeProperty, value); }
    /// No mudo: o preenchimento perde a cor de destaque.
    public bool Apagada { get => (bool)GetValue(ApagadaProperty); set => SetValue(ApagadaProperty, value); }
    /// Controle secundário (microfone): sem a cor de destaque.
    public bool Neutra { get => (bool)GetValue(NeutraProperty); set => SetValue(NeutraProperty, value); }
    /// A linha do pé, de 0 a 1 do que está preenchido.
    public double Nivel { get => (double)GetValue(NivelProperty); set => SetValue(NivelProperty, value); }

    private FrameworkElement? _frente, _linha, _botaoIcone;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _frente = GetTemplateChild("PART_Frente") as FrameworkElement;
        _linha = GetTemplateChild("PART_Nivel") as FrameworkElement;
        _botaoIcone = GetTemplateChild("BotaoIcone") as FrameworkElement;
        Recortar();
    }

    protected override void OnValueChanged(double antes, double agora)
    {
        base.OnValueChanged(antes, agora);
        Recortar();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        Recortar();
    }

    private void Recortar()
    {
        if (_frente is null || Maximum <= Minimum) return;
        double largura = ActualWidth * Math.Clamp((Value - Minimum) / (Maximum - Minimum), 0, 1);
        _frente.Clip = new RectangleGeometry(new Rect(0, 0, largura, ActualHeight));
        if (_linha is not null) _linha.Width = largura * Math.Clamp(Nivel, 0, 1);
    }

    // Na descida do evento: na subida, o Slider sem foco fica com o primeiro clique só para se focar.
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (e.Handled || _botaoIcone is { IsMouseOver: true, IsVisible: true }) return; // o ícone é um botão
        e.Handled = true;
        Focus();
        if (CaptureMouse()) Levar(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured) Levar(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Levar(MouseEventArgs e)
    {
        if (ActualWidth <= 0) return;
        double fracao = Math.Clamp(e.GetPosition(this).X / ActualWidth, 0, 1);
        SetCurrentValue(ValueProperty, Math.Round(Minimum + fracao * (Maximum - Minimum)));
    }
}
