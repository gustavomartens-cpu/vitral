using Vitral.Core.Configuracao;
using Vitral.Core.Perfis;

namespace Vitral.Core.Papel;

/// O que o Vitral aplicou por último (config.json): o papel com os caminhos completos das imagens, para o login e para o
/// monitor que aparece depois, e se foi o Vitral que parou o Wallpaper Engine.
public sealed record PapelAplicado(PapelPerfil Papel, bool ParouMotor);

/// A imagem de um monitor no retrato: o caminho de antes e o nome da cópia (nulo se não deu para copiar).
public sealed record ImagemRetratada(string Monitor, string Caminho, string? Copia);

/// O papel de parede antes de uma mudança (spec §6).
public sealed record PapelRetrato(TipoPapel Tipo, IReadOnlyList<ImagemRetratada> Imagens, int Posicao, uint Cor, SlidesPapel? Slides,
    bool MotorDesenhando, PapelAplicado? Aplicado);

/// Aplica, retrata e devolve o papel de parede (spec de 29/12/2026 §6). Falhas viram nomes na lista devolvida: o resto do
/// perfil continua. O Wallpaper Engine é parado depois da imagem nova, para a antiga não piscar.
public sealed class ServicoPapel(IPapelWindows windows, IMotorPapel motor, ServicoConfig config, string pastaCopias,
    Func<string, string, string?> caminhoDaImagem)
{
    public const string NomePapel = "o papel de parede";
    public const string NomeSpotlight = "o Windows Spotlight";
    public const string NomeMotor = "o Wallpaper Engine";

    /// Começo do nome da foto que o Wallpaper Engine grava como papel do Windows ao abrir e ao retomar.
    private const string FotoDoMotor = "WallpaperEngineOverride";

    /// O ajuste do Windows em que uma imagem só cobre todos os monitores.
    private const int Estender = 5;

    /// Os monitores vistos ligados desde que o Vitral abriu. Só cresce: um monitor que dorme e volta não é novo, e o papel
    /// que o usuário trocou nele à mão continua.
    private HashSet<string>? _vistos;

    /// O perfil muda o papel, ou desfaz o que um perfil anterior deixou: o retrato precisa dele.
    public bool VaiMexer(PapelPerfil? papel) => papel is not null || config.Ler().Papel is not null;

    /// Os arquivos que o Windows está mostrando e os do perfil aplicado (um monitor desligado ainda vai precisar do dele).
    public IReadOnlyList<string> EmUso() =>
        [.. windows.Ler().Imagens.Values.Where(c => c.Length > 0), .. config.Ler().Papel?.Papel.Imagens() ?? []];

    public IReadOnlyList<string> Aplicar(string perfil, PapelPerfil? papel)
    {
        var anterior = config.Ler().Papel;
        var falhas = new List<string>();
        if (papel is null)
        {
            if (anterior is null) return falhas;
            if (anterior.ParouMotor) Tentar(falhas, NomeMotor, motor.Retomar);
            Guardar(null);
            return falhas;
        }

        // Só entram as imagens que existem: uma que falta não leva as outras.
        string? Caminho(string? nome) => nome is null ? null : caminhoDaImagem(perfil, nome);
        var completo = new PapelPerfil(Caminho(papel.Imagem),
            [.. (papel.PorMonitor ?? []).Select(m => Caminho(m.Imagem) is { } c ? m with { Imagem = c } : null).OfType<PapelMonitor>()], papel.Ajuste);
        if (completo.Imagens().Count() < papel.Imagens().Count()) falhas.Add(NomePapel);

        bool mudou = false;
        Tentar(falhas, NomePapel, () => mudou = PorNaTela(completo, _ => true));
        if (!mudou)
        {
            if (falhas.Count == 0) falhas.Add(NomePapel); // nenhum monitor ligado tem imagem neste perfil
            return falhas;
        }
        bool parou = anterior?.ParouMotor == true;
        Tentar(falhas, NomeMotor, () =>
        {
            if (!motor.Desenhando) return;
            motor.Parar();
            parou = true;
        });
        Guardar(new PapelAplicado(completo, parou));
        return falhas;
    }

    /// Põe as imagens nos monitores ligados que passam no filtro; falso se nenhum tem imagem.
    private bool PorNaTela(PapelPerfil papel, Func<MonitorDaTela, bool> filtro)
    {
        var monitores = windows.Monitores();
        Ver(monitores);
        var imagens = monitores.Where(m => m.Conectado && filtro(m))
            .Select(m => (m.Id, Imagem: EscolhaDoPapel.Para(papel, m, monitores))).Where(x => x.Imagem is not null).ToList();
        if (imagens.Count == 0) return false;
        var agora = windows.Ler();
        int posicao = EscolhaDoPapel.Posicao(papel);
        var trocar = imagens.Where(x => agora.Tipo != TipoPapel.Imagem || !Igual(agora.Imagens.GetValueOrDefault(x.Id), x.Imagem)).ToList();
        if (posicao == Estender && (trocar.Count > 0 || agora.Posicao != posicao)) windows.DefinirImagem(null, imagens[0].Imagem!);
        else foreach (var (id, imagem) in trocar) windows.DefinirImagem(id, imagem!);
        if (windows.Ler().Posicao != posicao) windows.DefinirPosicao(posicao); // depois das imagens, que podem mudá-lo
        return true;
    }

    // ---- retrato ----

    /// Nulo se o Windows não respondeu: sem saber como estava, o papel não pode ser trocado (ver o Aplicador).
    public PapelRetrato? Retratar()
    {
        try
        {
            var e = windows.Ler();
            return new PapelRetrato(e.Tipo, [.. e.Imagens.Select(i => new ImagemRetratada(i.Key, i.Value, Copiar(i.Value)))],
                e.Posicao, e.Cor, e.Slides, motor.Desenhando, config.Ler().Papel);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    private string? Copiar(string caminho)
    {
        if (caminho.Length == 0) return null;
        try
        {
            byte[] conteudo = File.ReadAllBytes(caminho);
            string nome = ArquivoImagem.Hash(conteudo) + (ArquivoImagem.Extensao(conteudo) ?? Path.GetExtension(caminho));
            string destino = Path.Combine(pastaCopias, nome);
            if (!File.Exists(destino))
            {
                Directory.CreateDirectory(pastaCopias);
                File.WriteAllBytes(destino + ".tmp", conteudo);
                File.Move(destino + ".tmp", destino, overwrite: true);
            }
            return nome;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public IReadOnlyList<string> Restaurar(PapelRetrato? r)
    {
        var falhas = new List<string>();
        if (r is null) return falhas;
        Tentar(falhas, NomePapel, () =>
        {
            var monitores = windows.Monitores();
            Ver(monitores);
            switch (r.Tipo)
            {
                case TipoPapel.CorSolida: windows.DefinirCorSolida(r.Cor); windows.DefinirPosicao(r.Posicao); return;
                case TipoPapel.Slides when r.Slides is { Itens.Count: > 0 } s: windows.DefinirCor(r.Cor); windows.DefinirSlides(s); windows.DefinirPosicao(r.Posicao); return;
            }
            windows.DefinirCor(r.Cor);
            if (r.Posicao == Estender && r.Imagens.Select(i => i.Caminho).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 && Arquivo(r.Imagens[0]) is { } paraTodos)
            {
                windows.DefinirImagem(null, paraTodos);
                windows.DefinirPosicao(r.Posicao);
                if (r.Tipo == TipoPapel.Slides) falhas.Add(NomePapel);
                return;
            }
            string? primeira = null;
            foreach (var i in r.Imagens)
            {
                string? arquivo = i.Caminho.Length > 0 ? Arquivo(i) : null;
                primeira ??= arquivo;
                if (monitores.Any(m => m.Conectado && Igual(m.Id, i.Monitor)))
                {
                    if (arquivo is not null) windows.DefinirImagem(i.Monitor, arquivo);
                    else if (!falhas.Contains(NomePapel)) falhas.Add(NomePapel);
                }
                else if (arquivo is not null) Tentar([], NomePapel, () => windows.DefinirImagem(i.Monitor, arquivo)); // desligado: se der
            }
            // Um monitor ligado depois do retrato não pode ficar com a imagem do perfil que saiu.
            foreach (var m in monitores.Where(m => m.Conectado && !r.Imagens.Any(i => Igual(i.Monitor, m.Id))))
                if (primeira is not null) windows.DefinirImagem(m.Id, primeira);
            windows.DefinirPosicao(r.Posicao); // depois das imagens, que podem mudá-lo
            if (r.Tipo == TipoPapel.Slides && !falhas.Contains(NomePapel)) falhas.Add(NomePapel); // os itens não vieram no retrato
        });
        if (r.Tipo == TipoPapel.Spotlight) falhas.Add(NomeSpotlight);
        Tentar(falhas, NomeMotor, () =>
        {
            bool desenhando = motor.Desenhando;
            if (r.MotorDesenhando && !desenhando) motor.Retomar();
            else if (!r.MotorDesenhando && desenhando && r.Aplicado?.ParouMotor == true) motor.Parar();
        });
        Guardar(r.Aplicado);
        return falhas;
    }

    /// O arquivo de antes, se ainda é o mesmo; senão a cópia (o Wallpaper Engine e o Spotlight apagam e regravam os seus).
    private string? Arquivo(ImagemRetratada i)
    {
        string? copia = i.Copia is { } nome && Path.Combine(pastaCopias, Path.GetFileName(nome)) is var c && File.Exists(c) ? c : null;
        if (!File.Exists(i.Caminho)) return copia;
        if (copia is null) return i.Caminho;
        try { return ArquivoImagem.Hash(File.ReadAllBytes(i.Caminho)) == Path.GetFileNameWithoutExtension(copia) ? i.Caminho : copia; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return copia; }
    }

    /// Apaga as cópias que nenhum retrato cita (<paramref name="citada"/>) e que não estão na tela.
    public void LimparCopias(Func<string, bool> citada)
    {
        try
        {
            if (!Directory.Exists(pastaCopias)) return;
            var sobras = Directory.GetFiles(pastaCopias).Where(f => !citada(Path.GetFileName(f))).ToList();
            if (sobras.Count == 0) return;
            var emUso = EmUso();
            foreach (var f in sobras.Where(f => !emUso.Contains(f, StringComparer.OrdinalIgnoreCase))) File.Delete(f);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { /* limpeza: fica para a próxima */ }
    }

    // ---- login e monitores ----

    /// Logo depois do login: o Wallpaper Engine abre depois do Vitral, cobre o papel do perfil e grava a foto dele por cima.
    public void Conferir()
    {
        if (config.Ler().Papel is not { } aplicado) return;
        Tentar([], NomeMotor, () =>
        {
            if (motor.Desenhando)
            {
                motor.Parar();
                if (!aplicado.ParouMotor) Guardar(aplicado with { ParouMotor = true });
            }
            var imagens = windows.Ler().Imagens;
            bool Foto(MonitorDaTela m) => imagens.GetValueOrDefault(m.Id) is { } c && Path.GetFileName(c).StartsWith(FotoDoMotor, StringComparison.OrdinalIgnoreCase);
            if (imagens.Keys.Any(id => Foto(new MonitorDaTela(id, true, false, 0, 0, 0, 0)))) PorNaTela(aplicado.Papel, Foto);
        });
    }

    /// Um monitor foi ligado: recebe a imagem dele. Os que já estavam ficam como estão (o usuário pode ter trocado).
    public void MonitoresMudaram()
    {
        Tentar([], NomePapel, () =>
        {
            var antes = _vistos?.ToHashSet(StringComparer.OrdinalIgnoreCase);
            Ver(windows.Monitores());
            if (antes is null || config.Ler().Papel is not { } aplicado || _vistos!.IsSubsetOf(antes)) return;
            PorNaTela(aplicado.Papel, m => !antes.Contains(m.Id));
        });
    }

    private void Ver(IReadOnlyList<MonitorDaTela> monitores) =>
        (_vistos ??= new(StringComparer.OrdinalIgnoreCase)).UnionWith(monitores.Where(m => m.Conectado).Select(m => m.Id));

    private void Guardar(PapelAplicado? aplicado) => config.Atualizar(c => c with { Papel = aplicado });

    private static void Tentar(List<string> falhas, string nome, Action acao)
    {
        try { acao(); }
        catch (Exception e) when (e is not OutOfMemoryException) { if (!falhas.Contains(nome)) falhas.Add(nome); }
    }

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
