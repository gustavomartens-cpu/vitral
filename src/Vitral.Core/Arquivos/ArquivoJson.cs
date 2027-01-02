using System.Security.Cryptography;
using System.Text.Json;

namespace Vitral.Core.Arquivos;

/// O arquivo existe, mas não deu para ler ou gravar (em uso por outro programa, sem permissão, disco cheio). Nada mudou nele.
public sealed class ArquivoIndisponivelException(string mensagem, Exception causa) : IOException(mensagem, causa);

/// Um JSON do Vitral que é lido, mudado e regravado inteiro. Quem não conseguiu ler não pode gravar: o que iria para o
/// disco seria o padrão, por cima do que o usuário tinha. Não cuida de threads: a trava é de quem usa.
/// <param name="oQue">Como chamar o arquivo nas mensagens ("as configurações").</param>
/// <param name="registrar">O log: origem e erro. Não pode lançar.</param>
internal sealed class ArquivoJson<T>(string arquivo, string oQue, Action<string, Exception>? registrar) where T : class
{
    private const int Tentativas = 5;
    private static readonly TimeSpan Espera = TimeSpan.FromMilliseconds(100); // no pior caso, 0,4 s na thread da interface

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// O último conteúdo bom lido ou gravado: vale enquanto o arquivo estiver preso ou corrompido.
    private T? _conhecido;
    private bool _corrompido;
    private bool _desistiu;
    private Type? _falhaRegistrada;

    /// Nulo se o arquivo não existe ou está corrompido. Preso, devolve o último conteúdo bom; sem nenhum, espera um pouco (só
    /// na primeira vez, para quem lê em sequência não somar esperas) e lança <see cref="ArquivoIndisponivelException"/>.
    public T? Ler()
    {
        try { return LerDoDisco(_conhecido is not null || _desistiu ? 1 : Tentativas); }
        catch (ArquivoIndisponivelException) when (_conhecido is not null) { return _conhecido; }
    }

    /// Lê, muda e grava. Lança <see cref="ArquivoIndisponivelException"/> sem tocar no arquivo se ele não puder ser lido ou trocado.
    public void Atualizar(Func<T?, T> mudar) => Gravar(mudar(LerDoDisco(Tentativas)));

    private T? LerDoDisco(int tentativas)
    {
        _corrompido = false;
        string texto;
        try { texto = Insistir(() => File.ReadAllText(arquivo), tentativas); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            (_conhecido, _desistiu, _falhaRegistrada) = (null, false, null);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _desistiu = true;
            RegistrarLeitura(e);
            throw Falha("ler", e);
        }
        _desistiu = false;
        try
        {
            _conhecido = JsonSerializer.Deserialize<T>(texto, Opcoes) ?? throw new JsonException("O arquivo não tem conteúdo.");
            _falhaRegistrada = null;
        }
        catch (JsonException e)
        {
            _corrompido = true;
            RegistrarLeitura(e);
        }
        return _conhecido;
    }

    /// Grava num temporário e troca, para uma queda no meio não deixar o arquivo pela metade.
    private void Gravar(T valor)
    {
        string tmp = arquivo + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo))!);
            if (_corrompido) Insistir(GuardarCorrompido, Tentativas); // sem a cópia, o original não é trocado
            Insistir(() => { File.WriteAllText(tmp, JsonSerializer.Serialize(valor, Opcoes)); return true; }, Tentativas);
            Insistir(() => { File.Move(tmp, arquivo, overwrite: true); return true; }, Tentativas);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(tmp); }
            catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException) { /* a próxima gravação o troca */ }
            registrar?.Invoke($"Gravar {Path.GetFileName(arquivo)}", e);
            throw Falha("gravar", e);
        }
        (_conhecido, _corrompido) = (valor, false);
    }

    /// config.json vira config.corrompido-1A2B3C4D.json, ao lado. O nome vem do conteúdo: tentar de novo não junta cópias.
    private bool GuardarCorrompido()
    {
        byte[] conteudo = File.ReadAllBytes(arquivo);
        string nome = $"{Path.GetFileNameWithoutExtension(arquivo)}.corrompido-{Convert.ToHexString(SHA256.HashData(conteudo))[..8]}{Path.GetExtension(arquivo)}";
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(arquivo))!, nome), conteudo);
        return true;
    }

    /// Antivírus, backup e editor seguram um arquivo por um instante. O que não existe não volta: esse sai na hora.
    private static TResultado Insistir<TResultado>(Func<TResultado> acao, int tentativas)
    {
        for (int vez = 1; ; vez++)
        {
            try { return acao(); }
            catch (Exception e) when (vez < tentativas && (e is IOException or UnauthorizedAccessException)
                && e is not (FileNotFoundException or DirectoryNotFoundException)) { Thread.Sleep(Espera); }
        }
    }

    /// Uma vez por motivo, até uma leitura dar certo: o arquivo é lido a toda hora, e o log encheria.
    private void RegistrarLeitura(Exception e)
    {
        if (_falhaRegistrada == e.GetType()) return;
        _falhaRegistrada = e.GetType();
        registrar?.Invoke($"Ler {Path.GetFileName(arquivo)}", e);
    }

    private ArquivoIndisponivelException Falha(string verbo, Exception e) =>
        new($"Não deu para {verbo} {oQue} do Vitral. Outro programa pode estar usando o arquivo: tente de novo daqui a pouco.\n({e.Message})", e);
}
