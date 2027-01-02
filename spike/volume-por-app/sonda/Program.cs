using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

// Uso: SondaVolume [segundos ouvindo eventos]. Só leitura: nenhum Set* é chamado.
// Ordem dos métodos conferida no audiopolicy.h/audioclient.h e nas páginas da Microsoft Learn (01/01/2027).
Console.OutputEncoding = Encoding.UTF8;
int ouvir = args.Length > 0 ? int.Parse(args[0]) : 0;
var fio = new Thread(Rodar); fio.SetApartmentState(ApartmentState.MTA); fio.Start(); fio.Join();

void Rodar()
{
    var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
    string Padrao(int papel) { if (en.GetDefaultAudioEndpoint(0, papel, out var d) != 0) return ""; d.GetId(out var i); return i; }
    string multimidia = Padrao(1), comunicacoes = Padrao(2);
    var vivos = new List<object>();
    en.EnumAudioEndpoints(0, 1, out var col); col.GetCount(out var n);
    for (uint i = 0; i < n; i++)
    {
        col.Item(i, out var dev); dev.GetId(out var id);
        Console.WriteLine($"\n=== saída {i}{(id == multimidia ? " [PADRÃO]" : "")}{(id == comunicacoes ? " [COMUNICAÇÕES]" : "")}");
        var iid = typeof(IAudioSessionManager2).GUID;
        int hr = dev.Activate(ref iid, 23, 0, out var o);
        if (hr != 0) { Console.WriteLine($"Activate 0x{hr:X8}"); continue; }
        var ger = (IAudioSessionManager2)o; vivos.Add(ger);
        if (ouvir > 0) { var nn = new Novas(i); ger.RegisterSessionNotification(nn); vivos.Add(nn); }
        ger.GetSessionEnumerator(out var lista); lista.GetCount(out int q);
        for (int s = 0; s < q; s++)
        {
            lista.GetSession(s, out var c); vivos.Add(c);
            Descrever(c);
            if (ouvir > 0) { c.GetProcessId(out var p); var ev = new Eventos($"{i}:{p}:{Nome(p)}"); c.RegisterAudioSessionNotification(ev); vivos.Add(ev); }
        }
    }
    if (ouvir > 0) { Console.WriteLine($"\nouvindo {ouvir}s"); Thread.Sleep(ouvir * 1000); GC.KeepAlive(vivos); }
}

static string Nome(uint pid) { try { using var p = Process.GetProcessById((int)pid); return p.ProcessName; } catch { return "?"; } }

static void Descrever(IAudioSessionControl2 c)
{
    c.GetState(out int estado); c.GetDisplayName(out var nome); c.GetIconPath(out var icone); c.GetGroupingParam(out var grupo);
    int hrPid = c.GetProcessId(out var pid); int sistema = c.IsSystemSoundsSession(); c.GetSessionIdentifier(out var sid);
    var v = (ISimpleAudioVolume)c; v.GetMasterVolume(out float vol); v.GetMute(out bool mudo);
    ((IAudioMeterInformation)c).GetPeakValue(out float pico);
    string exe = "", aumid = "", descr = "", prod = "";
    var h = Win.OpenProcess(0x1000, false, pid);
    if (h != 0)
    {
        var b = new StringBuilder(1024); int t = b.Capacity; if (Win.QueryFullProcessImageName(h, 0, b, ref t)) exe = b.ToString();
        var a = new StringBuilder(256); int ta = a.Capacity; if (Win.GetApplicationUserModelId(h, ref ta, a) == 0) aumid = a.ToString();
        Win.CloseHandle(h);
        try { var f = FileVersionInfo.GetVersionInfo(exe); descr = f.FileDescription ?? ""; prod = f.ProductName ?? ""; } catch (Exception e) { descr = "(" + e.GetType().Name + ")"; }
    }
    Console.WriteLine($"- {estado switch { 0 => "parada", 1 => "TOCANDO", _ => "encerrada" }} pid={pid} ({Nome(pid)}) hrPid=0x{hrPid:X} sistema={sistema == 0} vol={vol:0.00} mudo={mudo} pico={pico:0.000}");
    Console.WriteLine($"    nome='{nome}' icone='{icone}' grupo={grupo}\n    exe={exe}\n    descrição='{descr}' produto='{prod}' aumid='{aumid}'\n    sessão={sid}");
}

