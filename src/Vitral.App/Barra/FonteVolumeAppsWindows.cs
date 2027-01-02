using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Vitral.Ui.Barra;
using static Vitral.App.Barra.CoreAudio;

namespace Vitral.App.Barra;

/// O som de cada app, pelas sessões do Core Audio em todas as saídas ligadas (spec do volume por app §4 e §5).
/// Todo o COM vive numa thread MTA própria, que só existe entre Abrir e Fechar: o Windows só avisa de sessão nova a quem
/// está em MTA, e a interface nunca espera por um app. A tela recebe fotos prontas, na thread dela.
internal sealed class FonteVolumeAppsWindows(Dispatcher ui) : IFonteVolumeApps, IDisposable
{
    private const int Ativa = 1, Encerrada = 2; // AudioSessionState
    private const int EsperaPrimeiraMs = 150;

    /// Marca as mudanças feitas aqui, para o aviso delas não ser lido de novo.
    private static readonly Guid Nossa = new("6f1b1b0e-5b0c-4b57-9a53-3f2c1b7f6a11");

    private readonly IdentidadeDoSom _identidade = new();
    private Execucao? _atual;

    public IReadOnlyList<SessaoSom> Sessoes { get; private set; } = [];
    public event Action? Mudou;

    public void Abrir()
    {
        if (_atual is not null) return;
        var e = _atual = new Execucao(this);
        e.Comecar();
        // O painel se mede ao abrir: uma espera curta pela primeira foto evita que ele cresça já na tela.
        if (e.Primeira.Wait(EsperaPrimeiraMs) && _atual == e) Sessoes = e.Foto;
    }

    public void Fechar()
    {
        if (_atual is null) return;
        _atual.Terminar();
        _atual = null;
        Sessoes = [];
    }

    public void Dispose() => Fechar();

    public void Definir(string chave, int volume) => _atual?.PedirMudanca(chave, (som, c) => som.SetMasterVolume(Math.Clamp(volume, 0, 100) / 100f, ref c));

    public void DefinirMudo(string chave, bool mudo) => _atual?.PedirMudanca(chave, (som, c) => som.SetMute(mudo, ref c));

    private delegate int Mudanca(ISimpleAudioVolume som, Guid contexto);

    /// Uma abertura do painel: a própria thread, fila e registros. Fechar e reabrir logo não divide nada com a anterior.
    private sealed class Execucao(FonteVolumeAppsWindows dono) : IAudioSessionNotification, IMMNotificationClient
    {
        private readonly BlockingCollection<Action> _fila = [];
        private readonly List<IAudioSessionManager2> _gerentes = [];
        private readonly List<Sessao> _sessoes = [];
        private readonly Dictionary<string, IdentidadeDoSom.App> _apps = [];
        private IMMDeviceEnumerator? _enumerador;
        private volatile bool _ligada = true;
        private int _relerPendente;

        // Pedidos da tela: feitos por ela, e quantos a thread já atendeu. Uma foto mais velha que o último pedido
        // devolveria o controle para trás no meio do arraste, então não vale.
        private int _pedidos, _atendidos;

        public readonly ManualResetEventSlim Primeira = new();
        public volatile IReadOnlyList<SessaoSom> Foto = [];

