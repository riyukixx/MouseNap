# O projeto em uma tela

1. [01_protocolo](stages/01_protocolo/CONTEXT.md): o REA lê o LAMZU Aurora e sai `protocolo.md`, com os comandos do mouse.
2. [02_app](stages/02_app/CONTEXT.md): os comandos viram código C# e saem `mousenap.exe` (bandeja) e `mousenap-cli.exe` (console).
3. [03_instalacao](stages/03_instalacao/CONTEXT.md): o app é testado no mouse de verdade e passa a abrir com o Windows.
4. [04_publicacao](stages/04_publicacao/CONTEXT.md): o GitHub monta o instalador a partir do código e lança a versão.

Cada etapa lê a pasta `output/` da anterior. Um `check.md` que começa com `fail` para tudo.
