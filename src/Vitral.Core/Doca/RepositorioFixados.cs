using Vitral.Core.Arquivos;

namespace Vitral.Core.Doca;

/// O fixados.json da doca. Arquivo ausente ou corrompido devolve null (quem chama decide importar de novo); do corrompido
/// fica uma cópia ao lado. Preso por outro programa, ler e gravar lançam <see cref="ArquivoIndisponivelException"/>.
/// <param name="registrar">O log das falhas: origem e erro. Não pode lançar.</param>
public sealed class RepositorioFixados(string arquivo, Action<string, Exception>? registrar = null)
{
    private readonly ArquivoJson<List<Fixado>> _json = new(arquivo, "os fixados da doca", registrar);

    public IReadOnlyList<Fixado>? Ler() => _json.Ler();

    public void Gravar(IReadOnlyList<Fixado> lista) => _json.Atualizar(_ => [.. lista]);
}
