using System.Windows;
using System.Windows.Automation;

namespace Vitral.App;

/// A pergunta de excluir um perfil: o MessageBox do Windows não deixa dar nome ao botão.
public partial class JanelaExcluir : Window
{
    public JanelaExcluir(string titulo, string texto)
    {
        InitializeComponent();
        Vidro.Aplicar(this);
        (Titulo.Text, Detalhe.Text) = (titulo, texto);
        // O leitor de tela lê a pergunta inteira ao entrar no Cancelar.
        AutomationProperties.SetHelpText(BotaoCancelar, $"{titulo} {texto}");
        Loaded += (_, _) => BotaoCancelar.Focus();
    }

    private void Excluir_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
