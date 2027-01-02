using System.IO.Compression;
using Vitral.Core.Aplicacao;
using Vitral.Core.Configuracao;
using Vitral.Core.Nativo;
using Vitral.Core.Papel;
using Vitral.Core.Perfis;
using Vitral.Core.Registro;
using Vitral.Core.Retratos;
using Vitral.Core.Servicos;

namespace Vitral.Core.Tests;

/// O papel de parede do perfil (spec de 29/12/2026), com o Windows e o Wallpaper Engine falsos.
public sealed class PapelTests : IDisposable
{
    private const string M1 = @"\\?\DISPLAY#SAM79A8#5&1&0&UID1#{guid}", M2 = @"\\?\DISPLAY#MLT0236#4&2&0&UID2#{guid}";

    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "vitral-testes-" + Guid.NewGuid().ToString("N"));
    private readonly WindowsFalso _windows = new();
    private readonly MotorFalso _motor = new();
    private readonly RepositorioPerfis _perfis;
    private readonly ServicoConfig _config;
    private readonly ServicoPapel _papel;
    private readonly ServicoRetratos _retratos;
    private readonly ServicoVitral _servico;

    public PapelTests()
    {
        Directory.CreateDirectory(_pasta);
        _perfis = new RepositorioPerfis(Path.Combine(_pasta, "perfis"));
        _config = new ServicoConfig(Path.Combine(_pasta, "config.json"));
        _papel = new ServicoPapel(_windows, _motor, _config, Path.Combine(_pasta, "retratos", "imagens"), _perfis.CaminhoDaImagem);
        var registro = new RegistroEmMemoria();
        _retratos = new ServicoRetratos(registro, Path.Combine(_pasta, "retratos"), papel: _papel);
        _servico = new ServicoVitral(new Aplicador(registro, _retratos, new SemAviso(), papel: _papel), _retratos, _perfis, _config);
        _windows.Monitores = [new(M1, true, true, 0, 0, 2560, 1440), new(M2, true, false, -1080, 0, 1080, 1920)];
        string antes = Imagem("antes.jpg", 1);
        _windows.Imagens = new() { [M1] = antes, [M2] = antes };
        _windows.Posicao = 5;
    }

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private string Imagem(string nome, byte semente)
    {
        string arquivo = Path.Combine(_pasta, nome);
        File.WriteAllBytes(arquivo, [0xFF, 0xD8, 0xFF, semente, 1, 2, 3]);
        return arquivo;
    }

    private string Salvar(string nome, PapelPerfil? papel)
    {
        _perfis.Salvar(new Perfil(PerfilJson.EsquemaSuportado, nome, null, null, Papel: papel));
        return nome;
    }

    private string Guardar(string perfil, byte semente) => _perfis.GuardarImagem(perfil, Imagem($"o{semente}.jpg", semente));
    private string Caminho(string perfil, string nome) => _perfis.CaminhoDaImagem(perfil, nome)!;

    // ---- escolha da imagem ----

    private static readonly MonitorDaTela Principal = new(M1, true, true, 0, 0, 2560, 1440), Segundo = new(M2, true, false, 0, 0, 1080, 1920);

    [Fact]
    public void Id_exato_vale_mais_que_a_imagem_geral()
    {
        var p = new PapelPerfil("geral", [new(M2, "dois")]);
        Assert.Equal("dois", EscolhaDoPapel.Para(p, Segundo, [Principal, Segundo]));
        Assert.Equal("geral", EscolhaDoPapel.Para(p, Principal, [Principal, Segundo]));
    }

    [Fact]
    public void Mesmo_modelo_noutra_porta_recebe_a_imagem_dele()
    {
        var p = new PapelPerfil(null, [new(@"\\?\DISPLAY#MLT0236#9&9&0&UID9#{guid}", "dois")]);
        Assert.Equal("dois", EscolhaDoPapel.Para(p, Segundo, [Principal, Segundo]));
        Assert.Null(EscolhaDoPapel.Para(p, Principal, [Principal, Segundo]));
    }

    [Fact]
    public void Dois_monitores_iguais_nao_roubam_a_imagem_um_do_outro()
    {
        var outro = Segundo with { Id = @"\\?\DISPLAY#MLT0236#4&2&0&UID3#{guid}" };
        var p = new PapelPerfil(null, [new(M2, "dois")]);
        Assert.Null(EscolhaDoPapel.Para(p, outro, [Segundo, outro]));
    }

    [Fact]
    public void Noutro_computador_o_principal_recebe_a_do_principal()
    {
        var p = new PapelPerfil(null, [new(@"\\?\DISPLAY#XYZ0001#1#{guid}", "um", Principal: true), new(@"\\?\DISPLAY#XYZ0002#1#{guid}", "dois")]);
        Assert.Equal("um", EscolhaDoPapel.Para(p, Principal, [Principal, Segundo]));
        Assert.Null(EscolhaDoPapel.Para(p, Segundo, [Principal, Segundo]));
    }

    // ---- aplicar ----

    [Fact]
    public void Uma_imagem_por_monitor_mexe_so_nos_escolhidos_e_para_o_motor_por_ultimo()
    {
        string antes = _windows.Imagens[M1];
        string img = Guardar("p", 2);
        _motor.Desenhando = true;
        _motor.AoParar = () => Assert.Equal(Caminho("p", img), _windows.Imagens[M2]); // sem piscar a antiga
        var r = _servico.Aplicar(Salvar("p", new PapelPerfil(null, [new(M2, img)], AjustePapel.Ajustar)));
        Assert.True(r.Ok);
        Assert.Equal((antes, Caminho("p", img)), (_windows.Imagens[M1], _windows.Imagens[M2]));
        Assert.Equal(3, _windows.Posicao);
        Assert.False(_motor.Desenhando);
    }

    [Fact]
    public void Estender_so_vale_com_uma_imagem_para_todos()
    {
        string img = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(null, [new(M2, img)], AjustePapel.Estender)));
        Assert.Equal(4, _windows.Posicao);
        _servico.Aplicar(Salvar("p", new PapelPerfil(img, null, AjustePapel.Estender)));
        Assert.Equal(5, _windows.Posicao);
    }

    [Fact]
    public void Nao_mexer_nao_toca_no_papel_nem_tira_retrato_dele()
    {
        _motor.Desenhando = true;
        _servico.Aplicar(Salvar("p", null));
        Assert.Equal(0, _windows.Mudancas);
        Assert.True(_motor.Desenhando);
        Assert.Null(_retratos.Ultimo()!.Papel);
    }

    [Fact]
    public void Nao_mexer_retoma_o_motor_que_o_Vitral_parou_e_desfazer_volta_a_parar()
    {
        _motor.Desenhando = true;
        string img = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        _servico.Aplicar(Salvar("q", null));
        Assert.True(_motor.Desenhando);
        _servico.Desfazer();
        Assert.False(_motor.Desenhando);
        Assert.Equal(Caminho("p", img), _windows.Imagens[M1]);
    }

    [Fact]
    public void Imagem_que_sumiu_vira_aplicado_em_parte()
    {
        var r = _servico.Aplicar(Salvar("p", new PapelPerfil("0123456789abcdef.jpg")));
        Assert.False(r.Ok);
        Assert.Equal(0, _windows.Mudancas);
    }

    [Fact]
    public void Falha_do_Windows_vira_aplicado_em_parte_e_nao_para_o_motor()
    {
        _motor.Desenhando = true;
        string img = Guardar("p", 2);
        _windows.Falhar = true;
        Assert.False(_servico.Aplicar(Salvar("p", new PapelPerfil(img))).Ok);
        Assert.True(_motor.Desenhando);
    }

    [Fact]
    public void Sem_conseguir_ler_o_papel_de_antes_nao_troca()
    {
        string img = Guardar("p", 2);
        _windows.FalharAoLer = true;
        var r = _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        Assert.False(r.Ok);
        Assert.Equal(0, _windows.Mudancas);
    }

    // ---- voltar ----

    [Fact]
    public void Monitor_ligado_depois_do_retrato_tambem_perde_a_imagem_do_perfil()
    {
        var todos = _windows.Monitores;
        string antes = _windows.Imagens[M1];
        _windows.Monitores = [todos[0]];
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        _servico.CancelarTeste();
        Assert.Equal((antes, antes), (_windows.Imagens[M1], _windows.Imagens[M2]));
    }

    [Fact]
    public void Testar_e_voltar_devolve_imagens_diferentes_ajuste_e_motor()
    {
        string a = Imagem("a.jpg", 10), b = Imagem("b.jpg", 11);
        _windows.Imagens = new() { [M1] = a, [M2] = b };
        _motor.Desenhando = true;
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        Assert.Empty(_servico.CancelarTeste());
        Assert.Equal((a, b, 5), (_windows.Imagens[M1], _windows.Imagens[M2], _windows.Posicao));
        Assert.True(_motor.Desenhando);
    }

    [Fact]
    public void Estender_volta_mesmo_com_o_perfil_em_estender()
    {
        string antes = _windows.Imagens[M1], img = Guardar("p", 2);
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(img, null, AjustePapel.Estender)));
        Assert.Equal((Caminho("p", img), 5), (_windows.Imagens[M2], _windows.Posicao));
        Assert.Empty(_servico.CancelarTeste());
        Assert.Equal((antes, antes, 5), (_windows.Imagens[M1], _windows.Imagens[M2], _windows.Posicao));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Original_apagado_ou_trocado_volta_pela_copia(bool apagar)
    {
        string antes = _windows.Imagens[M1];
        byte[] conteudo = File.ReadAllBytes(antes);
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        if (apagar) File.Delete(antes); else File.WriteAllBytes(antes, [9, 9]);
        Assert.Empty(_servico.CancelarTeste());
        Assert.NotEqual(antes, _windows.Imagens[M1]);
        Assert.Equal(conteudo, File.ReadAllBytes(_windows.Imagens[M1]));
    }

    [Fact]
    public void Queda_no_meio_do_teste_devolve_ao_reabrir()
    {
        string antes = _windows.Imagens[M1];
        _motor.Desenhando = true;
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        Assert.True(_servico.AoIniciar(true).TesteCancelado);
        Assert.Equal(antes, _windows.Imagens[M1]);
        Assert.True(_motor.Desenhando);
    }

    [Fact]
    public void Cor_solida_volta()
    {
        _windows.Imagens = new() { [M1] = "", [M2] = "" };
        _windows.Cor = 0x5A3C14;
        _windows.Tipo = TipoPapel.CorSolida;
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        Assert.Empty(_servico.CancelarTeste());
        Assert.Equal((TipoPapel.CorSolida, 0x5A3C14u), (_windows.Tipo, _windows.Cor));
    }

    [Fact]
    public void Slides_voltam_com_as_opcoes()
    {
        _windows.Tipo = TipoPapel.Slides;
        _windows.Slides = new(["C:\\fotos"], 1, 600000);
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        Assert.Equal(TipoPapel.Imagem, _windows.Tipo);
        Assert.Empty(_servico.CancelarTeste());
        Assert.Equal(TipoPapel.Slides, _windows.Tipo);
        Assert.Equal((1, 600000u), (_windows.Slides!.Opcoes, _windows.Slides.Intervalo));
        Assert.Equal(["C:\\fotos"], _windows.Slides.Itens);
    }

    [Fact]
    public void Spotlight_volta_a_ultima_imagem_e_avisa()
    {
        string antes = _windows.Imagens[M1];
        _windows.Tipo = TipoPapel.Spotlight;
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        var item = Assert.Single(_servico.CancelarTeste());
        Assert.Equal(ServicoPapel.NomeSpotlight, item.Valor.Nome);
        Assert.Equal(antes, _windows.Imagens[M1]);
    }

    [Fact]
    public void Monitor_que_nao_estava_ligado_no_retrato_nao_atrapalha_a_volta()
    {
        string antes = _windows.Imagens[M1];
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        _windows.Monitores = [_windows.Monitores[0]];
        Assert.Empty(_servico.CancelarTeste());
        Assert.Equal(antes, _windows.Imagens[M1]);
    }

    [Fact]
    public void Desfazer_e_desfazer_de_novo()
    {
        string antes = _windows.Imagens[M1], img = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        _servico.Desfazer();
        Assert.Equal(antes, _windows.Imagens[M1]);
        _servico.Desfazer();
        Assert.Equal(Caminho("p", img), _windows.Imagens[M1]);
    }

    [Fact]
    public void Original_guarda_o_papel_de_antes_da_primeira_troca()
    {
        _servico.Aplicar(Salvar("sem", null));
        string depois = Imagem("depois.jpg", 20);
        _windows.Imagens = new() { [M1] = depois, [M2] = depois };
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        _servico.Aplicar(Salvar("r", new PapelPerfil(Guardar("r", 3))));
        Assert.Empty(_servico.Original());
        Assert.Equal(depois, _windows.Imagens[M1]);
    }

    [Fact]
    public void Original_sem_troca_do_Vitral_nao_mexe_no_papel()
    {
        _servico.Aplicar(Salvar("sem", null));
        _servico.Original();
        Assert.Equal(0, _windows.Mudancas);
    }

    [Fact]
    public void Copias_sem_retrato_saem_mas_a_que_esta_na_tela_fica()
    {
        string antes = _windows.Imagens[M1];
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        File.Delete(antes);
        _servico.CancelarTeste();
        string copia = _windows.Imagens[M1];
        File.Delete(Path.Combine(_pasta, "retratos", "original.json"));
        for (int i = 0; i < 12; i++) _servico.Aplicar(Salvar("sem", null));
        Assert.True(File.Exists(copia));
        _windows.Imagens = new() { [M1] = "", [M2] = "" };
        _servico.Aplicar("sem");
        Assert.False(File.Exists(copia));
    }

    // ---- revisão final ----

    [Fact]
    public void Desfazer_depois_do_login_volta_ao_papel_de_antes()
    {
        string antes = _windows.Imagens[M1];
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        for (int i = 0; i < 12; i++) _servico.AoIniciar(true);
        Assert.Empty(_servico.Desfazer());
        Assert.Equal(antes, _windows.Imagens[M1]);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Depois_de_voltar_o_login_nao_reaplica_o_perfil(bool original)
    {
        string antes = _windows.Imagens[M1];
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        if (original) _servico.Original(); else _servico.Desfazer();
        Assert.Null(_servico.PerfilAtivo);
        _servico.AoIniciar(true);
        Assert.Equal(antes, _windows.Imagens[M1]);
    }

    [Fact]
    public void Original_retoma_o_motor_que_abriu_depois_do_retrato()
    {
        Salvar("p", new PapelPerfil(Guardar("p", 2)));
        _config.Gravar(_config.Ler() with { PerfilAtivo = "p" });
        _servico.AoIniciar(true); // o motor ainda não abriu
        _motor.Desenhando = true;
        _papel.Conferir();
        Assert.False(_motor.Desenhando);
        Assert.Empty(_servico.Original());
        Assert.True(_motor.Desenhando);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Voltar_enquanto_o_motor_ainda_esta_parando_o_retoma(bool original)
    {
        var p = Salvar("p", new PapelPerfil(Guardar("p", 2)));
        _servico.Aplicar(p);
        _motor.Lento = _motor.Desenhando = true; // abriu depois do Vitral
        _papel.Conferir();
        if (original) _servico.Original(); else _papel.Aplicar("nada", null);
        _motor.Assentar();
        Assert.True(_motor.Desenhando);
    }

    [Theory, InlineData("""{"imagem":"0123456789abcdef.jpg"}"""), InlineData("null"), InlineData("""{"monitor":" ","imagem":"0123456789abcdef.jpg"}""")]
    public void Perfil_com_monitor_sem_nome_e_recusado(string entrada) =>
        Assert.Throws<PerfilInvalidoException>(() => PerfilJson.Ler($$$"""{"esquema":4,"nome":"x","papel":{"porMonitor":[{{{entrada}}}]}}"""));

    [Fact]
    public void Monitor_desligado_ao_aplicar_recebe_a_imagem_quando_volta()
    {
        var todos = _windows.Monitores;
        _papel.MonitoresMudaram();
        _windows.Monitores = [todos[0]];
        string img = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        Assert.Equal(Caminho("p", img), _windows.Imagens[M2]);
    }

    [Fact]
    public void Perfil_so_com_imagem_de_monitor_desligado_espera_por_ele()
    {
        var todos = _windows.Monitores;
        _windows.Monitores = [todos[0]];
        _motor.Desenhando = true;
        string img = Guardar("p", 2);
        Assert.True(_servico.Aplicar(Salvar("p", new PapelPerfil(null, [new(M2, img)]))).Ok);
        _papel.Conferir();
        Assert.True(_motor.Desenhando); // nada na tela ainda: o motor segue
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        Assert.Equal(Caminho("p", img), _windows.Imagens[M2]);
        Assert.False(_motor.Desenhando);
    }

    [Fact]
    public void Volta_recusada_em_monitor_desligado_e_avisada()
    {
        _windows.Posicao = 4; // em "Estender" a volta é uma gravação só, para todos
        _servico.IniciarTeste(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        _windows.Monitores = [_windows.Monitores[0]];
        _windows.Recusados.Add(M2);
        Assert.Equal(ServicoPapel.NomeDesligado, Assert.Single(_servico.CancelarTeste()).Valor.Nome);
    }

    [Fact]
    public void Sem_conseguir_copiar_a_imagem_de_antes_nao_troca()
    {
        string img = Guardar("p", 2);
        using var preso = new FileStream(_windows.Imagens[M1], FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.False(_servico.Aplicar(Salvar("p", new PapelPerfil(img))).Ok);
        Assert.Equal(0, _windows.Mudancas);
    }

    [Fact]
    public void Dois_monitores_iguais_noutras_portas_recebem_cada_um_a_sua()
    {
        MonitorDaTela a = Principal with { Id = @"\\?\DISPLAY#IGU0001#a#{g}" }, b = Segundo with { Id = @"\\?\DISPLAY#IGU0001#b#{g}" };
        var p = new PapelPerfil(null, [new(@"\\?\DISPLAY#IGU0001#x#{g}", "um"), new(@"\\?\DISPLAY#IGU0001#y#{g}", "dois")]);
        Assert.Equal(("um", "dois"), (EscolhaDoPapel.Para(p, a, [a, b]), EscolhaDoPapel.Para(p, b, [a, b])));
    }

    // ---- Wallpaper Engine já parado antes do perfil (relato de 01/01/2027) ----

    /// Aberto e parado, com a foto que ele grava ainda como papel do Windows.
    private void MotorParadoComAFotoDele()
    {
        string foto = Imagem("WallpaperEngineOverride_randomX.jpg", 30);
        _windows.Imagens = new() { [M1] = foto, [M2] = foto };
        _motor.Desenhando = false;
    }

    [Fact]
    public void Sair_do_perfil_com_imagem_retoma_o_motor_que_ja_estava_parado_com_a_foto_dele()
    {
        MotorParadoComAFotoDele();
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        _servico.Aplicar(Salvar("q", null));
        Assert.True(_motor.Desenhando);
    }

    [Theory, InlineData("desfazer"), InlineData("testar"), InlineData("original")]
    public void Voltar_ao_papel_do_motor_o_retoma_mesmo_que_ja_estivesse_parado(string como)
    {
        MotorParadoComAFotoDele();
        var p = Salvar("p", new PapelPerfil(Guardar("p", 2)));
        if (como == "testar") { _servico.IniciarTeste(p); _servico.CancelarTeste(); }
        else { _servico.Aplicar(p); if (como == "original") _servico.Original(); else _servico.Desfazer(); }
        Assert.True(_motor.Desenhando);
        Assert.Null(_config.Ler().Papel);
    }

    [Theory, InlineData("nao mexer"), InlineData("desfazer"), InlineData("testar"), InlineData("original")]
    public void Motor_parado_com_imagem_propria_na_tela_continua_parado(string como)
    {
        var p = Salvar("p", new PapelPerfil(Guardar("p", 2)));
        if (como == "testar") { _servico.IniciarTeste(p); _servico.CancelarTeste(); }
        else _servico.Aplicar(p);
        if (como == "nao mexer") _servico.Aplicar(Salvar("q", null));
        if (como == "desfazer") _servico.Desfazer();
        if (como == "original") _servico.Original();
        Assert.False(_motor.Desenhando);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Desfazer_de_volta_ao_perfil_com_imagem_para_o_motor_e_sair_de_novo_o_retoma(bool retratoAntigo)
    {
        MotorParadoComAFotoDele();
        string img = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        // Na 0.26.1 e antes, a marca ficava falsa neste caso.
        if (retratoAntigo) _config.Atualizar(c => c with { Papel = c.Papel! with { ParouMotor = false } });
        _servico.Aplicar(Salvar("q", null));
        _motor.Desenhando = true;
        _servico.Desfazer();
        Assert.False(_motor.Desenhando);
        Assert.Equal(Caminho("p", img), _windows.Imagens[M1]);
        _servico.Aplicar("q");
        Assert.True(_motor.Desenhando);
    }

    [Fact]
    public void Motor_parado_volta_tambem_quando_a_imagem_so_entrou_com_o_monitor_ligado_depois()
    {
        MotorParadoComAFotoDele();
        var todos = _windows.Monitores;
        _windows.Monitores = [todos[0]];
        _servico.Aplicar(Salvar("p", new PapelPerfil(null, [new(M2, Guardar("p", 2))])));
        Assert.False(_config.Ler().Papel!.ParouMotor); // nada na tela ainda
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        _servico.Aplicar(Salvar("q", null));
        Assert.True(_motor.Desenhando);
    }

    // ---- login e monitores ----

    [Fact]
    public void Conferir_para_o_motor_que_abriu_depois_e_repoe_a_imagem()
    {
        string img = Guardar("p", 2);
        _motor.Desenhando = true;
        _servico.Aplicar(Salvar("p", new PapelPerfil(img)));
        string foto = Imagem("WallpaperEngineOverride_randomX.jpg", 30);
        _windows.Imagens = new() { [M1] = foto, [M2] = foto };
        _motor.Desenhando = true;
        _papel.Conferir();
        Assert.False(_motor.Desenhando);
        Assert.Equal(Caminho("p", img), _windows.Imagens[M1]);
        int mudancas = _windows.Mudancas;
        _papel.Conferir();
        Assert.Equal(mudancas, _windows.Mudancas);
    }

    [Fact]
    public void Conferir_nao_mexe_no_papel_que_o_usuario_trocou_nem_sem_papel_aplicado()
    {
        _motor.Desenhando = true;
        _papel.Conferir();
        Assert.True(_motor.Desenhando);
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        string dele = Imagem("dele.jpg", 31);
        _windows.Imagens = new() { [M1] = dele, [M2] = dele };
        _papel.Conferir();
        Assert.Equal(dele, _windows.Imagens[M1]);
    }

    [Fact]
    public void Monitor_que_aparece_recebe_a_imagem_dele_e_os_outros_ficam()
    {
        string um = Guardar("p", 2), dois = Guardar("p", 3);
        var todos = _windows.Monitores;
        _windows.Monitores = [todos[0]];
        _servico.Aplicar(Salvar("p", new PapelPerfil(null, [new(M1, um), new(M2, dois)])));
        string dele = Imagem("dele.jpg", 31);
        _windows.Imagens[M1] = dele;
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        Assert.Equal((dele, Caminho("p", dois)), (_windows.Imagens[M1], _windows.Imagens[M2]));
    }

    [Fact]
    public void Monitor_que_dorme_e_volta_fica_com_o_papel_que_o_usuario_pos()
    {
        var todos = _windows.Monitores;
        _servico.Aplicar(Salvar("p", new PapelPerfil(Guardar("p", 2))));
        string dele = Imagem("dele.jpg", 31);
        _windows.Imagens[M2] = dele;
        _windows.Monitores = [todos[0]];
        _papel.MonitoresMudaram();
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        Assert.Equal(dele, _windows.Imagens[M2]);
    }

    // ---- imagens do perfil e pacote ----

    [Theory, InlineData(@"..\..\x.jpg"), InlineData("x.exe"), InlineData(@"C:\x.jpg"), InlineData("")]
    public void Nome_de_imagem_estranho_nao_vira_caminho(string nome) => Assert.Null(_perfis.CaminhoDaImagem("p", nome));

    [Fact]
    public void Guardar_recusa_o_que_nao_e_imagem()
    {
        string texto = Path.Combine(_pasta, "x.jpg");
        File.WriteAllText(texto, "nada");
        Assert.Throws<PerfilInvalidoException>(() => _perfis.GuardarImagem("p", texto));
    }

    [Fact]
    public void Limpar_tira_so_as_imagens_sem_uso()
    {
        string a = Guardar("p", 2), b = Guardar("p", 3), c = Guardar("p", 4);
        string naTela = Caminho("p", c);
        _perfis.LimparImagens(_perfis.Carregar(Salvar("p", new PapelPerfil(a))), [naTela]);
        Assert.NotNull(_perfis.CaminhoDaImagem("p", a));
        Assert.Null(_perfis.CaminhoDaImagem("p", b));
        Assert.NotNull(_perfis.CaminhoDaImagem("p", c));
    }

    private string Exportado(out string a, out string b)
    {
        (a, b) = (Guardar("p", 2), Guardar("p", 3));
        Salvar("p", new PapelPerfil(a, [new(M2, b, false)], AjustePapel.Ajustar));
        string zip = Path.Combine(_pasta, "p.vitral");
        Pacote.Exportar(_perfis, ["p"], zip, "1", "1");
        return zip;
    }

    [Fact]
    public void Pacote_leva_e_traz_as_imagens()
    {
        string zip = Exportado(out var a, out var b);
        var destino = new RepositorioPerfis(Path.Combine(_pasta, "outro"));
        var p = Assert.Single(Pacote.Importar(zip, destino));
        Assert.Equal((a, b, AjustePapel.Ajustar), (p.Papel!.Imagem, p.Papel.PorMonitor![0].Imagem, p.Papel.Ajuste));
        Assert.Equal(File.ReadAllBytes(Caminho("p", a)), File.ReadAllBytes(destino.CaminhoDaImagem("p", a)!));
        Assert.NotNull(destino.CaminhoDaImagem("p", b));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Pacote_com_imagem_ausente_ou_trocada_nao_grava_nada(bool ausente)
    {
        string zip = Exportado(out var a, out _);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            z.GetEntry($"perfis/p/papel/{a}")!.Delete();
            if (!ausente)
            {
                using var s = z.CreateEntry($"perfis/p/papel/{a}").Open();
                s.Write([0xFF, 0xD8, 0xFF, 99]);
            }
        }
        var destino = new RepositorioPerfis(Path.Combine(_pasta, "outro"));
        Assert.Throws<PerfilInvalidoException>(() => Pacote.Importar(zip, destino));
        Assert.Empty(destino.Nomes());
    }

    private sealed class SemAviso : INotificador
    {
        public void AvisarMudancaDeTema() { }
        public void AvisarMudancaDaBarra() { }
        public void AvisarOcultarAutomatico(bool ligado) { }
    }

    // ---- perfil excluído (spec de excluir perfil, 01/01/2027) ----

    private void Excluir(string perfil) => _perfis.Excluir(perfil, p => Directory.Delete(p, recursive: true), _papel.EmUso());

    [Fact]
    public void Em_uso_e_o_ativo_ou_o_do_teste()
    {
        Salvar("Um", null);
        Salvar("Dois", null);
        Assert.False(_servico.EmUso("Um"));
        _servico.Aplicar("Um");
        Assert.True(_servico.EmUso("UM"));
        _servico.IniciarTeste("Dois");
        Assert.True(_servico.EmUso("dois"));
        Assert.True(_servico.EmUso("Um"));
        _servico.CancelarTeste();
        Assert.False(_servico.EmUso("Dois"));
    }

    [Fact]
    public void Desfazer_depois_de_excluir_devolve_a_imagem_ate_ao_monitor_religado()
    {
        var todos = _windows.Monitores;
        _papel.MonitoresMudaram();
        _windows.Monitores = [todos[0]];
        string a = Guardar("p", 2), b = Guardar("p", 3); // a do segundo monitor só está no papel aplicado, não na tela
        _servico.Aplicar(Salvar("p", new PapelPerfil(a, [new(M2, b)])));
        _servico.Aplicar(Salvar("q", new PapelPerfil(Guardar("q", 4))));
        Excluir("p");
        Assert.DoesNotContain("p", _perfis.Nomes());

        _servico.Desfazer();
        Assert.Equal(2, File.ReadAllBytes(_windows.Imagens[M1])[3]);
        _windows.Monitores = todos;
        _papel.MonitoresMudaram();
        Assert.Equal(3, File.ReadAllBytes(_windows.Imagens[M2])[3]);
    }

    [Fact]
    public void Em_uso_vale_para_nomes_que_dao_na_mesma_pasta()
    {
        Salvar("a/b", null);
        _servico.Aplicar("a/b");
        Assert.True(_servico.EmUso("a_b"));
        Assert.False(_servico.EmUso("a_c"));
    }

    [Fact]
    public void Excluir_guarda_a_imagem_que_o_Windows_lembra_de_um_monitor_desligado()
    {
        string a = Guardar("p", 2), b = Guardar("p", 3);
        _servico.Aplicar(Salvar("p", new PapelPerfil(a, [new(M2, b)])));
        string doDesligado = _windows.Imagens[M2];
        _windows.Monitores = [_windows.Monitores[0]];
        _servico.Aplicar(Salvar("semPapel", null)); // zera o papel aplicado: só o Windows ainda lembra
        Excluir("p");
        Assert.Equal(3, File.ReadAllBytes(doDesligado)[3]);
    }

    [Fact]
    public void Excluir_um_perfil_cuja_imagem_ficou_na_tela_nao_muda_a_tela()
    {
        string a = Guardar("p", 2);
        _servico.Aplicar(Salvar("p", new PapelPerfil(a)));
        _servico.Aplicar(Salvar("semPapel", null)); // "Não mexer": a imagem de p continua
        string naTela = _windows.Imagens[M1];
        Excluir("p");
        Assert.Equal(naTela, _windows.Imagens[M1]);
        Assert.Equal(2, File.ReadAllBytes(naTela)[3]);
    }

    private sealed class MotorFalso : IMotorPapel
    {
        public bool Desenhando { get; set; }
        public Action? AoParar;
        /// Como o de verdade: sem esperar, ele ainda desenha por um instante e só para depois (Assentar).
        public bool Lento;
        private bool _parando;
        public void Parar(bool esperar = true) { AoParar?.Invoke(); _parando = Lento && !esperar; Desenhando = _parando; }
        public void Retomar() => Desenhando = true;
        public void Assentar() { if (_parando) Desenhando = _parando = false; }
    }

    private sealed class WindowsFalso : IPapelWindows
    {
        public List<MonitorDaTela> Monitores = [];
        public Dictionary<string, string> Imagens = [];
        public int Posicao, Mudancas;
        public uint Cor;
        public TipoPapel Tipo;
        public SlidesPapel? Slides;
        public HashSet<string> Recusados = [];
        public bool Falhar, FalharAoLer;

        IReadOnlyList<MonitorDaTela> IPapelWindows.Monitores() => [.. Monitores];
        public EstadoPapel Ler() => FalharAoLer ? throw new IOException("falha simulada") : new(Tipo, Monitores.ToDictionary(m => m.Id, m => Imagens.GetValueOrDefault(m.Id, "")), Posicao, Cor, Slides);

        public IReadOnlyList<string> ImagensDeDesligados() => [.. Imagens.Where(i => Monitores.All(m => m.Id != i.Key)).Select(i => i.Value)];

        private void Mudar()
        {
            if (Falhar) throw new IOException("falha simulada");
            Mudancas++;
        }

        /// Como o Windows de verdade (medido em 29/12/2026): gravar por monitor desfaz o "Estender".
        public void DefinirImagem(string? monitor, string caminho)
        {
            Mudar();
            Assert.True(File.Exists(caminho));
            if (monitor is null) foreach (var m in Monitores) Imagens[m.Id] = caminho;
            else
            {
                if (Recusados.Contains(monitor)) throw new IOException("monitor desligado");
                Imagens[monitor] = caminho;
                if (Posicao == 5) Posicao = 4;
            }
            Tipo = TipoPapel.Imagem;
        }

        public void DefinirPosicao(int posicao) { Mudar(); Posicao = posicao; }
        public void DefinirCorSolida(uint cor) { Mudar(); Cor = cor; Tipo = TipoPapel.CorSolida; }
        public void DefinirCor(uint cor) { Mudar(); Cor = cor; }
        public void DefinirSlides(SlidesPapel slides) { Mudar(); Slides = slides; Tipo = TipoPapel.Slides; }
    }
}
