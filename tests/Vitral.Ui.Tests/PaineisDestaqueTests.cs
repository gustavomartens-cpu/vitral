using Vitral.Core.Controles;
using Vitral.Ui.Barra;

namespace Vitral.Ui.Tests;

/// As regras dos painéis em destaque vivo (spec de 01/01/2027).
public sealed class AparelhosDeSomTests
{
    [Theory]
    [InlineData("Alto-falantes (HyperX DuoCast)", TipoSom.AltoFalante, "HyperX DuoCast", "Alto-falantes", "HyperX DuoCast")]
    [InlineData("Alto-falantes (Realtek(R) Audio)", TipoSom.AltoFalante, "Realtek(R) Audio", "Alto-falantes", "Realtek Audio")]
    [InlineData("Odyssey G50SF (NVIDIA High Definition Audio)", TipoSom.Tela, "NVIDIA High Definition Audio", "Odyssey G50SF", "Monitor")]
    [InlineData("Altofalantes (2- Realtek(R) Audio)", TipoSom.AltoFalante, "Realtek(R) Audio", "Altofalantes", "Realtek Audio")]
    [InlineData("Fone (USB) Realtek)", TipoSom.Fone, "Realtek", "Fone (USB) Realtek)", null)]
    [InlineData("Fone do Gustavo", TipoSom.Fone, null, "Fone do Gustavo", null)]
    [InlineData("Saída (A)", TipoSom.Outro, "B", "Saída (A)", null)]
    [InlineData(" (X)", TipoSom.Outro, "X", " (X)", null)]
    public void Nome_em_duas_partes(string nome, TipoSom tipo, string? placa, string titulo, string? detalhe)
    {
        var d = new DispositivoAudio("1", nome, true, tipo, placa);
        Assert.Equal((titulo, detalhe), (d.Titulo, d.Detalhe));
    }

    [Fact]
    public void Cada_tipo_tem_seu_icone() =>
        Assert.Equal(5, Enum.GetValues<TipoSom>().Where(t => t != TipoSom.Outro).Select(t => new DispositivoAudio("1", "x", false, t).Icone).Distinct().Count());
}

public sealed class SomDestaqueTests
{
    private readonly VolumeFalso _volume = new();
    private readonly DispositivosFalsos _dispositivos = new();
    private readonly MicrofoneFalso _microfone = new();
    private readonly NivelFalso _nivel = new();
    private PainelVolumeViewModel Criar() => new(_volume, _dispositivos, _microfone, nivel: _nivel);

    [Fact]
    public void Mexer_na_barra_tira_do_mudo_uma_vez_so()
    {
        _volume.Mudo = true;
        using var vm = Criar();
        Assert.Equal("Mudo", vm.TextoVolume);
        vm.Volume = 60;
        vm.Volume = 61;
        Assert.Equal((1, false, "61"), (_volume.MudoAlternado, vm.Mudo, vm.TextoVolume));
    }

    [Fact]
    public void Levar_a_zero_no_mudo_continua_mudo()
    {
        _volume.Mudo = true;
        using var vm = Criar();
        vm.Volume = 0;
        Assert.True(vm.Mudo);
    }

    [Fact]
    public void Aviso_de_volume_novo_no_mudo_nao_tira_do_mudo()
    {
        _volume.Mudo = true;
        using var vm = Criar();
        _volume.Volume = 20;
        _volume.Disparar();
        Assert.Equal((0, true), (_volume.MudoAlternado, vm.Mudo));
    }

    [Fact]
    public void Microfone_com_volume_e_mudo()
    {
        using var vm = Criar();
        Assert.Equal("75", vm.TextoMicrofone);
        vm.AlternarMicrofoneCommand.Execute(null);
        Assert.Equal("Mudo", vm.TextoMicrofone);
        vm.VolumeMicrofone = 40;
        Assert.Equal([40], _microfone.Definidos);
        Assert.False(vm.MicrofoneMudo);
    }

    [Fact]
    public void Topo_mostra_a_saida_atual_e_acompanha_a_troca()
    {
        using var vm = Criar();
        Assert.Equal(("Alto-falantes", "2 saídas"), (vm.SaidaAtual?.Titulo, vm.TextoSaidas));
        vm.SaidasAbertas = true;
        vm.EscolherCommand.Execute(vm.Saidas[1]);
        Assert.False(vm.SaidasAbertas);
        _dispositivos.Saidas = [new("alto", "Alto-falantes", false), new("fone", "Fone Bluetooth", true)];
        _dispositivos.Disparar();
        Assert.Equal("Fone Bluetooth", vm.SaidaAtual?.Titulo);
    }

