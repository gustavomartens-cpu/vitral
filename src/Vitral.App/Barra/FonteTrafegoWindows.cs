using System.Net.NetworkInformation;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// Os bytes que passaram pela placa da conexão principal. A placa só é procurada quando a conexão muda.
internal sealed class FonteTrafegoWindows(Func<Guid?> placaPrincipal) : IFonteTrafego
{
    private Guid? _id;
    private NetworkInterface? _placa;

    public ContadorTrafego? Ler()
    {
        try
        {
            if (placaPrincipal() is not { } id) { _id = null; _placa = null; return null; }
            if (id != _id)
            {
                _id = id;
                _placa = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(p => Guid.TryParse(p.Id, out var g) && g == id);
            }
            if (_placa is null) return null;
            var e = _placa.GetIPStatistics();
            return new ContadorTrafego(_placa.Id, e.BytesReceived, e.BytesSent);
        }
        catch (Exception e)
        {
            LogBarra.Erro("Trafego.Ler", e);
            _placa = null; // não repete o erro a cada segundo; volta quando a conexão mudar
            return null;
        }
    }
}
