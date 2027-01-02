using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// A letra embaixo da linha da música (spec da letra §2): três linhas, só com o mouse em cima do notch.
internal sealed partial class JanelaNotch
{
    private const double LetraGrande = 13.5, LetraMenor = 11.5;
    private const int LinhaLonga = 48; // daí em diante a linha de agora usa a letra menor, para caber

    private readonly Grid _painelLetra = new() { Height = NotchMedidas.AlturaLetra, Visibility = Visibility.Collapsed };
    private readonly TextBlock _letraAnterior = LinhaDaLetra(), _letraAtual = LinhaDaLetra(), _letraProxima = LinhaDaLetra();
    private LetraViewModel? _letra;
    private bool _letraApareceu;

    public LetraViewModel? Letra
    {
        get => _letra;
        set
        {
            if (ReferenceEquals(_letra, value)) return;
            if (_letra is not null) { _letra.PropertyChanged -= AoMudarLetra; _letra.MouseSaiu(); }
            _letra = value;
            if (_letra is not null) _letra.PropertyChanged += AoMudarLetra;
            PreencherLetra();
            if (IsLoaded && value is not null) Ajustar(animar: true); // nula: a janela está fechando
        }
    }

    private static TextBlock LinhaDaLetra() => new()
    {
        FontSize = LetraMenor, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
    };

    private void MontarLetra()
    {
        _letraAnterior.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        _letraProxima.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
        _letraAnterior.Opacity = _letraProxima.Opacity = 0.75;
        _letraAtual.FontWeight = FontWeights.SemiBold;

        var linhas = new Grid { Margin = new Thickness(26, 9, 26, 0) }; // o × à direita não encosta no texto
        foreach (var (texto, altura) in new[] { (_letraAnterior, 18.0), (_letraAtual, 22.0), (_letraProxima, 18.0) })
        {
            Grid.SetRow(texto, linhas.RowDefinitions.Count);
            linhas.RowDefinitions.Add(new RowDefinition { Height = new GridLength(altura) });
            linhas.Children.Add(texto);
        }
        var fio = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top };
        fio.SetResourceReference(Border.BackgroundProperty, "Linha");
        var tirar = BotaoMidia("\uE711", "Letra errada? Tirar a letra desta música", () => _letra?.EsconderCommand.Execute(null));
        tirar.Width = tirar.Height = 22;
        tirar.HorizontalAlignment = HorizontalAlignment.Right;
        tirar.VerticalAlignment = VerticalAlignment.Top;
        tirar.Margin = new Thickness(0, 4, 0, 0);
        ((TextBlock)tirar.Child).FontSize = 9;
        ((TextBlock)tirar.Child).SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");

        var corpo = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        corpo.Children.Add(fio);
        corpo.Children.Add(linhas);
        corpo.Children.Add(tirar);
        _painelLetra.Children.Add(corpo);
        _linhaMidia.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _linhaMidia.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_painelLetra, 1);
        _linhaMidia.Children.Add(_painelLetra);
        IsVisibleChanged += (_, _) => AvisarMouseALetra();
        Closed += (_, _) => Letra = null;
    }

    /// O corpo cresce e encolhe pela mola, mas a linha do relógio fica na altura dela: com a letra, a sobra é grande e o
    /// conteúdo saltaria para baixo. Quem nunca viu a letra fica com a linha solta, como antes.
    private void FirmarLinhaDoRelogio(bool normal, bool cartao)
    {
        _letraApareceu |= _letra?.Visivel == true;
        var linha = _conteudo.RowDefinitions[0];
        bool firme = _letraApareceu && normal;
        double altura = Formas.Altura + (cartao ? NotchMedidas.AlturaLinhaMidia - _capaCartao.Height - _linhaMidia.Margin.Bottom : 0);
        linha.MinHeight = firme && cartao ? altura : 0;
        linha.MaxHeight = firme ? altura : double.PositiveInfinity;
    }

    private bool LetraVisivel => CartaoVisivel && _letra?.Visivel == true;

    private void AoMudarLetra(object? s, PropertyChangedEventArgs e)
    {
        PreencherLetra();
        if (e.PropertyName == nameof(LetraViewModel.Visivel) && IsLoaded) Ajustar(animar: true);
    }

    private void PreencherLetra()
    {
        _painelLetra.Visibility = _letra?.Visivel == true ? Visibility.Visible : Visibility.Collapsed;
        if (_letra is not { } l) return;
        _letraAnterior.Text = l.Anterior;
        _letraAtual.Text = l.Atual;
        _letraAtual.FontSize = l.Atual.Length > LinhaLonga ? LetraMenor : LetraGrande;
        _letraProxima.Text = l.Proxima;
    }

    /// A letra só trabalha (e só pede à internet) com o mouse em cima, música no notch e nenhum aviso ou ficha aberta.
    private void AvisarMouseALetra()
    {
        if (_letra is null) return;
        if (IsVisible && _areaMouse.IsMouseOver && _lados.Musica && _estado.Modo is ModoNotch.Normal or ModoNotch.Lembrete) _letra.MouseEntrou();
        else _letra.MouseSaiu();
    }
}
