using System.ComponentModel;
using System.Windows;
using Vitral.App.Barra;
using Vitral.Core.Aplicacao;
using Vitral.Core.Barra;
using Vitral.Core.Configuracao;
using Vitral.Core.Nativo;
using Vitral.Core.Perfis;
using Vitral.Core.Retratos;
using Vitral.Core.Servicos;
using Vitral.Core.Windows;
using Vitral.Ui;

namespace Vitral.App;

/// Ponto de montagem: liga o núcleo ao Windows real e abre a janela.
public partial class App : Application
{
    private JanelaPrincipal? _janela;
    private JanelaContagem? _janelaContagem;

    internal PrincipalViewModel Principal { get; private set; } = null!;
    internal ServicoVitral Servico { get; private set; } = null!;
    internal Inicializacao Inicializacao { get; private set; } = null!;

    private InstanciaUnica? _instancia;
    private NotificadorEmSegundoPlano? _notificador;
    private Bandeja? _bandeja;
    private ControleBarra? _barra;
    private Agenda.ServicoAgendaApp? _agenda; // spec da agenda
    private Vitral.App.Notificacoes.WindowsQuieto? _quieto;

    /// As notificações dos outros apps (spec das notificações).
    internal Vitral.App.Notificacoes.ServicoNotificacoes? ServicoDeNotificacoes { get; private set; }
    private BarraDeTarefas.ObservadorIcones? _observadorIcones;
    private EstadoBarra? _estadoBarra;
    private EstadoDoca? _estadoDoca;
    private Doca.ControleDoca? _doca;
    private Doca.BarraDoWindows? _barraWindows;
    private Doca.FonteBandeja? _bandejaApps;
    private Claude.CanalAvisos? _canalAvisos;
    private System.Windows.Threading.DispatcherTimer? _relogioAtualizacao;

    internal Vitral.Core.Atualizacao.ServicoAtualizacao Atualizador { get; private set; } = null!;
    internal string VersaoAtual { get; private set; } = "?";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += AoErroNaoTratado;
        Tema.TemaSemReentrada.Ligar(); // antes de qualquer janela: troca de tema sem "Referência cíclica"
        // Criada já: na hora do aperto pode faltar memória para uma thread nova.
        new Thread(VigiarReabertura) { IsBackground = true, Name = "Vitral.Reabrir" }.Start();

        // Reaberto porque o desenho morreu: o anterior precisa sair antes (a instância única ainda é dele).
        bool reaberto = RegrasReabertura.Anterior(e.Args) is not null;
        if (RegrasReabertura.Anterior(e.Args) is { } anterior) EsperarSair(anterior);

        // Identidade de pacote para ler as notificações: registrada agora, só vale num processo novo.
        if (Vitral.App.Notificacoes.PacoteVitral.RegistrarEReabrir(e.Args)) { Shutdown(); return; }
        Barra.LogBarra.Info($"Identidade de pacote: {(Vitral.App.Notificacoes.PacoteVitral.TemIdentidade ? "sim" : "não")}");

        bool peloWindows = e.Args.Contains(Vitral.Core.Configuracao.Inicializacao.Argumento);
        // Aberto pelo login com o Vitral já aberto (à mão, antes): sai quieto, sem jogar a janela na tela.
        _instancia = new InstanciaUnica(() => Dispatcher.BeginInvoke(MostrarJanela), pedirParaMostrar: !peloWindows && !reaberto);
        if (!_instancia.EhPrimeira)
        {
            Barra.LogBarra.Info($"Já havia um Vitral aberto: saindo (processo {Environment.ProcessId})");
            Shutdown(); // a outra instância mostra a janela, se foi pedido
            return;
        }

        // Uma abertura sem a linha do fim do mesmo processo quer dizer que ele foi morto por fora.
        Barra.LogBarra.Info($"Vitral aberto (processo {Environment.ProcessId}{(RegrasReabertura.Anterior(e.Args) is { } velho ? $", no lugar do {velho}" : "")})");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Barra.LogBarra.Info($"Fim do processo {Environment.ProcessId}");

