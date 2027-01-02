# Painel de notificações em cartões: plano

**Spec:** `docs/superpowers/specs/2027-01-01-painel-notificacoes-design.md`. Na própria sessão, testes primeiro.

**Não mexer:** `JanelaPrincipal`, `JanelaConfiguracoes`, `DialogosWpf`, janelas da agenda.

- [x] 1. `Vitral.Core/Notificacoes`: `RegrasNotificacoes.JuntarIguais` e `Inicial`; `RegrasIcone` (caixa do desenho,
  claridade, precisa de fundo). Testes antes.
- [x] 2. `PainelNotificacoesViewModel`: linhas, contagem, abrir iguais, "Mais N", limpar a linha. Testes antes.
- [x] 3. `Vitral.App/Notificacoes/IconesDeApp.cs` e `ServicoNotificacoes` (`Limpar` de vários ids, `Icone`).
- [x] 4. `PainelNotificacoes.xaml`, `RolagemPainel` em `IlhasConteudo.xaml`, Wi-Fi e pendências.
- [x] 5. Build sem avisos, todos os testes, revisão final (opus).
- [ ] 6. Prova na tela (a vez é dada pela sessão principal; fechar o Vitral depende do ok do Gustavo).
