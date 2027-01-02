# Painéis em destaque vivo — plano

**Spec:** `docs/superpowers/specs/2027-01-01-paineis-destaque-vivo-design.md` (aprovado em 01/01/2027: "pode programar assim")

**Arquitetura:** as regras (nomes, ícones, etiquetas, tráfego, estados do topo) ficam em `Vitral.Ui`, com testes primeiro.
`Vitral.App` lê o Windows e desenha. As peças visuais comuns ficam em `Barra/PaineisEstilos.xaml` e no controle
`BarraCheia`; cada painel só as combina. Execução na própria sessão, com revisão independente no fim.

- [ ] **1. Som** (`Fontes.cs`, `PainelVolumeViewModel.cs`, `PainelVolumeTests.cs`): `DispositivoAudio(…, TipoSom Tipo, string? Placa)`
  com `Titulo`, `Detalhe`, `Icone`; `SaidaAtual`, `EntradaAtual`, `SaidasAbertas`, `EntradasAbertas`, `TextoVolume`,
  `IconeVolume`, `VolumeMicrofone`, `Nivel`. `IFonteMicrofone` ganha `Volume` e `Definir`; `IFonteNivelSom` é nova.
- [ ] **2. Wi-Fi e tráfego** (`EtiquetasRede.cs`, `MedidorTrafego.cs`, `PainelWifiViewModel.cs`, testes): topo, `Antes` e
  `Depois` da caixa de senha, `Procurando`, `Conectando`, `Desconectar`, etiquetas, tráfego de 60 pontos.
- [ ] **3. Bateria, controles, calendário, pendências** (ViewModels e testes): saúde, aparelhos conectados, próximo compromisso, textos.
- [ ] **4. Fontes do Windows** (`FonteDispositivosAudioWindows`, `FonteNivelSomWindows`, `ConexaoWlan`, `FonteTrafegoWindows`,
  `FonteWifiWindows`, `FontesSistema`).
- [ ] **5. Telas** (`BarraCheia.cs`, `GraficoTrafego.cs`, `PaineisEstilos.xaml`, os sete painéis, `JanelaPainel.cs`, `ControleBarra.cs`).
- [ ] **6. Imagens** dos painéis reais (`spike/paineis`), claro e escuro; suítes, 0 avisos, revisão e acertos.

## Pontos para a revisão

- A lista de redes muda enquanto se digita a senha: o texto e o foco ficam.
- O aparelho padrão some com a lista aberta, ou o PC fica sem saída de som.
- A rede troca entre Wi-Fi e cabo com o painel aberto: o tráfego recomeça, sem pico falso.
- Painel fechado: nenhum relógio do nível nem do tráfego rodando.
- Arrastar uma barra não recebe de volta o valor atrasado do Windows, nem religa e desliga o mudo.
