using Vitral.Core.Arquivos;

namespace Vitral.Core.Configuracao;

/// Lê e grava o config.json. Arquivo ausente ou corrompido vira o padrão (o app nunca deixa de abrir por isso); do
/// corrompido fica uma cópia ao lado. Preso por outro programa, a leitura segue com o último conteúdo bom e a mudança é
/// recusada: o padrão nunca é gravado por cima do que o usuário tinha.
/// <param name="registrar">O log das falhas: origem e erro. Não pode lançar.</param>
public sealed class ServicoConfig(string arquivo, Action<string, Exception>? registrar = null)
{
    /// Uma trava para todas as instâncias: o app tem um config.json só, aberto por vários serviços.
    private static readonly object Trava = new();

    private readonly ArquivoJson<ConfigApp> _json = new(arquivo, "as configurações", registrar);

    /// Nunca lança. Preso sem nunca ter sido lido, devolve o padrão: serve para mostrar, não para decidir o que apagar ou
    /// mudar no Windows (ver <see cref="LerOuFalhar"/>).
    public ConfigApp Ler()
    {
        try { return LerOuFalhar(); }
        catch (ArquivoIndisponivelException) { return ConfigApp.Padrao; }
    }

    /// Como <see cref="Ler"/>, mas lança <see cref="ArquivoIndisponivelException"/> quando não dá para saber o que está guardado.
    public ConfigApp LerOuFalhar()
    {
        lock (Trava) return _json.Ler() ?? ConfigApp.Padrao;
    }

    /// Lê, muda e grava de uma vez, sem outra thread no meio (o modo avião grava fora da thread da interface). Lança
    /// <see cref="ArquivoIndisponivelException"/>, com o arquivo intacto, se ele continuar preso. Quem muda o Windows grava
    /// antes de mudar.
    public void Atualizar(Func<ConfigApp, ConfigApp> mudar)
    {
        lock (Trava) _json.Atualizar(c => mudar(c ?? ConfigApp.Padrao));
    }

    /// Troca tudo. Para mudar uma parte, <see cref="Atualizar"/>.
    public void Gravar(ConfigApp c) => Atualizar(_ => c);

    /// Antes de uma mudança grande no Windows: lança já, com tudo como estava, se o que for feito não puder ser guardado.
    public void ConferirGravacao() => Atualizar(c => c);
}
