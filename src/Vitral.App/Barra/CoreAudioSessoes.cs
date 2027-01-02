using System.Runtime.InteropServices;

namespace Vitral.App.Barra;

// Sessões de áudio por app (audiopolicy.h e audioclient.h; conferidas na Microsoft Learn em 01/01/2027). Os métodos que o
// Vitral não usa existem para manter a ordem da vtable.

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(IntPtr sessao, int bandeiras, out IntPtr controle);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr sessao, int bandeiras, out IntPtr volume);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessoes);
    [PreserveSig] int RegisterSessionNotification(IAudioSessionNotification aviso);
    [PreserveSig] int UnregisterSessionNotification(IAudioSessionNotification aviso);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int quantidade);
    [PreserveSig] int GetSession(int indice, out IAudioSessionControl2 sessao);
}

/// IAudioSessionControl seguido do IAudioSessionControl2 (herança de COM: um vtable só).
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int estado);
    [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string nome);
    [PreserveSig] int SetDisplayName(IntPtr nome, IntPtr contexto);
    [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string caminho);
    [PreserveSig] int SetIconPath(IntPtr caminho, IntPtr contexto);
    [PreserveSig] int GetGroupingParam(out Guid grupo);
    [PreserveSig] int SetGroupingParam(IntPtr grupo, IntPtr contexto);
    [PreserveSig] int RegisterAudioSessionNotification(IAudioSessionEvents aviso);
    [PreserveSig] int UnregisterAudioSessionNotification(IAudioSessionEvents aviso);
    [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetProcessId(out uint processo);

    /// S_OK (0) = são os sons do sistema; S_FALSE (1) = não são.
    [PreserveSig] int IsSystemSoundsSession();
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float nivel, ref Guid contexto);
    [PreserveSig] int GetMasterVolume(out float nivel);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mudo, ref Guid contexto);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mudo);
}

[ComImport, Guid("24918ACC-64B3-37C1-8CA9-74A66E9957A8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEvents
{
    [PreserveSig] int OnDisplayNameChanged(IntPtr nome, IntPtr contexto);
    [PreserveSig] int OnIconPathChanged(IntPtr caminho, IntPtr contexto);
    [PreserveSig] int OnSimpleVolumeChanged(float nivel, [MarshalAs(UnmanagedType.Bool)] bool mudo, IntPtr contexto);
    [PreserveSig] int OnChannelVolumeChanged(uint canais, IntPtr niveis, uint canal, IntPtr contexto);
    [PreserveSig] int OnGroupingParamChanged(IntPtr grupo, IntPtr contexto);
    [PreserveSig] int OnStateChanged(int estado);
    [PreserveSig] int OnSessionDisconnected(int motivo);
}

[ComImport, Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionNotification
{
    /// A sessão vem só como endereço: quem recebe relê a lista, e nada precisa ser solto dentro do aviso.
    [PreserveSig] int OnSessionCreated(IntPtr sessao);
}