        var registro = new RegistroWindows();
        var config = new ServicoConfig(System.IO.Path.Combine(Pastas.Raiz, "config.json"), Barra.LogBarra.Erro);
        _notificador = new NotificadorEmSegundoPlano(new NotificadorWindows()); // ver comentário da classe
        _bandejaApps = new Doca.FonteBandeja(Dispatcher);
        _barra = new ControleBarra(m => _bandeja?.Avisar("Vitral", m), _bandejaApps);
        _agenda = new Agenda.ServicoAgendaApp(config);
        _barra.Agenda = _agenda;
        _barra.Controles = new Controles.FonteControlesWindows(config); // spec dos controles
        _agenda.Lembrar += a => _barra?.Lembrar(a);
        _agenda.Sumiu += id => _barra?.SumiuDaAgenda(id);
        _estadoBarra = new EstadoBarra(_barra, config, registro, _notificador); // também cuida do relógio de baixo
        var estadoIcones = new EstadoIcones(config);
        _barraWindows = new Doca.BarraDoWindows(registro, _notificador);
        _doca = new Doca.ControleDoca(_barraWindows, _bandejaApps, m => _bandeja?.Avisar("Vitral", m));
        _estadoDoca = new EstadoDoca(_doca, _barraWindows, config);
        var estadoAparencia = new Core.Aparencia.EstadoAparencia(Tema.ServicoAparencia.Instancia, config); // spec da aparência §5
        var estadoFormas = new Core.Formas.EstadoFormas(Tema.ServicoFormas.Instancia, config); // spec das formas §5.1
        ServicoDoIniciar = new Vitral.App.Iniciar.ServicoIniciar(registro, _notificador); // spec do Iniciar §4.2
        var estadoIniciar = new Core.Iniciar.EstadoIniciar(ServicoDoIniciar, config);
        // Notificações no notch (spec das notificações): o balão do Windows calado de uma vez anterior (uma queda) volta
        // agora; o serviço cala de novo quando estiver lendo.
        _quieto = new Vitral.App.Notificacoes.WindowsQuieto(config);
        _quieto.Devolver();
        ServicoDeNotificacoes = new Vitral.App.Notificacoes.ServicoNotificacoes(Dispatcher, _quieto);
        ServicoDeNotificacoes.Novas += novas => Barra.LogBarra.Info($"Notificações novas: {novas.Count}");
        ServicoDeNotificacoes.NotchNaTela = () => _barra?.TemNotch == true;
        _barra.Notificacoes = ServicoDeNotificacoes; // o sino, os avisos e o painel do notch
        // Travamento fatal com a doca ligada: a barra do Windows volta antes de o processo sumir.
        // Na thread da interface também devolve os ícones da bandeja (a janela da ManagedShell morre com o processo).
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception fatal) Barra.LogBarra.Erro("Erro fatal", fatal);
            _quieto?.Encerrar();
            _barraWindows?.Mostrar();
            if (Dispatcher.CheckAccess())
                try { _bandejaApps?.Desligar(); } catch (Exception) { /* processo caindo: melhor esforço */ }
        };
        // Sair da conta ou desligar o Windows: mesma limpeza do Sair (barra do Windows e ocultar automático de volta).
        SessionEnding += (_, e) => Sair($"pedido do Windows ({e.ReasonSessionEnding})");
        // Papel de parede (spec de 29/12/2026)
        var perfis = new RepositorioPerfis(Pastas.Perfis);
        var papelWindows = new Papel.PapelWindows();
        var papel = new Core.Papel.ServicoPapel(papelWindows, new Papel.WallpaperEngine(), config,
            System.IO.Path.Combine(Pastas.Retratos, "imagens"), perfis.CaminhoDaImagem);
        Tema.ServicoAparencia.Instancia.PapelNaTela = () =>
            papelWindows.Monitores().FirstOrDefault(m => m.Principal) is { } m ? papelWindows.Ler().Imagens.GetValueOrDefault(m.Id) : null;
        var retratos = new ServicoRetratos(registro, Pastas.Retratos, _estadoBarra.Atual, estadoIcones.Atual, _estadoDoca.Atual, estadoAparencia.Atual, estadoFormas.Atual,
            estadoIniciar.AtualPerfil, papel);
        Servico = new ServicoVitral(new Aplicador(registro, retratos, _notificador, _estadoBarra, estadoIcones, _estadoDoca, estadoAparencia, estadoFormas, estadoIniciar, papel), retratos, perfis, config);
        Inicializacao = new Inicializacao(registro, new TarefaDeLoginWindows());
        // Quem ligou pelo Run passa para a tarefa (abre logo no login); o schtasks fica fora da abertura.
        _ = Task.Run(() =>
        {
            try { Inicializacao.Migrar(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Barra.LogBarra.Erro("Inicializacao.Migrar", ex); }
        });

        Servico.TerminarRenomeacao(papel.EmUso); // uma troca de nome interrompida: o login precisa achar o perfil
        var estado = Servico.AoIniciar(peloWindows);
        AcompanharPapel(papel, peloWindows);
        estadoAparencia.AoIniciar(); // antes das janelas: elas já nascem com a aparência e as formas guardadas
        estadoFormas.AoIniciar();
        estadoIniciar.AoIniciar(); // depois da aparência: as cores do Iniciar vêm da doca
        _estadoBarra.Mostrar(); // volta como estava (no login, o perfil ativo acabou de ser reaplicado)
        _estadoDoca.AoIniciar(); // liga a doca se estava ligada; senão garante a barra do Windows
        _ = ServicoDeNotificacoes.Iniciar(); // pede a permissão na primeira vez
        _ = _agenda.AtualizarAgora(); // a primeira leitura da agenda (depois, a cada 5 min)
        // Avisos do Claude Code (spec do notch vivo §4.4); ganchos de uma versão anterior ganham o tempo novo das perguntas
        new Claude.ServicoGanchosClaude().AtualizarSeLigado();
        _canalAvisos = new Claude.CanalAvisos(Dispatcher, a => _barra?.Avisar(a),
            p => _barra?.Pedir(p) ?? Task.FromResult<Core.Claude.RespostaPedido?>(null),
            r => _barra?.Responder(r) ?? Task.FromResult<string?>(null), id => _barra?.Desistir(id));
        // Atualização automática pelas releases do GitHub (spec da atualização §5): confere 1 min depois de abrir e a
        // cada 6 h; a versão baixada é avisada no notch e entra com o clique (ou na próxima vez que o Vitral abrir).
        var fonte = new Atualizacao.FonteVelopack(Vitral.Core.Atualizacao.TokenEmbutido.Ler(typeof(App).Assembly), LimparParaSair);
        VersaoAtual = fonte.VersaoAtual;
        Atualizador = new Vitral.Core.Atualizacao.ServicoAtualizacao(fonte, () => DateTime.Now);
        Atualizador.Pronta += AvisarAtualizacao;
        Atualizador.PodeReiniciar = PodeFechar; // pelo notch e pela linha de Configurações
        _barra.Reiniciar = Atualizador.Reiniciar;
        _relogioAtualizacao = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _relogioAtualizacao.Tick += async (_, _) =>
        {
            await Atualizador.TiqueAsync();
            // Mantém ligada a acessibilidade do app do Claude: o gancho lê por ela que conversa está à vista, e o
            // Chromium só monta essa leitura depois que alguém pergunta.
            Claude.JanelasDoClaude.Aquecer();
        };
        _relogioAtualizacao.Start();
        // Depois de AoIniciar: um teste que ficou aberto já voltou, e o observador começa com a lista certa.
        _observadorIcones = new BarraDeTarefas.ObservadorIcones(registro, estadoIcones, _notificador);
        // Monitores, resolução ou escala mudaram, ou o PC voltou da suspensão: reposiciona e relê a barra.
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => { _barra.Reajustar(); _doca.Reajustar(); });
        Microsoft.Win32.SystemEvents.PowerModeChanged += (_, p) =>
        {
            if (p.Mode == Microsoft.Win32.PowerModes.Resume) Dispatcher.BeginInvoke(() => { _barra.Reajustar(); _doca.Reajustar(); });
        };

        Principal = new PrincipalViewModel(Servico, perfis, new DialogosWpf(), new RelogioWpf(), () => Icones.Programas(registro));
        Principal.EditorAparencia.LerWindows = () => Tema.ServicoAparencia.Instancia.VisualDoWindows;
        Principal.EditorAparencia.LerCores = Tema.ServicoAparencia.Instancia.CoresDe;
        Tema.ServicoAparencia.Instancia.PapelDeParedeMudou += Principal.EditorAparencia.Recalcular;
        Principal.EditorPapel.LerMonitores = papelWindows.Monitores;
        Principal.EditorPapel.LerTela = papelWindows.Ler;
        Principal.EditorPapel.LerMotorAberto = () => Papel.WallpaperEngine.Aberto;
        Principal.EditorPapel.AtualizarMonitores();
        Principal.PapeisEmUso = papel.EmUso;
        Principal.MandarParaLixeira = Lixeira.Enviar;
        Principal.LimparSobras(); // imagens de perfis excluídos que já saíram da tela
        Principal.AbrirPapelDoWindows = () => System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("ms-settings:personalization-background") { UseShellExecute = true })?.Dispose();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(Principal.EditorPapel.AtualizarMonitores);
        Principal.CantosEmVigor = () => Tema.ServicoAparencia.Instancia.Valores(Tema.ParteAparencia.Notch).Cantos;
        // O Windows mudou (modo, destaque) ou outro perfil foi aplicado: a prévia da aba Aparência acompanha.
        Tema.ServicoAparencia.Instancia.Mudou += Principal.EditorAparencia.Recalcular;
        // O Iniciar: a linha de estado acompanha o serviço, e o botão da reserva liga a opção nativa.
        Principal.EditorIniciar.Estado = ServicoDoIniciar.Estado;
        ServicoDoIniciar.EstadoMudou += m => Principal.EditorIniciar.Estado = m;
        Principal.EditorIniciar.PediuDestaqueDoWindows += ServicoDoIniciar.UsarDestaqueDoWindows;
        Principal.EditorFormas.Atuais = estadoFormas.Atual; // "Não mexer" mantém o que está: a prévia mostra isso
        Tema.ServicoFormas.Instancia.Mudou += Principal.EditorFormas.Recalcular;
        Principal.EditorFormas.Recalcular();
        Principal.PropertyChanged += AoMudarPrincipal;
        if (estado.TesteCancelado) Principal.Mensagem = "Um teste ficou aberto da última vez; o visual voltou ao anterior.";
        if (estado.Aviso is not null) Principal.Mensagem = estado.Aviso;

        _bandeja = new Bandeja(this);
        if (_bandejaApps is not null) _bandeja.ManterNoPainel(_bandejaApps);
        if (_barra is not null) _barra.MenuDoVitral = painel => _bandeja?.AbrirNoCursor(painel); // clique direito no ícone do Vitral no painel da setinha
        if (reaberto) _bandeja.Avisar("Vitral", "O desenho na tela parou, e o Vitral se reabriu sozinho.");
        else if (!peloWindows) MostrarJanela();
        else if (estado.Aviso is not null || estado.TesteCancelado) _bandeja.Avisar("Vitral", Principal.Mensagem ?? "");
    }

    private System.Windows.Threading.DispatcherTimer? _relogioDoPapel, _relogioDosMonitores;
    private Papel.ObservadorPapel? _observadorPapel;

    /// O monitor ligado depois recebe a imagem dele. E, no login, o Wallpaper Engine abre depois do Vitral e cobre o papel
    /// do perfil: por 3 minutos, o Vitral confere; depois disso, quem o reabrir à mão fica com ele.
    private void AcompanharPapel(Core.Papel.ServicoPapel papel, bool peloWindows)
    {
        _observadorPapel = new Papel.ObservadorPapel(() => Dispatcher.BeginInvoke(Tema.ServicoAparencia.Instancia.PapelMudou));
        _observadorPapel.Iniciar();
        papel.MonitoresMudaram(); // guarda quais estão ligados agora
        _relogioDosMonitores = new() { Interval = TimeSpan.FromSeconds(2) }; // o aviso vem várias vezes, antes de o Windows assentar
        _relogioDosMonitores.Tick += (_, _) => { _relogioDosMonitores.Stop(); papel.MonitoresMudaram(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) =>
            Dispatcher.BeginInvoke(() => { _relogioDosMonitores.Stop(); _relogioDosMonitores.Start(); });
        if (!peloWindows) return;
        var ate = DateTime.UtcNow.AddMinutes(3);
        _relogioDoPapel = new() { Interval = TimeSpan.FromSeconds(3) };
        _relogioDoPapel.Tick += (_, _) =>
        {
            papel.Conferir();
            Tema.ServicoAparencia.Instancia.ConferirCores();
            if (DateTime.UtcNow > ate) _relogioDoPapel.Stop();
        };
        _relogioDoPapel.Start();
    }

    /// Antes de sair ou reiniciar para atualizar: com edição pendente, a janela aparece primeiro, para a pergunta de
    /// salvar abrir presa a ela (e não perdida atrás das outras) e mostrar o que está pendente.
    internal bool PodeFechar()
    {
        if (Principal.TemAlteracoes) MostrarJanela();
        return Principal.PodeSair();
    }

    internal void MostrarJanela()
    {
        _janela ??= new JanelaPrincipal(Principal, Inicializacao, Atualizador, VersaoAtual) { Agenda = _agenda };
        Principal.EditorPapel.AtualizarMonitores(); // o Wallpaper Engine pode ter sido aberto ou fechado
        _janela.Show();
        if (_janela.WindowState == WindowState.Minimized) _janela.WindowState = WindowState.Normal;
        _janela.Activate();
    }

    /// Versão nova baixada: aviso no notch (sem a barra do topo, fica só a linha de estado na janela).
    internal void AvisarAtualizacao(string versao) =>
        _barra?.Avisar(new Vitral.Core.Claude.AvisoClaude(Vitral.Core.Claude.TipoAviso.Atualizacao, "Vitral", $"{versao} pronto"));

    /// O Iniciar com o visual da doca (spec do Iniciar §4.2).
    internal Vitral.App.Iniciar.ServicoIniciar? ServicoDoIniciar { get; private set; }

    /// <param name="motivo">Quem pediu a saída; vai para o log.</param>
    internal void Sair(string motivo)
    {
        Barra.LogBarra.Info($"Saindo: {motivo}");
        LimparParaSair();
        Shutdown();
    }

    /// Tudo o que o Sair desfaz antes de fechar (também usado antes de reiniciar para atualizar).
    private void LimparParaSair()
    {
        // O balão do Windows volta primeiro, e nada mais o cala: um passo que falhe depois não pode deixá-lo calado.
        Passo("Notificacoes", () => ServicoDeNotificacoes?.Dispose());
        Passo("Quieto", () => _quieto?.Encerrar());
        Passo("Papel", () => { _relogioDoPapel?.Stop(); _relogioDosMonitores?.Stop(); _observadorPapel?.Dispose(); });
        Passo("Atualizacao", () => _relogioAtualizacao?.Stop());
        // Sair no meio de um teste volta ao anterior, como se a contagem tivesse acabado.
        Passo("Contagem", () => Principal.Contagem?.VoltarCommand.Execute(null));
        Passo("JanelaContagem", () => _janelaContagem?.Close());
        Passo("Barra", () => _barra?.Fechar());
        Passo("EstadoBarra", () => _estadoBarra?.Encerrar()); // sem a barra do topo, o relógio de baixo volta
        Passo("EstadoDoca", () => _estadoDoca?.Encerrar()); // sem a doca, a barra do Windows volta
        Passo("BarraWindows", () => _barraWindows?.Dispose());
        Passo("CanalAvisos", () => _canalAvisos?.Dispose());
        Passo("BandejaApps", () => _bandejaApps?.Dispose()); // devolve os ícones ao Windows
        Passo("Iniciar", () => ServicoDoIniciar?.Dispose()); // o Iniciar volta ao do Windows quando o processo sai
        Passo("ObservadorIcones", () => _observadorIcones?.Dispose());
        Passo("Notificador", () => _notificador?.Aguardar(TimeSpan.FromSeconds(5)));
        Passo("Bandeja", () => _bandeja?.Dispose());
        Passo("Instancia", () => _instancia?.Dispose());
    }

    /// Um passo da saída: a falha de um vai para o log e não impede os seguintes de devolverem o Windows.
    private static void Passo(string nome, Action fazer)
    {
        try { fazer(); }
        catch (Exception e) { Barra.LogBarra.Erro($"Sair.{nome}", e); } // até falta de memória: os passos seguintes importam mais
    }

    private readonly FiltroErros _filtroErros = new();
    private bool _reabrindo;
    private bool _avisouAoAbrir;
    private volatile bool _podeReabrir;
    private int _lancou;
    private readonly ManualResetEventSlim _pediuReabrir = new();

    /// Rede de segurança: um erro inesperado na interface vira log e um balão discreto (um por tipo a cada hora), em vez de
    /// derrubar o app (com um teste em andamento, cair deixaria o visual de teste aplicado até a próxima abertura).
    private void AoErroNaoTratado(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Core.Arquivos.LogLimitado.Escrever(System.IO.Path.Combine(Pastas.Logs, "app-erros.log"), $"{DateTimeOffset.Now:O} {e.Exception}{Environment.NewLine}");
        }
        catch { /* sem log, o aviso abaixo ainda aparece */ }
        e.Handled = true;
        if (_reabrindo) return; // já de saída: a limpeza com o desenho morto falha de novo, e basta o log
        try
        {
            switch (_filtroErros.Decidir(e.Exception, DateTime.UtcNow))
            {
                case AcaoErro.Reabrir:
                    _reabrindo = true;
                    Dispatcher.BeginInvoke(ReabrirPorDesenho, System.Windows.Threading.DispatcherPriority.Send);
                    break;
                case AcaoErro.Avisar when _bandeja is not null:
                    _bandeja.Avisar("Vitral", e.Exception is OutOfMemoryException
                        ? "O computador ficou sem memória por um momento. O Vitral continua aberto."
                        : "Algo deu errado, mas o Vitral continua aberto. Os detalhes estão no log.");
                    break;
                case AcaoErro.Avisar when !_avisouAoAbrir:
                    _avisouAoAbrir = true;
                    // O erro foi ao abrir, antes do ícone da bandeja: sem a caixa, o Vitral pareceria não ter aberto.
                    MessageBox.Show($"O Vitral não conseguiu abrir direito: {e.Exception.Message}\n\nDetalhes em {Pastas.Logs}.", "Vitral",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    break;
            }
        }
        catch { /* sem memória nem para avisar: o log acima basta */ }
    }

    /// A thread de desenho do WPF morreu e não volta: a mesma limpeza do Sair e outro Vitral no lugar, até 3 vezes em 10
    /// minutos. Passou disso, só fecha, e a barra do Windows fica no lugar da doca.
    private void ReabrirPorDesenho()
    {
        bool pode = false;
        try
        {
            string arquivo = System.IO.Path.Combine(Pastas.Raiz, "reaberturas.txt");
            (pode, var guardar) = RegrasReabertura.Tentar(
                RegrasReabertura.Ler(System.IO.File.Exists(arquivo) ? System.IO.File.ReadAllText(arquivo) : ""), DateTime.UtcNow);
            System.IO.File.WriteAllText(arquivo, RegrasReabertura.Texto(guardar));
        }
        catch (Exception ex) { pode = false; Barra.LogBarra.Erro("Reabrir", ex); } // sem poder contar, não arrisca reabrir sem fim
        Barra.LogBarra.Info(pode ? "Saindo: o desenho morreu, e outro Vitral abre no lugar" : "Saindo: o desenho morreu de novo");
        _podeReabrir = pode;
        _pediuReabrir.Set();
        LimparParaSair();
        LancarOutro();
        Environment.Exit(0);
    }

    /// A limpeza mexe em janelas sem desenho e pode travar (ou a própria saída): 15 s depois do pedido, se o processo
    /// ainda estiver aqui, esta thread devolve o Windows, abre o outro Vitral e mata este.
    private void VigiarReabertura()
    {
        _pediuReabrir.Wait();
        Thread.Sleep(TimeSpan.FromSeconds(15));
        // Numa tarefa com prazo: o que travou a limpeza também pode travar isto.
        Passo("DevolverWindows", () => Task.Run(() =>
        {
            Passo("Quieto", () => _quieto?.Encerrar());
            Passo("EstadoDoca", () => _estadoDoca?.DevolverWindows());
            Passo("Icones", Doca.FonteBandeja.DevolverIcones);
        }).Wait(TimeSpan.FromSeconds(3)));
        LancarOutro();
        // Morto aqui, o processo não passa pelo ProcessExit: sem esta linha, o log diria que o mataram por fora.
        Barra.LogBarra.Info($"Fim do processo {Environment.ProcessId} (a limpeza travou)");
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }

    private void LancarOutro()
    {
        if (!_podeReabrir || Interlocked.Exchange(ref _lancou, 1) != 0) return;
        Passo("Reabrir", () =>
        {
            var novo = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            novo.ArgumentList.Add(RegrasReabertura.Argumento);
            novo.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            System.Diagnostics.Process.Start(novo);
        });
    }

    private static void EsperarSair(int pid)
    {
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            p.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { /* já saiu */ }
    }

    /// A contagem do "Testar" aparece numa janelinha sempre visível, no canto da tela.
    private void AoMudarPrincipal(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PrincipalViewModel.Contagem)) return;
        _janelaContagem?.Close();
        _janelaContagem = null;
        if (Principal.Contagem is { } contagem)
        {
            _janelaContagem = new JanelaContagem(contagem);
            _janelaContagem.Show();
        }
    }
}
