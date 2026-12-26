# 03_instalacao - provar no mouse e instalar

One job: confirmar a troca no mouse de verdade e instalar o app, que abre com o Windows.

## Inputs
- Working (this run): `../02_app/output/mousenap-cli.exe`
- Working (this run): `../02_app/output/mousenap-setup.exe`
- Working (this run): `../02_app/output/check.md`
- Reference (every run): `../../_shared/regras.md`

Do NOT load: `../02_app/src/`.

## Process
1. Se `../02_app/output/check.md` não começar com `pass`, pare.
2. Feche todos os jogos e saia do app.
3. Run `powershell -ExecutionPolicy Bypass -File _tools/testar-mouse.ps1`. Ele aplica os ajustes de jogo e de economia e lê de volta. O modo competitivo termina como estava; polling e DPI ficam no valor geral dos ajustes.
4. Com o ok do dono do PC, Run `powershell -ExecutionPolicy Bypass -File _tools/instalar.ps1`. Para desfazer, use `-Remover`, ou Configurações > Aplicativos.

O app fica em `%LOCALAPPDATA%\Programs\MouseNap\` e não depende desta pasta. Lá estão as escolhas (`config.ini`) e o histórico (`bateria.csv`) do dono. Atualizar mantém os dois; remover também, a menos que ele peça para apagar.

## Outputs
- `check.md` -> `output/`

## Check
`_tools/testar-mouse.ps1` confirma as duas trocas lendo o mouse e grava `output/check.md`.
