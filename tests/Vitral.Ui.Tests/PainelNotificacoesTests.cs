using Vitral.Core.Notificacoes;
using Vitral.Ui.Barra;

namespace Vitral.Ui.Tests;

public sealed class PainelNotificacoesTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 2, 10, 0, 0, TimeSpan.FromHours(-3));
    private static NotificacaoApp N(uint id, string app, double min) => new(id, app, app + " (nome)", $"T{id}", "texto", Agora.AddMinutes(-min));
    private static PainelNotificacoesViewModel Criar() => new(() => Agora);

    [Fact]
    public void Agrupa_e_mostra_o_estado()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [N(1, "Chrome", 5), N(2, "Email", 1), N(3, "Chrome", 30)]);
        Assert.Equal(["Email", "Chrome"], p.Grupos.Select(g => g.AppId));
        Assert.Equal("Chrome (nome)", p.Grupos[1].NomeApp);
        Assert.Equal(["há 5 min", "há 30 min"], p.Grupos[1].Linhas.Select(i => i.Quando));
        Assert.Null(p.TextoEstado);
        Assert.False(p.Vazio);
        p.Atualizar(EstadoNotificacoes.SemPermissao, []);
        Assert.Equal(RegrasNotificacoes.Texto(EstadoNotificacoes.SemPermissao), p.TextoEstado);
        Assert.False(p.Vazio); // o texto do estado ocupa o lugar do "Nenhuma notificação"
    }

    [Fact]
    public void Limpar_um_grupo_e_tudo_pedem_ao_servico()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [N(1, "Chrome", 5)]);
        var pedidos = new List<string>();
        p.PediuLimpar += ids => pedidos.Add($"um {string.Join("+", ids)}");
        p.PediuLimparApp += app => pedidos.Add($"app {app}");
        p.PediuLimparTudo += () => pedidos.Add("tudo");
        p.PediuAbrirApp += app => pedidos.Add($"abrir {app}");
        p.PediuCentral += () => pedidos.Add("central");
        p.LimparCommand.Execute(p.Grupos[0].Linhas[0]);
        p.LimparAppCommand.Execute(p.Grupos[0]);
        p.LimparTudoCommand.Execute(null);
        p.AbrirAppCommand.Execute(p.Grupos[0].Linhas[0]);
        p.AbrirCentralCommand.Execute(null);
        Assert.Equal(["um 1", "app Chrome", "tudo", "abrir Chrome", "central"], pedidos);
    }

    [Fact]
    public void Ao_avisar_Grupos_o_Vazio_ja_vale()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, []);
        var vistos = new List<bool>();
        p.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(p.Grupos)) vistos.Add(p.Vazio); };
        p.Atualizar(EstadoNotificacoes.Ligado, [N(1, "Chrome", 1)]);
        p.Atualizar(EstadoNotificacoes.Ligado, []);
        Assert.Equal([false, true], vistos);
    }

    [Fact]
    public void Vazio_mostra_nenhuma()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, []);
        Assert.True(p.Vazio);
        Assert.Empty(p.Grupos);
    }

    private static NotificacaoApp A(uint id, string titulo, double min) => new(id, "Alien", "Alien", titulo, null, Agora.AddMinutes(-min));

    [Fact]
    public void Iguais_numa_linha_com_contagem_e_horarios()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [A(1, "Equilibrado", 5), A(2, "Desempenho", 6), A(3, "Equilibrado", 30)]);
        var linha = p.Grupos[0].Linhas[0];
        Assert.Equal((2, "há 5 min", false), (linha.Quantas, linha.Quando, linha.Aberta));
        Assert.Equal(["há 30 min"], linha.Outras);
        Assert.Equal("NOTIFICAÇÕES · 3", p.Cabecalho);
        Assert.True(p.Grupos[0].PodeLimparTodos);
        IReadOnlyList<uint>? limpos = null;
        p.PediuLimpar += ids => limpos = ids;
        p.LimparCommand.Execute(linha);
        Assert.Equal([1u, 3u], limpos!);
    }

    [Fact]
    public void Linha_aberta_continua_aberta_quando_chega_outra()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [A(1, "Equilibrado", 5), A(3, "Equilibrado", 30)]);
        p.AlternarIguaisCommand.Execute(p.Grupos[0].Linhas[0]);
        Assert.True(p.Grupos[0].Linhas[0].Aberta);
        p.Atualizar(EstadoNotificacoes.Ligado, [A(9, "Equilibrado", 0), A(1, "Equilibrado", 5), A(3, "Equilibrado", 30)]);
        Assert.Equal((true, 3), (p.Grupos[0].Linhas[0].Aberta, p.Grupos[0].Linhas[0].Quantas));
        p.AlternarIguaisCommand.Execute(p.Grupos[0].Linhas[0]);
        Assert.False(p.Grupos[0].Linhas[0].Aberta);
    }

    [Fact]
    public void Limpa_e_volta_fechada()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [A(1, "Equilibrado", 5), A(3, "Equilibrado", 30)]);
        p.AlternarIguaisCommand.Execute(p.Grupos[0].Linhas[0]);
        p.Atualizar(EstadoNotificacoes.Ligado, []);
        p.Atualizar(EstadoNotificacoes.Ligado, [A(5, "Equilibrado", 1), A(6, "Equilibrado", 2)]);
        Assert.False(p.Grupos[0].Linhas[0].Aberta);
    }

    [Fact]
    public void Mostra_tres_linhas_e_o_resto_em_Mais()
    {
        var p = Criar();
        var cinco = Enumerable.Range(1, 5).Select(i => A((uint)i, $"T{i}", i)).ToList();
        p.Atualizar(EstadoNotificacoes.Ligado, cinco);
        Assert.Equal((3, "Mais 2"), (p.Grupos[0].Linhas.Count, p.Grupos[0].TextoMais));
        p.AlternarMaisCommand.Execute(p.Grupos[0]);
        Assert.Equal((5, "Mostrar menos"), (p.Grupos[0].Linhas.Count, p.Grupos[0].TextoMais));
        p.Atualizar(EstadoNotificacoes.Ligado, cinco.Take(3).ToList());
        Assert.Null(p.Grupos[0].TextoMais);
        p.Atualizar(EstadoNotificacoes.Ligado, cinco);
        Assert.Equal(3, p.Grupos[0].Linhas.Count); // o que ficou sem sobra volta fechado
    }

    [Fact]
    public void Um_aviso_so_nao_tem_Limpar_do_app_nem_contagem()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [A(1, "Um", 5)]);
        Assert.False(p.Grupos[0].PodeLimparTodos);
        Assert.Equal(1, p.Grupos[0].Linhas[0].Quantas);
        Assert.Equal("Alien, Um, há 5 min. Abrir o app", p.Grupos[0].Linhas[0].Descricao);
        p.Atualizar(EstadoNotificacoes.Ligado, []);
        Assert.Equal(("NOTIFICAÇÕES", false), (p.Cabecalho, p.TemAvisos));
    }

    [Fact]
    public void Sem_titulo_usa_o_texto_ou_o_nome()
    {
        var p = Criar();
        p.Atualizar(EstadoNotificacoes.Ligado, [new(1, "X", "Xis", null, null, Agora)]);
        Assert.Equal(("Xis", null), (p.Grupos[0].Linhas[0].Titulo, p.Grupos[0].Linhas[0].Texto));
    }
}
