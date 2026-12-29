using System.Text.Json;
using Vitral.Core.Nativo;
using Vitral.Core.Perfis;
using Vitral.Core.Registro;

namespace Vitral.Core.Retratos;

/// Tira, guarda e lista retratos em uma pasta. Mantém os 10 mais recentes;
/// o original.json (estado do Windows antes do primeiro uso) nunca é apagado.
/// <paramref name="barraAtual"/> e <paramref name="iconesAtuais"/> informam o estado da barra do topo e a lista de ícones
/// aplicada para o retrato; sem eles, o retrato não mexe nessas partes.
public sealed class ServicoRetratos(IRegistro registro, string pasta, Func<BarraTopoPerfil>? barraAtual = null,
    Func<IReadOnlyList<string>?>? iconesAtuais = null, Func<BarraBaixoPerfil>? docaAtual = null, Func<AparenciaPerfil>? aparenciaAtual = null,
    Func<FormasPerfil>? formasAtuais = null, Func<Iniciar.IniciarPerfil>? iniciarAtual = null,
    Papel.ServicoPapel? papel = null)
{
    private const int Limite = 10;
    private const string NomeOriginal = "original.json";

    /// <param name="comPapel">A mudança mexe no papel de parede: guarda também o papel e uma cópia das imagens.</param>
    public Retrato Tirar(string? perfil, bool comPapel = false) => new(
        DateTimeOffset.Now,
        perfil,
        AjustesNativos.Controlados.Concat(BarraDeTarefas.Controlados).Select(c => registro.Ler(c.Chave, c.Nome, c.Tipo))
            .Concat(Icones.Retratar(registro)).ToList(),
        barraAtual?.Invoke(), iconesAtuais?.Invoke(), docaAtual?.Invoke(), aparenciaAtual?.Invoke(), formasAtuais?.Invoke(), iniciarAtual?.Invoke(),
        comPapel ? papel?.Retratar() : null);

    /// Grava o retrato e devolve o nome do arquivo (para guardar a referência, por exemplo num teste em andamento).
    public string Salvar(Retrato r)
    {
        Directory.CreateDirectory(pasta);
        // Sequencial com 3 dígitos para que dois retratos no mesmo milissegundo ordenem certo pelo nome.
        string arquivo;
        int seq = 0;
        do arquivo = Path.Combine(pasta, $"{r.Quando:yyyyMMdd-HHmmssfff}-{seq++:D3}.json");
        while (File.Exists(arquivo));
        File.WriteAllText(arquivo, Serializar(r));
        foreach (var velho in ArquivosDoHistorico().Skip(Limite)) File.Delete(velho);
        LimparCopias();
        return Path.GetFileName(arquivo);
    }

    /// Carrega um retrato pelo nome do arquivo; nulo se ele não existir mais.
    public Retrato? Carregar(string nomeArquivo)
    {
        string arquivo = Path.Combine(pasta, Path.GetFileName(nomeArquivo));
        return File.Exists(arquivo) ? LerArquivo(arquivo) : null;
    }

    public Retrato? Ultimo() => ArquivosDoHistorico().Select(LerArquivo).FirstOrDefault();

    public IReadOnlyList<Retrato> Historico() => ArquivosDoHistorico().Select(LerArquivo).ToList();

    public Retrato GarantirOriginal()
    {
        string arquivo = Path.Combine(pasta, NomeOriginal);
        // O original de antes da barra existir não tem barraTopo: o Windows original nunca teve barra, então vale desligada.
        if (File.Exists(arquivo))
        {
            var o = LerArquivo(arquivo);
            return o with { BarraTopo = o.BarraTopo ?? BarraTopoPerfil.Desligada, BarraBaixo = o.BarraBaixo ?? BarraBaixoPerfil.Desligada,
                Aparencia = o.Aparencia ?? new AparenciaPerfil(TemaAparencia.VidroEscuro), Formas = o.Formas ?? new FormasPerfil(),
                Iniciar = o.Iniciar ?? Iniciar.EstadoIniciar.Padrao }; // antes do Iniciar existir, ninguém o pintava
        }
        Directory.CreateDirectory(pasta);
        var r = Tirar(null);
        File.WriteAllText(arquivo, Serializar(r));
        return r;
    }

    /// O papel entra no original só quando o Vitral vai trocá-lo pela primeira vez: até lá, a escolha é do usuário.
    /// Falso se não deu para guardá-lo.
    public bool GarantirPapelOriginal()
    {
        if (papel is null) return false;
        GarantirOriginal();
        string arquivo = Path.Combine(pasta, NomeOriginal);
        var original = LerArquivo(arquivo);
        if (original.Papel is not null) return true;
        if (papel.Retratar() is not { } retratado) return false;
        string tmp = arquivo + ".tmp"; // queda no meio não pode estragar o original
        File.WriteAllText(tmp, Serializar(original with { Papel = retratado }));
        File.Move(tmp, arquivo, overwrite: true);
        return true;
    }

    /// As cópias de imagem que nenhum retrato cita saem do disco.
    private void LimparCopias()
    {
        if (papel is null) return;
        var textos = new Lazy<List<string>>(() => Directory.GetFiles(pasta, "*.json").Select(File.ReadAllText).ToList());
        papel.LimparCopias(nome => textos.Value.Any(t => t.Contains(nome, StringComparison.OrdinalIgnoreCase)));
    }

    /// Do mais recente para o mais antigo, sem o original.
    private IEnumerable<string> ArquivosDoHistorico() =>
        Directory.Exists(pasta)
            ? Directory.GetFiles(pasta, "*.json")
                .Where(f => !Path.GetFileName(f).Equals(NomeOriginal, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
            : [];

    // ---- serialização: Dado vira número (Dword), base64 (Binario), texto (Texto) ou null (ausente) ----

    private sealed record ValorJson(string Chave, string Nome, TipoValor Tipo, uint? Dword, string? Binario, string? Texto);
    private sealed record RetratoJson(DateTimeOffset Quando, string? PerfilAplicado, List<ValorJson> Valores, BarraTopoPerfil? BarraTopo = null,
        List<string>? IconesVisiveis = null, BarraBaixoPerfil? BarraBaixo = null, AparenciaPerfil? Aparencia = null, FormasPerfil? Formas = null, Iniciar.IniciarPerfil? Iniciar = null,
        Papel.PapelRetrato? Papel = null);

    private static readonly JsonSerializerOptions Opcoes = new() { WriteIndented = true };

    private static string Serializar(Retrato r) => JsonSerializer.Serialize(new RetratoJson(
        r.Quando, r.PerfilAplicado,
        r.Valores.Select(v => new ValorJson(v.Chave, v.Nome, v.Tipo,
            v.Dado as uint?, v.Dado is byte[] b ? Convert.ToBase64String(b) : null, v.Dado as string)).ToList(), r.BarraTopo, r.IconesVisiveis?.ToList(), r.BarraBaixo, r.Aparencia, r.Formas, r.Iniciar, r.Papel), Opcoes);

    private static Retrato LerArquivo(string arquivo)
    {
        var j = JsonSerializer.Deserialize<RetratoJson>(File.ReadAllText(arquivo), Opcoes)
                ?? throw new InvalidDataException($"Retrato vazio: {arquivo}");
        return new Retrato(j.Quando, j.PerfilAplicado, j.Valores.Select(v => new ValorRegistro(v.Chave, v.Nome, v.Tipo,
            v.Tipo switch
            {
                TipoValor.Dword => v.Dword,
                TipoValor.Binario => v.Binario is null ? null : Convert.FromBase64String(v.Binario),
                _ => v.Texto,
            })).ToList(), j.BarraTopo, j.IconesVisiveis, j.BarraBaixo, j.Aparencia, j.Formas, j.Iniciar, j.Papel);
    }
}
