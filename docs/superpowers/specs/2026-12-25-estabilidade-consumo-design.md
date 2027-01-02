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

### Uso real e a causa dos picos (26/12/2026, conferido em 01/01/2027)
- O registro de 24 h só durou 36 min: das 23:22 às 23:58 de 26/12 (a última linha; a seguinte era esperada às 00:02). Parou
  sem gravar o fim, com o Vitral ainda aberto. Média de 3,2% em 7 blocos de 5 min, de 2,0 a 6,7%; com o PC quieto, 2 a 3% fora
  do primeiro bloco (8,1%). Foram 22 leituras de 10 s acima de 6%, 8 delas nos dois primeiros minutos. Não há registro igual
  da versão sem as mudanças: o uso real não diz se elas ajudaram.
- Medido: entre 23:22:47 e 23:23:37, 12 a 26%, quase tudo na thread de desenho. Nesse período dois avisos de fim do Claude
  ficaram presos de 30 a 34 s cada (23:22:34 a 23:23:06 e 23:22:57 a 23:23:31), que é o tempo do cartão de resposta. O pico de
  26/12 às 20:19 também coincide com um (20:19:00 a 20:19:34).
- Medido, numa janela isolada do mesmo tamanho: a barrinha de tempo, como está, gasta 19 a 27%; a 10 quadros por segundo,
  1,6 a 1,9%; o spinner, até 0,4%; nada se mexendo, até 0,1%.
- Conclusão: os picos longos vêm da barrinha de tempo dos cartões (resposta, 30 s; permissão; pergunta, até 5 min), que era
  animada a cada quadro. O código era anterior a este branch e igual nas duas versões. Não explica os picos curtos com o PC
  em uso.
- Correção (`00826a6`): as três barrinhas a 10 quadros por segundo (`Efeitos.Esvaziar`). No Vitral, com a ficha de resposta
  aberta, 4 aberturas de cada, 2 leituras de 11 s por abertura: antes 3,7 a 25,0% (média 11,4); depois 1,3 a 4,4% (média
  2,6). Sem a ficha: 0,2 a 2,2% nas duas.

### Convivência com a 0.25.0
- O log de abertura e saída (`7847de3`) diz também quando o Vitral reabriu pelo desenho e no lugar de qual processo; a vigia
  grava o fim antes de matar o processo, para não parecer que ele foi morto por fora.
- Papel de parede, provado na tela em 01/01/2027, com o Wallpaper Engine ligado e um perfil de teste: a reabertura não conta como login, então não reaplica o perfil nem mexe
  no Wallpaper Engine; a marca de que o Vitral o parou fica no `config.json`. Num teste em andamento, a limpeza volta ao papel
  anterior; se a vigia a cortar no meio, a marca do teste continua e a abertura seguinte repete a volta.
- Limite: se o desenho morrer nos 3 min depois do login, o Vitral reaberto não confere mais se o Wallpaper Engine cobriu o
  papel do perfil.
- Provado também: perfil aplicado, falha do desenho e reabertura com a imagem na tela e o Wallpaper Engine ainda parado;
  depois, "Desfazer" devolveu os dois. Com um teste em aberto, a reabertura devolveu os dois sozinha.
- Doca em tela cheia, 2 vezes: não aparece com o mouse na borda; fora dela, aparece em 190 a 250 ms, antes e depois.
