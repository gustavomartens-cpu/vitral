using Vitral.Core.Letra;
using Vitral.Ui.Barra;

namespace Vitral.Ui.Tests;

/// A letra no cartão (spec da letra §2, §3 e §5), com letra inventada.
public sealed class LetraTests
{
    private static readonly DateTime Lida = new(2027, 1, 1, 10, 0, 0);
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    private sealed class Servico : IServicoLetra
    {
        private bool _ligada = true;
        public bool Ligada { get => _ligada; set { _ligada = value; Mudou?.Invoke(); } }
        public event Action? Mudou;
        public List<PedidoLetra> Pedidos { get; } = [];
        public List<PedidoLetra> Escondidas { get; } = [];
        public Dictionary<string, TaskCompletionSource<IReadOnlyList<LinhaLetra>?>> Lentas { get; } = [];
        public IReadOnlyList<LinhaLetra>? Letra { get; set; } = [new(S(10), "um"), new(S(20), "dois"), new(S(30), ""), new(S(40), "três")];
        public Task<IReadOnlyList<LinhaLetra>?> BuscarAsync(PedidoLetra p, CancellationToken c)
        {
            Pedidos.Add(p);
            return Lentas.TryGetValue(p.Titulo, out var t) ? t.Task : Task.FromResult(Letra);
        }
        public IOException? Recusa { get; set; }
        public void Esconder(PedidoLetra p) { if (Recusa is { } r) throw r; Escondidas.Add(p); Letra = null; Mudou?.Invoke(); }
    }

    /// Guarda os despertadores pedidos; o teste os toca.
    private sealed class Despertador : IDespertador
    {
        private sealed class Um(Despertador dono, TimeSpan em, Action acao) : IDisposable
        {
            public TimeSpan Em => em;
            public Action Acao => acao;
            public void Dispose() => dono._pendentes.Remove(this);
        }
        private readonly List<Um> _pendentes = [];
        public IReadOnlyList<TimeSpan> Pendentes => [.. _pendentes.Select(p => p.Em)];
        public IDisposable Em(TimeSpan espera, Action acao) { var u = new Um(this, espera, acao); _pendentes.Add(u); return u; }
        public void Tocar() { foreach (var p in _pendentes.ToArray()) { _pendentes.Remove(p); p.Acao(); } }
    }

    private readonly MidiaFalsa _midia = new();
    private readonly Servico _servico = new();
    private readonly AgoraFalso _agora = new(Lida);
    private readonly Despertador _despertador = new();

    private LetraViewModel Criar() => new(_midia, _servico, _agora, _despertador);

    private static EstadoMidia Musica(double posicao = 12, bool tocando = true, string titulo = "Janela", string app = "Spotify",
        string? album = "Sétimo Andar", double duracao = 200, DateTime? lida = null, string? artista = "Banda de Mentira") =>
        new(titulo, artista, app, tocando, null, new LinhaDoTempo(S(posicao), S(duracao), lida ?? Lida), Album: album);

    private LetraViewModel ComMouse(EstadoMidia m)
    {
        _midia.Atual = m;
        var vm = Criar();
        _agora.Agora = Lida.AddSeconds(1);
        vm.MouseEntrou();
        return vm;
    }

    [Fact]
    public void So_pede_com_o_mouse_em_cima()
    {
        _midia.Atual = Musica();
        using var vm = Criar();
        Assert.Empty(_servico.Pedidos);
        Assert.Empty(_despertador.Pendentes);
        _agora.Agora = Lida.AddSeconds(1);
        vm.MouseEntrou();
        Assert.Equal(new PedidoLetra("Janela", "Banda de Mentira", "Sétimo Andar", 200), Assert.Single(_servico.Pedidos));
        Assert.True(vm.Visivel);
        Assert.Equal(("", "um", "dois"), (vm.Anterior, vm.Atual, vm.Proxima));
    }

