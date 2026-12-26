# MouseNap

**Português** | [English](README.en.md)

App de bandeja para Windows que liga o modo competitivo do mouse **LAMZU Maya X**, e sobe o polling, só enquanto um jogo está aberto. Fora do jogo ele volta para a economia, e a bateria dura mais.

O nome vem daí: o mouse cochila (*nap*) enquanto você não joga.

Não é um programa oficial da LAMZU.

## O que ele faz

- Reconhece o jogo aberto e troca o modo sozinho.
- Guarda uma escolha por jogo: desempenho ou economia, Hz, DPI e 20K FPS.
- Mostra quanto a bateria ainda dura, o gasto de cada jogo, e avisa quando está acabando.
- Muda os ajustes gravados no mouse: Motion Sync, Ripple Control, Angle Snap, LOD, tempo para dormir, Debounce, Angle Tune e níveis de DPI.
- Fala português e inglês. Começa no idioma do Windows; para trocar, use "Padrão para tudo".

Ele não abre, lê nem altera o processo do jogo, e não acessa a internet.

## Instalar

1. Baixe o [mousenap-setup.exe](https://github.com/riyukixx/MouseNap/releases/latest/download/mousenap-setup.exe).
2. Abra e siga a tela. O Windows pode avisar que não conhece o programa, porque ele ainda não tem assinatura digital.
3. O app abre com o Windows e fica na bandeja, perto do relógio.

As escolhas e o histórico ficam só no PC, em `%LOCALAPPDATA%\Programs\MouseNap\`. Eles não estão neste repositório. Para guardar uma cópia, copie `config.ini` e `bateria.csv` dessa pasta.

## Apoiar

O MouseNap é de graça. Se ele fez a sua bateria durar mais, você pode [me pagar um café no Ko-fi](https://ko-fi.com/riyukixx). ☕

## Compilar

Não precisa instalar nada: usa o compilador que já vem no Windows. Na pasta do projeto:

```powershell
powershell -ExecutionPolicy Bypass -File _tools/compilar.ps1
```

O script compila, roda o autoteste e monta o instalador em `stages/02_app/output/`.

## Limites

- Testado só no Maya X com o receptor 8K, firmware 0.0.0.19, em um PC com Windows 11.
- Atualizar firmware, parear, voltar ao padrão de fábrica, trocar a função dos botões e criar macros continuam no LAMZU Aurora.

## Como o projeto está organizado

O mapa está em [AGENTS.md](AGENTS.md), e as regras que valem sempre em [_shared/regras.md](_shared/regras.md).

## Política de assinatura (Code signing policy)

Cada versão é montada pelo GitHub a partir deste código. As versões ainda não são assinadas: o projeto está pedindo a assinatura gratuita da [SignPath Foundation](https://signpath.org). As regras, em inglês e português, estão em [CODE_SIGNING.md](CODE_SIGNING.md).

## Licença

[MIT](LICENSE): pode usar, copiar e mudar, desde que mantenha o crédito. LAMZU e Maya X são marcas da LAMZU.
