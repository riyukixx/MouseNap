# Aplica no mouse de verdade os ajustes de jogo e de economia (modo competitivo, polling e DPI) e lê de volta.
# Também troca cada ajuste gravado no mouse e devolve o valor que estava.
$root = Split-Path $PSScriptRoot
$cli = "$root\stages\02_app\output\mousenap-cli.exe"
$out = "$root\stages\03_instalacao\output"

if (& $cli jogos | Where-Object { $_ -like 'JOGO*' }) { 'Há um jogo aberto. Feche antes de testar.'; exit 2 }
if (Get-Process mousenap -ErrorAction Ignore) { 'Saia do MouseNap pela bandeja antes de testar.'; exit 2 }

$before = & $cli status
if ($LASTEXITCODE) { $before; exit 1 }
$wasOn = "$before" -clike '*LIGADO*'
$log = @("antes:  $before")
$ok = $true
# termina no modo competitivo em que começou; polling e DPI ficam no valor do config.ini
$steps = if ($wasOn) { 'desligar', 'ligar' } else { 'ligar', 'desligar' }
foreach ($s in $steps) {
    $log += "${s}: $(& $cli $s)"
    if ($LASTEXITCODE) { $ok = $false }
    $log += "        $(& $cli status)"
}
$log += & $cli dpi
if ($LASTEXITCODE) { $ok = $false }
$log += & $cli hz
if ($LASTEXITCODE) { $ok = $false }
$log += & $cli opcoes testar
if ($LASTEXITCODE) { $ok = $false }
$log += "depois: $(& $cli status)"
$log
New-Item -ItemType Directory -Force $out | Out-Null
$verdict = if ($ok) { 'pass' } else { 'fail: o mouse não confirmou uma das trocas' }
($verdict, '', "Gerado por _tools/testar-mouse.ps1 em $(Get-Date -Format 'yyyy-MM-dd HH:mm'):", '') + ($log | ForEach-Object { "    $_" }) | Out-File "$out\check.md" -Encoding utf8
if (-not $ok) { exit 1 }
