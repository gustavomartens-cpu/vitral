# Acabamento da janela principal: plano

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans.

**Goal:** aplicar os oito pontos da spec sem mudar perfis nem o Windows.

**Architecture:** as regras ficam em `Vitral.Ui`, com teste; o visual, em recursos nomeados de `Tokens.xaml` e estilos de
`Estilos.xaml`. Um teste lê os XAML e impede a volta de tamanhos soltos, caixas sem estilo e botões de ícone sem nome.

**Spec:** `docs/superpowers/specs/2026-12-25-acabamento-janela-design.md`

## Global Constraints

- Não tocar em `App.xaml.cs`, `ServicoIniciar.cs`, `BarraDoWindows.cs`, `ControleDoca.cs`, `CapturaSom.cs`, `JanelaNotch*`.
- Perfis salvos continuam iguais.

## Review Focus

- "Ilhas e painéis" com transparência própria menor que 100: o aviso não aparece no geral.
- Diferenciar marcado sem transparência própria: vale o geral.
- Trocar de perfil com o aviso aberto: ele acompanha o perfil novo.
- Janela no tamanho mínimo (860×580): nenhum corte novo.
- Perfil ativo trocado: o leitor de tela acompanha o "ativo".

## Tarefas

- [x] 1. `EditorAjustesAparencia.SugereSemFundo` e `PrincipalViewModel.UsarSemFundoCommand` (`SugestaoSemFundoTests`).
- [x] 2. Tokens, `Caixa`, `SeletorLinha`, nomes e textos (`JanelaPrincipalXamlTests`).
- [x] 3. Prévia sem a ilha da esquerda.
- [x] 4. Imagens e árvore de acessibilidade em 1040×720 e 860×580; suíte completa; revisão por agente Opus.
