# Estabilidade e consumo: plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans.

**Goal:** aplicar o desenho de 25/12/2026 sem mudar o que o Gustavo vê, fora o que o desenho diz.

**Architecture:** as decisões ficam em classes puras (`Vitral.Core`/`Vitral.Ui`) com teste antes; o App só executa.

**Tech Stack:** .NET 10, WPF, xUnit. **Spec:** `docs/superpowers/specs/2026-12-25-estabilidade-consumo-design.md`

## Global Constraints
- Não tocar em `JanelaPrincipal.xaml` nem `Tema/Estilos.xaml`. Sem merge, push ou publicação.
- Um balão por tipo por hora; 3 reaberturas em 10 min; conferência da barra a cada 2 s; mouse 50/150 ms; 20 envios/s;
  1 MB por log e uma cópia; 7 dias nos logs do Iniciar.

## Review Focus
- Falha de desenho dentro de outra exceção (`InnerException`): reabre do mesmo jeito.
- Arquivo de reaberturas ilegível ou com hora no futuro: não bloqueia nem libera para sempre.
- PID reaproveitado depois que o Iniciar sai: o processo guardado não pode parecer vivo.
- Log aberto por outro programa na hora de girar: a linha não se perde e nada lança.
- Tela cheia com a doca se escondendo: o vigia do mouse volta ao sair dela.

## Tarefas
### 1. Logs com limite
- [ ] `Vitral.Core/Arquivos/LogLimitado.cs`: `static void Escrever(string caminho, string texto, long limite = 1 MB)`
  (gira para `<caminho>.1`); `static IReadOnlyList<string> Vencidos(IEnumerable<(string Caminho, DateTime Escrito)> logs, int? pidAtual, DateTime agora)`.
- [ ] `LogBarra` e `app-erros.log` usam `Escrever`; `ServicoIniciar` apaga os vencidos ao achar o processo atual.
- [ ] Testes: gira ao passar do limite, substitui a cópia, girar travado ainda escreve; vencidos poupam o atual e os novos.
### 2. Erros e reabertura
- [ ] `Vitral.Core/Aplicacao/RegrasErros.cs`: `enum AcaoErro { SoLog, Avisar, Reabrir }`;
  `FiltroErros.Decidir(Exception, DateTime) -> AcaoErro`; `RegrasReabertura.Tentar(IReadOnlyList<DateTime>, DateTime) -> (bool Pode, IReadOnlyList<DateTime> Guardar)`, `Ler(string)`, `Texto(...)`.
- [ ] `App`: sem `MessageBox`; `--reaberto-desenho <pid>` espera o anterior sair e não mostra a janela; vigia de 15 s
  para a limpeza que travar.
### 3. Iniciar
- [ ] `AcompanhamentoIniciar.PrecisaProcurarWindhawk(int pid) -> bool`; `App/Iniciar/ProcessoVivo.cs` segura o handle.
- [ ] `ServicoIniciar.Conferir`: vivo e já tentado, nenhuma varredura; senão a procura vai para `Task.Run`.
### 4. Barra e mouse
- [ ] `Vitral.Ui/Doca/RitmoMouse.cs`: `Intervalo(bool visivel, bool telaCheia, double distanciaPx) -> TimeSpan?` (nulo = parado; perto = até 200 px).
- [ ] `ControleDoca` usa o ritmo; `BarraDoWindows` ganha `SetWinEventHook(EVENT_OBJECT_SHOW)` e vigia de 2 s.
### 5. Barras do som
- [ ] `App/Barra/BarrasSom.cs`: um elemento que muda só a geometria (sem layout). `ScaleTransform` achataria as pontas.
- [ ] `Vitral.Ui/Barra/RitmoEnvio.cs`: `bool Deve(long agoraMs)`, 50 ms em média. Laço da captura: 20 ms.
### 6. Pulso
- [ ] Medir. Se pesar, repetir por ~5 s e deixar aceso.
### 7. Medição, revisão Opus, Vitral instalado de volta.
