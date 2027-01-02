using CommunityToolkit.Mvvm.Input;

namespace Vitral.Ui;

/// Excluir perfil e reler a lista (spec de excluir perfil, 01/01/2027).
public sealed partial class PrincipalViewModel
{
    private const string AvisoEmUso = "Este perfil está em uso. Aplique outro ou use Desfazer antes.";

    /// Manda uma pasta para a Lixeira do Windows, ou lança sem apagar nada. O App liga.
    public Action<string> MandarParaLixeira { get; set; } = _ => throw new InvalidOperationException("A Lixeira não está disponível.");

    /// <param name="nome">O perfil clicado na lista; nulo = o selecionado (menu "⋯").</param>
    [RelayCommand]
    private void ExcluirPerfil(string? nome)
    {
        nome ??= Selecionado;
        if (nome is null) { _dialogos.Avisar("Escolha um perfil primeiro."); return; }
        if (!PodeExcluir(nome)) return;

        bool aberto = string.Equals(nome, Selecionado, StringComparison.OrdinalIgnoreCase);
        bool noDisco = _perfis.Existe(nome); // o aberto fica na lista mesmo apagado pelo Explorer (RelerLista)
        string texto = !noDisco ? "Ele já não está no disco: só sai da lista." : _perfis.TemImagens(nome)
            ? "Ele vai para a Lixeira do Windows, junto com a cópia da imagem do papel de parede. Seu arquivo original não é apagado."
            : "Ele vai para a Lixeira do Windows.";
        if (aberto && TemAlteracoes) texto += "\nAs alterações não salvas serão perdidas.";
        if (!_dialogos.ConfirmarExclusao($"Excluir o perfil \"{nome}\"?", texto)) return;
        if (!PodeExcluir(nome)) return; // pela bandeja, ele pode ter entrado em uso com a pergunta aberta

        int i = Perfis.ToList().FindIndex(p => string.Equals(p, nome, StringComparison.OrdinalIgnoreCase));
        string? vizinho = Perfis.ElementAtOrDefault(i + 1) ?? Perfis.ElementAtOrDefault(i - 1);
        if (noDisco && !Executar(() => { _perfis.Excluir(nome, MandarParaLixeira, PapeisEmUso()); return true; })) return;

        _mantemGaleria = true;
        try
        {
            if (aberto)
            {
                // Antes de a linha sair: a lista soltaria a seleção, e a edição que se perde já foi avisada.
                MarcarSemAlteracoes();
                Selecionado = vizinho;
                if (Selecionado != vizinho) Selecionado = null; // o vizinho não abriu
            }
            RelerLista(); // e não AtualizarLista: o aberto pode ter sumido do disco, e a edição dele fica
        }
        finally { _mantemGaleria = false; }
        Mensagem = noDisco ? $"“{nome}” foi para a Lixeira." : $"“{nome}” saiu da lista.";
    }

    private bool PodeExcluir(string nome)
    {
        if (Contagem is not null) { Mensagem = AvisoTesteEmCurso; return false; }
        if (Executar(() => (bool?)_servico.EmUso(nome)) is not { } emUso) return false; // não deu para saber: já avisou
        if (emUso) { _dialogos.Avisar(AvisoEmUso); return false; }
        return true;
    }

    /// A janela voltou à frente: um perfil restaurado da Lixeira aparece. O aberto fica na lista mesmo que tenha sumido do
    /// disco: tirá-lo soltaria a seleção e a edição.
    public void RelerLista()
    {
        try
        {
            var nomes = _perfis.Nomes();
            if (Selecionado is { } aberto && !nomes.Contains(aberto, StringComparer.OrdinalIgnoreCase))
                nomes = [.. nomes.Append(aberto).Order(StringComparer.CurrentCultureIgnoreCase)];
            Sincronizar(nomes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* fica a lista de antes */ }
    }

    /// Ao abrir: imagens de perfis excluídos que já saíram da tela.
    public void LimparSobras()
    {
        try { _perfis.LimparSobras(PapeisEmUso()); }
        catch (Exception e) when (e is not OutOfMemoryException) { /* o Windows não respondeu: fica para a próxima */ }
    }
}
