# Protocolo do LAMZU Maya X

Origem: LAMZU Aurora 1.0.37, `app.asar` SHA-256 `111b6383ef9dc8f0b28a8ea19694fb734f372041d263fa8e07cdf092daa1b279`, analisado com REA 7.2.0 em 2026-12-24. O Aurora é um app Electron que fala com o mouse por WebHID; os comandos estão em `web/static/js/index-BYu7rQ3i.js`.

## Conexão

| VID:PID | O que é | Testado |
|---|---|---|
| 373E:001E | dongle 8K | leitura e gravação, em 2026-12-24 |
| 373E:001D | dongle 1K | não |
| 373E:001C | cabo | não |

Interface HID com feature report de 64 bytes, report ID 0 (65 bytes na API do Windows).

## Quadro

| Byte (com o report ID) | Pedido | Resposta |
|---|---|---|
| 0 | 0 | 0 |
| 1 | 0 | `A1` = pronto; maior = recusado; menor = ainda processando |
| 3 | 2 = mouse, 0 = dongle | eco |
| 4 | tamanho dos dados | eco |
| 5 | grupo | eco |
| 6 | comando | eco |
| 7 em diante | perfil, valor | perfil, valor |

## Comandos usados

| Comando | Tamanho | Grupo | Código | Resposta |
|---|---|---|---|---|
| ler bateria | 2 | 0 | `83` | byte 7 = carregando, byte 8 = % |
| ler perfil ativo | 1 | 0 | `85` | byte 7 = perfil |
| ler polling | 2 | 1 | `80` + perfil | byte 8 = código |
| ler modo competitivo | 2 | 1 | `8B` + perfil | byte 8 = 1 ligado |
| gravar modo competitivo | 2 | 1 | `0B` + perfil + 0/1 | eco |
| gravar polling | 2 | 1 | `00` + perfil + código | eco |
| ler estágios de DPI | 10 | 1 | `81` + perfil + 6 | byte 8 = quantos; depois X e Y de cada um, 2 bytes cada |
| ler estágio ativo | 2 | 1 | `82` + perfil | byte 8 = número, a partir de 1 |
| trocar o estágio ativo | 2 | 1 | `02` + perfil + número | eco |
| gravar estágios de DPI | 26 | 1 | `01` + perfil + quantos + X e Y | eco |
| ler firmware | 16 | 0 | `81` | bytes 7 a 10 = versão |

Ajustes gravados no mouse. Ler é o código + `80`, com o perfil; o valor vem no byte 8.

| Ajuste | Tamanho | Grupo | Código | Valor |
|---|---|---|---|---|
| Motion Sync | 2 | 1 | `09` | 0/1 |
| Ripple Control | 2 | 1 | `0A` | 0/1 |
| Angle Snap | 2 | 1 | `04` | 0/1 |
| LOD | 2 | 1 | `08` | 1 ou 2 mm; `87` = 0,7 mm |
| Angle Tune | 2 | 1 | `14` | -30 a 30, em complemento de dois |
| 20K FPS (`TrackingMode`) | 2 | 1 | `13` | 0/1 |
| Debounce | 2 | 0 | `08` | 0 a 15 ms |
| tempo para dormir | 3 | 0 | `07` | segundos, em 2 bytes; o Aurora oferece 10, 30, 60, 300, 600 e 1800 |

Mudar, criar ou apagar um estágio de DPI é gravar a tabela inteira, com no máximo 5. De 50 a 30000, de 50 em 50.

O Aurora sempre reenvia a tabela de estágios depois de trocar o ativo. O app faz igual, com a mesma tabela que leu.

Códigos de polling: 8 = 125 Hz, 4 = 250, 2 = 500, 1 (ou 16) = 1000, 32 = 2000, 64 = 4000, 128 = 8000. O código 32 foi conferido com a tela do Aurora em 2026-12-24.

O que o Aurora oferece para o Maya X (`web/Config/env-models.json`): dongle 8K, 500 a 8000 Hz; dongle 1K e cabo, 125 a 1000 Hz. O app não grava nada fora disso.

## Nomes que confundem

- O Aurora tem duas tabelas de polling em `index-C0uPoN_v.js`. A do Maya X é a `oM` (32 = 2000 Hz). A `nM` (16 = 2000 Hz) é da tela dos modelos Compx.
- `HyperMode` no código = `HighSpeedActive` na tela = "Competition Mode" para o usuário. Desligado, o Aurora chama de "High-Speed Mode".
- `TrackingMode` (`13`/`93`) é o modo 20K FPS. A configuração do Maya X traz `_20KFPS: 0`, mas o Aurora mostra a opção se o firmware for 0.0.0.16 ou mais novo. Só vale com o modo competitivo ligado, e o Aurora o desliga junto com ele. Segundo a LAMZU, gasta mais que o modo competitivo.
