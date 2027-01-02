namespace Vitral.Ui.Barra;

/// 20 envios por segundo na média. As janelas de som vêm a cada 20 ms: contar 50 ms desde o último envio daria um a cada
/// 60, então o próximo horário segue a grade de 50 ms.
public sealed class RitmoEnvio
{
    private const long IntervaloMs = 50;
    private long _proximo;

    public bool Deve(long agoraMs)
    {
        if (agoraMs < _proximo) return false;
        _proximo = agoraMs - _proximo >= IntervaloMs ? agoraMs + IntervaloMs : _proximo + IntervaloMs; // pausa: recomeça daqui
        return true;
    }
}
