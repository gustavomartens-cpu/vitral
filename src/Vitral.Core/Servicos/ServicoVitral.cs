using Vitral.Core.Aplicacao;
using Vitral.Core.Configuracao;
using Vitral.Core.Perfis;
using Vitral.Core.Registro;
using Vitral.Core.Retratos;

namespace Vitral.Core.Servicos;

/// O que aconteceu ao abrir o app.
public sealed record EstadoInicial(bool TesteCancelado, string? Aviso);

/// Fluxos que a janela e a bandeja usam. O "Testar" fica marcado no config.json até ser confirmado
/// ou cancelado, para que um app morto no meio volte ao anterior quando abrir de novo.
public sealed class ServicoVitral(Aplicador aplicador, ServicoRetratos retratos, RepositorioPerfis perfis, ServicoConfig config)
{
    public string? PerfilAtivo => config.Ler().PerfilAtivo;

    /// Estado guardado da barra do topo, para o App mostrá-la ao abrir. Sem registro, desligada.
    public BarraTopoPerfil BarraAtual() => config.Ler().BarraTopo ?? BarraTopoPerfil.Desligada;

    /// O mesmo para a doca.
    public BarraBaixoPerfil DocaAtual() => config.Ler().BarraBaixo ?? BarraBaixoPerfil.Desligada;

    /// O perfil é o ativo ou o do teste em andamento: excluí-lo deixaria o próximo login (ou o Manter) sem ele. Compara pela
    /// pasta: nomes diferentes podem dar na mesma ("a/b" e "a_b").
    public bool EmUso(string perfil)
    {
        var c = config.Ler();
        return new[] { c.PerfilAtivo, c.TesteEmAndamento?.Perfil }.Any(p => p is not null && RepositorioPerfis.MesmaPasta(p, perfil));
    }

    /// Troca o nome de um perfil, inclusive do ativo, sem reaplicar nada. A marca no config.json vai antes: se o app morrer no
    /// meio, <see cref="TerminarRenomeacao"/> conclui ao abrir.
    public void Renomear(string de, string para, IReadOnlyCollection<string> emUso)
    {
        if (config.Ler().TesteEmAndamento is not null) throw new InvalidOperationException("Há um teste em andamento. Espere ele terminar.");
        TerminarRenomeacao(() => emUso); // uma anterior que ficou pela metade: a marca é uma só
        config.Atualizar(c => c with { Renomeando = new Renomeacao(de, para) });
        try
        {
            perfis.Renomear(de, para, emUso);
            Concluir(de, para);
        }
        catch (Exception e)
        {
            if (TrocaFeita(de, para))
                try { perfis.Renomear(para, de, emUso); }
                catch (Exception e2) when (e2 is not OutOfMemoryException) { /* a marca fica */ }
            if (perfis.AbreComo(de) && TirarMarca()) throw;
            throw new IOException($"{e.Message}\nA troca de nome ficou pela metade. O Vitral termina quando for aberto de novo.", e);
        }
    }

    private bool TrocaFeita(string de, string para) => perfis.AbreComo(para) && (RepositorioPerfis.MesmaPasta(de, para) || !perfis.Existe(de));

    private void Concluir(string de, string para) => RepositorioPerfis.Insistir(() => config.Atualizar(c => c with
    {
        PerfilAtivo = c.PerfilAtivo is { } ativo && RepositorioPerfis.MesmaPasta(ativo, de) ? para : c.PerfilAtivo,
        Renomeando = null,
    }));

