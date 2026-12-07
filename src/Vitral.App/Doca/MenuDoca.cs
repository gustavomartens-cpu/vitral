using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Vitral.App.Tema;
using Vitral.Ui.Doca;
using Vitral.Ui.Tema;

namespace Vitral.App.Doca;

/// Menu do botão direito da doca, montado com DocaViewModel.Menu. O visual vem do estilo de menu do tema
/// (Tema/Estilos.xaml); abre subindo da doca.
internal static partial class MenuDoca
{
    [LibraryImport("user32.dll")] private static partial short GetAsyncKeyState(int tecla);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetCursorPos(out Ponto p);
    [StructLayout(LayoutKind.Sequential)] private struct Ponto { public int X, Y; }

    /// Devolve o menu aberto (a doca que se esconde não some enquanto ele está aberto).
    public static ContextMenu Abrir(UIElement alvo, IReadOnlyList<ItemMenu> itens)
    {
        var menu = new ContextMenu { PlacementTarget = alvo, Placement = PlacementMode.Top };
        Tema.ServicoAparencia.Instancia.Registrar(menu, Tema.ParteAparencia.Doca); // o menu é outra árvore: as cores da doca vão junto
        foreach (var item in itens)
        {
            if (item.Perigo && menu.Items.Count > 0) menu.Items.Add(new Separator());
            var mi = new MenuItem { Header = item.Texto, Icon = item.Icone };
            Efeitos.SetPerigo(mi, item.Perigo);
            mi.Click += (_, _) => item.Acao();
            menu.Items.Add(mi);
        }
        menu.Opened += (_, _) => Efeitos.Assentar(menu, AssentarDe.Baixo, cascata: false);
        AtivarDoca(alvo);
        menu.IsOpen = true;
        FecharAoClicarFora(menu);
        return menu;
    }

    /// A doca não rouba o foco, então o Windows não avisa o menu de um clique em outro app: confere os botões do mouse
    /// a cada 50 ms enquanto ele está aberto e fecha num clique novo fora dele.
    internal static void FecharAoClicarFora(ContextMenu menu)
    {
        bool antes = AlgumBotao();
        var vigia = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        vigia.Tick += (_, _) =>
        {
            bool agora = AlgumBotao();
            if (MenuFora.DeveFechar(antes, agora, CursorNoMenu(menu))) menu.IsOpen = false;
            antes = agora;
        };
        menu.Closed += (_, _) => vigia.Stop();
        vigia.Start();
    }

    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetForegroundWindow(IntPtr h);

    /// Sem o Vitral ativo (a doca não pega o foco), o WPF fecha o menu: ao trazer a janela do menu para a frente depois
    /// de aberto, o foco chega no meio da abertura, o menu refaz a captura do mouse, a perde por um instante e fecha
    /// (registro de 07/12: LostMouseCapture vindo de SetForegroundWindow → MenuBase.IsMenuMode). Então a doca vira a
    /// ativa antes, e o menu já nasce no app ativo, como os menus da bandeja do Windows.
    private static void AtivarDoca(UIElement alvo)
    {
        if (PresentationSource.FromVisual(alvo) is System.Windows.Interop.HwndSource doca) SetForegroundWindow(doca.Handle);
    }

    /// Para o menu da bandeja (StaysOpen, sem janela da doca por baixo): a janela do menu vira a ativa depois de aberto.
    internal static void TrazerParaFrente(ContextMenu menu)
    {
        if (PresentationSource.FromVisual(menu) is System.Windows.Interop.HwndSource fonte) SetForegroundWindow(fonte.Handle);
    }

    internal static bool AlgumBotao() =>
        (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;

    private static bool CursorNoMenu(ContextMenu menu)
    {
        if (!menu.IsLoaded || !GetCursorPos(out var p)) return false;
        try
        {
            var canto = menu.PointToScreen(new Point(0, 0));
            var outro = menu.PointToScreen(new Point(menu.ActualWidth, menu.ActualHeight));
            return p.X >= canto.X && p.X <= outro.X && p.Y >= canto.Y && p.Y <= outro.Y;
        }
        catch (InvalidOperationException) { return false; } // popup ainda sem janela
    }
}
