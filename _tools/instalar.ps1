# Instala (ou atualiza) o MouseNap com o instalador compilado. As escolhas e o histórico são mantidos.
# -Remover desinstala, mantendo as escolhas e o histórico.
param([switch]$Remover)
$ErrorActionPreference = 'Stop'
$setup = Join-Path (Split-Path $PSScriptRoot) 'stages\02_app\output\mousenap-setup.exe'
if (-not (Test-Path $setup)) { throw 'Compile primeiro: _tools\compilar.ps1' }
$opcoes = @('--silencioso')
if ($Remover) { $opcoes = '--remover', '--silencioso' }
# -Wait esperaria também o app que o instalador abre
$p = Start-Process $setup -ArgumentList $opcoes -PassThru
$null = $p.Handle # sem isto o ExitCode vem vazio
$p.WaitForExit()
if ($p.ExitCode) { throw "O instalador falhou (código $($p.ExitCode)). Abra $setup para ver o motivo." }
if ($Remover) { 'Removido.' } else { "Instalado em $env:LOCALAPPDATA\Programs\MouseNap" }