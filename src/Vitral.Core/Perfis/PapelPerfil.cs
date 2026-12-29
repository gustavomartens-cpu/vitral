namespace Vitral.Core.Perfis;

/// Como a imagem cobre a tela. O Windows tem um ajuste só para todos os monitores.
public enum AjustePapel { Preencher, Ajustar, Esticar, Centralizar, LadoALado, Estender }

/// A imagem de um monitor. <paramref name="Monitor"/> é o id do Windows (muda com a porta e o computador);
/// <paramref name="Principal"/>: era o monitor principal quando foi escolhida. <paramref name="Imagem"/> nula: não mexer nele,
/// nem com a imagem de outra porta ou de outro computador.
public sealed record PapelMonitor(string Monitor, string? Imagem, bool Principal = false);

/// O papel de parede do perfil (spec de 29/12/2026 §4). As imagens são nomes de arquivo na pasta do perfil, nunca caminhos.
/// <paramref name="Imagem"/> vale para os monitores sem imagem própria; nula, eles não são tocados.
public sealed record PapelPerfil(string? Imagem = null, IReadOnlyList<PapelMonitor>? PorMonitor = null, AjustePapel? Ajuste = null)
{
    /// Todos os nomes de imagem citados.
    public IEnumerable<string> Imagens() =>
        (PorMonitor ?? []).Select(m => m.Imagem).Prepend(Imagem).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);
}

/// Quais cores da doca, do notch e das ilhas saem do papel de parede.
public enum CoresDoPapel { Destaque, DestaqueEFundo }