    private bool TirarMarca()
    {
        try { RepositorioPerfis.Insistir(() => config.Atualizar(c => c with { Renomeando = null })); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// Ao abrir, antes do login aplicar o perfil ativo. Nunca lança. A marca só sai quando o perfil abre pelo nome que o
    /// config.json diz, ou quando ele não existe mais; senão, fica para a próxima.
    public void TerminarRenomeacao(Func<IReadOnlyCollection<string>> emUso)
    {
        if (config.Ler().Renomeando is not var (de, para)) return;
        try
        {
            if (TrocaFeita(de, para)) perfis.ReporEmUso(de, para, emUso());
            else perfis.Renomear(de, para, emUso());
            Concluir(de, para);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (TrocaFeita(de, para)) return;
            // Fica com o nome antigo, também dentro do arquivo: com o novo na pasta antiga, ele não abriria.
            try { perfis.Renomear(de, de, []); }
            catch (Exception e2) when (e2 is not OutOfMemoryException) { /* preso, ou não existe mais */ }
            if (perfis.AbreComo(de) || (!perfis.Existe(de) && !perfis.Existe(para))) TirarMarca();
        }
    }

    public Resultado Aplicar(string perfil)
    {
        var resultado = aplicador.Aplicar(perfis.Carregar(perfil));
        config.Gravar(config.Ler() with { PerfilAtivo = perfil, TesteEmAndamento = null });
        return resultado;
    }

    public Resultado IniciarTeste(string perfil)
    {
        var resultado = aplicador.Aplicar(perfis.Carregar(perfil));
        config.Gravar(config.Ler() with { TesteEmAndamento = new TesteEmAndamento(perfil, resultado.ArquivoRetratoAnterior!) });
        return resultado;
    }

    public void ConfirmarTeste()
    {
        var c = config.Ler();
        if (c.TesteEmAndamento is null) return;
        config.Gravar(c with { PerfilAtivo = c.TesteEmAndamento.Perfil, TesteEmAndamento = null });
    }

    /// Volta ao retrato de antes do teste. Lança se o retrato não existir mais (nunca finge que voltou).
    public IReadOnlyList<(ValorRegistro Valor, string Motivo)> CancelarTeste()
    {
        var c = config.Ler();
        if (c.TesteEmAndamento is null) return [];
        var retrato = retratos.Carregar(c.TesteEmAndamento.Retrato)
            ?? throw new InvalidOperationException(
                $"O retrato de antes do teste ({c.TesteEmAndamento.Retrato}) não existe mais. Use \"Desfazer\" ou \"Voltar ao Windows original\".");
        var naoVoltou = aplicador.Reverter(retrato);
        config.Gravar(config.Ler() with { TesteEmAndamento = null }); // relido: a reversão grava o estado da barra
        return naoVoltou;
    }

    public IReadOnlyList<(ValorRegistro Valor, string Motivo)> Desfazer()
    {
        var ultimo = retratos.Ultimo();
        return ultimo is null ? [] : Voltar(ultimo, "(antes de desfazer)");
    }

    public IReadOnlyList<(ValorRegistro Valor, string Motivo)> Original() =>
        Voltar(retratos.GarantirOriginal(), "(antes de original)");

    /// Quem voltou não está mais no perfil: se ele seguisse ativo, o próximo login o aplicaria de novo.
    private IReadOnlyList<(ValorRegistro Valor, string Motivo)> Voltar(Retrato alvo, string rotulo)
    {
        var naoVoltou = aplicador.Restaurar(alvo, rotulo);
        config.Atualizar(c => c with { PerfilAtivo = null });
        return naoVoltou;
    }

    /// Nunca lança: qualquer falha vira aviso, para o app abrir sempre (inclusive no login).
    public EstadoInicial AoIniciar(bool inicializacaoDoWindows)
    {
        var c = config.Ler();
        if (c.TesteEmAndamento is not null)
        {
            try
            {
                var naoVoltou = CancelarTeste();
                return new EstadoInicial(true, naoVoltou.Count == 0 ? null : FraseParcial("restaurar", naoVoltou));
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Retrato sumido ou ilegível: limpa a marca, senão o app tentaria (e falharia) a cada abertura.
                config.Atualizar(x => x with { TesteEmAndamento = null }); // relido: parte da volta pode já ter sido gravada
                return new EstadoInicial(false, $"Um teste ficou aberto, mas não foi possível voltar ao anterior: {e.Message}");
            }
        }

        if (inicializacaoDoWindows && c.PerfilAtivo is { } ativo)
        {
            try
            {
                var resultado = aplicador.Aplicar(perfis.Carregar(ativo), noHistorico: false);
                if (!resultado.Ok) return new EstadoInicial(false, $"\"{ativo}\" aplicado em parte: {FraseParcial("aplicar", resultado.NaoAplicados)}");
            }
            catch (FileNotFoundException)
            {
                return new EstadoInicial(false, $"O perfil ativo \"{ativo}\" não foi encontrado; nada foi aplicado.");
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                return new EstadoInicial(false, $"O perfil ativo \"{ativo}\" não pôde ser aplicado: {e.Message}");
            }
        }
        return new EstadoInicial(false, null);
    }

    private static string FraseParcial(string verbo, IReadOnlyList<(ValorRegistro Valor, string Motivo)> itens) =>
        $"o Windows não deixou {verbo} {string.Join(", ", itens.Select(i => i.Valor.Nome))}.";
}
