namespace Vitral.Core.Configuracao;

/// Um "Testar" que ainda não foi confirmado nem cancelado. <see cref="Retrato"/> é o arquivo do retrato
/// salvo antes do teste: se o app morrer no meio, ao abrir de novo volta a ele.
public sealed record TesteEmAndamento(string Perfil, string Retrato);

/// Uma troca de nome de perfil que não terminou: o app morreu no meio, e ela é concluída ao abrir.
public sealed record Renomeacao(string De, string Para);

/// Preferências do app (%LOCALAPPDATA%\Vitral\config.json). <see cref="BarraTopo"/> é o estado aplicado da barra do topo.
public sealed record ConfigApp(string? PerfilAtivo, bool IniciarComWindows, TesteEmAndamento? TesteEmAndamento,
    Perfis.BarraTopoPerfil? BarraTopo = null, IReadOnlyList<string>? IconesVisiveis = null,
    Perfis.BarraBaixoPerfil? BarraBaixo = null, bool? OcultarAutomaticoAntesDaDoca = null, Perfis.AparenciaPerfil? Aparencia = null, Perfis.FormasPerfil? Formas = null,
    Agenda.AgendaConfig? Agenda = null, Iniciar.IniciarPerfil? Iniciar = null, IReadOnlyList<string>? BannersDesligados = null,
    IReadOnlyDictionary<string, bool>? RadiosAntesDoAviao = null, Papel.PapelAplicado? Papel = null, Renomeacao? Renomeando = null)
{
    public static ConfigApp Padrao { get; } = new(null, true, null);
}
