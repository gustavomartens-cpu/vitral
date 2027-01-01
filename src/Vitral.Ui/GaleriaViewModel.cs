using CommunityToolkit.Mvvm.ComponentModel;
using Vitral.Core.Aparencia;
using Vitral.Core.Formas;
using Vitral.Core.Perfis;

namespace Vitral.Ui;

/// Um cartão da galeria: o visual e o que a miniatura precisa para desenhá-lo.
public sealed partial class CartaoVisual : ObservableObject
{
    public CartaoVisual(VisualPronto visual, bool transparencia)
    {
        Visual = visual;
        var n = visual.Perfil.Nativo;
        Valores = ResolverAparencia.Resolver(visual.Perfil.Aparencia, new VisualWindows(n?.ModoSistema != Modo.Claro, n?.CorDestaque ?? ItemPerfil.CorPadrao, transparencia));
        Formas = ResolverFormas.Resolver(visual.Perfil.Formas, Valores.Notch.Cantos);
        _papel = visual.Imagem;
    }

    public VisualPronto Visual { get; }
    public string Nome => Visual.Perfil.Nome;
    public string Apoio => Visual.Apoio;
    public string NomeAcessivel => $"{Nome}, {char.ToLower(Apoio[0])}{Apoio[1..]}";
    public ValoresAparencia Valores { get; }
    public ValoresFormas Formas { get; }

    /// A imagem da miniatura; nula = o papel de parede de agora.
    [ObservableProperty] private string? _papel;
}

/// A galeria dos visuais prontos (spec de 01/01/2027 §6): escolher um cartão não muda nada; só "Usar este visual" cria.
public sealed partial class GaleriaViewModel(IReadOnlyList<CartaoVisual> cartoes, bool motorAberto, bool faltaBarra, bool faltaDoca) : ObservableObject
{
    public IReadOnlyList<CartaoVisual> Cartoes { get; } = cartoes;
    public bool Vazia => Cartoes.Count == 0;

    /// O Wallpaper Engine está aberto: trocar o papel o para.
    public bool MotorAberto { get; } = motorAberto;

    public bool FaltaBarra { get; } = faltaBarra;
    public bool FaltaDoca { get; } = faltaDoca;

    /// A caixa de ligar o que está desligado; nula se não falta nada.
    public string? TextoLigar => (FaltaDoca, FaltaBarra) switch
    {
        (true, true) => "Ligar também a doca e a barra do topo",
        (true, false) => "Ligar também a doca",
        (false, true) => "Ligar também a barra do topo",
        _ => null,
    };

    public bool MostrarLigar => TextoLigar is not null;

    [ObservableProperty] private CartaoVisual? _selecionado = cartoes.FirstOrDefault();
    [ObservableProperty] private bool _trocarPapel = true;
    [ObservableProperty] private bool _ligarTambem = true;

    partial void OnTrocarPapelChanged(bool value)
    {
        foreach (var c in Cartoes) c.Papel = value ? c.Visual.Imagem : null;
    }
}
