using Vitral.Core.Arquivos;
using Vitral.Core.Configuracao;
using Vitral.Core.Perfis;

namespace Vitral.Core.Barra;

/// Estado aplicado da doca (config.json) e a troca com a barra do Windows (spec da doca §4).
/// Ao ligar, guarda o "ocultar automaticamente" do Windows e o liga (libera a área da barra); ao desligar, encerrar ou
/// abrir com a doca desligada depois de um travamento, mostra a barra do Windows e devolve o que estava guardado.
public sealed class EstadoDoca(IControleDoca controle, IBarraDoWindows barraWindows, ServicoConfig config)
{
    public BarraBaixoPerfil Atual() => config.Ler().BarraBaixo ?? BarraBaixoPerfil.Desligada;

    /// Nulo é "não mexer".
    public void Aplicar(BarraBaixoPerfil? estado)
    {
        if (estado is null) return;
        var atual = config.LerOuFalhar().BarraBaixo ?? BarraBaixoPerfil.Desligada;
        bool estava = atual.Visivel;
        // "Esconder automaticamente" nulo mantém o aplicado (spec de 17/11/2026 §5); o controle recebe sempre o valor.
        // Desligada, guarda a escolha para a próxima vez que um perfil ligar a doca com "não mexer" (revisão final, M3).
        estado = estado with { EsconderAutomatico = estado.EsconderAutomatico ?? atual.EsconderAutomatico ?? (estado.Visivel ? false : null) };
        // Tudo gravado antes de mexer no Windows: se não gravar, nada muda; numa queda no meio, a abertura seguinte acerta.
        bool guardar = estado.Visivel && !estava;
        bool ocultar = guardar && (barraWindows.OcultarAutomatico() ?? false);
        config.Atualizar(c => c with { BarraBaixo = estado, OcultarAutomaticoAntesDaDoca = guardar ? ocultar : c.OcultarAutomaticoAntesDaDoca });
        if (guardar) barraWindows.DefinirOcultarAutomatico(true);
        if (estado.Visivel) Ligar(estado);
        else if (estava) Desligar();
        else controle.Aplicar(estado);
    }

    /// Um perfil (ou um Voltar) gravou o "ocultar automaticamente" com a doca ligada: o valor fica guardado para quando
    /// a doca desligar e o Windows continua com ele ligado (a doca precisa). Devolve false com a doca desligada.
    public bool AbsorverOcultarAutomatico(bool ocultar)
    {
        if (!Atual().Visivel) return false;
        config.Atualizar(c => c with { OcultarAutomaticoAntesDaDoca = ocultar });
        barraWindows.DefinirOcultarAutomatico(true);
        return true;
    }

    /// Ao abrir o App: liga se estava ligada; senão garante a barra do Windows (e desfaz o que um travamento deixou).
    public void AoIniciar()
    {
        var atual = Atual();
        if (atual.Visivel)
        {
            // Sem onde guardar o valor do Windows, ele fica como está: a doca liga, e só a faixa da barra continua reservada.
            if (GarantirOcultarGuardado() && barraWindows.OcultarAutomatico() != true) barraWindows.DefinirOcultarAutomatico(true);
            Ligar(atual with { EsconderAutomatico = atual.EsconderAutomatico ?? false });
            return;
        }
        barraWindows.Mostrar();
        Restaurar();
    }

    /// Ao fechar o App: a doca some com ele, então a barra do Windows volta; o perfil continua com a doca.
    public void Encerrar()
    {
        if (!Atual().Visivel) return;
        Desligar();
    }

    /// Processo caindo com a interface travada: só o que não passa pelas janelas da doca. Pode vir de outra thread.
    public void DevolverWindows()
    {
        barraWindows.Mostrar();
        Restaurar();
    }

    private bool GarantirOcultarGuardado()
    {
        if (config.Ler().OcultarAutomaticoAntesDaDoca is not null) return true;
        bool ocultar = barraWindows.OcultarAutomatico() ?? false;
        try { config.Atualizar(c => c with { OcultarAutomaticoAntesDaDoca = ocultar }); return true; }
        catch (ArquivoIndisponivelException) { return false; }
    }

    private void Ligar(BarraBaixoPerfil estado)
    {
        barraWindows.Esconder();
        controle.Aplicar(estado);
    }

    private void Desligar()
    {
        controle.Aplicar(BarraBaixoPerfil.Desligada);
        barraWindows.Mostrar();
        Restaurar();
    }

    private void Restaurar()
    {
        if (config.Ler().OcultarAutomaticoAntesDaDoca is not { } antes) return;
        barraWindows.DefinirOcultarAutomatico(antes);
        // O Windows já voltou. Se a marca não sair, a próxima abertura a usa ou devolve o mesmo valor de novo.
        try { config.Atualizar(c => c with { OcultarAutomaticoAntesDaDoca = null }); }
        catch (ArquivoIndisponivelException) { }
    }
}
