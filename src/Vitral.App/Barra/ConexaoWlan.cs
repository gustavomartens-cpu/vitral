using System.Runtime.InteropServices;

namespace Vitral.App.Barra;

/// A antena em que o PC está conectado agora (wlanapi). O Windows.Devices.WiFi só lista as redes por perto, e duas antenas com
/// o mesmo nome podem ter bandas diferentes: é o endereço daqui que diz qual delas é.
internal static partial class ConexaoWlan
{
    /// <param name="Endereco">"aa:bb:cc:dd:ee:ff".</param>
    /// <param name="Padrao">dot11_phy_type.</param>
    public sealed record Antena(string Endereco, int Padrao, long BitsPorSegundo);

    private const int ConexaoAtual = 7; // wlan_intf_opcode_current_connection

    // WLAN_CONNECTION_ATTRIBUTES: estado e modo (8), nome do perfil (512) e a associação.
    private const int InicioAssociacao = 8 + 512;
    private const int InicioEndereco = InicioAssociacao + 36 + 4, InicioPadrao = InicioEndereco + 8, InicioRecepcao = InicioPadrao + 12;

    [LibraryImport("wlanapi.dll")] private static partial int WlanOpenHandle(uint versao, IntPtr reservado, out uint negociada, out IntPtr cliente);
    [LibraryImport("wlanapi.dll")] private static partial int WlanCloseHandle(IntPtr cliente, IntPtr reservado);
    [LibraryImport("wlanapi.dll")] private static partial int WlanQueryInterface(IntPtr cliente, in Guid placa, int pergunta, IntPtr reservado,
        out int tamanho, out IntPtr dados, IntPtr tipo);
    [LibraryImport("wlanapi.dll")] private static partial void WlanFreeMemory(IntPtr memoria);

    /// Null desconectado, sem permissão de localização ou em falha.
    public static Antena? Ler(Guid placa)
    {
        if (WlanOpenHandle(2, IntPtr.Zero, out _, out var cliente) != 0) return null;
        try
        {
            if (WlanQueryInterface(cliente, placa, ConexaoAtual, IntPtr.Zero, out int tamanho, out var dados, IntPtr.Zero) != 0) return null;
            try
            {
                if (tamanho < InicioRecepcao + 4) return null;
                var endereco = new byte[6];
                Marshal.Copy(dados + InicioEndereco, endereco, 0, 6);
                return new Antena(string.Join(':', endereco.Select(b => b.ToString("x2"))), Marshal.ReadInt32(dados, InicioPadrao),
                    (uint)Marshal.ReadInt32(dados, InicioRecepcao) * 1000L);
            }
            finally { WlanFreeMemory(dados); }
        }
        finally { _ = WlanCloseHandle(cliente, IntPtr.Zero); }
    }
}
