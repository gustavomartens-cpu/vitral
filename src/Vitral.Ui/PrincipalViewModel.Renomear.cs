using CommunityToolkit.Mvvm.Input;
using Vitral.Core.Perfis;

namespace Vitral.Ui;

/// Renomear perfil (spec de 01/01/2027).
public sealed partial class PrincipalViewModel
{
    /// O aviso de que o nome já é de um perfil, ou nulo. Vale a pasta: "a/b" gravaria por cima de "a_b".
    private string? NomeUsado(string nome, string? menos = null)
    {
        if (menos is not null && RepositorioPerfis.MesmaPasta(nome, menos)) return null;
        string? dono = Perfis.FirstOrDefault(p => RepositorioPerfis.MesmaPasta(p, nome));
        if (dono is null) return _perfis.Existe(nome) ? $"Já existe um perfil \"{nome}\"." : null; // um que não abre não está na lista
        return string.Equals(dono, nome, StringComparison.OrdinalIgnoreCase)
            ? $"Já existe um perfil \"{dono}\"." : $"\"{nome}\" usa a mesma pasta do perfil \"{dono}\". Escolha outro nome.";
    }

    /// <param name="nome">O perfil clicado na lista; nulo = o selecionado (menu "⋯").</param>
    [RelayCommand]
    private void RenomearPerfil(string? nome)
    {
        nome ??= Selecionado;
        if (nome is null) { _dialogos.Avisar("Escolha um perfil primeiro."); return; }
        if (Contagem is not null) { Mensagem = AvisoTesteEmCurso; return; }
        if (!_perfis.Existe(nome)) { _dialogos.Avisar($"O perfil \"{nome}\" não está mais no disco."); return; }

        string novo = nome;
        while (true)
        {
            if (_dialogos.PedirTexto($"Novo nome para \"{nome}\":", novo, "Renomear perfil")?.Trim() is not { Length: > 0 } digitado || digitado == nome) return;
            novo = digitado;
            if (NomeUsado(novo, menos: nome) is not { } aviso) break;
            _dialogos.Avisar(aviso);
        }
        if (Contagem is not null) { Mensagem = AvisoTesteEmCurso; return; } // começou pela bandeja, com a caixa aberta
        if (!Executar(() => { _servico.Renomear(nome, novo, PapeisEmUso()); return true; })) return;

        // Na própria linha, antes de a lista ser relida: trocar a linha soltaria a seleção, e a edição aberta se perderia.
        bool aberto = string.Equals(nome, Selecionado, StringComparison.OrdinalIgnoreCase);
        int i = Perfis.ToList().FindIndex(p => string.Equals(p, nome, StringComparison.OrdinalIgnoreCase));
        if (ItensPerfis.FirstOrDefault(p => string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase)) is { } linha) linha.Nome = novo;
        if (i >= 0) Perfis[i] = novo;
        if (aberto)
        {
            Reverter(novo); // troca a seleção sem recarregar nem perguntar
            EditorPapel.Renomear(novo);
        }
        PerfilAtivo = _servico.PerfilAtivo;
        RelerLista();
        Mensagem = $"“{nome}” agora se chama “{novo}”.";
    }
}
