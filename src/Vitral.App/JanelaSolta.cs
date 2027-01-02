using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Vitral.App;

/// Janelas do Vitral que não travam o resto. O ShowDialog do WPF desativa todas as janelas do app, e a doca, o notch e
/// as ilhas param de responder junto com a janela principal.
internal static partial class JanelaSolta
{
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnableWindow(IntPtr janela, [MarshalAs(UnmanagedType.Bool)] bool ativa);

    /// Abre a janela sem travar nada, acima da dona. Se já houver uma aberta, ela vem para a frente.
    public static void Mostrar<T>(Window dona, Func<T> criar) where T : Window
    {
        if (dona.OwnedWindows.OfType<T>().FirstOrDefault() is { } aberta) { aberta.Activate(); return; }
        var janela = criar();
        janela.Owner = dona;
        janela.Show();
    }

    /// Pergunta que precisa de resposta: segura a dona e as janelas abertas dela, e libera todas as outras do app.
    public static bool Perguntar(Window pergunta)
    {
        pergunta.SourceInitialized += (_, _) =>
        {
            foreach (Window outra in Application.Current.Windows)
                if (outra != pergunta && !Presa(outra, pergunta.Owner) && new WindowInteropHelper(outra).Handle is var h && h != IntPtr.Zero)
                    EnableWindow(h, true);
        };
        return pergunta.ShowDialog() == true;
    }

    private static bool Presa(Window? janela, Window? dona)
    {
        for (; janela is not null; janela = janela.Owner)
            if (janela == dona) return true;
        return false;
    }
}