    [Fact]
    public void Lista_fecha_quando_so_sobra_uma_ou_nenhuma_saida()
    {
        using var vm = Criar();
        vm.SaidasAbertas = true;
        _dispositivos.Saidas = [new("alto", "Alto-falantes", true)];
        _dispositivos.Disparar();
        Assert.Equal((false, false), (vm.MostrarSaidas, vm.SaidasAbertas));
        _dispositivos.Saidas = [];
        _dispositivos.Disparar();
        Assert.Null(vm.SaidaAtual);
    }

    [Fact]
    public void Nivel_so_com_o_painel_aberto_e_desce_aos_poucos()
    {
        using var vm = Criar();
        _nivel.Proximo = 0.8;
        vm.LerNivel();
        Assert.Equal(0, vm.Nivel);
        vm.Abrir();
        vm.LerNivel();
        Assert.Equal(0.8, vm.Nivel, 3);
        _nivel.Proximo = 0;
        vm.LerNivel();
        Assert.Equal(0.72, vm.Nivel, 3);
        vm.Fechar();
        Assert.Equal((0, false), (vm.Nivel, _nivel.Aberta));
    }

    [Fact]
    public void Nivel_segue_a_saida_nova_e_some_no_mudo()
    {
        using var vm = Criar();
        vm.Abrir();
        _dispositivos.Disparar();
        Assert.Equal(2, _nivel.Aberturas);
        _nivel.Proximo = 1;
        _volume.AlternarMudo();
        vm.LerNivel();
        Assert.Equal(0, vm.Nivel);
    }
}

public sealed class RedeDestaqueTests
{
    private readonly WifiFalso _wifi = new();
    private readonly RedeFalsa _rede = new();
    private readonly TrafegoFalso _trafego = new();
    private readonly AgoraFalso _agora = new(new DateTime(2027, 1, 1, 10, 0, 0));
    private PainelWifiViewModel Criar() => new(_wifi, _rede, _trafego, _agora);

    private void Passou(PainelWifiViewModel vm, long recebidos, long enviados, string placa = "wifi", double segundos = 1)
    {
        _agora.Agora = _agora.Agora.AddSeconds(segundos);
        _trafego.Proximo = new(placa, recebidos, enviados);
        vm.Tique();
    }

    [Theory]
    [InlineData(AcessoRede.Internet, "Conectado, com internet")]
    [InlineData(AcessoRede.SemInternet, "Conectado, sem internet")]
    [InlineData(AcessoRede.Portal, "Conectado, falta entrar na rede")]
    [InlineData(null, "Conectado")]
    public void Topo_diz_a_rede_e_se_tem_internet(AcessoRede? acesso, string esperado)
    {
        _wifi.Atual = _wifi.Atual! with { Acesso = acesso };
        using var vm = Criar();
        Assert.Equal(("Casa", esperado), (vm.Titulo, vm.Subtitulo));
    }

    [Fact]
    public void Desligado_e_sem_conexao()
    {
        _wifi.Atual = new(true, false, true, []);
        using var vm = Criar();
        Assert.Equal(("Wi-Fi", "Desligado", false), (vm.Titulo, vm.Subtitulo, vm.MostrarLista));
        _wifi.Atual = new(true, true, true, []);
        _wifi.Disparar();
        Assert.Equal(("Sem conexão", "Nenhuma por perto"), (vm.Subtitulo, vm.SituacaoLista));
    }

    [Fact]
    public void Cabo_tambem_num_PC_sem_wifi()
    {
        _wifi.Atual = new(false, false, true, []);
        _rede.Atual = TipoRede.Cabo;
        _rede.Acesso = AcessoRede.Internet;
        using var vm = Criar();
        Assert.Equal(("Cabo de rede", "Conectado, com internet"), (vm.Titulo, vm.Subtitulo));
        Assert.False(vm.PodeDesconectar);
    }

    [Fact]
    public void Troca_do_wifi_para_o_cabo_com_o_painel_aberto()
    {
        _wifi.Atual = _wifi.Atual! with { Detalhes = new(5_200_000, 5, 780_000_000) };
        using var vm = Criar();
        Assert.Equal(["5 GHz", "Wi-Fi 5", "780 Mb/s"], vm.Etiquetas);
        _rede.Atual = TipoRede.Cabo;
        _rede.Disparar();
        Assert.Equal("Cabo de rede", vm.Titulo);
        Assert.Empty(vm.Etiquetas);
        Assert.Equal((_wifi.Atual!.Redes.Single(r => r.Conectada).Nome, "Conectada"), (vm.Antes[0].Rede.Nome, vm.Antes[0].Detalhe)); // o que "Desconectar o Wi-Fi" desliga
    }

