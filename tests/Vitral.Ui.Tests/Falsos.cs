using Vitral.Core.Aplicacao;
using Vitral.Core.Configuracao;
using Vitral.Core.Nativo;
using Vitral.Core.Perfis;
using Vitral.Core.Registro;
using Vitral.Core.Retratos;
using Vitral.Core.Servicos;

namespace Vitral.Ui.Tests;

/// Vários assinantes ao mesmo tempo, como o relógio de verdade (a contagem do teste e a mensagem que some).
internal sealed class RelogioFalso : IRelogio
{
    private readonly List<Action> _tiques = [];

    /// O último assinante soltou o relógio.
    public bool Liberado { get; private set; }

    public IDisposable ACadaSegundo(Action tique)
    {
        _tiques.Add(tique);
        Liberado = false;
        return new Liberador(this, tique);
    }

    public void Tique(int vezes = 1)
    {
        for (int i = 0; i < vezes; i++)
            foreach (var t in _tiques.ToList()) t();
    }

    private sealed class Liberador(RelogioFalso r, Action tique) : IDisposable
    {
        public void Dispose()
        {
            r._tiques.Remove(tique);
            r.Liberado = r._tiques.Count == 0;
        }
    }
}

internal sealed class DialogosFalsos : IDialogos
{
    public string? ArquivoParaAbrir { get; set; }
    public string? ArquivoParaSalvar { get; set; }
    public bool RespostaConfirmar { get; set; }
    public string? RespostaTexto { get; set; }
    public List<string> Avisos { get; } = [];
    public List<string> Perguntas { get; } = [];

    public string? EscolherArquivoParaAbrir(string filtro) => ArquivoParaAbrir;
    public string? EscolherArquivoParaSalvar(string filtro, string nomeSugerido) => ArquivoParaSalvar;
    public bool Confirmar(string pergunta) { Perguntas.Add(pergunta); return RespostaConfirmar; }
    public void Avisar(string mensagem) => Avisos.Add(mensagem);
    /// Uma por pergunta; sem nenhuma, vale a RespostaTexto.
    public Queue<string?> Respostas { get; } = new();
    public List<(string Pergunta, string Sugestao)> Textos { get; } = [];
    public Action? AoPedirTexto { get; set; }

    public string? PedirTexto(string pergunta, string sugestao, string titulo = "Vitral")
    {
        Textos.Add((pergunta, sugestao));
        AoPedirTexto?.Invoke();
        return Respostas.TryDequeue(out string? r) ? r : RespostaTexto;
    }

    public bool RespostaExcluir { get; set; } = true;
    /// Roda com a pergunta aberta: o que mudou enquanto a pessoa decidia.
    public Action? AoPerguntarExcluir { get; set; }
    public List<string> Exclusoes { get; } = [];

    public bool ConfirmarExclusao(string titulo, string texto)
    {
        Exclusoes.Add($"{titulo}\n{texto}");
        AoPerguntarExcluir?.Invoke();
        return RespostaExcluir;
    }

    public RespostaPendente RespostaPendente { get; set; } = RespostaPendente.Cancelar;
    public List<string> PerguntasDeSalvar { get; } = [];

    public RespostaPendente PerguntarSalvar(string perfil)
    {
        PerguntasDeSalvar.Add(perfil);
        return RespostaPendente;
    }
}

/// Monta o núcleo inteiro sobre um registro em memória e pastas temporárias.
internal sealed class Ambiente : IDisposable
{
    public const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public string Raiz { get; }
    public RegistroEmMemoria Registro { get; } = new();
    public RepositorioPerfis Perfis { get; }
    public ServicoConfig Config { get; }
    public ServicoVitral Servico { get; }

    /// <param name="raiz">A pasta de outro ambiente, para simular o app aberto de novo; nula = uma nova.</param>
    public Ambiente(string? raiz = null)
    {
        Raiz = raiz ?? Path.Combine(Path.GetTempPath(), "vitral-ui-" + Guid.NewGuid().ToString("N"));
        Perfis = new RepositorioPerfis(Path.Combine(Raiz, "perfis"));
        Config = new ServicoConfig(Path.Combine(Raiz, "config.json"));
        var retratos = new ServicoRetratos(Registro, Path.Combine(Raiz, "retratos"));
        Servico = new ServicoVitral(new Aplicador(Registro, retratos, new NotificadorNulo()), retratos, Perfis, Config);
        Registro.Gravar(new ValorRegistro(Personalize, "AppsUseLightTheme", TipoValor.Dword, 0u));
    }

    public uint? Apps() => Registro.Ler(Personalize, "AppsUseLightTheme", TipoValor.Dword).Dado as uint?;

    public void Dispose()
    {
        if (Directory.Exists(Raiz)) Directory.Delete(Raiz, recursive: true);
    }

    private sealed class NotificadorNulo : INotificador
    {
        public void AvisarMudancaDeTema() { }
        public void AvisarMudancaDaBarra() { }
        public void AvisarOcultarAutomatico(bool ligado) { }
    }
}
