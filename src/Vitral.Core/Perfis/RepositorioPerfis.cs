using Vitral.Core.Papel;

namespace Vitral.Core.Perfis;

/// Perfis em disco: <pasta>\<nome do perfil, sem caracteres inválidos>\perfil.json.
public sealed class RepositorioPerfis(string pastaPerfis)
{
    public string Pasta { get; } = pastaPerfis;

    /// Nomes dos perfis válidos. Um perfil.json ilegível é ignorado aqui (não pode impedir o app de abrir);
    /// ao tentar carregá-lo, <see cref="Carregar"/> mostra o erro.
    public IReadOnlyList<string> Nomes() =>
        Directory.Exists(Pasta)
            ? Directory.GetDirectories(Pasta)
                .Select(d => Path.Combine(d, "perfil.json"))
                .Where(File.Exists)
                .Select(NomeSeValido)
                .OfType<string>()
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .ToList()
            : [];

    private static string? NomeSeValido(string arquivo)
    {
        try { return PerfilJson.Ler(File.ReadAllText(arquivo)).Nome; }
        catch (Exception e) when (e is PerfilInvalidoException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// Há um perfil nessa pasta, mesmo que ele não abra: o nome está usado.
    public bool Existe(string nome) => File.Exists(ArquivoDe(nome));

    public Perfil Carregar(string nome)
    {
        string arquivo = ArquivoDe(nome);
        if (!File.Exists(arquivo)) throw new FileNotFoundException($"Perfil \"{nome}\" não encontrado.", arquivo);
        return PerfilJson.Ler(File.ReadAllText(arquivo));
    }

    public void Salvar(Perfil p)
    {
        string arquivo = ArquivoDe(p.Nome);
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        // Temporário e troca: uma queda no meio não deixa o perfil.json pela metade.
        string tmp = arquivo + ".tmp";
        File.WriteAllText(tmp, PerfilJson.Escrever(p));
        File.Move(tmp, arquivo, overwrite: true);
    }

    /// Nome da pasta de um perfil: caracteres inválidos em nome de arquivo viram "_". Um nome vazio ou só de pontos também:
    /// para o Windows, "." e ".." são outras pastas.
    public static string NomeDePasta(string nome)
    {
        var invalidos = Path.GetInvalidFileNameChars();
        string pasta = new(nome.Trim().Select(c => invalidos.Contains(c) ? '_' : c).ToArray());
        return pasta.Trim('.', ' ').Length == 0 ? new string('_', Math.Max(1, pasta.Length)) : pasta;
    }

    // ---- imagens do papel de parede: <pasta do perfil>\papel\<hash>.<ext> ----

    private string PastaDeImagens(string perfil) => Path.Combine(Pasta, NomeDePasta(perfil), "papel");

    /// O caminho completo da imagem do perfil; nulo se ela não existe ou se o nome não é um dos que o Vitral dá.
    public string? CaminhoDaImagem(string perfil, string nome) =>
        ArquivoImagem.NomeValido(nome) && Path.Combine(PastaDeImagens(perfil), nome) is var c && File.Exists(c) ? c : null;

    /// Copia a imagem para a pasta do perfil e devolve o nome dela.
    public string GuardarImagem(string perfil, string origem)
    {
        if (new FileInfo(origem).Length > ArquivoImagem.TamanhoMaximo) throw new PerfilInvalidoException("A imagem passa de 60 MB.");
        byte[] conteudo = File.ReadAllBytes(origem);
        string extensao = ArquivoImagem.Extensao(conteudo) ?? throw new PerfilInvalidoException("Use uma imagem JPG, PNG ou BMP.");
        string nome = ArquivoImagem.Hash(conteudo) + extensao;
        GravarImagem(perfil, nome, conteudo);
        return nome;
    }

    internal void GravarImagem(string perfil, string nome, byte[] conteudo)
    {
        if (CaminhoDaImagem(perfil, nome) is not null) return; // o nome é o hash: já é a mesma
        string destino = Path.Combine(PastaDeImagens(perfil), nome);
        Directory.CreateDirectory(PastaDeImagens(perfil));
        File.WriteAllBytes(destino + ".tmp", conteudo);
        File.Move(destino + ".tmp", destino, overwrite: true);
    }

    /// Apaga as imagens que o perfil salvo não usa mais, menos as que estão na tela.
    public void LimparImagens(Perfil p, IReadOnlyCollection<string> naTela)
    {
        string pasta = PastaDeImagens(p.Nome);
        if (!Directory.Exists(pasta)) return;
        var usadas = p.Papel?.Imagens().ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        foreach (var f in Directory.GetFiles(pasta))
            if (!usadas.Contains(Path.GetFileName(f)) && !naTela.Contains(f, StringComparer.OrdinalIgnoreCase)) File.Delete(f);
    }

    public bool TemImagens(string perfil) =>
        PastaDeImagens(perfil) is var p && Directory.Exists(p) && Directory.EnumerateFiles(p).Any();

    // ---- excluir (spec de 01/01/2027) ----

    /// Manda a pasta do perfil para a Lixeira (<paramref name="lixeira"/> lança se não puder, sem apagar nada). Uma imagem
    /// dele que está em uso volta ao mesmo caminho, para a tela não mudar; <see cref="LimparSobras"/> a tira depois.
    public void Excluir(string nome, Action<string> lixeira, IReadOnlyCollection<string> emUso)
    {
        if (!Existe(nome)) throw new FileNotFoundException($"Perfil \"{nome}\" não encontrado.", ArquivoDe(nome));
        string pasta = Path.GetDirectoryName(ArquivoDe(nome))!, guardada = $"{pasta}.{Guid.NewGuid():N}";
        // Cinto de segurança: só uma pasta de perfil, nunca a de todos nem nada fora dela.
        if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(pasta)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(Pasta)), StringComparison.OrdinalIgnoreCase))
            throw new IOException("A pasta desse perfil está fora do lugar. Nada foi apagado.");
        string imagens = PastaDeImagens(nome);
        var ficam = Directory.Exists(imagens) ? Directory.GetFiles(imagens).Where(f => EmUso(f, emUso)).ToList() : [];
        try
        {
            if (ficam.Count > 0) Directory.CreateDirectory(Path.Combine(guardada, "papel"));
            foreach (string f in ficam) File.Copy(f, Path.Combine(guardada, "papel", Path.GetFileName(f)));
            lixeira(pasta);
            if (Existe(nome)) throw new IOException("O Windows não mandou o perfil para a Lixeira.");
        }
        finally
        {
            try
            {
                if (ficam.Count > 0 && !Directory.Exists(pasta)) Directory.Move(guardada, pasta);
                else if (Directory.Exists(guardada)) Directory.Delete(guardada, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* a limpeza da próxima abertura a tira */ }
        }
    }