    [Fact]
    public void Lista_sem_a_rede_do_topo_e_com_o_estado_escrito()
    {
        using var vm = Criar();
        Assert.Equal([("Escritorio", null), ("Casa 2.4", "Salva"), ("Vizinho", null), ("Aberta", "Aberta")], vm.Antes.Select(l => (l.Rede.Nome, l.Detalhe)));
        Assert.Empty(vm.Depois);
    }

    [Fact]
    public async Task Senha_abre_depois_da_rede_escolhida_e_fecha_no_segundo_clique()
    {
        using var vm = Criar();
        var vizinho = vm.Redes.Single(r => r.Nome == "Vizinho");
        await vm.EscolherCommand.ExecuteAsync(vizinho);
        Assert.Equal("Vizinho", vm.Antes[^1].Rede.Nome);
        Assert.Equal(["Aberta"], vm.Depois.Select(l => l.Rede.Nome));
        await vm.EscolherCommand.ExecuteAsync(vizinho);
        Assert.Null(vm.PedindoSenha);
        Assert.Equal(4, vm.Antes.Count);
    }

    [Fact]
    public async Task Senha_sendo_digitada_sobrevive_a_rede_que_muda_ou_some()
    {
        using var vm = Criar();
        await vm.EscolherCommand.ExecuteAsync(vm.Redes.Single(r => r.Nome == "Vizinho"));
        vm.Senha = "pela metade";
        _wifi.Atual = _wifi.Atual! with { Redes = [new("Vizinho", 4, true, false, false, false)] };
        _wifi.Disparar();
        Assert.Equal((4, "pela metade"), (vm.PedindoSenha?.Sinal, vm.Senha));
        _wifi.Atual = _wifi.Atual! with { Redes = [new("Outra", 4, true, false, false, false)] };
        _wifi.Disparar();
        Assert.Equal(("Vizinho", "pela metade"), (vm.PedindoSenha?.Nome, vm.Senha));
        Assert.Equal("Vizinho", vm.Antes[^1].Rede.Nome);
        _wifi.Atual = _wifi.Atual! with { RadioLigado = false, Redes = [] };
        _wifi.Disparar();
        Assert.Equal((null, ""), (vm.PedindoSenha, vm.Senha));
    }

    [Fact]
    public async Task Procurando_e_conectando()
    {
        var busca = new TaskCompletionSource();
        _wifi.Busca = busca.Task;
        using var vm = Criar();
        var abrir = vm.AbrirAsync();
        Assert.Equal("Procurando…", vm.SituacaoLista);
        busca.SetResult();
        await abrir;
        Assert.Null(vm.SituacaoLista);

        var conexao = new TaskCompletionSource();
        _wifi.Conexao = conexao.Task;
        var conectar = vm.EscolherCommand.ExecuteAsync(vm.Redes.Single(r => r.Nome == "Casa 2.4"));
        Assert.Equal("Conectando…", vm.Antes.Single(l => l.Rede.Nome == "Casa 2.4").Detalhe);
        conexao.SetResult();
        await conectar;
        Assert.Equal("Salva", vm.Antes.Single(l => l.Rede.Nome == "Casa 2.4").Detalhe);
    }

    [Fact]
    public async Task Trafego_por_segundo_e_grafico_do_ultimo_minuto()
    {
        using var vm = Criar();
        Assert.False(vm.MostrarTrafego);
        Passou(vm, 1000, 1000);
        Assert.Equal((true, "—"), (vm.MostrarTrafego, vm.Descida));
        Passou(vm, 1000 + 2_300_000, 1000 + 262_500);
        Assert.Equal(("18,4 Mb/s", "2,1 Mb/s"), (vm.Descida, vm.Subida));
        for (int i = 0; i < 80; i++) Passou(vm, 2_301_000 + i * 10, 263_500);
        Assert.Equal(60, vm.Grafico.Count);
        Assert.All(vm.Grafico, v => Assert.InRange(v, 0, 1));
        await vm.AbrirAsync(); // abrir de novo: o gráfico recomeça
        Assert.Empty(vm.Grafico);
    }

    [Fact]
    public void Trocar_de_placa_ou_zerar_o_contador_nao_vira_pico()
    {
        using var vm = Criar();
        Passou(vm, 1000, 1000);
        Passou(vm, 5_000_000_000, 1000, placa: "cabo");
        Assert.Equal("—", vm.Descida);
        Passou(vm, 10, 10, placa: "cabo");
        Assert.Equal("—", vm.Descida);
        _trafego.Proximo = null;
        vm.Tique();
        Assert.False(vm.MostrarTrafego);
    }

