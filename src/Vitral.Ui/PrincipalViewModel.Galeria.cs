using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vitral.Core.Perfis;

namespace Vitral.Ui;

/// A galeria dos visuais prontos na janela (spec de 01/01/2027).
public sealed partial class PrincipalViewModel
{
    /// Onde estão os visuais que vêm com o Vitral.
    public string PastaVisuais { get; set; } = Path.Combine(AppContext.BaseDirectory, "Visuais");

    /// Aberta no lugar do editor; nula = fechada.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GaleriaAberta))]
    [NotifyCanExecuteChangedFor(nameof(UsarVisualCommand))]
    private GaleriaViewModel? _galeria;

    public bool GaleriaAberta => Galeria is not null;

    /// Excluir troca o perfil aberto por trás, e a galeria continua na frente.
    private bool _mantemGaleria;

    [RelayCommand]
    private void AbrirGaleria()
    {
        if (GaleriaAberta) return;
        bool transparencia = EditorAparencia.LerWindows().Transparencia;
        Galeria = new GaleriaViewModel([.. new VisuaisProntos(PastaVisuais).Ler().Select(v => new CartaoVisual(v, transparencia))],
            EditorPapel.LerMotorAberto(), !_servico.BarraAtual().Visivel, !_servico.DocaAtual().Visivel);
    }

    [RelayCommand]
    private void FecharGaleria() => Galeria = null;

    private bool PodeUsarVisual() => Galeria is { Vazia: false };

    /// O visual escolhido vira um perfil normal, aberto no editor. O Windows só muda depois, em Testar ou Aplicar.
    [RelayCommand(CanExecute = nameof(PodeUsarVisual))]
    private void UsarVisual()
    {
        if (Galeria is not { Selecionado: { } cartao } g) return;
        if (Contagem is not null) { Mensagem = AvisoTesteEmCurso; return; }
        if (!ResolverPendencia()) return;
        var (barra, doca) = (_servico.BarraAtual(), _servico.DocaAtual());
        var opcoes = new OpcoesVisual(g.TrocarPapel, g is { LigarTambem: true, FaltaBarra: true } && !barra.Visivel,
            g is { LigarTambem: true, FaltaDoca: true } && !doca.Visivel, barra, doca);
        var (nome, novo) = Executar(() => VisuaisProntos.Criar(cartao.Visual, _perfis, opcoes));
        if (nome is null) return;
        Galeria = null;
        AtualizarLista(nome);
        Mensagem = novo ? $"Perfil “{nome}” criado. Teste por 20 s ou aplique quando quiser." : $"Você já tem o perfil “{nome}”, sem mudanças: abri esse.";
    }
}
