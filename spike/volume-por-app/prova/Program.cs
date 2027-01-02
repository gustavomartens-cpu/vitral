using System.Diagnostics;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vitral.App.Barra;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra
{
    static class LogBarra
    {
        public static void Info(string m) => Console.WriteLine("  [log] " + m);
        public static void Erro(string o, Exception e) => Console.WriteLine($"  [LOG ERRO] {o}: {e.Message}");
    }
}

static class Prova
{
    static int _falhas;
    static void Conferir(string nome, bool ok, object? detalhe = null) { if (!ok) _falhas++; Console.WriteLine($"{(ok ? "ok   " : "FALHA")} {nome} {detalhe}"); }

    static bool Ate(Func<bool> f, int ms = 4000)
    {
        for (var r = Stopwatch.StartNew(); r.ElapsedMilliseconds < ms; Thread.Sleep(10))
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            if (f()) return true;
        }
        return false;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args is ["tom"]) { Tocar(); return 0; }
        var exe = Environment.ProcessPath!;
        // O mesmo programa em outra pasta: para o Windows (e para o painel) é outro app.
        var pasta = Path.Combine(Path.GetTempPath(), "vitral-tom", args is [not "desenhar", var nome, ..] ? nome : "a");
        Directory.CreateDirectory(pasta);
        foreach (var f in Directory.GetFiles(AppContext.BaseDirectory)) File.Copy(f, Path.Combine(pasta, Path.GetFileName(f)), true);
        Process Tom() => Process.Start(new ProcessStartInfo(Path.Combine(pasta, Path.GetFileName(exe)), "tom") { UseShellExecute = false, CreateNoWindow = true })!;

        var app = new Application { ThemeMode = ThemeMode.Dark, ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var d in new[] { "Tema/Tokens", "Tema/Estilos", "Tema/Logo", "Barra/IlhasConteudo" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Vitral;component/{d}.xaml") });
        if (args is ["desenhar", var arquivo])
        {
            SessaoSom S(string nome, int v, bool mudo = false, bool toca = true, string? exe = null) =>
                new(nome, nome, exe is null ? null : ManagedShell.Common.Helpers.IconImageConverter.GetImageFromAssociatedIcon(exe, ManagedShell.Common.Enums.IconSize.Large), v, mudo, toca);
            var muitos = new Exemplo { Sessoes = [S("Google Chrome", 100, exe: @"C:\Program Files\Google\Chrome\Application\chrome.exe"), S("Explorador", 62, true, exe: @"C:\Windows\explorer.exe"), S("Jogo com nome bem comprido que não cabe", 30), S("Steam", 45, exe: @"G:\Steam\steam.exe"), S("Um app", 80), S("Vídeo", 55), S("Zoom", 20)] };
            var v = new PainelVolumeViewModel(new Vol(), new Disp(), null, muitos); v.Abrir();
            muitos.Sessoes = muitos.Sessoes.Where(x => x.Nome != "Um app").ToList(); muitos.Avisar();
            Desenhar(v, arquivo); return 0;
        }
        var fonte = new FonteVolumeAppsWindows(Dispatcher.CurrentDispatcher);
        var vm = new PainelVolumeViewModel(new Vol(), new Disp(), null, fonte);
        AppSomViewModel? Linha() => vm.Apps.FirstOrDefault(a => a.Chave.Contains("vitral-tom"));

        var t = Stopwatch.StartNew(); vm.Abrir();
        Console.WriteLine($"abrir (1ª vez): {t.ElapsedMilliseconds} ms; tocando: {string.Join(", ", vm.Apps.Select(a => $"{a.Nome} {a.Volume}{(a.Mudo ? " mudo" : "")}"))}");
        var tons = new List<Process>();
        try
        {
            tons.Add(Tom());
            t.Restart();
            Ate(() => Externo(null, null).Length > 0, 20000); // quando outro programa já vê o som
            var windows = t.ElapsedMilliseconds;
            Conferir("app que começa a tocar entra", Ate(() => Linha() is { Parado: false }, 1500), $"Windows: {windows} ms, painel: {t.ElapsedMilliseconds} ms");
            if (Linha() is null) { Console.WriteLine($"processo do tom vivo: {!tons[0].HasExited}; fora: {string.Join(",", Externo(null, null))}; fonte: {string.Join(" | ", fonte.Sessoes.Select(x => $"{x.Chave} {x.Tocando}"))}"); return 1; }
            var l = Linha()!;
            l.Volume = 37;
            Conferir("mover no painel muda no Windows", Ate(() => Externo(null, null) is [37]), string.Join(",", Externo(null, null)));
            Externo(80, null);
            Conferir("mudança de volume feita fora aparece", Ate(() => l.Volume == 80), l.Volume);
            Externo(null, true);
            Conferir("mudo feito fora aparece", Ate(() => l.Mudo));
            l.AlternarMudoCommand.Execute(null);
            Conferir("tirar do mudo no painel", Ate(() => !l.Mudo));
            bool voltou = false; int ultimo = 0;
            l.PropertyChanged += (_, e) => { if (e.PropertyName == "Volume" && l.Volume < ultimo) voltou = true; };
            for (int v = 1; v <= 100; v++) { ultimo = v; l.Volume = v; if (v % 3 == 0) Ate(() => true); }
            Ate(() => false, 300);
            Conferir("arrastar de 1 a 100 não volta para trás", !voltou && l.Volume == 100);
            tons.Add(Tom());
            Conferir("segundo processo do mesmo app", Ate(() => Externo(null, null).Length == 2), $"linhas: {vm.Apps.Count(a => a.Chave == l.Chave)}");
            l.Volume = 50;
            Conferir("as duas sessões juntas", Ate(() => Externo(null, null) is [50, 50]), string.Join(",", Externo(null, null)));
            Desenhar(vm, args[0]);
            l.Volume = 100;
            Ate(() => Externo(null, null).All(v => v == 100));
            foreach (var p in tons) { p.Kill(); p.WaitForExit(); }
            Conferir("app que fechou fica apagado e desligado", Ate(() => l is { Parado: true, Disponivel: false }) && vm.Apps.Contains(l));
            tons.Clear(); tons.Add(Tom());
            Conferir("voltou a tocar: a mesma linha acende", Ate(() => l is { Parado: false, Disponivel: true }));
        }
        finally { foreach (var p in tons) try { p.Kill(); } catch { } }

        t.Restart(); vm.Fechar();
        Conferir("fechar não trava", t.ElapsedMilliseconds < 20, $"{t.ElapsedMilliseconds} ms");
        Ate(() => false, 500);
        var eu = Process.GetCurrentProcess(); int alcas = eu.HandleCount, fios = eu.Threads.Count;
        long maior = 0, soma = 0;
        for (int i = 0; i < 40; i++) { t.Restart(); vm.Abrir(); maior = Math.Max(maior, t.ElapsedMilliseconds); soma += t.ElapsedMilliseconds; Ate(() => true); vm.Fechar(); Ate(() => true); }
        Ate(() => false, 1500); GC.Collect(); GC.WaitForPendingFinalizers(); eu.Refresh();
        Console.WriteLine($"abrir 40 vezes: média {soma / 40} ms, maior {maior} ms; alças {alcas} -> {eu.HandleCount}; threads {fios} -> {eu.Threads.Count}");
        Conferir("abrir e fechar não acumula", eu.HandleCount < alcas + 40 && eu.Threads.Count <= fios + 4);
        var cpu = eu.TotalProcessorTime; Ate(() => false, 3000); eu.Refresh();
        vm.Dispose();
        Console.WriteLine(_falhas == 0 ? "TUDO OK" : $"{_falhas} FALHAS");
        return _falhas;
    }

    /// Como outro programa (o misturador): lê, e muda se pedido, as sessões do tom. Devolve os volumes das que tocam.
    static int[] Externo(int? volume, bool? mudo) => Task.Run(() =>
    {
        var saida = new List<int>(); var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        en.GetDefaultAudioEndpoint(0, 1, out var d); var iid = typeof(IAudioSessionManager2).GUID; d.Activate(ref iid, 23, 0, out var o);
        ((IAudioSessionManager2)o).GetSessionEnumerator(out var lista); lista.GetCount(out int n);
        for (int i = 0; i < n; i++)
        {
            lista.GetSession(i, out var c); c.GetSessionIdentifier(out var id); c.GetState(out int e);
            if (!id.Contains("vitral-tom") || e != 1) continue;
            var s = (ISimpleAudioVolume)c; var ctx = Guid.Empty;
            if (volume is { } v) s.SetMasterVolume(v / 100f, ref ctx);
            if (mudo is { } m) s.SetMute(m, ref ctx);
            s.GetMasterVolume(out float nivel); saida.Add((int)Math.Round(nivel * 100));
        }
        return saida.ToArray();
    }).Result;

    static void Desenhar(PainelVolumeViewModel vm, string arquivo)
    {
        var casca = new Border { Width = 280, Padding = new Thickness(16, 14, 16, 14), Background = (Brush)Application.Current.Resources["Noite"], Child = new PainelVolume { DataContext = vm } };
        TextBlock.SetForeground(casca, (Brush)Application.Current.Resources["Texto"]); TextBlock.SetFontSize(casca, 12);
        var j = new Window { Content = casca, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false, Left = -20000, Top = -20000 };
        j.Show(); Ate(() => false, 200);
        var b = new RenderTargetBitmap((int)(casca.ActualWidth * 2), (int)(casca.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32); b.Render(casca);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(arquivo)) png.Save(f);
        j.Close();
    }

    /// Um tom de 100 Hz fraco demais para ouvir (1 em 32768), em repetição.
    static void Tocar()
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m); int taxa = 44100, n = taxa;
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(taxa); w.Write(taxa * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(n * 2); for (int i = 0; i < n; i++) w.Write((short)(i / 220 % 2));
        m.Position = 0; new System.Media.SoundPlayer(m).PlayLooping(); Thread.Sleep(45000);
    }

    class Exemplo : IFonteVolumeApps
    {
        public IReadOnlyList<SessaoSom> Sessoes { get; set; } = []; public event Action? Mudou; public void Avisar() => Mudou?.Invoke();
        public void Abrir() { } public void Fechar() { } public void Definir(string c, int v) { } public void DefinirMudo(string c, bool m) { }
    }

    class Vol : IFonteVolume { public int? Volume => 54; public bool? Mudo => false; public event Action? Mudou { add { } remove { } } public void Definir(int v) { } public void AlternarMudo() { } }
    class Disp : IFonteDispositivosAudio
    {
        public IReadOnlyList<DispositivoAudio> Saidas => [new("1", "Alto-falantes", true)];
        public IReadOnlyList<DispositivoAudio> Entradas => []; public bool PodeTrocar => true;
        public event Action? Mudou { add { } remove { } } public void TornarPadrao(string i) { } public void TornarEntradaPadrao(string i) { }
    }
}
