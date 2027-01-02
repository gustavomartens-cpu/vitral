using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Vitral.Core.Claude;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// A lista de pendências que desce do notch (spec da resposta §4.2 e dos painéis §4.7): quantas sessões esperam e um cartão
/// por sessão. O clique mostra a mensagem inteira com "Abrir no Claude" e "Descartar"; o "×" tira direto.
internal sealed class PainelPendencias : StackPanel
{
    private readonly Pendencias _pendencias;
    private readonly List<(Pendencias.Pendencia Item, Button Linha, Border Cartao)> _cartoes = [];
    private Pendencias.Pendencia? _aberta;

    /// A lista ficou vazia: o painel pode fechar.
    public event Action? Vazia;

    public PainelPendencias(Pendencias pendencias)
    {
        _pendencias = pendencias;
        _pendencias.Mudou += Montar;
        Montar();
    }

    private static Style Estilo(string chave) => (Style)Application.Current.Resources[chave];
    private static TextBlock Texto(string texto, string estilo) => new() { Text = texto, Style = Estilo(estilo) };

    private void Montar()
    {
        // Os cartões são refeitos: o foco do teclado volta para o mesmo, ou para o vizinho de quem saiu.
        int foco = _cartoes.FindIndex(c => c.Cartao.IsKeyboardFocusWithin);
        var focada = foco < 0 ? null : _cartoes[foco].Item;
        Children.Clear();
        _cartoes.Clear();
        if (_pendencias.Quantas == 0)
        {
            var vazio = new TextBlock { Text = "Nenhuma sessão sem resposta", Margin = new Thickness(0, 4, 0, 4) };
            vazio.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
            Children.Add(vazio);
            Vazia?.Invoke();
            return;
        }
        if (_aberta is not null && !_pendencias.Itens.Contains(_aberta)) _aberta = null;
        Children.Add(Topo());
        foreach (var p in _pendencias.Itens) Children.Add(Cartao(p));
        if (foco < 0) return;
        int mesmo = _cartoes.FindIndex(c => c.Item == focada);
        _cartoes[mesmo >= 0 ? mesmo : Math.Min(foco, _cartoes.Count - 1)].Linha.Focus();
    }

    private DockPanel Topo()
    {
        var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textos.Children.Add(Texto(_pendencias.Titulo, "NomePainel"));
        textos.Children.Add(Texto(_pendencias.Detalhe, "DetalhePainel"));
        var topo = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        topo.Children.Add(new ContentControl { Style = Estilo("Circulo"), Content = $"{_pendencias.Quantas}", Tag = true, FontFamily = (FontFamily)Application.Current.Resources["FonteCorpo"] });
        topo.Children.Add(textos);
        return topo;
    }

    private Border Cartao(Pendencias.Pendencia p)
    {
        bool aberto = p == _aberta;
        string quando = $"{(p.Tipo == TipoAviso.Esperando ? "esperando você" : "terminou")}, {p.Hora:HH:mm}";

        var fechar = new Button { Style = Estilo("IconePainel"), Content = "\uE711", FontSize = 10, ToolTip = "Descartar", Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(fechar, $"Descartar {p.Sessao}");
        fechar.Click += (_, _) => _pendencias.Saiu(p);

        var hora = Texto(quando, "DetalhePainel");
        hora.VerticalAlignment = VerticalAlignment.Center;
        hora.Margin = new Thickness(8, 0, 0, 0);
        var icone = JanelaNotch.IconeClaude(14);
        icone.VerticalAlignment = VerticalAlignment.Center;
        icone.Margin = new Thickness(0, 0, 8, 0);
        var cabeca = new DockPanel();
        DockPanel.SetDock(hora, Dock.Right);
        cabeca.Children.Add(hora);
        cabeca.Children.Add(icone);
        cabeca.Children.Add(Texto(p.Sessao, "SecaoPainel"));
        var resumo = new StackPanel();
        resumo.Children.Add(cabeca);
        if (!aberto)
        {
            var primeira = Texto(p.Completo.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "", "DetalhePainel");
            primeira.Margin = new Thickness(0, 3, 0, 0);
            resumo.Children.Add(primeira);
        }
        var linha = new Button { Style = Estilo("EscolhaPainel"), Content = resumo, Margin = new Thickness(0) };
        AutomationProperties.SetName(linha, $"{p.Sessao}, {quando}");
        AutomationProperties.SetItemStatus(linha, aberto ? "aberta" : "fechada");
        linha.Click += (_, _) =>
        {
            _aberta = aberto ? null : p;
            Montar();
        };

        var conteudo = new StackPanel();
        var alto = new DockPanel();
        DockPanel.SetDock(fechar, Dock.Right);
        alto.Children.Add(fechar);
        alto.Children.Add(linha);
        conteudo.Children.Add(alto);
        if (aberto) conteudo.Children.Add(Inteira(p));

        var cartao = new Border { CornerRadius = (CornerRadius)Application.Current.Resources["RaioCartao"], BorderThickness = new Thickness(1), Padding = new Thickness(6), Margin = new Thickness(0, 6, 0, 0), Child = conteudo };
        cartao.SetResourceReference(Border.BackgroundProperty, "Superficie");
        cartao.SetResourceReference(Border.BorderBrushProperty, "Borda");
        _cartoes.Add((p, linha, cartao));
        return cartao;
    }

    private StackPanel Inteira(Pendencias.Pendencia p)
    {
        var texto = new ScrollViewer
        {
            MaxHeight = 110, Style = Estilo("RolagemPainel"),
            Content = new TextBlock { Text = p.Completo, TextWrapping = TextWrapping.Wrap, LineHeight = 17 },
        };
        var abrir = new Button { Style = Estilo("PilulaCheia"), Content = "Abrir no Claude", Margin = new Thickness(0, 0, 8, 0) };
        abrir.Click += (_, _) =>
        {
            Claude.AbrirClaude.Trazer(p.AppId); // a conversa que originou a pendência
            _pendencias.Saiu(p);
        };
        var descartar = new Button { Style = Estilo("PilulaPainel"), Content = "Descartar" };
        descartar.Click += (_, _) => _pendencias.Saiu(p);
        var acoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        acoes.Children.Add(abrir);
        acoes.Children.Add(descartar);
        var tudo = new StackPanel { Margin = new Thickness(6, 4, 0, 6) };
        tudo.Children.Add(texto);
        tudo.Children.Add(acoes);
        return tudo;
    }
}
