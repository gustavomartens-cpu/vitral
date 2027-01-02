using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vitral.Core.Notificacoes;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O painel que desce do sino do notch (spec de 01/01/2027 §3). O desenho está no XAML; aqui ficam o ícone de cada app, que
/// vem do serviço, e o foco do teclado, que a lista refeita perderia.
internal sealed partial class PainelNotificacoes : UserControl
{
    private readonly Func<string, Task<ImageSource?>> _icone;
    private bool _porTeclado;

    public PainelNotificacoes(PainelNotificacoesViewModel vm, Func<string, Task<ImageSource?>> icone)
    {
        _icone = icone;
        // Assina antes de a lista se ligar ao ViewModel: o foco é lido com a lista velha ainda na tela.
        vm.PropertyChanged += AoMudar;
        PreviewKeyDown += (_, _) => _porTeclado = true;
        PreviewMouseDown += (_, _) => _porTeclado = false;
        InitializeComponent();
        DataContext = vm;
    }

    private async void Icone_Carregou(object sender, RoutedEventArgs e)
    {
        if (sender is not PratoIcone { DataContext: GrupoPainelNotificacao grupo } prato) return;
        ImageSource? icone = null;
        try { icone = await _icone(grupo.AppId); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { LogBarra.Erro("PainelNotificacoes.Icone", ex); }
        prato.Mostrar(icone, RegrasNotificacoes.Inicial(grupo.NomeApp) ?? "?");
    }

    /// A lista se refaz a cada leitura. Quem está no teclado volta para o mesmo botão ou, se ele sumiu (foi limpo), para o
    /// do mesmo tipo que ficou no lugar ou para o × mais perto, nunca para "abrir o app" (outro Enter abriria). Com o
    /// mouse, não: o × da linha vizinha ficaria aceso.
    private void AoMudar(object? s, PropertyChangedEventArgs e)
    {
        if (!_porTeclado || !IsKeyboardFocusWithin || s is not PainelNotificacoesViewModel vm) return;
        if (e.PropertyName == nameof(PainelNotificacoesViewModel.TemAvisos) && !vm.TemAvisos)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Central.Focus()); // limpou o último: só sobra o pé
            return;
        }
        if (e.PropertyName != nameof(PainelNotificacoesViewModel.Grupos) || !vm.TemAvisos
            || !Lista.IsKeyboardFocusWithin || Keyboard.FocusedElement is not Button atual) return;
        var (nome, chave) = (atual.Name, Chave(atual));
        var antes = Botoes(Lista).TakeWhile(b => b != atual).ToList();
        int iguaisAntes = antes.Count(b => b.Name == nome), fecharAntes = antes.Count(b => b.Name == "Fechar");
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var botoes = Botoes(Lista).ToList();
            var alvo = botoes.FirstOrDefault(b => Chave(b) == chave) ?? (nome == "Abrir" ? null : Vizinho(botoes, nome, iguaisAntes))
                ?? Vizinho(botoes, "Fechar", fecharAntes);
            alvo?.Focus();
        });
    }

    private static Button? Vizinho(List<Button> botoes, string nome, int posicao)
    {
        var iguais = botoes.Where(b => b.Name == nome).ToList();
        return iguais.Count == 0 ? null : iguais[Math.Min(posicao, iguais.Count - 1)];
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