    [Fact]
    public void Um_despertador_so_para_a_proxima_linha()
    {
        using var vm = ComMouse(Musica(12)); // 1 s depois da leitura: 13 s
        Assert.Equal([S(7)], _despertador.Pendentes);
        _agora.Agora = Lida.AddSeconds(8);
        _despertador.Tocar();
        Assert.Equal(("um", "dois", "três"), (vm.Anterior, vm.Atual, vm.Proxima));
        _agora.Agora = Lida.AddSeconds(18.5);
        _despertador.Tocar();
        Assert.Equal(("dois", "♪", "três"), (vm.Anterior, vm.Atual, vm.Proxima)); // trecho sem canto
        _agora.Agora = Lida.AddSeconds(29);
        _despertador.Tocar();
        Assert.Equal(("dois", "três", ""), (vm.Anterior, vm.Atual, vm.Proxima));
        Assert.Empty(_despertador.Pendentes); // acabou a letra
    }

    [Fact]
    public void Antes_da_primeira_linha()
    {
        using var vm = ComMouse(Musica(2));
        Assert.Equal(("", "♪", "um"), (vm.Anterior, vm.Atual, vm.Proxima));
        Assert.Equal([S(7)], _despertador.Pendentes);
    }

    [Fact]
    public void Mouse_fora_para_tudo_e_a_volta_acerta()
    {
        using var vm = ComMouse(Musica(12));
        vm.MouseSaiu();
        Assert.Empty(_despertador.Pendentes);
        _agora.Agora = Lida.AddSeconds(10);
        vm.MouseEntrou();
        Assert.Equal("dois", vm.Atual);
        Assert.Single(_servico.Pedidos); // já tinha
    }

    [Fact]
    public void Pausa_para_e_avanco_refaz()
    {
        using var vm = ComMouse(Musica(12));
        _midia.Atual = Musica(13, tocando: false, lida: Lida.AddSeconds(1));
        Assert.Empty(_despertador.Pendentes);
        _agora.Agora = Lida.AddSeconds(60);
        Assert.Equal("um", vm.Atual);
        _midia.Atual = Musica(41, lida: Lida.AddSeconds(60));
        Assert.Equal("três", vm.Atual);
        _midia.Atual = Musica(11, lida: Lida.AddSeconds(60));
        Assert.Equal("um", vm.Atual);
        Assert.Equal([S(9)], _despertador.Pendentes);
    }

    [Fact]
    public void Troca_espera_o_sossego_e_ignora_o_tempo_velho()
    {
        using var vm = ComMouse(Musica(12));
        _agora.Agora = Lida.AddSeconds(100);
        _midia.Atual = Musica(12, titulo: "Outra"); // título novo com o tempo da anterior
        Assert.Equal((true, "", "♪", ""), (vm.Visivel, vm.Anterior, vm.Atual, vm.Proxima)); // guarda o lugar, sem a letra anterior
        Assert.Single(_servico.Pedidos);
        _midia.Atual = Musica(0, titulo: "Outra", duracao: 180, lida: Lida.AddSeconds(100));
        Assert.Equal([LetraViewModel.GuardaLugar, LetraViewModel.Sossego], _despertador.Pendentes);
        _agora.Agora = Lida.AddSeconds(100.4);
        _despertador.Tocar();
        Assert.Equal(180, _servico.Pedidos[^1].Segundos);
        Assert.Equal(2, _servico.Pedidos.Count);
        Assert.True(vm.Visivel);
        Assert.Equal("♪", vm.Atual);
    }

    [Fact]
    public void Tempo_velho_nao_mostra_linha()
    {
        using var vm = ComMouse(Musica(12));
        _agora.Agora = Lida.AddSeconds(100);
        _midia.Atual = Musica(12, titulo: "Outra");
        _agora.Agora = Lida.AddSeconds(100.5);
        _despertador.Tocar();
        Assert.False(vm.Visivel);
        _midia.Atual = Musica(12, titulo: "Outra", lida: Lida.AddSeconds(100));
        Assert.True(vm.Visivel);
        Assert.Equal("um", vm.Atual);
    }

