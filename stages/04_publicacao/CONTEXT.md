# 04_publicacao - lançar uma versão no GitHub

One job: publicar o instalador que o próprio GitHub montou a partir do código.

## Inputs
- Working (this run): `../02_app/output/check.md`
- Working (this run): `../03_instalacao/output/check.md`
- Reference (every run): `../../CODE_SIGNING.md`

Do NOT load: `../02_app/src/`, fora `Version.cs`.

## Process
1. Se um dos dois `check.md` não começar com `pass`, pare. Se o código que fala com o mouse mudou, a etapa 03 precisa rodar de novo.
2. Mude o número em `../02_app/src/Version.cs` e reescreva `output/notas.md`, em português e inglês.
3. Com o ok do dono, envie para o `main` e espere a montagem "Montar" passar.
4. Crie a tag `v` + a versão e envie. A tag monta de novo e cria o lançamento com o instalador.

O instalador não fica no repositório: só no lançamento. Assim, o que as pessoas baixam sai sempre do código publicado.

## Outputs
- `notas.md` -> `output/`: o texto do lançamento

## Check
Baixe `releases/latest/download/mousenap-setup.exe` sem login e compare o SHA-256 com o que a montagem mostrou.
