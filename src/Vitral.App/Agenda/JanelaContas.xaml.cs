using System.Windows;
using Vitral.Core.Agenda;
using Vitral.Ui;

namespace Vitral.App.Agenda;

/// Uma conta na lista da janela.
internal sealed record LinhaConta(ContaAgenda Conta, string Email, string Provedor, string Estado, bool PrecisaEntrar, string Cor)
{
    /// Só o Google lista as agendas da conta por enquanto (a Microsoft espera o cadastro do app).
    public bool PodeEscolher => Conta.Provedor == ProvedorAgenda.Google && !PrecisaEntrar;
}

/// Ligar e remover as contas da agenda e escolher a antecedência do aviso (spec da agenda §5.3).
public partial class JanelaContas : Window
{
    private static readonly IReadOnlyList<Opcao<int>> Antecedencias = [new("5 min", 5), new("10 min", 10), new("15 min", 15)];
    private readonly ServicoAgendaApp _agenda;
    private bool _carregando;

    internal JanelaContas(ServicoAgendaApp agenda)
    {
        InitializeComponent();
        Vidro.Aplicar(this);
        _agenda = agenda;
        EntrarGoogle.IsEnabled = ServicoAgendaApp.Disponivel(ProvedorAgenda.Google);
        EntrarMicrosoft.IsEnabled = ServicoAgendaApp.Disponivel(ProvedorAgenda.Microsoft);
        if (!EntrarGoogle.IsEnabled) EntrarGoogle.ToolTip = "Falta cadastrar o app no Google (docs/agenda-cadastro.md)";
        if (!EntrarMicrosoft.IsEnabled) EntrarMicrosoft.ToolTip = "Falta cadastrar o app na Microsoft (docs/agenda-cadastro.md)";
        _carregando = true;
        Antecedencia.ItemsSource = Antecedencias;
        Antecedencia.SelectedValue = _agenda.Config.AntecedenciaMin;
        _carregando = false;
        _agenda.Agenda.Mudou += Recarregar;
        Closed += (_, _) => { _agenda.Agenda.Mudou -= Recarregar; _login?.Cancel(); };
        Recarregar();
    }

    private void Recarregar() => Dispatcher.BeginInvoke(() =>
    {
        var estados = _agenda.Agenda.Contas;
        var linhas = _agenda.Config.Contas.Select(c =>
        {
            var (estado, quando) = estados.TryGetValue(c, out var v) ? v : (EstadoConta.Ok, null);
            string texto = estado switch
            {
                EstadoConta.PrecisaEntrar => "precisa entrar de novo",
                EstadoConta.SemConexao => quando is { } q ? $"atualizado às {q.ToLocalTime():HH:mm}" : "sem conexão",
                _ => quando is null ? "lendo…" : "ok",
            };
            return new LinhaConta(c, c.Email, c.Provedor == ProvedorAgenda.Google ? "Google" : "Microsoft", texto,
                estado == EstadoConta.PrecisaEntrar, c.Cor);
        }).ToList();
        Lista.ItemsSource = linhas;
        SemContas.Visibility = linhas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    });

    private CancellationTokenSource? _login;

    private async Task Entrar(ProvedorAgenda provedor)
    {
        if (_login is not null) return;
        _login = new CancellationTokenSource();
        Travar(true);
        Mostrar("Continue no navegador que abriu…");
        try { Mostrar(await _agenda.Entrar(provedor, _login.Token)); }
        finally
        {
            _login.Dispose();
            _login = null;
            Travar(false);
            Recarregar();
        }
    }

    /// Durante o login só o Cancelar responde.
    private void Travar(bool travar)
    {
        EntrarGoogle.IsEnabled = !travar && ServicoAgendaApp.Disponivel(ProvedorAgenda.Google);
        EntrarMicrosoft.IsEnabled = !travar && ServicoAgendaApp.Disponivel(ProvedorAgenda.Microsoft);
        Lista.IsEnabled = Antecedencia.IsEnabled = !travar;
        CancelarLogin.Visibility = travar ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CancelarLogin_Click(object sender, RoutedEventArgs e) => _login?.Cancel();

    private void Mostrar(string? texto)
    {
        Mensagem.Text = texto ?? "";
        Mensagem.Visibility = string.IsNullOrEmpty(texto) ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void EntrarGoogle_Click(object sender, RoutedEventArgs e) => await Entrar(ProvedorAgenda.Google);

    private async void EntrarMicrosoft_Click(object sender, RoutedEventArgs e) => await Entrar(ProvedorAgenda.Microsoft);

    private async void EntrarDeNovo_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is LinhaConta linha) await Entrar(linha.Conta.Provedor);
    }

    private void Agendas_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not LinhaConta linha) return;
        FecharAgendas(c => c != linha.Conta);
        JanelaSolta.Mostrar(this, () => new JanelaAgendas(_agenda, linha.Conta));
    }

    private void FecharAgendas(Func<ContaAgenda, bool> quais)
    {
        foreach (var aberta in OwnedWindows.OfType<JanelaAgendas>().Where(j => quais(j.Conta)).ToList()) aberta.Close();
    }

    private async void Remover_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not LinhaConta linha) return;
        if (MessageBox.Show(this, $"Remover a conta {linha.Email}? O Vitral deixa de ler essa agenda e apaga o acesso deste computador.",
                "Contas da agenda", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        FecharAgendas(c => c == linha.Conta); // salvar depois gravaria agendas de uma conta removida
        try { await _agenda.Remover(linha.Conta); }
        catch (Core.Arquivos.ArquivoIndisponivelException erro) { Mostrar(erro.Message); }
        Recarregar();
    }

    private void Antecedencia_Mudou(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_carregando && Antecedencia.SelectedValue is int minutos)
            try { _agenda.DefinirAntecedencia(minutos); }
            catch (Core.Arquivos.ArquivoIndisponivelException erro)
            {
                Mostrar(erro.Message);
                _carregando = true;
                Antecedencia.SelectedValue = _agenda.Config.AntecedenciaMin; // recusada: volta ao que está guardado
                _carregando = false;
            }
    }
}
