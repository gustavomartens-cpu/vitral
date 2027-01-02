using System.Windows.Controls;
using System.Windows.Input;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

public partial class PainelVolume : UserControl
{
    public PainelVolume() => InitializeComponent();

    private void Dispositivos_MouseEnter(object sender, MouseEventArgs e) => Segurar(true);
    private void Dispositivos_MouseLeave(object sender, MouseEventArgs e) => Segurar(false);

    private void Segurar(bool segurar)
    {
        if (DataContext is PainelVolumeViewModel vm) vm.SegurarEntradas = segurar;
    }
}
