using Vitral.Ui.Barra;

namespace Vitral.Ui.Tests;

public sealed class PainelVolumeAppsTests
{
    private readonly AppsFalsos _apps = new();

    private PainelVolumeViewModel Aberto(params SessaoSom[] sessoes)
    {
        _apps.Sessoes = sessoes;
        var vm = new PainelVolumeViewModel(new VolumeParado(), new SemDispositivos(), null, _apps);
        vm.Abrir();
        return vm;
    }

    private static SessaoSom S(string chave, int volume = 100, bool mudo = false, bool tocando = true) =>
        new(chave, chave.ToUpperInvariant(), null, volume, mudo, tocando);

    private void Chega(params SessaoSom[] sessoes) { _apps.Sessoes = sessoes; _apps.Disparar(); }

    private static string Nomes(PainelVolumeViewModel vm) => string.Join(",", vm.Apps.Select(a => a.Nome));

    [Fact]
    public void Fechado_nao_le_nada()
    {
        _apps.Sessoes = [S("a")];
        using var vm = new PainelVolumeViewModel(new VolumeParado(), new SemDispositivos(), null, _apps);
        _apps.Disparar();
        Assert.Empty(vm.Apps);
        Assert.Equal(0, _apps.Aberturas);
    }

    [Fact]
    public void Abrir_liga_e_fechar_solta_a_fonte_uma_vez()
    {
        var vm = Aberto(S("a"));
        vm.Abrir();
        Assert.Equal((1, 0), (_apps.Aberturas, _apps.Fechamentos));
        vm.Fechar();
        vm.Dispose();
        Assert.Equal((1, 1), (_apps.Aberturas, _apps.Fechamentos));
        Assert.Empty(vm.Apps);
        Assert.False(vm.MostrarApps);
    }

    [Fact]
    public void Fechado_no_meio_da_abertura_fica_vazio()
    {
        _apps.Sessoes = [S("a")];
        using var vm = new PainelVolumeViewModel(new VolumeParado(), new SemDispositivos(), null, _apps);
        _apps.AoAbrir = vm.Fechar;
        vm.Abrir();
        Assert.Empty(vm.Apps);
        Assert.False(vm.MostrarApps);
    }

    [Fact]
    public void Descartar_com_o_painel_aberto_solta_a_fonte()
    {
        Aberto(S("a")).Dispose();
        Assert.Equal(1, _apps.Fechamentos);
    }

    [Fact]
    public void So_entram_os_que_tocam_em_ordem_de_nome()
    {
        using var vm = Aberto(S("c"), S("b", tocando: false), S("a"));
        Assert.Equal("A,C", Nomes(vm));
        Assert.True(vm.MostrarApps);
    }

    [Fact]
    public void Nenhum_tocando_o_painel_fica_como_hoje()
    {
        using var vm = Aberto(S("a", tocando: false));
        Assert.False(vm.MostrarApps);
    }

    [Fact]
    public void Sessoes_do_mesmo_app_viram_uma_linha_com_o_maior_volume_entre_as_que_tocam()
    {
        using var vm = Aberto(S("a", 30), S("a", 60), S("a", 90, tocando: false));
        Assert.Equal(60, Assert.Single(vm.Apps).Volume);
    }

    [Fact]
    public void Mudo_so_quando_todas_as_que_tocam_estao()
    {
        using var vm = Aberto(S("a", mudo: true), S("a"));
        Assert.False(vm.Apps[0].Mudo);
        Chega(S("a", mudo: true), S("a", tocando: false));
        Assert.True(vm.Apps[0].Mudo);
    }

    [Fact]
    public void Quem_comeca_a_tocar_entra_no_fim_e_ninguem_troca_de_lugar()
    {
        using var vm = Aberto(S("m"));
        var linha = vm.Apps[0];
        Chega(S("a"), S("m"));
        Assert.Equal("M,A", Nomes(vm));
        Assert.Same(linha, vm.Apps[0]);
    }

    [Fact]
    public void Quem_para_fica_apagado_e_volta_no_mesmo_lugar()
    {
        using var vm = Aberto(S("a"), S("b"));
        Chega(S("a", 40, tocando: false), S("b"));
        Assert.Equal("A,B", Nomes(vm));
        Assert.Equal((true, true, 40), (vm.Apps[0].Parado, vm.Apps[0].Disponivel, vm.Apps[0].Volume));
        Chega(S("a", 40), S("b"));
        Assert.False(vm.Apps[0].Parado);
    }

