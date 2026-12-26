# 01_protocolo - descobrir os comandos do mouse

One job: tirar do LAMZU Aurora instalado os bytes que leem e gravam o modo competitivo.

## Inputs
- Reference (every run): `../../_shared/regras.md`
- O Aurora instalado em C:\LAMZU Aurora (fora deste projeto).

Do NOT load: `../02_app/src/`, nem os scripts extraídos inteiros (têm megabytes); busque neles por trecho.

## Process
1. Se o Aurora não estiver instalado, pare e avise.
2. Run `powershell -ExecutionPolicy Bypass -File _tools/analisar-aurora.ps1`. Ele roda o REA e extrai os scripts para uma pasta temporária.
3. Nos scripts extraídos, ache `setHyperMode` e `getHyperMode` (nome interno do modo competitivo) e compare com `output/protocolo.md`.
4. Atualize `output/protocolo.md` com a versão analisada e o que mudou.

## Outputs
- `protocolo.md` -> `output/`

## Check
Rode `stages/02_app/output/mousenap-cli.exe status` e compare perfil, polling e modo competitivo com o que o Aurora mostra na tela. Têm que ser iguais.
