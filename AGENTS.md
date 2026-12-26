# MouseNap

Liga o modo competitivo do mouse LAMZU Maya X, e sobe o polling, só enquanto um jogo está aberto. Também mostra quanto a bateria está durando. O que sai daqui é o `mousenap-setup.exe`, que instala o app; ele fica na bandeja do Windows.

## Onde fica cada coisa

| Pasta | O que guarda |
|---|---|
| `stages/` | o caminho do projeto, em ordem: protocolo, app, instalação, publicação |
| `_shared/` | o que não muda entre rodadas: [regras](_shared/regras.md) e `config-padrao.ini` |
| `_tools/` | scripts que as etapas chamam; `links.py` confere os links |

## Para onde ir

| Se | Vá para | Pare em |
|---|---|---|
| o LAMZU Aurora ou o firmware atualizou, ou o mouse é outro | [01_protocolo](stages/01_protocolo/CONTEXT.md) | a checagem da etapa |
| quer mudar o comportamento do app | [02_app](stages/02_app/CONTEXT.md) | a checagem da etapa |
| compilou uma versão nova, ou quer instalar ou remover | [03_instalacao](stages/03_instalacao/CONTEXT.md) | a checagem da etapa |
| um jogo não foi reconhecido, não precisa do modo, ou quer outro DPI | a capa do jogo, na janela do app | a mensagem "Salvo" |
| quer mudar o Hz, o DPI, os avisos de bateria ou o idioma | a capa "Padrão para tudo", na janela do app | a mensagem "Salvo" |
| quer mudar DPI, LOD, Motion Sync, Debounce ou o tempo para dormir | a capa "Ajustes do mouse", na janela do app | a mensagem "Salvo no mouse" |
| quer mandar para o GitHub ou lançar uma versão | [04_publicacao](stages/04_publicacao/CONTEXT.md) | a checagem da etapa |
| pediram o status | leia `stages/*/output/`, incluindo os `check.md` | relatar o que existe |

## A regra

Nada passa para a próxima etapa sem a checagem da anterior.