    [Fact]
    public void Trafego_leva_em_conta_o_tempo_que_passou()
    {
        using var vm = Criar();
        Passou(vm, 0, 0);
        Passou(vm, 1_000_000, 0, segundos: 4);
        Assert.Equal("2 Mb/s", vm.Descida);
    }

    [Theory]
    [InlineData(2_437_000, 4, "2,4 GHz", "Wi-Fi 4")]
    [InlineData(5_200_000, 6, "5 GHz", "Wi-Fi 6")]
    [InlineData(6_115_000, 6, "6 GHz", "Wi-Fi 6E")]
    public void Banda_e_geracao(int khz, int geracao, string banda, string nome) =>
        Assert.Equal([banda, nome], EtiquetasRede.De(new(khz, geracao, null)));

    [Fact]
    public void O_que_o_Windows_nao_diz_nao_vira_etiqueta()
    {
        Assert.Empty(EtiquetasRede.De(null));
        Assert.Empty(EtiquetasRede.De(new(null, EtiquetasRede.Geracao(99), 0)));
        Assert.Equal(["1,2 Gb/s"], EtiquetasRede.De(new(1, null, 1_201_000_000)));
    }

    [Theory]
    [InlineData(0, "0 kb/s")]
    [InlineData(999_600, "1 Mb/s")]
    [InlineData(99_960_000, "100 Mb/s")]
    [InlineData(999_700_000, "1 Gb/s")]
    public void Velocidade_na_virada_da_unidade(double bps, string esperado) => Assert.Equal(esperado, EtiquetasRede.Velocidade(bps));
}

public sealed class DemaisPaineisTests
{
    [Theory]
    [InlineData(41439, 54891, "75%")]
    [InlineData(56000, 54891, "100%")]
    [InlineData(0, 54891, null)]
    [InlineData(41439, 0, null)]
    public void Saude_da_bateria(int hoje, int nova, string? esperado)
    {
        using var vm = new PainelBateriaViewModel(new BateriaFalsa { Atual = new(100, true), Guarda = (hoje, nova) }, new ModoEnergiaFalso());
        Assert.Equal(esperado, vm.Saude);
    }

    [Fact]
    public async Task Bluetooth_diz_quantos_estao_conectados()
    {
        var fonte = new ControlesFalsos();
        var vm = new PainelControlesViewModel(fonte, () => DateTime.Now);
        Assert.Equal("Indisponível", vm.EstadoBluetooth);
        await vm.Abrir();
        Assert.Equal("1 conectado", vm.EstadoBluetooth);
        fonte.Estado = fonte.Estado with { Aparelhos = fonte.Estado.Aparelhos.Select(a => a with { Conectado = true }).ToList() };
        await vm.Abrir();
        Assert.Equal("2 conectados", vm.EstadoBluetooth);
        fonte.Estado = fonte.Estado with { Aparelhos = [] };
        await vm.Abrir();
        Assert.Equal("Ligado", vm.EstadoBluetooth);
        fonte.Estado = fonte.Estado with { Bluetooth = false };
        await vm.Abrir();
        Assert.Equal("Desligado", vm.EstadoBluetooth);
    }

    [Theory]
    [InlineData("Discord", "Discord")]
    [InlineData("OneDrive\r\nAtualizado", "OneDrive")]
    [InlineData("  ", "Sem nome")]
    public void Nome_embaixo_do_icone(string dica, string nome) => Assert.Equal(nome, new IconeBandeja("1", dica, null, false).Nome);

    [Fact]
    public void Pendencias_contam_e_dizem_a_hora()
    {
        var p = new Pendencias();
        p.Entrou(new("a", "vitral", default, new DateTime(2027, 1, 1, 13, 40, 0), ""));
        Assert.Equal(("Sessão sem resposta", "A mais recente às 13:40"), (p.Titulo, p.Detalhe));
        p.Entrou(new("b", "campanhas", default, new DateTime(2027, 1, 1, 14, 2, 0), ""));
        Assert.Equal(("Sessões sem resposta", "A mais recente às 14:02"), (p.Titulo, p.Detalhe));
    }

    [Theory]
    [InlineData(1080, 1016)]
    [InlineData(720, 656)]
    [InlineData(150, 160)]
    public void Painel_nao_passa_do_fim_do_monitor(double altura, double esperado) =>
        Assert.Equal(esperado, PosicaoIlhas.AlturaMaximaPainel(new(0, 8, 200, 38), new(0, 0, 1920, altura)));
}
