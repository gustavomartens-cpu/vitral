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
        Gravar(arquivo, p);
    }

    private static void Gravar(string arquivo, Perfil p)
    {
        // Temporário e troca: uma queda no meio não deixa o perfil.json pela metade.
        string tmp = arquivo + ".tmp";
        File.WriteAllText(tmp, PerfilJson.Escrever(p));
        try { Insistir(() => File.Move(tmp, arquivo, overwrite: true)); }
        catch { Tentar(() => File.Delete(tmp)); throw; }
    }

    /// Nome da pasta de um perfil: caracteres inválidos em nome de arquivo viram "_". Um nome vazio ou só de pontos também:
    /// para o Windows, "." e ".." são outras pastas.
    public static string NomeDePasta(string nome)
    {
        var invalidos = Path.GetInvalidFileNameChars();
        string pasta = new(nome.Trim().Select(c => invalidos.Contains(c) ? '_' : c).ToArray());
        string semFim = pasta.TrimEnd('.', ' ');
        if (semFim.Length == 0) return new string('_', Math.Max(1, pasta.Length));
        // Um ponto no fim o Windows tira sozinho; com mais de um, cada chamada dele entende uma pasta diferente.
        return semFim.Length < pasta.Length - 1 ? semFim : pasta;
    }

    /// Nomes diferentes podem dar na mesma pasta: "a/b" e "a_b", ou "Teste" e "Teste." (o Windows tira o ponto do fim).
    public static bool MesmaPasta(string a, string b)
    {
        static string Pasta(string nome) => NomeDePasta(nome).TrimEnd('.', ' ');
        return string.Equals(Pasta(a), Pasta(b), StringComparison.OrdinalIgnoreCase);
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
            if (!usadas.Contains(Path.GetFileName(f)) && !EmUso(f, naTela)) File.Delete(f);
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
        if (!DentroDaPasta(pasta)) throw new IOException("A pasta desse perfil está fora do lugar. Nada foi apagado.");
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

    /// Cinto de segurança: só uma pasta de perfil, nunca a de todos nem nada fora dela.
    private bool DentroDaPasta(string pasta) =>
        string.Equals(Path.GetDirectoryName(Path.GetFullPath(pasta)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(Pasta)), StringComparison.OrdinalIgnoreCase);

    // ---- renomear (spec de 01/01/2027) ----

    /// Troca o nome e a pasta do perfil, ou lança e deixa tudo como estava. As imagens em uso ganham cópia no caminho antigo,
    /// para a tela não mudar; <see cref="LimparSobras"/> as tira depois.
    public void Renomear(string de, string para, IReadOnlyCollection<string> emUso)
    {
        var perfil = Carregar(de);
        string origem = Path.GetDirectoryName(ArquivoDe(de))!, destino = Path.GetDirectoryName(ArquivoDe(para))!;
        if (!DentroDaPasta(origem) || !DentroDaPasta(destino)) throw new IOException("A pasta desse perfil está fora do lugar. Nada mudou.");
        bool mesma = MesmaPasta(de, para);
        if (!mesma && Existe(para)) throw new IOException($"Já existe um perfil com a pasta de \"{para}\". Nada mudou.");
        bool ocupado = !mesma && Directory.Exists(destino);
        if (ocupado && !SoImagens(destino)) throw new IOException($"Já existe uma pasta \"{Path.GetFileName(destino)}\" entre os perfis. Nada mudou.");

        string sobra = $"{destino}.{Guid.NewGuid():N}";
        bool trocouNome = false, tirouSobra = false, mudou = false;
        try
        {
            // Antes de a sobra sair do lugar: se o app morrer no meio, as imagens dela já vão junto com o perfil.
            if (ocupado) foreach (string f in ImagensEmUso(destino, destino, emUso)) CopiarImagem(f, origem);
            trocouNome = true;
            Gravar(ArquivoDe(de), perfil with { Nome = para });
            if (ocupado) { Insistir(() => Directory.Move(destino, sobra)); tirouSobra = true; }
            if (!mesma) { Insistir(() => Directory.Move(origem, destino)); mudou = true; }
            if (Carregar(para).Nome != para) throw new IOException("O Windows não aceitou esse nome. Nada mudou.");
            ReporEmUso(de, para, emUso);
        }
        catch
        {
            if (mudou) { Tentar(() => Apagar(origem)); Tentar(() => Insistir(() => Directory.Move(destino, origem))); } // no lugar antigo só há cópias
            if (tirouSobra) Tentar(() => Insistir(() => Directory.Move(sobra, destino)));
            if (trocouNome) Tentar(() => Gravar(ArquivoDe(de), perfil with { Nome = de }));
            throw;
        }
        // Daqui em diante a troca está feita: o que não der certo fica para a limpeza.
        Tentar(() => Apagar(sobra));
        // Só maiúsculas: o nome da pasta acompanha, se o Windows deixar.
        if (mesma && Path.GetFileName(origem) != Path.GetFileName(destino)) Tentar(() => Directory.Move(origem, destino));
    }

    /// As imagens do perfil que alguém ainda procura na pasta do nome antigo ganham cópia lá. Pode ser repetido.
    public void ReporEmUso(string de, string para, IReadOnlyCollection<string> emUso)
    {
        if (MesmaPasta(de, para)) return;
        string origem = Path.GetDirectoryName(ArquivoDe(de))!, destino = Path.GetDirectoryName(ArquivoDe(para))!;
        foreach (string f in ImagensEmUso(origem, destino, emUso)) CopiarImagem(f, origem);
    }

    /// O perfil abre por esse nome e é ele mesmo que está escrito dentro.
    public bool AbreComo(string nome)
    {
        try { return Carregar(nome).Nome == nome; }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }

    /// Antivírus, backup e indexador seguram um arquivo por um instante: tenta de novo antes de desistir.
    internal static void Insistir(Action acao)
    {
        for (int vez = 1; ; vez++)
        {
            try { acao(); return; }
            catch (Exception e) when (vez < 5 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(100); }
        }
    }

    private static void Tentar(Action acao)
    {
        try { acao(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static void Apagar(string pasta) { if (Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true); }

    /// As imagens que estão em <paramref name="onde"/> e que alguém procura em <paramref name="caminho"/>.
    private static List<string> ImagensEmUso(string caminho, string onde, IReadOnlyCollection<string> emUso) =>
        Directory.Exists(Path.Combine(onde, "papel"))
            ? [.. Directory.GetFiles(Path.Combine(onde, "papel")).Where(f => EmUso(Path.Combine(caminho, "papel", Path.GetFileName(f)), emUso))] : [];

    /// O nome é o hash: se já está lá, é a mesma.
    private static void CopiarImagem(string arquivo, string pasta)
    {
        string destino = Path.Combine(pasta, "papel", Path.GetFileName(arquivo));
        if (File.Exists(destino)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        // Num temporário: uma queda no meio da cópia deixaria meia imagem com o nome certo.
        string tmp = destino + ".tmp";
        try
        {
            File.Copy(arquivo, tmp, overwrite: true);
            Insistir(() => File.Move(tmp, destino));
        }
        catch { Tentar(() => File.Delete(tmp)); throw; }
    }

    /// Sobra de um perfil que saiu com a imagem na tela: só a pasta papel, com nomes de imagem dados pelo Vitral.
    private static bool SoImagens(string pasta)
    {
        string imagens = Path.Combine(pasta, "papel");
        return Directory.GetFileSystemEntries(pasta) is [var unica] && Directory.Exists(imagens) && Path.GetFileName(unica).Equals("papel", StringComparison.OrdinalIgnoreCase)
            && Directory.GetFileSystemEntries(imagens).All(f => File.Exists(f) && ArquivoImagem.NomeValido(Path.GetFileName(f)));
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
                if (SoImagens(pasta) && ImagensEmUso(pasta, pasta, emUso).Count == 0) Directory.Delete(pasta, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* fica para a próxima */ }
        }
    }

    private string ArquivoDe(string nome) => Path.Combine(Pasta, NomeDePasta(nome), "perfil.json");
}
