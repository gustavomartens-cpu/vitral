using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using H.NotifyIcon;
using Vitral.Ui;

namespace Vitral.App;

/// Ícone do Vitral perto do relógio. O menu é refeito a cada abertura, com os perfis atuais.
internal sealed partial class Bandeja : IDisposable
{
    private const int VoltasMaximo = 3;

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string nome);
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr janela, uint mensagem, IntPtr w, IntPtr l);

    private readonly TaskbarIcon _icone;
    private readonly App _app;

    public Bandeja(App app)
    {
        _app = app;
        _icone = new TaskbarIcon
        {
            ToolTipText = "Vitral",
            IconSource = BitmapFrame.Create(new Uri("pack://application:,,,/Recursos/vitral.ico")),
            ContextMenu = new ContextMenu(),
        };
        _icone.ContextMenu.Opened += (_, _) => { MontarMenu(); Assentar(); };
        _icone.TrayLeftMouseUp += (_, _) => _app.MostrarJanela();
        _icone.ForceCreate(false);
    }

    /// Com a doca ligada, o registro do ícone feito enquanto a bandeja troca de dono às vezes se perde (visto na 0.27.0), e o
    /// Vitral some do painel da setinha. Se, 5 s depois da última mudança, ele não estiver na lista, recebe só ele o
    /// TaskbarCreated e se registra de novo.
    public void ManterNoPainel(Doca.FonteBandeja fonte)
    {
        int voltas = 0;
        var espera = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        espera.Tick += (_, _) =>
        {
            espera.Stop();
            if (!fonte.Disponivel || fonte.Icones.Any(i => i.DoVitral)) { voltas = 0; return; }
            if (voltas++ >= VoltasMaximo) return;
            Barra.LogBarra.Info("O ícone do Vitral não estava no painel: registrado de novo");
            PostMessage(_icone.TrayIcon.WindowHandle, RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
            espera.Start();
        };
        fonte.Mudou += () => { espera.Stop(); espera.Start(); };
        espera.Start();
    }

    /// O balão do Windows; se ele falhar (o H.NotifyIcon lança "Show notification failed"), fica só no log, sem
    /// interromper quem avisou (a doca recriando, por exemplo).
    public void Avisar(string titulo, string mensagem)
    {
        try { _icone.ShowNotification(titulo, mensagem); }
        catch (Exception e) when (e is not OutOfMemoryException) { Barra.LogBarra.Erro("Bandeja.Avisar", e); }
    }

    /// O menu do ícone aberto pelo próprio Vitral no cursor (clique direito no ícone do Vitral no painel da setinha): o
    /// clique repassado ao ícone abria o menu dentro do mesmo clique e ele fechava na hora. O painel continua aberto por
    /// baixo, como no menu dos outros apps, e é a janela ativa antes de o menu abrir: sem janela ativa, ou com o foco
    /// chegando no meio da abertura, o WPF perde a captura do mouse e fecha o menu (ver <see cref="Doca.MenuDoca"/>).
    public void AbrirNoCursor(Window painel)
    {
        painel.Activate();
        var menu = new ContextMenu { PlacementTarget = painel, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        MontarMenu(menu);
        menu.Opened += (_, _) => Tema.Efeitos.Assentar(menu, Tema.AssentarDe.Cima, cascata: false);
        menu.IsOpen = true;
        Doca.MenuDoca.FecharAoClicarFora(menu);
    }

    private void MontarMenu() => MontarMenu(_icone.ContextMenu!);

    private void MontarMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        var vm = _app.Principal;
        foreach (var item in MenuBandeja.Montar(vm.NomesParaMenu(), vm.PerfilAtivo)) // não mexe na janela (editor não salvo)
        {
            if (item.Separador) { menu.Items.Add(new Separator()); continue; }
            var mi = new MenuItem { Header = item.Texto, IsCheckable = false, IsChecked = item.Marcado, Icon = item.Icone };
            string acao = item.Acao;
            mi.Click += (_, _) => Executar(acao);
            menu.Items.Add(mi);
        }
    }

    /// O ícone fica no topo com a doca ligada e embaixo, na barra do Windows, com ela desligada: o menu desce na metade
    /// de cima do monitor e sobe na de baixo.
    private void Assentar()
    {
        var cursor = System.Windows.Forms.Control.MousePosition;
        var tela = System.Windows.Forms.Screen.FromPoint(cursor).Bounds;
        var de = cursor.Y < tela.Top + tela.Height / 2 ? Tema.AssentarDe.Cima : Tema.AssentarDe.Baixo;
        Tema.Efeitos.Assentar(_icone.ContextMenu!, de, cascata: false);
    }

    private void Executar(string acao)
    {
        var vm = _app.Principal;
        switch (acao)
        {
            case "desfazer": vm.DesfazerCommand.Execute(null); Mostrar(vm.Mensagem); break;
            case "original": _app.MostrarJanela(); vm.OriginalCommand.Execute(null); break;
            case "abrir": _app.MostrarJanela(); break;
            case "sair": if (_app.PodeFechar()) _app.Sair("menu do ícone"); break; // alteração pendente pergunta antes, com a janela à vista
            default:
                if (acao.StartsWith("perfil:", StringComparison.Ordinal))
                    Mostrar(vm.TrocarPelaBandeja(acao["perfil:".Length..])); // parcial ou teste já em curso
                break;
        }
    }

    private void Mostrar(string? mensagem)
    {
        if (!string.IsNullOrEmpty(mensagem)) Avisar("Vitral", mensagem);
    }

    public void Dispose() => _icone.Dispose();
}