    [Fact]
    public void Resposta_atrasada_da_anterior_nao_aparece()
    {
        var lenta = _servico.Lentas["Janela"] = new();
        using var vm = ComMouse(Musica(12));
        Assert.False(vm.Visivel);
        _servico.Letra = null;
        _midia.Atual = Musica(0, titulo: "Outra", lida: Lida.AddSeconds(1));
        _agora.Agora = Lida.AddSeconds(2);
        _despertador.Tocar();
        lenta.SetResult([new(S(0), "da anterior"), new(S(9), "x")]);
        Assert.False(vm.Visivel);
    }

    [Fact]
    public void Resposta_lenta_da_musica_certa_aparece()
    {
        var lenta = _servico.Lentas["Janela"] = new();
        using var vm = ComMouse(Musica(12));
        Assert.False(vm.Visivel);
        lenta.SetResult(_servico.Letra);
        Assert.Equal("um", vm.Atual);
        Assert.True(vm.Visivel);
    }

    [Fact]
    public void Primeira_musica_informada_com_tempo_antigo_vale()
    {
        using var vm = Criar(); // o Vitral abriu antes de o Windows informar a mídia
        _agora.Agora = Lida.AddSeconds(50);
        _midia.Atual = Musica(12, tocando: false);
        _agora.Agora = Lida.AddSeconds(51);
        vm.MouseEntrou();
        Assert.True(vm.Visivel);
        Assert.Equal("um", vm.Atual);
    }

    [Fact]
    public void Sessao_que_volta_com_tempo_antigo_vale()
    {
        using var vm = ComMouse(Musica(12, tocando: false));
        _midia.Atual = Musica(5, titulo: "Vídeo", app: "Chrome", album: null, lida: Lida.AddSeconds(30));
        _midia.Atual = null;
        _agora.Agora = Lida.AddSeconds(60);
        _midia.Atual = Musica(12, tocando: false);
        _agora.Agora = Lida.AddSeconds(61);
        _despertador.Tocar();
        Assert.True(vm.Visivel);
        Assert.Equal("um", vm.Atual);
    }

    [Fact]
    public void Tempo_novo_que_chega_antes_do_titulo_vale()
    {
        using var vm = ComMouse(Musica(12)); // visto no Spotify em 01/01/2027
        var tempo = Musica(0.2, duracao: 180, lida: Lida.AddSeconds(60));
        _agora.Agora = Lida.AddSeconds(60);
        _midia.Atual = tempo;
        _agora.Agora = Lida.AddSeconds(60.5);
        _midia.Atual = tempo with { Titulo = "Outra" };
        _agora.Agora = Lida.AddSeconds(61);
        _despertador.Tocar();
        Assert.Equal("Outra", _servico.Pedidos[^1].Titulo);
        Assert.True(vm.Visivel);
        Assert.Equal("um", vm.Proxima);
    }

    [Fact]
    public void Troca_para_musica_sem_letra_solta_o_lugar()
    {
        using var vm = ComMouse(Musica(12));
        _servico.Letra = null;
        _midia.Atual = Musica(0, titulo: "Outra", lida: Lida.AddSeconds(1));
        Assert.True(vm.Visivel);
        _agora.Agora = Lida.AddSeconds(2);
        _despertador.Tocar();
        Assert.False(vm.Visivel);
        Assert.Empty(_despertador.Pendentes);
    }

    [Fact]
    public void Lugar_guardado_tem_limite_e_sai_com_o_mouse()
    {
        using var vm = ComMouse(Musica(12));
        _midia.Atual = Musica(5, titulo: "Vídeo", app: "Chrome", album: null, lida: Lida.AddSeconds(1)); // nunca vai pedir
        Assert.True(vm.Visivel);
        _despertador.Tocar();
        Assert.False(vm.Visivel);

        _midia.Atual = Musica(12, lida: Lida.AddSeconds(1));
        _agora.Agora = Lida.AddSeconds(2);
        _despertador.Tocar();
        Assert.True(vm.Visivel);
        _midia.Atual = Musica(0, titulo: "Outra", lida: Lida.AddSeconds(2));
        vm.MouseSaiu();
        Assert.False(vm.Visivel);
        Assert.Empty(_despertador.Pendentes);
    }

