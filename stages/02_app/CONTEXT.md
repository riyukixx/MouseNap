# 02_app - transformar o protocolo em app

One job: manter e compilar o app que troca o modo competitivo sozinho.

## Inputs
- Reference (every run): `../01_protocolo/output/protocolo.md`
- Reference (every run): `../../_shared/regras.md`
- Reference (every run): `../../_shared/config-padrao.ini`
- Reference (every run): `src/`

Do NOT load: os scripts do Aurora. O que importa deles já está em `protocolo.md`.

| Arquivo em `src/` | Trabalho |
|---|---|
| `Version.cs` | nome e número da versão, num lugar só |
| `Say.cs` | os dois idiomas: cada texto é escrito uma vez, com `Say.It("português", "inglês")` |
| `Mouse.cs` | montar quadros, achar o mouse, ler e gravar |
| `Games.cs` | ler e gravar a configuração, e decidir o que é jogo |
| `Controller.cs` | quando ligar, quando desligar, quando insistir |
| `Battery.cs` | histórico, tempo de uso, gasto por jogo, mouse desligado e quando avisar |
| `Library.cs` | lista de jogos com nome, e a escolha feita para cada um |
| `MainWindow.cs` | a janela: jogo escolhido, "Padrão para tudo" e a chave Automático / Sempre |
| `MousePage.cs` | a página "Ajustes do mouse": o que fica gravado nele |
| `Shelf.cs` | prateleira de capas, embaixo |
| `BatteryCard.cs` | canto da bateria: nível, tempo e as abas Esta carga, Cargas anteriores e Gasto em jogos |
| `Widgets.cs` | botões, e quais números oferecer |
| `MouseIcon.cs` | desenho do ícone, com o formato do Maya X; a cor diz o estado |
| `Look.cs` | cores, letras e desenhos usados em tudo |
| `Art.cs` | capas e ícones dos jogos |
| `Tray.cs` | ícone da bandeja; junta tudo |
| `Setup.cs` | instalador e desinstalador |
| `Cli.cs` | comandos de console e autoteste |

## Process
1. Mude o código. Use C# 5: é o que o compilador embutido no Windows aceita.
2. Regra nova de decisão ganha um caso no autoteste, em `Cli.cs`.
3. Run `powershell -ExecutionPolicy Bypass -File _tools/compilar.ps1`. Para testar sem mexer em `output/`, use `-Saida outra-pasta`.

Nunca encerre o app à força: até 10 minutos de uso se perdem. Use `mousenap.exe --sair`. Para ver o aviso de bateria sem esperar, abra o app com `--testar-aviso`.

## Outputs
- `mousenap-setup.exe` -> `output/`. É o único arquivo a passar adiante: leva o app e o `config-padrao.ini` dentro.
- `mousenap.exe`, `mousenap-cli.exe` -> `output/`

Para conferir o visual sem abrir a janela: `mousenap-cli janela imagem.png [jogo | geral | mouse [historico.csv]] [ingles]`. O `mousenap-cli` usa as escolhas e o histórico do app instalado, se houver.

## Check
`_tools/compilar.ps1` roda `mousenap-cli teste` e grava o resultado em `output/check.md`.
