namespace Vitral.Ui.Barra;

// Fontes de dados das ilhas da barra do topo. O App implementa com APIs do Windows; os testes usam falsas.
// Contrato das implementações: nunca lançam (falha vira null e log) e disparam Mudou na thread da interface.

/// Previa: o Spotify está fechado e isto é a última música dele (spec da prévia do Spotify); Tocando = abrindo.
public sealed record EstadoMidia(string? Titulo, string? Artista, string NomeApp, bool Tocando, byte[]? Capa, LinhaDoTempo? Tempo = null,
    bool Previa = false, string? Album = null);

/// Posição e duração da faixa, lidas em LidaEm (hora local); enquanto toca, a posição real é estimada a partir daí.
public sealed record LinhaDoTempo(TimeSpan Posicao, TimeSpan Duracao, DateTime LidaEm)
{
    /// A posição estimada na hora dada, entre o começo e o fim da faixa.
    public TimeSpan Em(DateTime agora, bool tocando)
    {
        var p = tocando ? Posicao + (agora - LidaEm) : Posicao;
        return p < TimeSpan.Zero ? TimeSpan.Zero : p > Duracao ? Duracao : p;
    }
}

public interface IFonteMidia
{
    /// Null quando nada está tocando (a ilha some).
    EstadoMidia? Atual { get; }
    event Action? Mudou;
    void Anterior();
    void TocarPausar();
    void Proxima();
    void TrazerApp();

    /// O × da prévia do Spotify: esconde até ele tocar de novo. Só a fonte com prévia faz algo.
    void EsconderPrevia() { }
}

public interface IFonteVolume
{
    /// 0 a 100; null quando indisponível.
    int? Volume { get; }
    bool? Mudo { get; }
    event Action? Mudou;
    void Definir(int volume);
    void AlternarMudo();
}

public enum TipoRede { Desconectada, Wifi, Cabo }

public interface IFonteRede
{
    TipoRede? Atual { get; }
    event Action? Mudou;
}

/// TempoRestante: null carregando ou quando o Windows não sabe.
public sealed record EstadoBateria(int Porcentagem, bool Carregando, TimeSpan? TempoRestante = null);

public interface IFonteBateria
{
    /// Null sem bateria (desktop) ou indisponível.
    EstadoBateria? Atual { get; }
    event Action? Mudou;
}

/// CPU e memória em uso, de 0 a 1.
public sealed record Desempenho(double Cpu, double Memoria);

public interface IFonteDesempenho
{
    /// Null na primeira leitura (a CPU precisa de duas amostras) e em falha.
    Desempenho? Ler();
}

public interface IRelogioDoSistema
{
    DateTime Agora { get; }
}

public sealed record DispositivoAudio(string Id, string Nome, bool Padrao);

/// Dispositivos de reprodução ativos e a troca do padrão (spec v2 §5). PodeTrocar = false quando a interface
/// não documentada do Windows (IPolicyConfig) não está disponível.
public interface IFonteDispositivosAudio
{
    IReadOnlyList<DispositivoAudio> Saidas { get; }
    bool PodeTrocar { get; }
    event Action? Mudou;
    void TornarPadrao(string id);

    /// Os microfones ativos (spec dos controles §4.5); a troca usa a mesma interface das saídas.
    IReadOnlyList<DispositivoAudio> Entradas { get; }
    void TornarEntradaPadrao(string id);
}

/// O mudo do microfone padrão (spec dos controles §4.5); Mudo nulo = sem microfone.
public interface IFonteMicrofone
{
    bool? Mudo { get; }
    event Action? Mudou;
    void AlternarMudo();
}

/// Uma sessão de som de um app (spec do volume por app §4); a Chave é igual em todas as do mesmo app.
public sealed record SessaoSom(string Chave, string Nome, object? Icone, int Volume, bool Mudo, bool Tocando);

/// Os apps com som. Só lê e escuta o Windows entre Abrir e Fechar; fechada, Sessoes é vazia.
public interface IFonteVolumeApps
{
    IReadOnlyList<SessaoSom> Sessoes { get; }
    event Action? Mudou;
    void Abrir();
    void Fechar();

    /// 0 a 100, em todas as sessões do app.
    void Definir(string chave, int volume);
    void DefinirMudo(string chave, bool mudo);
}

/// Uma tela com controle de brilho: a do notebook (WMI) ou um monitor com DDC/CI (spec dos controles §3).
public sealed record TelaBrilho(string Id, string Nome, int Valor);

/// O estado dos controles quando o painel abre; nulo = indisponível (o interruptor fica apagado).
public sealed record EstadoControles(bool? Bluetooth, bool Aviao, bool? NaoPerturbe, bool? LuzNoturna,
    IReadOnlyList<TelaBrilho> Telas, IReadOnlyList<Core.Controles.AparelhoBluetooth> Aparelhos);

/// Os controles do Windows (spec dos controles §4); cada falha devolve false, nunca exceção.
public interface IFonteControles
{
    Task<EstadoControles> Ler();
    Task<bool> Bluetooth(bool ligar);
    Task<bool> Aviao(bool ligar);
    Task<bool> NaoPerturbe(bool ligar);
    Task<bool> LuzNoturna(bool ligar);
    void Brilho(string telaId, int valor);
    Task<bool> Aparelho(Core.Controles.AparelhoBluetooth aparelho);
}

public enum ModoEnergia { Economia, Equilibrado, Desempenho }

/// Modo de energia do Windows 11 (spec v2 §5). Atual null = indisponível (o seletor some). Usa uma chamada não
/// documentada do Windows; Reler é chamado ao abrir o painel (o Windows não avisa a troca feita por fora).
public interface IFonteModoEnergia
{
    ModoEnergia? Atual { get; }
    event Action? Mudou;
    void Definir(ModoEnergia modo);
    void Reler();
}

/// Uma rede por perto. Sinal de 0 a 4 barras; Salva = o Windows já tem o perfil (conecta sem senha);
/// Corporativa = 802.1X (abre as configurações do Windows).
public sealed record RedeWifi(string Nome, int Sinal, bool Protegida, bool Salva, bool Conectada, bool Corporativa);

/// PermissaoLocalizacao false: o Windows não mostra as redes por perto (só a atual).
public sealed record EstadoWifi(bool TemAdaptador, bool RadioLigado, bool PermissaoLocalizacao, IReadOnlyList<RedeWifi> Redes);

public sealed record ResultadoConexao(bool Ok, string? Mensagem);

/// Wi-Fi (spec v2 §5): adaptador, rádio, redes por perto, conectar e desconectar.
public interface IFonteWifi
{
    EstadoWifi? Atual { get; }
    event Action? Mudou;
    Task AtualizarAsync();
    Task<ResultadoConexao> ConectarAsync(string rede, string? senha);
    void Desconectar();
    Task LigarAsync(bool ligado);
    void AbrirConfiguracoes(string uri);
}

/// Um ícone de bandeja de app (spec da doca §7). Imagem é do WPF (ImageSource), opaca aqui.
public sealed record IconeBandeja(string Id, string Titulo, object? Imagem, bool JaNoTopo)
{
    public bool DoVitral { get; init; }
}

public enum BotaoMouse { Esquerdo, Direito }

/// Os ícones de bandeja recebidos pelo Vitral enquanto a doca está ligada. Disponivel = false: a bandeja não iniciou.
public interface IFonteBandeja
{
    IReadOnlyList<IconeBandeja> Icones { get; }
    bool Disponivel { get; }
    event Action? Mudou;
    void Clicar(string id, BotaoMouse botao);
}
