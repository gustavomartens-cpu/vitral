using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vitral.App.Notificacoes;
using Vitral.App.Tema;
using Vitral.Core.Notificacoes;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O painel que desce do sino do notch (spec de 01/01/2027 §3). O desenho está no XAML; aqui ficam o ícone de cada app, que
/// vem do serviço, e o foco do teclado, que a lista refeita perderia.
internal sealed partial class PainelNotificacoes : UserControl
{
    // Fundo atrás de um ícone que sumiria no tema: claro no escuro, escuro no claro.
    private static readonly Brush PratoClaro = Congelar(0xE6, 0xF2), PratoEscuro = Congelar(0xCC, 0x1B);

    private readonly Func<string, Task<ImageSource?>> _icone;

    public PainelNotificacoes(PainelNotificacoesViewModel vm, Func<string, Task<ImageSource?>> icone)
    {
        _icone = icone;
        // Assina antes de a lista se ligar ao ViewModel: o foco é lido com a lista velha ainda na tela.
        vm.PropertyChanged += AoMudar;
        InitializeComponent();
        DataContext = vm;
    }

    private static SolidColorBrush Congelar(byte alfa, byte tom)
    {
        var p = new SolidColorBrush(Color.FromArgb(alfa, tom, tom, tom));
        p.Freeze();
        return p;
    }

    private async void Icone_Carregou(object sender, RoutedEventArgs e)
    {
        if (sender is not Border { DataContext: GrupoPainelNotificacao grupo, Child: Grid { Children: [TextBlock inicial, Image imagem] } } prato) return;
        try
        {
            if (await _icone(grupo.AppId) is { } icone)
            {
                bool temaEscuro = ServicoAparencia.Instancia.Valores(ParteAparencia.Ilhas).TextoClaro;
                bool comPrato = IconesDeApp.PrecisaFundo(icone, temaEscuro);
                imagem.Source = icone;
                imagem.Margin = new Thickness(comPrato ? 2 : 0);
                prato.Background = comPrato ? temaEscuro ? PratoClaro : PratoEscuro : null;
                inicial.Text = "";
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { LogBarra.Erro("PainelNotificacoes.Icone", ex); }
        inicial.Text = RegrasNotificacoes.Inicial(grupo.NomeApp) ?? "?";
        prato.SetResourceReference(Border.BackgroundProperty, "SuperficieBotaoHover");
    }

    /// A lista se refaz a cada leitura. Quem está no teclado volta para o mesmo botão ou, se ele sumiu (foi limpo), para o
    /// do mesmo tipo que ficou no lugar. Com o mouse, não: o × da linha vizinha ficaria aceso.
    private void AoMudar(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PainelNotificacoesViewModel.Grupos) || !Lista.IsKeyboardFocusWithin
            || InputManager.Current.MostRecentInputDevice is MouseDevice || Keyboard.FocusedElement is not Button atual) return;
        var (nome, chave) = (atual.Name, Chave(atual));
        int posicao = Botoes(Lista).TakeWhile(b => b != atual).Count(b => b.Name == nome);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var botoes = Botoes(Lista).ToList();
            if (botoes.Count == 0) { MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); return; }
            var iguais = botoes.Where(b => b.Name == nome).ToList(); // do × para o × vizinho, nunca para "abrir o app"
            (botoes.FirstOrDefault(b => Chave(b) == chave) ?? (iguais.Count > 0 ? iguais[Math.Min(posicao, iguais.Count - 1)] : botoes[0])).Focus();
        });
    }

    private static string Chave(Button b) => b.DataContext switch
    {
        LinhaPainelNotificacao l => $"{b.Name}\n{l.Chave}",
        GrupoPainelNotificacao g => $"{b.Name}\n{g.AppId}",
        _ => b.Name,
    };

    private static IEnumerable<Button> Botoes(DependencyObject raiz)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var filho = VisualTreeHelper.GetChild(raiz, i);
            if (filho is Button { IsVisible: true } b) yield return b;
            else foreach (var neto in Botoes(filho)) yield return neto;
        }
    }
}
