using Vitral.Core.Configuracao;
using Vitral.Core.Perfis;

namespace Vitral.Core.Papel;

/// O que o Vitral aplicou por último (config.json): o papel com os caminhos completos das imagens, para o login e para o
/// monitor que aparece depois, e se o Wallpaper Engine volta quando o perfil sair: o Vitral o parou, ou ele já estava parado
/// com o papel dele na tela.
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
    public const string NomeDesligado = "o papel do monitor desligado";
    public const string NomeMotor = "o Wallpaper Engine";

    /// Começo do nome da foto que o Wallpaper Engine grava como papel do Windows ao abrir e ao retomar.
    private const string FotoDoMotor = "WallpaperEngineOverride";

    /// O ajuste do Windows em que uma imagem só cobre todos os monitores.
    private const int Estender = 5;

    /// Os monitores vistos ligados desde que o Vitral abriu. Só cresce: um monitor que dorme e volta não é novo, e o papel
    /// que o usuário trocou nele à mão continua.
    private HashSet<string>? _vistos;

    /// Até quando uma parada pedida sem esperar ainda pode estar a caminho: nesse meio-tempo ele parece desenhar.
    private long _parandoAte;
    private bool Parando => Environment.TickCount64 < _parandoAte;

    /// O perfil muda o papel, ou desfaz o que um perfil anterior deixou: o retrato precisa dele.
    public bool VaiMexer(PapelPerfil? papel) => papel is not null || config.LerOuFalhar().Papel is not null;

    /// Os arquivos que o Windows está mostrando, os que ele guarda para monitores desligados e os do perfil aplicado.
    /// Lança se não der para saber: quem pergunta vai apagar os outros.
    public IReadOnlyList<string> EmUso() =>
        [.. windows.Ler().Imagens.Values.Where(c => c.Length > 0), .. windows.ImagensDeDesligados(), .. config.LerOuFalhar().Papel?.Papel.Imagens() ?? []];

    public IReadOnlyList<string> Aplicar(string perfil, PapelPerfil? papel)
    {
        var anterior = config.LerOuFalhar().Papel;
        var falhas = new List<string>();
        if (papel is null)
        {
            if (anterior is null) return falhas;
            if (anterior.ParouMotor) Tentar(falhas, NomeMotor, RetomarMotor);
            Guardar(null);
            return falhas;
        }

        // Só entram as imagens que existem: uma que falta não leva as outras.
        string? Caminho(string? nome) => nome is null ? null : caminhoDaImagem(perfil, nome);
        var completo = new PapelPerfil(Caminho(papel.Imagem),
            [.. (papel.PorMonitor ?? []).Where(m => m.Imagem is null || Caminho(m.Imagem) is not null).Select(m => m with { Imagem = Caminho(m.Imagem) })], papel.Ajuste);
        if (completo.Imagens().Count() < papel.Imagens().Count()) falhas.Add(NomePapel);

        if (!completo.Imagens().Any()) return falhas;

        (bool NaTela, bool EraDoMotor)? posto = null;
        _vistos = null; // o que está desligado agora recebe a imagem deste perfil quando voltar
        Tentar(falhas, NomePapel, () => posto = PorNaTela(completo, _ => true));
        if (posto is not { } p) return falhas;
        Guardar(new PapelAplicado(completo, anterior?.ParouMotor == true || p.EraDoMotor));
        if (p.NaTela) Tentar(falhas, NomeMotor, () => PararMotor(esperar: true));
        return falhas;
    }

    /// A marca vai antes: se ele demorar a parar, quem voltar ainda sabe que precisa retomá-lo.
    private void PararMotor(bool esperar)
    {
        if (!motor.Desenhando) return;
        MarcarMotor();
        motor.Parar(esperar);
        _parandoAte = esperar ? 0 : Environment.TickCount64 + 5000;
    }

    private void MarcarMotor()
    {
        if (config.Ler().Papel is { ParouMotor: false } a) Guardar(a with { ParouMotor = true });
    }

    private static bool FotoDele(string caminho) => Path.GetFileName(caminho).StartsWith(FotoDoMotor, StringComparison.OrdinalIgnoreCase);

    /// Com uma parada a caminho, espera por ela antes: senão ela chegaria depois do pedido de retomar e ele ficaria parado.
    private void RetomarMotor()
    {
        if (Parando && motor.Desenhando)
            try { motor.Parar(); }
            catch (TimeoutException) { /* não parou: segue desenhando, que é o que se quer */ }
        _parandoAte = 0;
        motor.Retomar();
    }

    /// Põe as imagens nos monitores ligados que passam no filtro. NaTela: algum tem imagem. EraDoMotor: ela entrou no lugar do
    /// papel do Wallpaper Engine, mesmo que ele já estivesse parado.
    private (bool NaTela, bool EraDoMotor) PorNaTela(PapelPerfil papel, Func<MonitorDaTela, bool> filtro)
    {
        var monitores = windows.Monitores();
        Ver(monitores);
        var imagens = monitores.Where(m => m.Conectado && filtro(m))
            .Select(m => (m.Id, Imagem: EscolhaDoPapel.Para(papel, m, monitores))).Where(x => x.Imagem is not null).ToList();
        if (imagens.Count == 0) return (false, false);
        var agora = windows.Ler();
        int posicao = EscolhaDoPapel.Posicao(papel);
        var trocar = imagens.Where(x => agora.Tipo != TipoPapel.Imagem || !Igual(agora.Imagens.GetValueOrDefault(x.Id), x.Imagem)).ToList();
        if (posicao == Estender && (trocar.Count > 0 || agora.Posicao != posicao)) windows.DefinirImagem(null, imagens[0].Imagem!);
        else foreach (var (id, imagem) in trocar) windows.DefinirImagem(id, imagem!);
        if (windows.Ler().Posicao != posicao) windows.DefinirPosicao(posicao); // depois das imagens, que podem mudá-lo
        return (true, agora.Imagens.Values.Any(FotoDele));
    }

    // ---- retrato ----

    /// Nulo se o Windows não respondeu: sem saber como estava, o papel não pode ser trocado (ver o Aplicador).
    public PapelRetrato? Retratar()
    {
        try
        {
            var e = windows.Ler();
            var aplicado = config.LerOuFalhar().Papel;
            // A imagem de um monitor desligado só está no papel aplicado: também ganha cópia, para o caso de o perfil ser
            // excluído. Sem ela, a volta ainda vale para o que está na tela.
            foreach (string imagem in aplicado?.Papel.Imagens() ?? [])
                try { Copiar(imagem); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return new PapelRetrato(e.Tipo, [.. e.Imagens.Select(i => new ImagemRetratada(i.Key, i.Value, Copiar(i.Value)))],
                e.Posicao, e.Cor, e.Slides, motor.Desenhando && !Parando, aplicado);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    /// Nulo se o arquivo não existe mais. Existe e não deu para copiar (disco cheio, preso): lança, e o papel não é trocado.
    private string? Copiar(string caminho)
    {
        if (!File.Exists(caminho)) return null;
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

    public IReadOnlyList<string> Restaurar(PapelRetrato? r)
    {
        var falhas = new List<string>();
        if (r is null) return falhas;
        Tentar(falhas, NomePapel, () =>
        {
            var monitores = windows.Monitores();
            _vistos = null;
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
                else if (arquivo is not null) Tentar(falhas, NomeDesligado, () => windows.DefinirImagem(i.Monitor, arquivo));
            }
            // Um monitor ligado depois do retrato não pode ficar com a imagem do perfil que saiu.
            foreach (var m in monitores.Where(m => m.Conectado && !r.Imagens.Any(i => Igual(i.Monitor, m.Id))))
                if (primeira is not null) windows.DefinirImagem(m.Id, primeira);
            windows.DefinirPosicao(r.Posicao); // depois das imagens, que podem mudá-lo
            if (r.Tipo == TipoPapel.Slides && !falhas.Contains(NomePapel)) falhas.Add(NomePapel); // os itens não vieram no retrato
        });
        if (r.Tipo == TipoPapel.Spotlight) falhas.Add(NomeSpotlight);
        bool parouAgora = false;
        Tentar(falhas, NomeMotor, () =>
        {
            bool desenhando = motor.Desenhando;
            // Aberto depois do retrato e parado pelo Vitral desde então: volta também.
            bool parouDepois = config.Ler().Papel?.ParouMotor == true && r.Aplicado?.ParouMotor != true;
            // Já parado no retrato, mas o papel era o dele: a foto parada não é o que o usuário tinha escolhido.
            bool eraDele = r.Aplicado is null && r.Imagens.Any(i => FotoDele(i.Caminho));
            if (r.MotorDesenhando || parouDepois || eraDele) { if (!desenhando || Parando) RetomarMotor(); }
            else if (desenhando && r.Aplicado is not null) { parouAgora = true; motor.Parar(); }
        });
        Guardar(ComCopias(r.Aplicado is { } a && parouAgora ? a with { ParouMotor = true } : r.Aplicado));
        return falhas;
    }

    /// O perfil pode ter sido excluído depois do retrato: a imagem dele que sumiu dá lugar à cópia (que tem o mesmo nome,
    /// o hash), para o monitor que for religado.
    private PapelAplicado? ComCopias(PapelAplicado? aplicado)
    {
        if (aplicado is null) return null;
        string? Achar(string? c) => c is null || File.Exists(c) || Path.Combine(pastaCopias, Path.GetFileName(c)) is not { } copia || !File.Exists(copia) ? c : copia;
        var p = aplicado.Papel;
        return aplicado with { Papel = p with { Imagem = Achar(p.Imagem), PorMonitor = p.PorMonitor?.Select(m => m with { Imagem = Achar(m.Imagem) }).ToList() } };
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
            var monitores = windows.Monitores();
            if (!monitores.Any(m => m.Conectado && EscolhaDoPapel.Para(aplicado.Papel, m, monitores) is not null)) return;
            PararMotor(esperar: false); // roda de novo daqui a pouco, e não pode prender a janela
            var imagens = windows.Ler().Imagens;
            bool Foto(MonitorDaTela m) => imagens.GetValueOrDefault(m.Id) is { } c && FotoDele(c);
            if (imagens.Keys.Any(id => Foto(new MonitorDaTela(id, true, false, 0, 0, 0, 0))) && PorNaTela(aplicado.Papel, Foto).EraDoMotor) MarcarMotor();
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
            var (naTela, eraDoMotor) = PorNaTela(aplicado.Papel, m => !antes.Contains(m.Id));
            if (eraDoMotor) MarcarMotor();
            if (naTela) PararMotor(esperar: false);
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
