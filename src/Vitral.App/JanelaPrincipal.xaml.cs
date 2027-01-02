using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vitral.Core.Atualizacao;
using Vitral.Core.Configuracao;
using Vitral.Ui;

namespace Vitral.App;

public partial class JanelaPrincipal : Window
{
    private readonly Inicializacao _inicializacao;
    private readonly ServicoAtualizacao _atualizacao;
    private readonly string _versao;

    public JanelaPrincipal(PrincipalViewModel vm, Inicializacao inicializacao, ServicoAtualizacao atualizacao, string versao)
    {
        InitializeComponent();
        Vidro.Aplicar(this);
        DataContext = vm;
        // A mensagem só conta os 6 s com a janela à vista: escondida ou minimizada, ninguém está lendo.
        void Visivel() => vm.JanelaVisivel = IsVisible && WindowState != WindowState.Minimized;
        Visivel();
        IsVisibleChanged += (_, _) => Visivel();
        StateChanged += (_, _) => Visivel();
        Activated += (_, _) => vm.RelerLista(); // um perfil restaurado da Lixeira volta à lista
        _inicializacao = inicializacao;
        _atualizacao = atualizacao;
        _versao = versao;
#if DEBUG
        // F9 simula o aviso de versão pronta no notch (sem a fonte real, reiniciar não faz nada).
        KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.F9) ((App)Application.Current).AvisarAtualizacao("9.9.9"); };
#endif
    }

    /// A agenda, para a janela de Configurações (avisos e contas).
    internal Agenda.ServicoAgendaApp? Agenda { get; set; }

    /// A engrenagem da barra lateral (spec da interface §3.5).
    private void Configuracoes_Click(object sender, RoutedEventArgs e) =>
        JanelaSolta.Mostrar(this, () => new JanelaConfiguracoes(_inicializacao, _atualizacao, _versao, Agenda));

    /// O "⋯" ao lado de "PERFIS": abre o menu com Importar, Exportar, Desfazer e Voltar ao original.
    private void MaisPerfis_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } botao) return;
        menu.PlacementTarget = botao;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.DataContext = DataContext;
        menu.IsOpen = true;
    }

    /// Trocar de perfil com alteração pendente e escolher Cancelar volta o perfil no editor, mas a lista, no meio da
    /// própria troca, não acompanha a volta: depois que tudo assenta, ela é posta de novo no perfil do editor.
    private void ListaPerfis_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            // Compara pelo item destacado: o SelectedValue já volta, mas o destaque fica no perfil clicado.
            if (DataContext is not PrincipalViewModel vm
                || string.Equals((ListaPerfis.SelectedItem as ItemPerfil)?.Nome, vm.Selecionado, StringComparison.OrdinalIgnoreCase)) return;
            ListaPerfis.SelectedItem = vm.ItensPerfis.FirstOrDefault(i => string.Equals(i.Nome, vm.Selecionado, StringComparison.OrdinalIgnoreCase));
        }, System.Windows.Threading.DispatcherPriority.ContextIdle);

    // ---- excluir e renomear perfil, e sair da galeria pela lista (specs de 01/01/2027) ----

    private PrincipalViewModel Vm => (PrincipalViewModel)DataContext;

    private ListBoxItem? LinhaDe(object origem) =>
        origem is DependencyObject d ? ItemsControl.ContainerFromElement(ListaPerfis, d) as ListBoxItem : null;

    private static string? NomeDe(ListBoxItem? linha) => (linha?.DataContext as ItemPerfil)?.Nome;

    private void ListaPerfis_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (LinhaDe(e.OriginalSource) is not { } linha) return;
        if (e.Key == Key.Delete) Vm.ExcluirPerfilCommand.Execute(NomeDe(linha));
        else if (e.Key == Key.F2) Vm.RenomearPerfilCommand.Execute(NomeDe(linha));
        else if (e.Key is Key.Enter or Key.Space && Vm.GaleriaAberta) Vm.FecharGaleriaCommand.Execute(null);
        else return;
        e.Handled = true;
    }

    /// Clicar no perfil que já estava aberto não troca a seleção: a galeria sai por aqui.
    private void ListaPerfis_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (LinhaDe(e.OriginalSource) is not null) Vm.FecharGaleriaCommand.Execute(null);
    }

    /// O botão direito age no perfil clicado sem abri-lo: trocar perguntaria pela edição aberta.
    private void ListaPerfis_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = LinhaDe(e.OriginalSource) is not null;

    private void ListaPerfis_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        string? nome = NomeDe(LinhaDe(e.OriginalSource));
        if (nome is null) { e.Handled = true; return; } // fora de uma linha
        foreach (MenuItem item in ListaPerfis.ContextMenu.Items) item.CommandParameter = nome;
    }

    private void RenomearPerfil_Click(object sender, RoutedEventArgs e) => Vm.RenomearPerfilCommand.Execute(((MenuItem)sender).CommandParameter);

    private void ExcluirPerfil_Click(object sender, RoutedEventArgs e) => Vm.ExcluirPerfilCommand.Execute(((MenuItem)sender).CommandParameter);

    /// O foco entra no visual escolhido ao abrir e volta para a lista de perfis ao sair.
    private void PainelGaleria_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            var lista = PainelGaleria.IsVisible ? ListaVisuais : ListaPerfis;
            if (lista.ItemContainerGenerator.ContainerFromItem(lista.SelectedItem) is ListBoxItem linha) linha.Focus();
        }, System.Windows.Threading.DispatcherPriority.Input);

    /// Aba Aparência: a transparência volta a "do tema" (o deslizante não tem como mostrar nulo).
    private void TransparenciaDoTema_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is EditorAjustesAparencia campos) campos.Transparencia = null;
    }

    /// O aviso some junto com o botão: o foco volta ao deslizante, logo antes dele, em vez de recomeçar no alto da janela.
    private void UsarSemFundo_Click(object sender, RoutedEventArgs e) =>
        ((UIElement)sender).MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Previous));

    /// Fechar a janela só esconde: o Vitral continua na bandeja. "Sair" fica no menu da bandeja.
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        foreach (var aberta in OwnedWindows.Cast<Window>().ToList()) aberta.Close(); // Configurações não fica sozinha na tela
        Hide();
    }
}