    /// Pelo caminho inteiro: num perfil chamado "Teste.", o Windows cria a pasta "Teste", e o caminho guardado fica com o ponto.
    private static bool EmUso(string arquivo, IReadOnlyCollection<string> emUso) =>
        emUso.Any(u => u.Length > 0 && string.Equals(Path.GetFullPath(u), Path.GetFullPath(arquivo), StringComparison.OrdinalIgnoreCase));

    /// Apaga as pastas que só têm imagens dadas pelo Vitral, sem perfil.json, quando nenhuma está em uso: são de perfis
    /// excluídos com a imagem ainda na tela. Qualquer outra coisa na pasta a deixa como está.
    public void LimparSobras(IReadOnlyCollection<string> emUso)
    {
        if (!Directory.Exists(Pasta)) return;
        foreach (string pasta in Directory.GetDirectories(Pasta))
        {
            try
            {
                string imagens = Path.Combine(pasta, "papel");
                if (Directory.GetFileSystemEntries(pasta) is not [var unica] || !Directory.Exists(imagens) || !Path.GetFileName(unica).Equals("papel", StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.GetFileSystemEntries(imagens).All(f => File.Exists(f) && ArquivoImagem.NomeValido(Path.GetFileName(f)) && !EmUso(f, emUso)))
                    Directory.Delete(pasta, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* fica para a próxima */ }
        }
    }

    private string ArquivoDe(string nome) => Path.Combine(Pasta, NomeDePasta(nome), "perfil.json");
}
