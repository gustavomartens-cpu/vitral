# Papel de parede por perfil: plano

**Spec:** `docs/superpowers/specs/2026-12-29-papel-de-parede-design.md`

**Arquitetura:** as regras ficam em `Vitral.Core/Papel` atrás de `IPapelWindows` (COM) e `IMotorPapel` (Wallpaper
Engine), com falsos nos testes. O App liga as implementações reais. A CLI segue sem papel, como já é com a barra.

## Atenção na revisão

- Queda no meio de um teste: ao reabrir, o papel e o Wallpaper Engine voltam.
- Cópia do retrato apagada enquanto está na tela.
- Pacote com nome de imagem malicioso ou gigante.
- Reaplicar no login não pode criar retratos que escondam o papel anterior.
- Sem mexer em `App.xaml.cs` além do necessário (a estabilidade também mexe nele).

## Tarefas

- [x] 1. Core: modelo, escolha da imagem e imagens do repositório.
- [x] 2. Core: `ServicoPapel` (retratar, aplicar, restaurar, conferir) e o encaixe em `Aplicador` e `ServicoRetratos`.
- [x] 3. Core: `CoresDaImagem` e `ResolverAparencia`.
- [x] 4. Core: pacote com as imagens.
- [x] 5. Ui: `EditorPapelViewModel`, `CoresDoPapel` no editor da aparência, Spotlight na volta.
- [x] 6. App: COM, Wallpaper Engine, leitura da imagem, aba, prévia, login e monitores.
- [x] 7. Suíte completa, prova na tela e revisão final (Opus).
