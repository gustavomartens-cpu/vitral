using Vitral.Core.Aparencia;
using Vitral.Core.Papel;
using Vitral.Core.Perfis;

namespace Vitral.Ui.Tests;

/// A aba "Papel de parede" (spec de 29/12/2026 §8).
public sealed class EditorPapelTests : IDisposable
{
    private const string M1 = @"\\?\DISPLAY#SAM79A8#1#{g}", M2 = @"\\?\DISPLAY#MLT0236#2#{g}";
    private readonly Ambiente _a = new();
    private readonly DialogosFalsos _d = new();
    private readonly EditorPapelViewModel _e;
    private List<MonitorDaTela> _monitores = [new(M2, true, false, -1080, -480, 1080, 1920), new(M1, true, true, 0, 0, 2560, 1440)];

    public EditorPapelTests()
    {
        Directory.CreateDirectory(_a.Raiz);
        _e = new EditorPapelViewModel(_d, _a.Perfis) { LerMonitores = () => _monitores };
        _e.Carregar("p", null);
    }

    public void Dispose() => _a.Dispose();

    private string Arquivo(byte semente)
    {
        string f = Path.Combine(_a.Raiz, $"o{semente}.jpg");
        File.WriteAllBytes(f, [0xFF, 0xD8, 0xFF, semente]);
        return f;
    }

    private void Escolher(int linha, byte semente)
    {
        _d.ArquivoParaAbrir = Arquivo(semente);
        _e.EscolherCommand.Execute(_e.Linhas[linha]);
    }

    [Fact]
    public void Perfil_sem_papel_abre_em_nao_mexer()
    {
        Assert.Equal(ModoPapel.NaoMexer, _e.Modo);
        Assert.Null(_e.ParaPerfil());
        Assert.Empty(_e.Linhas);
    }

    [Fact]
    public void Uma_imagem_em_todos_copia_o_arquivo_para_o_perfil()
    {
        _e.Modo = ModoPapel.Todos;
        Assert.Null(_e.ParaPerfil()); // sem imagem ainda, não mexe
        Escolher(0, 1);
        var p = _e.ParaPerfil()!;
        Assert.Equal(_a.Perfis.CaminhoDaImagem("p", p.Imagem!), _e.Linhas[0].Caminho);
        Assert.NotNull(_e.ImagemDoPrincipal);
        Assert.All(_e.Telas, t => Assert.Equal(_e.ImagemDoPrincipal, t.Caminho));
    }

    [Fact]
    public void Por_monitor_o_principal_vem_primeiro_e_cada_um_tem_a_sua()
    {
        _e.Modo = ModoPapel.PorMonitor;
        Assert.Equal(["Monitor 1 (principal) · 2560 × 1440", "Monitor 2 · 1080 × 1920"], _e.Linhas.Select(l => l.Titulo));
        Escolher(1, 2);
        var entrada = Assert.Single(_e.ParaPerfil()!.PorMonitor!);
        Assert.Equal((M2, false), (entrada.Monitor, entrada.Principal));
        Assert.Null(_e.ImagemDoPrincipal);
        _e.TirarCommand.Execute(_e.Linhas[1]);
        Assert.Null(_e.ParaPerfil());
    }

    [Fact]
    public void Trocar_de_modo_leva_a_imagem_junto()
    {
        _e.Modo = ModoPapel.Todos;
        Escolher(0, 1);
        string nome = _e.ParaPerfil()!.Imagem!;
        _e.Modo = ModoPapel.PorMonitor;
        Assert.Equal([nome, nome], _e.ParaPerfil()!.PorMonitor!.Select(m => m.Imagem));
        _e.Modo = ModoPapel.Todos;
        Assert.Equal(nome, _e.ParaPerfil()!.Imagem);
    }

    [Fact]
    public void Imagem_de_monitor_desligado_continua_no_perfil()
    {
        _e.Modo = ModoPapel.PorMonitor;
        Escolher(0, 1);
        Escolher(1, 2);
        var p = _e.ParaPerfil()!;
        _monitores = [_monitores[1]];
        _e.Carregar("p", p);
        Assert.Single(_e.Linhas);
        Escolher(0, 3);
        Assert.Contains(_e.ParaPerfil()!.PorMonitor!, m => m.Monitor == M2);
    }

