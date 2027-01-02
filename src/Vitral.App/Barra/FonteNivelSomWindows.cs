using System.Runtime.InteropServices;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O nível do som na saída padrão (IAudioMeterInformation). Só ouve o que sai: nenhum aparelho de captura é aberto.
internal sealed class FonteNivelSomWindows : IFonteNivelSom, IDisposable
{
    private IAudioMeterInformation? _medidor;

    /// (Re)liga à saída padrão de agora.
    public void Abrir()
    {
        Fechar();
        IMMDeviceEnumerator? enumerador = null;
        try
        {
            enumerador = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (enumerador.GetDefaultAudioEndpoint(CoreAudio.Saida, CoreAudio.Multimidia, out var saida) != 0) return; // PC sem saída
            try
            {
                var iid = typeof(IAudioMeterInformation).GUID;
                Marshal.ThrowExceptionForHR(saida.Activate(ref iid, CoreAudio.ClsctxAll, IntPtr.Zero, out object obj));
                _medidor = (IAudioMeterInformation)obj;
            }
            finally { Marshal.ReleaseComObject(saida); }
        }
        catch (Exception e) { LogBarra.Erro("NivelSom.Abrir", e); }
        finally { if (enumerador is not null) Marshal.ReleaseComObject(enumerador); }
    }

    public void Fechar()
    {
        if (_medidor is null) return;
        Marshal.ReleaseComObject(_medidor);
        _medidor = null;
    }

    public double? Ler()
    {
        if (_medidor is null) return null;
        try
        {
            Marshal.ThrowExceptionForHR(_medidor.GetPeakValue(out float pico));
            return pico;
        }
        catch (Exception e)
        {
            LogBarra.Erro("NivelSom.Ler", e); // uma vez só: solta o medidor, e a próxima saída liga de novo
            Fechar();
            return null;
        }
    }

    public void Dispose() => Fechar();
}
