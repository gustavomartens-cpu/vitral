using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

public partial class PainelIcones : UserControl
{
    public PainelIcones() => InitializeComponent();

    /// Clique esquerdo, Enter ou Espaço: vai ao app dono do ícone.
    private void Icone_Clique(object sender, RoutedEventArgs e) =>
        (DataContext as PainelIconesViewModel)?.ClicarEsquerdoCommand.Execute((sender as FrameworkElement)?.DataContext as IconeBandeja);

    private void Icone_Direito(object sender, MouseButtonEventArgs e)
    {
        PedirMenu(sender);
        e.Handled = true;
    }

    /// A tecla de menu e Shift+F10 valem o clique direito.
    private void Icone_Tecla(object sender, KeyEventArgs e)
    {
        bool menu = e.RoutedEvent == KeyUpEvent ? e.Key == Key.Apps
            : e.Key == Key.System && e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift;
        if (!menu) return;
        PedirMenu(sender);
        e.Handled = true;
    }

    private void PedirMenu(object sender)
    {
        if (DataContext is not PainelIconesViewModel vm || (sender as FrameworkElement)?.DataContext is not IconeBandeja icone) return;
        (Window.GetWindow(this) as JanelaPainel)?.SegurarDuranteMenu();
        vm.ClicarDireitoCommand.Execute(icone);
    }
}