    [Fact]
    public void Relogio_do_PC_atrasado_nao_deixa_acordando_sem_parar()
    {
        using var vm = ComMouse(Musica(5));
        _midia.Atual = Musica(5, titulo: "Outra", lida: Lida.AddSeconds(1));
        _agora.Agora = Lida.AddHours(-1);
        _despertador.Tocar();
        Assert.Equal(2, _servico.Pedidos.Count); // pediu, em vez de esperar o relógio alcançar
        Assert.True(Assert.Single(_despertador.Pendentes) > TimeSpan.FromMinutes(59));
    }

    [Fact]
    public void Descartado_nao_volta_a_trabalhar()
    {
        var vm = ComMouse(Musica());
        vm.Dispose();
        vm.MouseEntrou();
        Assert.False(vm.Visivel);
        Assert.Empty(_despertador.Pendentes);
    }

    [Fact]
    public void Mouse_de_volta_com_a_busca_andando_nao_pede_de_novo()
    {
        _servico.Lentas["Janela"] = new();
        using var vm = ComMouse(Musica(12));
        vm.MouseSaiu();
        vm.MouseEntrou();
        Assert.Single(_servico.Pedidos);
    }

    [Fact]
    public void Depois_de_uma_falha_tenta_de_novo_so_na_proxima_passada()
    {
        var letra = _servico.Letra;
        _servico.Letra = null;
        using var vm = ComMouse(Musica(12));
        _midia.Atual = Musica(12); // o Windows avisa de novo: não insiste
        Assert.Single(_servico.Pedidos);
        _servico.Letra = letra;
        vm.MouseSaiu();
        vm.MouseEntrou();
        Assert.Equal(2, _servico.Pedidos.Count);
        Assert.True(vm.Visivel);
    }

    public static TheoryData<EstadoMidia?> NaoPede => new()
    {
        null,
        Musica(app: "Chrome", album: null), // vídeo comum: o título não sai do PC
        Musica(app: "Chrome", album: " "),
        Musica(duracao: 20), Musica(duracao: 1000),
        Musica(artista: null), Musica(titulo: "Advertisement"),
        Musica() with { Previa = true },
        Musica() with { Tempo = null },
    };

    [Theory]
    [MemberData(nameof(NaoPede))]
    public void Nao_pede(EstadoMidia? m)
    {
        _midia.Atual = m;
        using var vm = Criar();
        _agora.Agora = Lida.AddSeconds(1);
        vm.MouseEntrou();
        _despertador.Tocar();
        Assert.Empty(_servico.Pedidos);
        Assert.False(vm.Visivel);
    }

    [Fact]
    public void Navegador_com_album_pede()
    {
        using var vm = ComMouse(Musica(app: "Chrome"));
        Assert.Single(_servico.Pedidos);
    }

    [Fact]
    public void Desligar_tira_e_o_x_tira()
    {
        using var vm = ComMouse(Musica());
        _servico.Ligada = false;
        Assert.False(vm.Visivel);
        Assert.Empty(_despertador.Pendentes);
        _servico.Ligada = true;
        Assert.True(vm.Visivel); // ligar com o mouse em cima busca de novo
        vm.EsconderCommand.Execute(null);
        Assert.Single(_servico.Escondidas);
        Assert.False(vm.Visivel);
        Assert.Empty(_despertador.Pendentes);
    }

    [Fact]
    public void O_x_recusado_avisa_e_a_letra_continua()
    {
        using var vm = ComMouse(Musica());
        string? aviso = null;
        vm.Recusado += m => aviso = m;
        _servico.Recusa = new Vitral.Core.Arquivos.ArquivoIndisponivelException("preso", new IOException());
        vm.EsconderCommand.Execute(null);
        Assert.Equal("preso", aviso);
        Assert.True(vm.Visivel);
    }

    [Fact]
    public void Solta_tudo_no_fim()
    {
        var vm = ComMouse(Musica());
        vm.Dispose();
        Assert.Empty(_despertador.Pendentes);
        _midia.Atual = Musica(titulo: "Outra");
        Assert.Empty(_despertador.Pendentes);
    }
}
