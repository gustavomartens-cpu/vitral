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

## Resultado (25/12/2026)
CPU em % de um núcleo, cursor parado, versões intercaladas, sem a recompilação do .NET (`DOTNET_TieredCompilation=0`).

| Cenário | Antes: total (interface) | Depois: total (interface) |
|---|---|---|
| Vídeo no Chrome + Claude (3 medições de cada) | 4,5 a 6,3 (1,2 a 1,6) | 3,4 a 3,9 (0,3 a 0,6) |
| Só o vídeo (5 antes, 3 depois) | 3,0 a 6,6 (0,9 a 2,6) | 3,5 a 5,2 (0,6 a 1,1) |
| Barra do Windows à vista ao reaparecer | 7 a 213 ms | 1 ms |

- Memória: igual, perto de 150 MB privados logo depois de abrir.
- Parado sem mídia (26/12/2026): antes 1,5 a 2,8% (3 aberturas); depois 0,4 a 0,8% (4 aberturas). Fora da conta: uma
  abertura da versão antiga, medida com a janela principal aberta (2,9%), e o pico abaixo.
- Pico sem causa achada: numa quinta abertura, a versão nova ficou em 10,6% parada e 18,1% no cenário do Claude, sem mídia
  e com o cursor parado, com 180 a 195 MB. No fim havia um aviso de outra sessão do Claude no notch, mas a foto do trecho
  parado não mostra nada. Não se repetiu nas 3 aberturas seguintes. Não dá para descartar que venha da versão nova.
- Claude trabalhando sem mídia: antes 1,2 a 1,8%, depois 2,5% (fora o pico). São poucas medições e não mostram ganho.
- Barras do som: isoladas, `Height`, `ScaleTransform` e geometria empatam. Ficou a geometria (`BarrasSom`), que mantém as
  pontas redondas; o ganho não pode ser atribuído à técnica.
- Pulso: com a doca escondida, 1,6% contra 0,8% logo antes (uma medição, sem foto do pulso); ficou como estava. Com a doca à mostra não foi medido.
- Reabertura simulada: 3 vezes e depois fecha, com a barra do Windows de volta; com a limpeza travada, a vigia assume em 15 s.
- Exceção ao "nenhuma janela modal": um erro antes de o ícone da bandeja existir ainda abre uma caixa, uma vez só.