    [Fact]
    public void Tirar_a_imagem_vale_tambem_para_a_que_veio_de_outra_porta()
    {
        string nome = _a.Perfis.GuardarImagem("p", Arquivo(1));
        _e.Carregar("p", new PapelPerfil(null, [new(@"\\?\DISPLAY#MLT0236#outra#{g}", nome)]));
        Assert.True(_e.Linhas[1].TemImagem);
        _e.TirarCommand.Execute(_e.Linhas[1]);
        Assert.False(_e.Linhas[1].TemImagem);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Mudar_um_monitor_nao_apaga_a_imagem_do_monitor_de_casa(bool tirar)
    {
        const string casa = @"\\?\DISPLAY#CASA001#1#{g}";
        string nome = _a.Perfis.GuardarImagem("p", Arquivo(1));
        _e.Carregar("p", new PapelPerfil(null, [new(casa, nome, true), new(M1, nome, true)]));
        if (tirar) _e.TirarCommand.Execute(_e.Linhas[0]); else Escolher(0, 5);
        Assert.Equal(!tirar, _e.Linhas[0].TemImagem);
        Assert.Contains(_e.ParaPerfil()!.PorMonitor!, m => m.Monitor == casa && m.Imagem == nome);
    }

    [Fact]
    public void Usar_a_da_tela_copia_a_imagem_e_o_ajuste()
    {
        string f = Arquivo(7);
        _e.LerTela = () => new EstadoPapel(TipoPapel.Imagem, new Dictionary<string, string> { [M1] = f, [M2] = "" }, 3, 0, null);
        _e.Modo = ModoPapel.Todos;
        _e.UsarDaTelaCommand.Execute(_e.Linhas[0]);
        Assert.Equal(AjustePapel.Ajustar, _e.ParaPerfil()!.Ajuste);
        _e.Modo = ModoPapel.PorMonitor;
        _e.UsarDaTelaCommand.Execute(_e.Linhas[1]);
        Assert.Single(_d.Avisos);
    }

    [Fact]
    public void Arquivo_que_nao_e_imagem_avisa_e_nao_muda()
    {
        _e.Modo = ModoPapel.Todos;
        string f = Path.Combine(_a.Raiz, "x.jpg");
        File.WriteAllText(f, "nada");
        _d.ArquivoParaAbrir = f;
        _e.EscolherCommand.Execute(_e.Linhas[0]);
        Assert.Single(_d.Avisos);
        Assert.Null(_e.ParaPerfil());
    }

    [Fact]
    public void O_desenho_guarda_a_posicao_e_cabe()
    {
        var t = EditorPapelViewModel.Desenhar(_monitores);
        Assert.Equal(0, t[0].X);
        Assert.True(t[1].X >= t[0].X + t[0].Largura);
        Assert.True(t[1].Y > 0);
        Assert.All(t, x => Assert.True(x.X + x.Largura <= EditorPapelViewModel.LarguraDesenho && x.Y + x.Altura <= EditorPapelViewModel.AlturaDesenho));
    }

    // ---- com a janela inteira ----

    private PrincipalViewModel Janela()
    {
        _a.Perfis.Salvar(new Perfil(PerfilJson.EsquemaSuportado, "p", null, null, Aparencia: new(TemaAparencia.VidroEscuro)));
        var vm = new PrincipalViewModel(_a.Servico, _a.Perfis, _d, new RelogioFalso());
        vm.EditorPapel.LerMonitores = () => _monitores;
        vm.EditorPapel.AtualizarMonitores();
        return vm;
    }

    [Fact]
    public void Salvar_guarda_o_papel_e_tira_as_imagens_sem_uso()
    {
        var vm = Janela();
        Assert.False(vm.TemAlteracoes);
        vm.EditorPapel.Modo = ModoPapel.Todos;
        _d.ArquivoParaAbrir = Arquivo(1);
        vm.EditorPapel.EscolherCommand.Execute(vm.EditorPapel.Linhas[0]);
        string velha = vm.EditorPapel.ImagemDoPrincipal!;
        _d.ArquivoParaAbrir = Arquivo(2);
        vm.EditorPapel.EscolherCommand.Execute(vm.EditorPapel.Linhas[0]);
        Assert.True(vm.TemAlteracoes);
        vm.SalvarPerfilCommand.Execute(null);
        Assert.False(vm.TemAlteracoes);
        Assert.NotNull(_a.Perfis.Carregar("p").Papel?.Imagem);
        Assert.False(File.Exists(velha));
        Assert.True(File.Exists(vm.EditorPapel.ImagemDoPrincipal));
    }

    [Fact]
    public void Salvar_em_nao_mexer_esquece_a_imagem_apagada()
    {
        var vm = Janela();
        vm.EditorPapel.Modo = ModoPapel.Todos;
        _d.ArquivoParaAbrir = Arquivo(1);
        vm.EditorPapel.EscolherCommand.Execute(vm.EditorPapel.Linhas[0]);
        vm.SalvarPerfilCommand.Execute(null);
        vm.EditorPapel.Modo = ModoPapel.NaoMexer;
        vm.SalvarPerfilCommand.Execute(null);
        vm.EditorPapel.Modo = ModoPapel.Todos;
        Assert.Null(vm.EditorPapel.ParaPerfil());
    }

    [Fact]
    public void Cores_do_papel_vao_ao_perfil_e_a_previa_usa_a_imagem_dele()
    {
        var vm = Janela();
        var lidos = new List<string?>();
        vm.EditorAparencia.LerCores = c => { lidos.Add(c); return new CoresDaImagem(250, 0.04, 60, 0.15); };
        var antes = vm.EditorAparencia.Previa!.Doca.Destaque;
        vm.EditorAparencia.CoresDoPapel = CoresDoPapel.Destaque;
        Assert.True(vm.TemAlteracoes);
        Assert.NotEqual(antes, vm.EditorAparencia.Previa!.Doca.Destaque);
        Assert.Null(lidos[^1]);
        vm.EditorPapel.Modo = ModoPapel.Todos;
        _d.ArquivoParaAbrir = Arquivo(1);
        vm.EditorPapel.EscolherCommand.Execute(vm.EditorPapel.Linhas[0]);
        Assert.Equal(vm.EditorPapel.ImagemDoPrincipal, lidos[^1]);
        vm.SalvarPerfilCommand.Execute(null);
        Assert.Equal(CoresDoPapel.Destaque, _a.Perfis.Carregar("p").Aparencia!.CoresDoPapel);
    }
}
