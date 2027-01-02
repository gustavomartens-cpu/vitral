using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

public partial class PainelVolume : UserControl
{
    private readonly DispatcherTimer _nivel = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };

    public PainelVolume()
    {
        InitializeComponent();
        _nivel.Tick += (_, _) => (DataContext as PainelVolumeViewModel)?.LerNivel();
        IsVisibleChanged += (_, _) => _nivel.IsEnabled = IsVisible && Tema.Movimento.Ligado; // só com o painel aberto
    }

    private void Dispositivos_MouseEnter(object sender, MouseEventArgs e) => Segurar(true);
    private void Dispositivos_MouseLeave(object sender, MouseEventArgs e) => Segurar(false);

    private void Segurar(bool segurar)
    {
        if (DataContext is PainelVolumeViewModel vm) vm.SegurarEntradas = segurar;
    }
}
