# Estabilidade e consumo do Vitral (25/12/2026)

Aprovado pelo Gustavo em 25/12/2026, com a reabertura automática e sem o ponto do `Geometry.Parse`.

**Por quê:** faltas de memória e falhas da thread de desenho empilhavam caixas modais, e o app gasta CPU parado. Base: 0.23.1.

## O que muda
1. **Erros** (`App.AoErroNaoTratado`): tudo vai para o log; no máximo um balão por tipo a cada hora; nenhuma janela modal.
   `UCEERR_RENDERTHREADFAILURE` (0x88980406): limpeza do Sair e reabertura, até 3 em 10 minutos; depois disso, fecha e a
   barra do Windows volta. Uma edição de perfil não salva se perde nessa reabertura.
2. **Iniciar** (`ServicoIniciar`): guarda o processo; procura de novo só quando ele sai, fora da thread da interface. O
   Windhawk só é procurado quando o Iniciar muda de processo.
3. **Barra do Windows**: escondida pelo evento de exibição (`SetWinEventHook`), com conferência de segurança a cada 2 s.
   **Mouse da doca**: 50 ms perto da borda ou com a doca visível; 150 ms longe; parado em tela cheia.
4. **Música**: `ScaleTransform` no lugar de `Height`, 20 atualizações por segundo no lugar de 30. As pontas
   arredondadas não podem deformar.
5. **Logs**: 1 MB por arquivo e uma cópia anterior. Os do Iniciar saem após 7 dias, exceto o do processo atual.
6. **Pulso de "pedindo atenção"**: medir; se pesar, para depois de alguns segundos e a marca fica acesa.

## Fora
`Geometry.Parse` do notch (só roda em movimento); `JanelaPrincipal.xaml` e `Tema/Estilos.xaml`.

## Caminhos considerados
- Desenho morto: só avisar (o app fica sem desenhar) ou reabrir com limite. **Escolhido: reabrir.**
- Barra: só aumentar o intervalo (pisca por mais tempo) ou evento com conferência. **Escolhido: evento.**
- Iniciar: só mudar de thread (a varredura continua) ou guardar o processo. **Escolhido: guardar.**

## Conferência
CPU por thread, na mesma compilação Release, antes e depois: parado, Claude trabalhando, música, pulso. Sem promessa de
ganho. Regras em `Vitral.Core`/`Vitral.Ui` com teste antes. Revisão final por agente Opus.