class Eventos(string quem) : IAudioSessionEvents
{
    void D(string t) => Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {quem} {t}");
    public int OnDisplayNameChanged(string n, nint c) { D("nome " + n); return 0; }
    public int OnIconPathChanged(string n, nint c) { D("icone " + n); return 0; }
    public int OnSimpleVolumeChanged(float v, bool m, nint c) { D($"volume {v:0.00} mudo {m}"); return 0; }
    public int OnChannelVolumeChanged(uint q, nint v, uint i, nint c) => 0;
    public int OnGroupingParamChanged(nint g, nint c) => 0;
    public int OnStateChanged(int e) { D($"estado {e}"); return 0; }
    public int OnSessionDisconnected(int r) { D($"desligada {r}"); return 0; }
}
class Novas(uint saida) : IAudioSessionNotification
{
    public int OnSessionCreated(IAudioSessionControl2 s) { s.GetProcessId(out var p); Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} saída {saida}: sessão nova pid {p}"); return 0; }
}

static class Win
{
    [DllImport("kernel32.dll")] public static extern nint OpenProcess(uint a, bool b, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")] public static extern bool QueryFullProcessImageName(nint h, int f, StringBuilder b, ref int t);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int GetApplicationUserModelId(nint h, ref int t, StringBuilder b);
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator;
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int fluxo, int estado, out IMMDeviceCollection d);
    [PreserveSig] int GetDefaultAudioEndpoint(int fluxo, int papel, out IMMDevice d);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int OpenPropertyStore(int a, out nint p);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(nint g, int f, out nint c);
    [PreserveSig] int GetSimpleAudioVolume(nint g, int f, out nint v);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
    [PreserveSig] int RegisterSessionNotification(IAudioSessionNotification n);
    [PreserveSig] int UnregisterSessionNotification(IAudioSessionNotification n);
}
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s); }
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int e);
    [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n);
    [PreserveSig] int SetDisplayName(nint n, nint c);
    [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string n);
    [PreserveSig] int SetIconPath(nint n, nint c);
    [PreserveSig] int GetGroupingParam(out Guid g);
    [PreserveSig] int SetGroupingParam(nint g, nint c);
    [PreserveSig] int RegisterAudioSessionNotification(IAudioSessionEvents e);
    [PreserveSig] int UnregisterAudioSessionNotification(IAudioSessionEvents e);
    [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string i);
    [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string i);
    [PreserveSig] int GetProcessId(out uint p);
    [PreserveSig] int IsSystemSoundsSession();
}
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float v, nint c);
    [PreserveSig] int GetMasterVolume(out float v);
    [PreserveSig] int SetMute(int m, nint c);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float p); }
[ComImport, Guid("24918ACC-64B3-37C1-8CA9-74A66E9957A8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEvents
{
    [PreserveSig] int OnDisplayNameChanged([MarshalAs(UnmanagedType.LPWStr)] string n, nint c);
    [PreserveSig] int OnIconPathChanged([MarshalAs(UnmanagedType.LPWStr)] string n, nint c);
    [PreserveSig] int OnSimpleVolumeChanged(float v, [MarshalAs(UnmanagedType.Bool)] bool m, nint c);
    [PreserveSig] int OnChannelVolumeChanged(uint q, nint v, uint i, nint c);
    [PreserveSig] int OnGroupingParamChanged(nint g, nint c);
    [PreserveSig] int OnStateChanged(int e);
    [PreserveSig] int OnSessionDisconnected(int r);
}
[ComImport, Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionNotification { [PreserveSig] int OnSessionCreated(IAudioSessionControl2 s); }