    [Fact]
    public void App_que_fechou_fica_desligado_e_nao_recebe_pedidos()
    {
        using var vm = Aberto(S("a", 50));
        Chega();
        Assert.Equal((true, false, 50), (vm.Apps[0].Parado, vm.Apps[0].Disponivel, vm.Apps[0].Volume));
        vm.Apps[0].Volume = 10;
        vm.Apps[0].AlternarMudoCommand.Execute(null);
        Assert.Empty(_apps.Pedidos);
    }

    [Fact]
    public void Reabrir_comeca_do_zero()
    {
        using var vm = Aberto(S("a"), S("b"));
        Chega(S("b"));
        vm.Fechar();
        vm.Abrir();
        Assert.Equal("B", Nomes(vm));
    }

    [Fact]
    public void Com_o_mouse_sobre_os_dispositivos_as_entradas_esperam()
    {
        using var vm = Aberto(S("a", 50));
        vm.SegurarEntradas = true;
        Chega(S("a", 20), S("b"));
        Assert.Equal("A", Nomes(vm));
        Assert.Equal(20, vm.Apps[0].Volume); // as que já estão seguem vivas
        vm.SegurarEntradas = false;
        Assert.Equal("A,B", Nomes(vm));
    }

    [Fact]
    public void Quem_esperava_e_parou_nao_entra()
    {
        using var vm = Aberto(S("a"));
        vm.SegurarEntradas = true;
        Chega(S("a"), S("b"));
        Chega(S("a"), S("b", tocando: false));
        vm.SegurarEntradas = false;
        Assert.Equal("A", Nomes(vm));
    }

    [Fact]
    public void Fechar_solta_a_espera()
    {
        using var vm = Aberto(S("a"));
        vm.SegurarEntradas = true;
        vm.Fechar();
        vm.Abrir();
        Assert.Equal("A", Nomes(vm));
    }

    [Fact]
    public void Mover_e_calar_vao_para_o_app_inteiro()
    {
        using var vm = Aberto(S("a", 30), S("a", 60));
        vm.Apps[0].Volume = 45;
        vm.Apps[0].AlternarMudoCommand.Execute(null);
        Assert.Equal(["a=45", "a mudo=True"], _apps.Pedidos);
    }

    [Fact]
    public void Mudanca_feita_no_Windows_aparece_e_nao_volta_como_pedido()
    {
        using var vm = Aberto(S("a", 30));
        Chega(S("a", 75, mudo: true));
        Assert.Equal((75, true), (vm.Apps[0].Volume, vm.Apps[0].Mudo));
        Assert.Empty(_apps.Pedidos);
    }

    private sealed class AppsFalsos : IFonteVolumeApps
    {
        public IReadOnlyList<SessaoSom> Sessoes { get; set; } = [];
        public int Aberturas, Fechamentos;
        public List<string> Pedidos { get; } = [];
        public event Action? Mudou;
        public void Disparar() => Mudou?.Invoke();
        public Action? AoAbrir;
        public void Abrir() { Aberturas++; AoAbrir?.Invoke(); }
        public void Fechar() => Fechamentos++;
        public void Definir(string chave, int volume) => Pedidos.Add($"{chave}={volume}");
        public void DefinirMudo(string chave, bool mudo) => Pedidos.Add($"{chave} mudo={mudo}");
    }

    private sealed class VolumeParado : IFonteVolume
    {
        public int? Volume => 50;
        public bool? Mudo => false;
        public event Action? Mudou { add { } remove { } }
        public void Definir(int volume) { }
        public void AlternarMudo() { }
    }

    private sealed class SemDispositivos : IFonteDispositivosAudio
    {
        public IReadOnlyList<DispositivoAudio> Saidas => [];
        public IReadOnlyList<DispositivoAudio> Entradas => [];
        public bool PodeTrocar => false;
        public event Action? Mudou { add { } remove { } }
        public void TornarPadrao(string id) { }
        public void TornarEntradaPadrao(string id) { }
    }
}
