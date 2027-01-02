namespace Vitral.Core.Papel;

public enum TipoPapel { Imagem, CorSolida, Slides, Spotlight }

/// Um monitor que o Windows conhece. Desconectado, só o id vale.
public sealed record MonitorDaTela(string Id, bool Conectado, bool Principal, int X, int Y, int Largura, int Altura);

/// Os itens (imagens de uma pasta, ou a própria pasta), as opções e o intervalo em ms, como o Windows os devolve.
public sealed record SlidesPapel(IReadOnlyList<string> Itens, int Opcoes, uint Intervalo);

/// O papel de parede do Windows agora: a imagem de cada monitor ligado (vazia sem imagem), o ajuste e a cor (COLORREF).
public sealed record EstadoPapel(TipoPapel Tipo, IReadOnlyDictionary<string, string> Imagens, int Posicao, uint Cor, SlidesPapel? Slides);

/// O papel de parede do Windows (IDesktopWallpaper no App). Falha lança exceção; cada mudança só volta quando já vale, para a
/// leitura seguinte (o retrato, as cores) não pegar o estado antigo. Gravar a imagem de um monitor desfaz o "Estender": o ajuste
/// vem depois das imagens.
public interface IPapelWindows
{
    IReadOnlyList<MonitorDaTela> Monitores();
    EstadoPapel Ler();
    /// O que o Windows ainda lembra para os monitores que não estão ligados agora, e volta a pôr quando eles voltam.
    IReadOnlyList<string> ImagensDeDesligados();
    /// <param name="monitor">Nulo = todos, com uma imagem só (o "Estender" pede assim).</param>
    void DefinirImagem(string? monitor, string caminho);
    void DefinirPosicao(int posicao);
    void DefinirCor(uint cor);
    void DefinirCorSolida(uint cor);
    void DefinirSlides(SlidesPapel slides);
}

/// Quem desenha por cima do papel do Windows (o Wallpaper Engine).
public interface IMotorPapel
{
    bool Desenhando { get; }
    /// <param name="esperar">Só volta quando parou de desenhar; se não parar, lança.</param>
    void Parar(bool esperar = true);
    void Retomar();
}