        public void Comecar()
        {
            var thread = new Thread(Rodar) { IsBackground = true, Name = "Vitral.VolumeApps" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        /// Não espera: a thread atende os pedidos que já estavam na fila, solta tudo e acaba.
        public void Terminar()
        {
            _ligada = false;
            _fila.CompleteAdding();
        }

        private void Pedir(Action acao)
        {
            try { if (!_fila.IsAddingCompleted) _fila.Add(acao); }
            catch (InvalidOperationException) { } // fechou entre uma coisa e outra
        }

        public void PedirMudanca(string chave, Mudanca mudanca)
        {
            _pedidos++; // thread da interface
            Pedir(() =>
            {
                try
                {
                    foreach (var s in _sessoes.Where(s => s.App.Chave == chave))
                    {
                        // Uma sessão que acabou de encerrar recusa; as outras do app seguem.
                        int erro = mudanca(s.Som, Nossa);
                        if (erro < 0) LogBarra.Info($"VolumeApps: uma sessão recusou a mudança (0x{erro:X8})");
                        s.Ler();
                    }
                }
                finally
                {
                    _atendidos++; // mesmo com falha: sem isto nenhuma foto valeria mais
                    Publicar();
                }
            });
        }

        private void Rodar()
        {
            try
            {
                Fazer(() =>
                {
                    _enumerador = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                    Marshal.ThrowExceptionForHR(_enumerador.RegisterEndpointNotificationCallback(this));
                });
                Fazer(Reler);
                Primeira.Set();
                foreach (var acao in _fila.GetConsumingEnumerable()) Fazer(acao);
            }
            finally
            {
                Fazer(SoltarSessoes);
                Fazer(() =>
                {
                    if (_enumerador is null) return;
                    _enumerador.UnregisterEndpointNotificationCallback(this);
                    Marshal.ReleaseComObject(_enumerador);
                });
                // Ler um ícone cria um Dispatcher (com janela oculta) nesta thread: sem encerrar, ele sobraria a cada abertura.
                Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown();
            }
        }

        private static void Fazer(Action acao)
        {
            try { acao(); }
            catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("VolumeApps", e); }
        }

        /// Refaz a lista inteira: sessão nova, saída ligada, desligada ou trocada.
        private void Reler()
        {
            Interlocked.Exchange(ref _relerPendente, 0);
            if (!_ligada || _enumerador is null) return;
            SoltarSessoes();
            IReadOnlyDictionary<uint, uint>? pais = null;
            IMMDeviceCollection? saidas = null;
            try
            {
                Marshal.ThrowExceptionForHR(_enumerador.EnumAudioEndpoints(Saida, DispositivoAtivo, out saidas));
                saidas.GetCount(out uint quantas);
                for (uint i = 0; i < quantas; i++)
                {
                    uint indice = i;
                    Fazer(() => LerSaida(saidas, indice, () => pais ??= IdentidadeDoSom.Pais()));
                }
            }
            finally
            {
                if (saidas is not null) Marshal.ReleaseComObject(saidas);
                Publicar(); // numa falha geral, a lista vazia: as linhas antigas não mandam em mais nada
            }
        }

        private void LerSaida(IMMDeviceCollection saidas, uint indice, Func<IReadOnlyDictionary<uint, uint>> pais)
        {
            Marshal.ThrowExceptionForHR(saidas.Item(indice, out var saida));
            IAudioSessionManager2 gerente;
            try
            {
                var iid = typeof(IAudioSessionManager2).GUID;
                Marshal.ThrowExceptionForHR(saida.Activate(ref iid, ClsctxAll, IntPtr.Zero, out object obj));
                gerente = (IAudioSessionManager2)obj;
            }
            finally { Marshal.ReleaseComObject(saida); }
            _gerentes.Add(gerente);
            Marshal.ThrowExceptionForHR(gerente.RegisterSessionNotification(this));
            Marshal.ThrowExceptionForHR(gerente.GetSessionEnumerator(out var lista));
            try
            {
                Marshal.ThrowExceptionForHR(lista.GetCount(out int quantas)); // é o GetCount que liga os avisos de sessão nova
                for (int i = 0; i < quantas; i++)
                {
                    int numero = i;
                    Fazer(() =>
                    {
                        Marshal.ThrowExceptionForHR(lista.GetSession(numero, out var controle));
                        if (!Acompanhar(controle, pais)) Marshal.ReleaseComObject(controle);
                    });
                }
            }
            finally { Marshal.ReleaseComObject(lista); }
        }

        /// Falso = não entra na lista (sons do sistema, o próprio Vitral, ou falhou).
        private bool Acompanhar(IAudioSessionControl2 controle, Func<IReadOnlyDictionary<uint, uint>> pais)
        {
            if (controle.IsSystemSoundsSession() == 0) return false;
            if (controle.GetProcessId(out uint processo) < 0 || processo == (uint)Environment.ProcessId) return false;
            if (controle.GetSessionInstanceIdentifier(out var id) < 0) return false;
            if (!_apps.TryGetValue(id, out var app))
            {
                controle.GetDisplayName(out var nome);
                _apps[id] = app = dono._identidade.Ler(processo, nome, id, pais);
            }
            var sessao = new Sessao(this, controle, app);
            if (controle.RegisterAudioSessionNotification(sessao) < 0) return false;
            _sessoes.Add(sessao);
            sessao.Ler(); // depois do registro: o que mudar a partir daqui chega por aviso
            return true;
        }

        private void SoltarSessoes()
        {
            foreach (var s in _sessoes)
            {
                s.Controle.UnregisterAudioSessionNotification(s);
                Marshal.ReleaseComObject(s.Controle);
            }
            _sessoes.Clear();
            foreach (var g in _gerentes)
            {
                g.UnregisterSessionNotification(this);
                Marshal.ReleaseComObject(g);
            }
            _gerentes.Clear();
        }

        private void Publicar()
        {
            var foto = Foto = _sessoes.Where(s => s.Estado != Encerrada)
                .Select(s => new SessaoSom(s.App.Chave, s.App.Nome, s.App.Icone, s.Volume, s.Mudo, s.Estado == Ativa)).ToList();
            int atendidos = _atendidos;
            dono.UiChamar(() =>
            {
                if (dono._atual != this || atendidos < _pedidos) return;
                dono.Sessoes = foto;
                dono.Mudou?.Invoke();
            });
        }

        private void PedirReler()
        {
            if (Interlocked.Exchange(ref _relerPendente, 1) == 0) Pedir(Reler);
        }

        private void SessaoMudou(Sessao s) => Pedir(() =>
        {
            if (!_ligada || !_sessoes.Contains(s)) return; // já refeita por um Reler
            s.Ler();
            Publicar();
        });

        // Avisos do Windows (threads dele): só põem na fila, sem esperar nem soltar nada.
        public int OnSessionCreated(IntPtr sessao) { PedirReler(); return 0; }
        public int OnDeviceStateChanged(IntPtr id, uint estado) { PedirReler(); return 0; }
        public int OnDeviceAdded(IntPtr id) { PedirReler(); return 0; }
        public int OnDeviceRemoved(IntPtr id) { PedirReler(); return 0; }
        public int OnDefaultDeviceChanged(int fluxo, int papel, IntPtr id)
        {
            if (fluxo == Saida && papel == Multimidia) PedirReler();
            return 0;
        }
        public int OnPropertyValueChanged(IntPtr id, IntPtr chave) => 0;

        private sealed class Sessao(Execucao execucao, IAudioSessionControl2 controle, IdentidadeDoSom.App app) : IAudioSessionEvents
        {
            public readonly IAudioSessionControl2 Controle = controle;
            public readonly ISimpleAudioVolume Som = (ISimpleAudioVolume)controle; // o mesmo objeto: solto junto com o controle
            public readonly IdentidadeDoSom.App App = app;
            public int Estado { get; private set; } = Encerrada;
            public int Volume { get; private set; }
            public bool Mudo { get; private set; }

            public void Ler()
            {
                // Sessão que não responde (a saída sumiu) conta como encerrada.
                if (Controle.GetState(out int estado) < 0 || Som.GetMasterVolume(out float nivel) < 0 || Som.GetMute(out bool mudo) < 0)
                {
                    Estado = Encerrada;
                    return;
                }
                (Estado, Volume, Mudo) = (estado, (int)Math.Round(nivel * 100), mudo);
            }

            public int OnSimpleVolumeChanged(float nivel, bool mudo, IntPtr contexto)
            {
                if (contexto == IntPtr.Zero || Marshal.PtrToStructure<Guid>(contexto) != Nossa) execucao.SessaoMudou(this);
                return 0;
            }
            public int OnStateChanged(int estado) { execucao.SessaoMudou(this); return 0; }
            public int OnSessionDisconnected(int motivo) { execucao.PedirReler(); return 0; }
            public int OnDisplayNameChanged(IntPtr nome, IntPtr contexto) => 0;
            public int OnIconPathChanged(IntPtr caminho, IntPtr contexto) => 0;
            public int OnChannelVolumeChanged(uint canais, IntPtr niveis, uint canal, IntPtr contexto) => 0;
            public int OnGroupingParamChanged(IntPtr grupo, IntPtr contexto) => 0;
        }
    }

    private void UiChamar(Action acao) => ui.BeginInvoke(acao);
}
