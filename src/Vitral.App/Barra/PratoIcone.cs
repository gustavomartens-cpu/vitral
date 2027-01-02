using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vitral.App.Notificacoes;
using Vitral.App.Tema;

namespace Vitral.App.Barra;

/// O ícone de um app no painel de notificações e no aviso do notch (spec de 01/01/2027 §4): o que sumiria no fundo do tema
/// ganha um fundo contrário; sem ícone, a letra dada.
internal sealed class PratoIcone : Border
{
    private static readonly Brush Claro = Congelar(0xE6, 0xF2), Escuro = Congelar(0xCC, 0x1B);

    private readonly Image _imagem = new();
    private readonly TextBlock _letra = new() { FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public ParteAparencia Parte { get; set; } = ParteAparencia.Ilhas;

    public PratoIcone()
    {
        CornerRadius = new CornerRadius(5);
        VerticalAlignment = VerticalAlignment.Center;
        RenderOptions.SetBitmapScalingMode(_imagem, BitmapScalingMode.HighQuality);
        Child = new Grid { Children = { _letra, _imagem } };
    }

    public void Mostrar(ImageSource? icone, string? letra = null)
    {
        bool temaEscuro = ServicoAparencia.Instancia.Valores(Parte).TextoClaro;
        bool comPrato = icone is not null && IconesDeApp.PrecisaFundo(icone, temaEscuro);
        _imagem.Source = icone;
        _imagem.Margin = new Thickness(comPrato ? 2 : 0);
        _letra.Text = icone is null ? letra ?? "" : "";
        _letra.FontSize = Width * 0.55;
        if (icone is null && letra is not null) SetResourceReference(BackgroundProperty, "SuperficieBotaoHover");
        else Background = !comPrato ? null : temaEscuro ? Claro : Escuro;
    }

    private static SolidColorBrush Congelar(byte alfa, byte tom)
    {
        var p = new SolidColorBrush(Color.FromArgb(alfa, tom, tom, tom));
        p.Freeze();
        return p;
    }
}
