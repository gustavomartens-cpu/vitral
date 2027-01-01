namespace Vitral.Core.Perfis;

/// Um visual da galeria. <paramref name="Apoio"/> é a linha embaixo do nome; <paramref name="Imagem"/>, o arquivo do papel.
public sealed record VisualPronto(string Id, string Apoio, Perfil Perfil, string Imagem);

/// O que a pessoa marcou na galeria e o que está ligado no computador agora (nulo = desligado).
public sealed record OpcoesVisual(bool ComPapel, bool LigarBarra, bool LigarDoca, BarraTopoPerfil? BarraAtual, BarraBaixoPerfil? DocaAtual);

/// Os visuais prontos que vêm com o Vitral (spec de 01/01/2027): uma pasta de perfis ao lado do programa, com o id, sem
/// acento, no nome de cada pasta.
public sealed class VisuaisProntos(string pasta)
{
    /// A ordem da galeria e a linha de apoio de cada um.
    public static IReadOnlyList<(string Id, string Apoio)> Catalogo { get; } =
    [
        ("aurora", "Escuro e colorido"), ("onix", "Escuro e sóbrio"), ("rosacea", "Escuro e muito colorido"),
        ("neblina", "Claro e sóbrio"), ("mare", "Claro e colorido"), ("dunas", "Claro e quente"),
    ];

    /// Os visuais que abrem; um com problema sai da lista sem levar os outros.
    public IReadOnlyList<VisualPronto> Ler()
    {
        var repo = new RepositorioPerfis(pasta);
        var lista = new List<VisualPronto>();
        foreach (var (id, apoio) in Catalogo)
        {
            try
            {
                var p = repo.Carregar(id);
                if (p.Papel?.Imagem is { } nome && repo.CaminhoDaImagem(id, nome) is { } imagem) lista.Add(new(id, apoio, p, imagem));
            }
            catch (Exception e) when (e is PerfilInvalidoException or IOException or UnauthorizedAccessException) { /* some da galeria */ }
        }
        return lista;
    }

    /// Cria o perfil do visual, sem nunca gravar por cima de outro: se o nome já existe, abre o que for igual ou tenta
    /// "Maré 2", "Maré 3"… Devolve o nome do perfil e se ele foi criado agora.
    public static (string Nome, bool Novo) Criar(VisualPronto visual, RepositorioPerfis destino, OpcoesVisual o)
    {
        var p = visual.Perfil with
        {
            Papel = o.ComPapel ? visual.Perfil.Papel : null,
            BarraTopo = o.LigarBarra ? new BarraTopoPerfil(true, o.BarraAtual?.IlhasEfetivas ?? IlhasBarra.Todas) : null,
            BarraBaixo = o.LigarDoca ? new BarraBaixoPerfil(true) : null,
        };
        string nome = p.Nome;
        for (int i = 2; destino.Existe(nome); i++)
        {
            if (Igual(destino, nome, p, o) is { } existente) return (existente, false);
            nome = $"{p.Nome} {i}";
        }
        // O perfil.json vai por último: uma falha na cópia não deixa um perfil pela metade na lista.
        if (o.ComPapel) destino.GuardarImagem(nome, visual.Imagem);
        destino.Salvar(p with { Nome = nome });
        return (nome, true);
    }

    /// O nome do perfil guardado, se ele é o que seria criado agora; nulo se é outro ou não abre.
    private static string? Igual(RepositorioPerfis destino, string nome, Perfil novo, OpcoesVisual o)
    {
        try
        {
            var p = destino.Carregar(nome);
            if (!string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase)) return null; // a pasta foi renomeada à mão
            // Ligar o que já está ligado não muda nada: é o que sobra de um visual criado com "Ligar também…" e aplicado.
            if (novo.BarraTopo is null && p.BarraTopo is { Visivel: true } b && o.BarraAtual is { Visivel: true } atual && b.IlhasEfetivas == atual.IlhasEfetivas)
                p = p with { BarraTopo = null };
            if (novo.BarraBaixo is null && p.BarraBaixo == new BarraBaixoPerfil(true) && o.DocaAtual is { Visivel: true })
                p = p with { BarraBaixo = null };
            return Texto(p) == Texto(novo) ? p.Nome : null;
        }
        catch (Exception e) when (e is PerfilInvalidoException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// Nome e versão do Windows anotada ao salvar não contam.
    private static string Texto(Perfil p) => PerfilJson.Escrever(p with { Nome = "", BuildTestada = null });
}
