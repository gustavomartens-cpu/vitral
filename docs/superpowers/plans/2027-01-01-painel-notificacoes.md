# Painel de notificações em cartões: plano

**Spec:** `docs/superpowers/specs/2027-01-01-painel-notificacoes-design.md`. Na própria sessão, testes primeiro.

**Não mexer:** `JanelaPrincipal`, `JanelaConfiguracoes`, `DialogosWpf`, janelas da agenda.

- [ ] 1. `Vitral.Core/Notificacoes`: `RegrasNotificacoes.JuntarIguais` e `Inicial`; `RegrasIcone` (caixa do desenho,
  claridade, precisa de fundo). Testes antes.
- [ ] 2. `PainelNotificacoesViewModel`: linhas, contagem, abrir iguais, "Mais N", limpar a linha. Testes antes.
- [ ] 3. `Vitral.App/Notificacoes/IconesDeApp.cs` e `ServicoNotificacoes` (`Limpar` de vários ids, `Icone`).
- [ ] 4. `PainelNotificacoes.xaml`, `RolagemPainel` em `IlhasConteudo.xaml`, Wi-Fi e pendências.
- [ ] 5. Build sem avisos, todos os testes, revisão final (opus), prova na tela.
