using System.IO.Compression;
using System.Text.Json;
using Vitral.Core.Papel;

namespace Vitral.Core.Perfis;

/// Arquivo .vitral: zip com manifest.json, perfis/<pasta>/perfil.json e as imagens em perfis/<pasta>/papel/. Sem caminhos da máquina (spec §4.4).
public static class Pacote
{
    private const int EsquemaManifest = 1;

    private sealed record Manifest(int Esquema, string VersaoApp, string BuildOrigem, List<string> Perfis);

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static void Exportar(RepositorioPerfis repo, IEnumerable<string> nomes, string destinoZip, string versaoApp, string build)
    {
        var perfis = nomes.Select(repo.Carregar).ToList(); // falha antes de criar o zip se algum não existir
        var imagens = perfis.SelectMany(p => (p.Papel?.Imagens() ?? []).Select(nome => (Entrada: EntradaDaImagem(p.Nome, nome),
            Arquivo: repo.CaminhoDaImagem(p.Nome, nome) ?? throw new PerfilInvalidoException($"Falta uma imagem do papel de parede do perfil \"{p.Nome}\"."))))
            .ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinoZip))!);
        if (File.Exists(destinoZip)) File.Delete(destinoZip);

        using var zip = ZipFile.Open(destinoZip, ZipArchiveMode.Create);
        Escrever(zip, "manifest.json",
            JsonSerializer.Serialize(new Manifest(EsquemaManifest, versaoApp, build, perfis.Select(p => p.Nome).ToList()), Opcoes));
        foreach (var p in perfis)
            Escrever(zip, $"perfis/{RepositorioPerfis.NomeDePasta(p.Nome)}/perfil.json", PerfilJson.Escrever(p));
        foreach (var (entrada, arquivo) in imagens) zip.CreateEntryFromFile(arquivo, entrada, CompressionLevel.NoCompression);
    }

    /// Valida tudo antes de gravar qualquer coisa no destino. Perfil com o mesmo nome de um local
    /// só é sobrescrito com <paramref name="substituir"/>.
    public static IReadOnlyList<Perfil> Importar(string origemZip, RepositorioPerfis destino, bool substituir = false)
    {
        List<Perfil> perfis;
        var imagens = new List<(string Perfil, string Nome, byte[] Conteudo)>();
        ZipArchive zip;
        try { zip = ZipFile.OpenRead(origemZip); }
        catch (InvalidDataException e)
        {
            throw new PerfilInvalidoException($"\"{Path.GetFileName(origemZip)}\" não é um arquivo .vitral válido.", e);
        }

        using (zip)
        {
            var entradaManifest = zip.GetEntry("manifest.json")
                ?? throw new PerfilInvalidoException("Arquivo .vitral sem manifest.json.");
            Manifest? m;
            try { m = JsonSerializer.Deserialize<Manifest>(Ler(entradaManifest), Opcoes); }
            catch (JsonException e) { throw new PerfilInvalidoException($"manifest.json inválido: {e.Message}", e); }

            if (m is null) throw new PerfilInvalidoException("manifest.json vazio.");
            if (m.Esquema < 1 || m.Esquema > EsquemaManifest)
                throw new PerfilInvalidoException(
                    $"Este arquivo .vitral usa o esquema {m.Esquema}; esta versão do Vitral entende até o {EsquemaManifest}.");

            perfis = (m.Perfis ?? []).Select(nome =>
            {
                var entrada = zip.GetEntry($"perfis/{RepositorioPerfis.NomeDePasta(nome)}/perfil.json")
                    ?? throw new PerfilInvalidoException($"O manifest cita o perfil \"{nome}\", mas ele não está no arquivo.");
                return PerfilJson.Ler(Ler(entrada));
            }).ToList();
            foreach (var p in perfis)
                foreach (var nome in p.Papel?.Imagens() ?? [])
                {
                    imagens.Add((p.Nome, nome, LerImagem(zip, p.Nome, nome)));
                    if (imagens.Sum(i => (long)i.Conteudo.Length) > 5 * ArquivoImagem.TamanhoMaximo)
                        throw new PerfilInvalidoException("As imagens deste arquivo passam de 300 MB.");
                }
        }

        if (!substituir)
        {
            var existentes = destino.Nomes().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var conflitos = perfis.Where(p => existentes.Contains(p.Nome)).Select(p => p.Nome).ToList();
            if (conflitos.Count > 0)
                throw new PerfilJaExisteException(conflitos,
                    $"O perfil {string.Join(", ", conflitos.Select(n => $"\"{n}\""))} já existe neste computador. " +
                    "Nada foi importado. Use --substituir para sobrescrever.");
        }

        foreach (var (perfil, nome, conteudo) in imagens) destino.GravarImagem(perfil, nome, conteudo);
        foreach (var p in perfis) destino.Salvar(p);
        return perfis;
    }

    private static string EntradaDaImagem(string perfil, string nome) => $"perfis/{RepositorioPerfis.NomeDePasta(perfil)}/papel/{nome}";

    /// O pacote vem de fora: o nome tem que ser um dos que o Vitral dá, e o conteúdo, uma imagem com aquele hash.
    private static byte[] LerImagem(ZipArchive zip, string perfil, string nome)
    {
        var falha = new PerfilInvalidoException($"A imagem do papel de parede do perfil \"{perfil}\" falta no arquivo ou está estragada.");
        if (!ArquivoImagem.NomeValido(nome) || zip.GetEntry(EntradaDaImagem(perfil, nome)) is not { } entrada) throw falha;
        using var origem = entrada.Open();
        using var memoria = new MemoryStream();
        var bloco = new byte[81920];
        // O tamanho declarado no zip pode mentir: o limite vale para o que sai de verdade.
        for (int lidos; (lidos = origem.Read(bloco)) > 0;)
        {
            memoria.Write(bloco, 0, lidos);
            if (memoria.Length > ArquivoImagem.TamanhoMaximo) throw falha;
        }
        byte[] conteudo = memoria.ToArray();
        return ArquivoImagem.Hash(conteudo) + ArquivoImagem.Extensao(conteudo) == nome ? conteudo : throw falha;
    }

    private static void Escrever(ZipArchive zip, string caminho, string conteudo)
    {
        using var w = new StreamWriter(zip.CreateEntry(caminho).Open());
        w.Write(conteudo);
    }

    private static string Ler(ZipArchiveEntry entrada)
    {
        using var r = new StreamReader(entrada.Open());
        return r.ReadToEnd();
    }
}
