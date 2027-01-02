using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vitral.Core.Notificacoes;

namespace Vitral.Ui.Barra;

/// Uma linha do painel: um aviso, ou vários iguais juntos (Ids e Outras da mais recente para a mais antiga; Outras são os
/// horários sem o da mais recente, que é o Quando).
public sealed record LinhaPainelNotificacao(string Chave, string AppId, string NomeApp, string Titulo, string? Texto, string Quando,
    IReadOnlyList<uint> Ids, IReadOnlyList<string> Outras, bool Aberta)
{
    public int Quantas => Ids.Count;
    public bool Repetida => Ids.Count > 1;

    /// O que o leitor de tela fala na linha.
    public string Descricao =>
        string.Join(", ", new[] { NomeApp, Titulo, Texto, Quando, Repetida ? $"{Quantas} avisos iguais" : null }.Where(s => !string.IsNullOrEmpty(s))) + ". Abrir o app";

    public string DescricaoLimpar => Repetida ? $"Limpar os {Quantas} avisos iguais: {Titulo}" : $"Limpar: {Titulo}";
    public string DescricaoIguais => Aberta ? "Esconder os horários" : $"Mostrar os horários dos {Quantas} avisos iguais";
}

/// Um app no painel: as linhas à mostra, da mais recente para a mais antiga, e o botão do resto (nulo = não sobra nada).
public sealed record GrupoPainelNotificacao(string AppId, string NomeApp, IReadOnlyList<LinhaPainelNotificacao> Linhas, string? TextoMais, bool Inteiro, bool PodeLimparTodos)
{
    public string DescricaoLimpar => $"Limpar os avisos de {NomeApp}";
    public string DescricaoMais => $"{TextoMais} de {NomeApp}";
}

/// O painel que desce do sino do notch (spec de 01/01/2027): um cartão por app, avisos iguais juntos, com limpar (a linha,
/// o app, tudo), abrir o app e a central do Windows. Quem fala com o Windows é o App, pelos eventos.
public sealed partial class PainelNotificacoesViewModel(Func<DateTimeOffset> agora) : ObservableObject
{
    private const int LinhasPorApp = 3;

    // O que o usuário abriu, por chave: sobrevive às leituras novas e some com o aviso.
    private readonly HashSet<string> _linhasAbertas = [];
    private readonly HashSet<string> _appsInteiros = new(StringComparer.OrdinalIgnoreCase);
    private (EstadoNotificacoes Estado, IReadOnlyList<NotificacaoApp> Lista) _ultima = (EstadoNotificacoes.Ligado, []);

    [ObservableProperty] private IReadOnlyList<GrupoPainelNotificacao> _grupos = [];
    [ObservableProperty] private string? _textoEstado;
    [ObservableProperty] private bool _vazio;
    [ObservableProperty] private bool _temAvisos;
    [ObservableProperty] private string _cabecalho = "NOTIFICAÇÕES";

    public event Action<IReadOnlyList<uint>>? PediuLimpar;
    public event Action<string>? PediuLimparApp;
    public event Action? PediuLimparTudo;
    public event Action<string>? PediuAbrirApp;
    public event Action? PediuCentral;

    public void Atualizar(EstadoNotificacoes estado, IReadOnlyList<NotificacaoApp> notificacoes)
    {
        _ultima = (estado, notificacoes);
        var t = agora();
        var linhasVivas = new HashSet<string>();
        var appsComSobra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var grupos = estado == EstadoNotificacoes.Ligado
            ? RegrasNotificacoes.Agrupar(notificacoes).Select(g => Grupo(g, t, linhasVivas, appsComSobra)).ToList()
            : [];
        _linhasAbertas.IntersectWith(linhasVivas);
        _appsInteiros.IntersectWith(appsComSobra);

        int quantos = estado == EstadoNotificacoes.Ligado ? notificacoes.Count : 0;
        TextoEstado = RegrasNotificacoes.Texto(estado);
        Vazio = estado == EstadoNotificacoes.Ligado && grupos.Count == 0;
        TemAvisos = quantos > 0;
        Cabecalho = quantos > 0 ? $"NOTIFICAÇÕES · {quantos}" : "NOTIFICAÇÕES";
        Grupos = grupos; // por último: quem escuta os grupos lê o resto já certo
    }

    private GrupoPainelNotificacao Grupo(GrupoNotificacoes g, DateTimeOffset t, HashSet<string> linhasVivas, HashSet<string> appsComSobra)
    {
        var linhas = RegrasNotificacoes.JuntarIguais(g.Itens).Select(iguais => Linha(g, iguais, t, linhasVivas)).ToList();
        int sobra = linhas.Count - LinhasPorApp;
        if (sobra > 0) appsComSobra.Add(g.AppId);
        bool inteiro = _appsInteiros.Contains(g.AppId);
        return new GrupoPainelNotificacao(g.AppId, g.NomeApp, inteiro ? linhas : linhas.Take(LinhasPorApp).ToList(),
            sobra <= 0 ? null : inteiro ? "Mostrar menos" : $"Mais {sobra}", inteiro && sobra > 0, g.Itens.Count > 1);
    }

    private LinhaPainelNotificacao Linha(GrupoNotificacoes g, IReadOnlyList<NotificacaoApp> iguais, DateTimeOffset t, HashSet<string> linhasVivas)
    {
        var (titulo, texto) = (Limpo(iguais[0].Titulo), Limpo(iguais[0].Texto));
        string chave = $"{g.AppId}\n{titulo}\n{texto}";
        if (iguais.Count > 1) linhasVivas.Add(chave);
        // Aviso sem título: o texto sobe; sem nada, o nome do app.
        if (titulo is null) (titulo, texto) = (texto ?? g.NomeApp, null);
        return new LinhaPainelNotificacao(chave, g.AppId, g.NomeApp, titulo, texto, RegrasNotificacoes.HaQuanto(iguais[0].Chegou, t),
            iguais.Select(n => n.Id).ToList(), iguais.Skip(1).Select(n => RegrasNotificacoes.HaQuanto(n.Chegou, t)).ToList(),
            iguais.Count > 1 && _linhasAbertas.Contains(chave));
    }

    private static string? Limpo(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static void Alternar(HashSet<string> conjunto, string chave)
    {
        if (!conjunto.Remove(chave)) conjunto.Add(chave);
    }

    [RelayCommand]
    private void AlternarIguais(LinhaPainelNotificacao linha)
    {
        Alternar(_linhasAbertas, linha.Chave);
        Atualizar(_ultima.Estado, _ultima.Lista);
    }

    [RelayCommand]
    private void AlternarMais(GrupoPainelNotificacao grupo)
    {
        Alternar(_appsInteiros, grupo.AppId);
        Atualizar(_ultima.Estado, _ultima.Lista);
    }

    [RelayCommand] private void Limpar(LinhaPainelNotificacao linha) => PediuLimpar?.Invoke(linha.Ids);
    [RelayCommand] private void LimparApp(GrupoPainelNotificacao grupo) => PediuLimparApp?.Invoke(grupo.AppId);
    [RelayCommand] private void LimparTudo() => PediuLimparTudo?.Invoke();
    [RelayCommand] private void AbrirApp(LinhaPainelNotificacao linha) => PediuAbrirApp?.Invoke(linha.AppId);
    [RelayCommand] private void AbrirCentral() => PediuCentral?.Invoke();
}
