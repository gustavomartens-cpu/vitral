using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Vitral.Core.Papel;

namespace Vitral.App.Papel;

/// O Wallpaper Engine, pelos comandos de linha documentados (help.wallpaperengine.io): "stop" e "play" não mudam a
/// configuração dele.
internal sealed class WallpaperEngine : IMotorPapel
{
    private static readonly string[] Processos = ["wallpaper64", "wallpaper32"];

    public static bool Aberto => Achar() is not null;

    /// Ele desenha em janelas dentro da área de trabalho, que somem quando o papel para.
    public bool Desenhando
    {
        get
        {
            var ids = Ids();
            if (ids.Count == 0) return false;
            bool achou = false;
            bool Janela(IntPtr h, IntPtr _)
            {
                GetWindowThreadProcessId(h, out uint dono);
                achou = ids.Contains((int)dono) && IsWindowVisible(h);
                return !achou;
            }
            EnumWindows((h, _) =>
            {
                var classe = new char[16];
                int n = GetClassName(h, classe, classe.Length);
                if (new string(classe, 0, n) is "Progman" or "WorkerW") EnumChildWindows(h, Janela, IntPtr.Zero);
                return !achou;
            }, IntPtr.Zero);
            return achou;
        }
    }

    public void Parar(bool esperar = true)
    {
        Comandar("stop");
        if (esperar && !Esperar(false)) throw new TimeoutException("O Wallpaper Engine não parou.");
    }

    /// Fechado, não é aberto: ele volta sozinho ao que mostrava quando o usuário abrir.
    public void Retomar()
    {
        if (!Aberto) return;
        Comandar("play");
        if (!Esperar(true)) throw new TimeoutException("O Wallpaper Engine não voltou.");
    }

    private bool Esperar(bool desenhando)
    {
        var relogio = Stopwatch.StartNew();
        while (Desenhando != desenhando)
        {
            if (relogio.ElapsedMilliseconds > 4000) return false;
            Thread.Sleep(50);
        }
        return true;
    }

    private static void Comandar(string comando)
    {
        string arquivo = Achar() ?? throw new FileNotFoundException("O Wallpaper Engine não está aberto.");
        using var p = Process.Start(new ProcessStartInfo(arquivo, ["-control", comando]) { UseShellExecute = false, CreateNoWindow = true });
    }

    private static string? Achar()
    {
        string? arquivo = null;
        foreach (var p in Processos.SelectMany(Process.GetProcessesByName))
            using (p)
                try { arquivo ??= p.MainModule?.FileName; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { /* fechou agora ou é de administrador */ }
        return arquivo;
    }

    private static HashSet<int> Ids()
    {
        var ids = new HashSet<int>();
        foreach (var p in Processos.SelectMany(Process.GetProcessesByName)) using (p) ids.Add(p.Id);
        return ids;
    }

    private delegate bool Visitar(IntPtr janela, IntPtr parametro);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visitar visitar, IntPtr parametro);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr pai, Visitar visitar, IntPtr parametro);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr janela, [Out] char[] nome, int tamanho);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr janela, out uint processo);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr janela);
}
