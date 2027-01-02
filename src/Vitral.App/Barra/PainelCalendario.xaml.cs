using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

public partial class PainelCalendario : UserControl
{
    private readonly DispatcherTimer _tique = new() { Interval = TimeSpan.FromSeconds(15) };

    public PainelCalendario()
    {
        InitializeComponent();
        _tique.Tick += (_, _) => (DataContext as CalendarioViewModel)?.Tique(); // o "em 40 min" anda
        IsVisibleChanged += (_, _) => _tique.IsEnabled = IsVisible;
    }

    /// O compromisso abre no Google Agenda ou no Outlook, no navegador.
    private void Compromisso_Clique(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ItemCompromisso { LinkEvento: { } link }) Abrir(link);
    }

    /// "Entrar": o link da reunião (Meet, Teams, Zoom).
    private void Entrar_Clique(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ItemCompromisso { LinkReuniao: { } link }) Abrir(link);
    }

    internal static void Abrir(Uri link)
    {
        // O link vem do convite, de terceiros: o Windows só abre endereço da web (nada de file:, UNC, ms-msdt:...).
        if (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp) return;
        try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { LogBarra.Erro("Abrir link", e); }
    }
}
