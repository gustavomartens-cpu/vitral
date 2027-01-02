using System.Net.Http;
using System.Windows.Threading;
using Vitral.Core.Letra;
using Vitral.Ui.Barra;

namespace Vitral.App.Barra;

/// O serviço da letra da música (spec da letra): um só, para o cartão do notch e as Configurações.
internal static class LetraDoApp
{
    public static ServicoLetra Servico { get; } = new(Core.Windows.Pastas.Raiz,
        new BuscadorLrclib(new HttpClient(new SocketsHttpHandler { UseCookies = false, PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30) })
        {
            Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 4 * 1024 * 1024,
        }, typeof(LetraDoApp).Assembly.GetName().Version?.ToString(3) ?? "0"), () => new DateTime(Environment.TickCount64 * TimeSpan.TicksPerMillisecond), LogBarra.Erro); // não muda com o relógio do PC
}

/// Um DispatcherTimer de um tiro só.
internal sealed class DespertadorWpf : IDespertador
{
    public IDisposable Em(TimeSpan espera, Action acao) => new Um(espera, acao);

    private sealed class Um : IDisposable
    {
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Normal);

        public Um(TimeSpan espera, Action acao)
        {
            _timer.Interval = espera > TimeSpan.Zero ? espera : TimeSpan.Zero;
            _timer.Tick += (_, _) => { _timer.Stop(); acao(); };
            _timer.Start();
        }

        public void Dispose() => _timer.Stop();
    }
}
