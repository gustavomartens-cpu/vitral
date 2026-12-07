using Vitral.Core.Doca;
using System.Diagnostics;
using Vitral.App.Barra;
using Vitral.Ui.Doca;

namespace Vitral.App.Doca;

/// Ações da doca que saem para o Windows: o menu Iniciar e a pesquisa pelas teclas, os apps pelo shell.
internal sealed class AtalhosDoca : IAtalhosDoca
{
    public void Iniciar() => Atalhos.Win();

    public void Pesquisar() => Atalhos.Pesquisa();

    public void Abrir(Fixado fixado) => Executar(fixado.Caminho, "AtalhosDoca.Abrir");

    public void NovaJanela(string executavel) => Executar(executavel, "AtalhosDoca.NovaJanela");

    public void AbrirCom(string executavel, IReadOnlyList<string> arquivos)
    {
        try
        {
            var info = new ProcessStartInfo(executavel) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(executavel) ?? "" };
            foreach (var a in arquivos) info.ArgumentList.Add(a);
            Process.Start(info)?.Dispose();
        }
        catch (Exception e) { LogBarra.Erro("AtalhosDoca.AbrirCom", e); }
    }

    private static void Executar(string caminho, string onde)
    {
        try { Process.Start(new ProcessStartInfo(PacoteDaLoja.ComoAbrir(caminho, IdDoApp)) { UseShellExecute = true }); }
        catch (Exception e) { LogBarra.Erro(onde, e); }
    }

    /// O AppUserModelID do app que o pacote mostra no Iniciar (os outros do pacote são ajudantes, como o "SpotifyCli").
    private static string? IdDoApp(string familia)
    {
        try
        {
            return new Windows.Management.Deployment.PackageManager().FindPackagesForUser(string.Empty, familia)
                .SelectMany(p => p.GetAppListEntries()).Select(e => e.AppUserModelId).FirstOrDefault();
        }
        catch (Exception e) when (e is not OutOfMemoryException) { LogBarra.Erro("AtalhosDoca.IdDoApp", e); return null; }
    }
}
