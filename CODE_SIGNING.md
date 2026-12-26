# Code signing policy

[Português](#em-português)

**Status: releases are not signed yet.** The project intends to apply to the SignPath Foundation. If it is accepted, this line changes to: "Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org)".

## How releases are built

Every release is built by GitHub Actions from the source code in this repository, by [montar.yml](.github/workflows/montar.yml), and published under [Releases](https://github.com/riyukixx/MouseNap/releases). Nothing is built by hand, and there are no third-party binaries inside.

## Roles

- Authors, reviewers and approvers: [riyukixx](https://github.com/riyukixx)

Changes proposed by other people are reviewed before they are accepted. Every signing request will be approved by hand.

## Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. The choices and the battery history stay in `%LOCALAPPDATA%\Programs\MouseNap\`.

## What it changes on the computer

The installer needs no administrator rights. It copies the app to that folder, adds shortcuts to the Start menu and to the programs that start with Windows, and adds an entry under Settings > Apps, from where it can be removed.

## Em português

As versões ainda não têm assinatura digital. O projeto pretende pedir a assinatura gratuita da SignPath Foundation. Cada versão é montada pelo GitHub a partir do código deste repositório, e o responsável por mudanças e aprovações é [riyukixx](https://github.com/riyukixx). O programa não envia nenhuma informação para fora do computador. O instalador não pede administrador; ele copia o app, cria atalhos, faz o app abrir com o Windows e pode ser removido em Configurações > Aplicativos.
