using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Vitral.Core.Arquivos;
using Vitral.Core.Atualizacao;
using Vitral.Core.Configuracao;
using Vitral.Ui;

namespace Vitral.App;

/// As configurações do Vitral que são do computador (spec da interface §3.5): início com o Windows, avisos do Claude e
/// da agenda no notch, versão e atualização. Saíram da barra lateral da janela principal, com o mesmo comportamento.
public partial class JanelaConfiguracoes : Window
{
    private readonly Inicializacao _inicializacao;
    private readonly Claude.ServicoGanchosClaude _ganchos = new();
    private readonly ServicoAtualizacao _atualizacao;
    private readonly Agenda.ServicoAgendaApp? _agenda;
    private bool _carregando = true;

    internal JanelaConfiguracoes(Inicializacao inicializacao, ServicoAtualizacao atualizacao, string versao, Agenda.ServicoAgendaApp? agenda)
    {
        InitializeComponent();
        Vidro.Aplicar(this);
        _inicializacao = inicializacao;
        _atualizacao = atualizacao;
        _agenda = agenda;
        IniciarComWindows.IsChecked = inicializacao.Ativa();
        AvisosClaude.IsChecked = _ganchos.EstaLigado();
        MostrarGuardados();
        TextoVersao.Text = $"Vitral {versao}";
        TextoBuild.Text = $"Windows {Environment.OSVersion.Version}";
        _atualizacao.Mudou += MostrarAtualizacao;
        Closed += (_, _) => _atualizacao.Mudou -= MostrarAtualizacao;
        MostrarAtualizacao();
        _carregando = false;
    }

    /// A linha de estado da atualização, com "reiniciar" (versão pronta) ou "Procurar agora" clicáveis.
    private void MostrarAtualizacao()
    {
        var linha = LinhaAtualizacao.Inlines;
        linha.Clear();
        switch (_atualizacao.Estado)
        {
            case EstadoAtualizacao.Pronta:
                linha.Add(new Run($"Versão {_atualizacao.Versao} pronta — "));
                linha.Add(Link("reiniciar", _atualizacao.Reiniciar));
                break;
            case EstadoAtualizacao.Desligada or EstadoAtualizacao.Procurando or EstadoAtualizacao.Baixando:
                linha.Add(new Run(TextoAtualizacao.Para(_atualizacao.Estado, _atualizacao.Versao)));
                break;
            default:
                linha.Add(new Run(TextoAtualizacao.Para(_atualizacao.Estado, _atualizacao.Versao) + " · "));
                linha.Add(Link("Procurar agora", () => _ = _atualizacao.ProcurarAgoraAsync()));
                break;
        }
    }

    private static Hyperlink Link(string texto, Action acao)
    {
        var link = new Hyperlink(new Run(texto)) { Foreground = (Brush)Application.Current.Resources["Ambar"], TextDecorations = null, Cursor = System.Windows.Input.Cursors.Hand };
        link.Click += (_, _) => acao();
        return link;
    }

    private void IniciarComWindows_Mudou(object sender, RoutedEventArgs e)
    {
        if (_carregando) return;
        try
        {
            if (IniciarComWindows.IsChecked == true) _inicializacao.Ativar(Environment.ProcessPath!);
            else _inicializacao.Desativar();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show($"Não foi possível mudar o início com o Windows: {ex.Message}", "Vitral");
            _carregando = true;
            IniciarComWindows.IsChecked = _inicializacao.Ativa();
            _carregando = false;
        }
    }

    /// Liga ou desliga os ganchos do Claude Code; em falha, a chave volta ao que está no arquivo.
    private void AvisosClaude_Mudou(object sender, RoutedEventArgs e)
    {
        if (_carregando) return;
        try
        {
            if (AvisosClaude.IsChecked == true) _ganchos.Ligar(Environment.ProcessPath!);
            else _ganchos.Desligar();
        }
        catch (FormatException)
        {
            MessageBox.Show("O settings.json do Claude está com defeito; corrija-o antes.", "Vitral");
            VoltarAvisosClaude();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show($"Não foi possível alterar os avisos do Claude: {ex.Message}", "Vitral");
            VoltarAvisosClaude();
        }
    }

    private void VoltarAvisosClaude()
    {
        _carregando = true;
        AvisosClaude.IsChecked = _ganchos.EstaLigado();
        _carregando = false;
    }

    private void AgendaNoNotch_Mudou(object sender, RoutedEventArgs e)
    {
        if (_carregando || _agenda is null) return;
        MudarOuVoltar(() => _agenda.DefinirAvisar(AgendaNoNotch.IsChecked == true));
    }

    private void LetraNoNotch_Mudou(object sender, RoutedEventArgs e)
    {
        if (!_carregando) MudarOuVoltar(() => Barra.LetraDoApp.Servico.Ligada = LetraNoNotch.IsChecked == true);
    }

    /// Recusada (o arquivo está em uso por outro programa), a chave volta ao que está guardado.
    private void MudarOuVoltar(Action mudar)
    {
        try { mudar(); }
        catch (ArquivoIndisponivelException ex)
        {
            MessageBox.Show(this, ex.Message, "Vitral");
            MostrarGuardados();
        }
    }

    /// As chaves da agenda e da letra como estão guardadas; sem conseguir ler, no meio e sem clique.
    private void MostrarGuardados()
    {
        bool antes = _carregando;
        _carregando = true;
        bool? avisar = _agenda is null ? false : _agenda.Avisar, letra = Barra.LetraDoApp.Servico.Escolha;
        (AgendaNoNotch.IsChecked, AgendaNoNotch.IsEnabled) = (avisar, _agenda is not null && avisar is not null);
        (LetraNoNotch.IsChecked, LetraNoNotch.IsEnabled) = (letra, letra is not null);
        SemLeitura.Visibility = avisar is null || letra is null ? Visibility.Visible : Visibility.Collapsed;
        _carregando = antes;
    }

    private void ContasAgenda_Click(object sender, RoutedEventArgs e)
    {
        if (_agenda is null) return;
        JanelaSolta.Mostrar(this, () => new Agenda.JanelaContas(_agenda));
    }
}
