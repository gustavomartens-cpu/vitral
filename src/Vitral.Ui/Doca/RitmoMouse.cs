namespace Vitral.Ui.Doca;

/// De quanto em quanto tempo ler o cursor com a doca se escondendo sozinha: rápido onde a resposta aparece (doca à mostra
/// ou cursor perto da borda), devagar no resto da tela, e nunca em tela cheia, que ganha da borda.
public static class RitmoMouse
{
    public const double PertoPx = 200;
    public static readonly TimeSpan Rapido = TimeSpan.FromMilliseconds(50), Lento = TimeSpan.FromMilliseconds(150);

    /// <param name="distanciaPx">Do cursor até a borda de baixo do monitor principal.</param>
    /// <returns>Nulo = parado.</returns>
    public static TimeSpan? Intervalo(bool visivel, bool telaCheia, double distanciaPx) =>
        telaCheia ? null : visivel || distanciaPx <= PertoPx ? Rapido : Lento;
}
