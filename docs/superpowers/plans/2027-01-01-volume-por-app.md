# Volume por app — plano

**Spec:** `docs/superpowers/specs/2027-01-01-volume-por-app-design.md`

**Arquitetura:** as regras (de quem é o som, nome, juntar sessões, entrar e sair da lista) ficam em `Vitral.Ui`, com
testes primeiro. `FonteVolumeAppsWindows` faz todo o COM numa thread MTA própria, que vive só com o painel aberto (a
Microsoft exige MTA para os avisos de sessão nova), e entrega fotos imutáveis na thread da interface.

- [ ] **1. Regras de identidade** (`Vitral.Ui/Barra/DonoDoSom.cs`, `DonoDoSomTests.cs`): dono do som e nome.
- [ ] **2. Lista no painel** (`Fontes.cs`, `AppSomViewModel.cs`, `PainelVolumeViewModel.cs`, `PainelVolumeAppsTests.cs`).
- [ ] **3. Fonte do Windows** (`CoreAudio.cs`, `FonteVolumeAppsWindows.cs`, `ProcessosDoSom.cs`, `IconeDoIniciar.cs`).
- [ ] **4. Tela** (`PainelVolume.xaml(.cs)`, `ControleBarra.cs`).
- [ ] **5. Revisão final e prova na tela**, com o misturador do Windows; devolver os volumes.

## Pontos para a revisão

- Um pedido de volume ainda na fila não pode ser desfeito por uma foto anterior a ele (o controle não volta sozinho).
- Nenhum `Unregister` nem `Release` dentro de um aviso do Windows; avisos nunca esperam.
- Fechar e reabrir rápido: a thread antiga não entrega nada ao painel novo.
- Painel fechado: nenhuma thread, nenhum registro.
