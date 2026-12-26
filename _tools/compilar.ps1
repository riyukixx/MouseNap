# Compila stages/02_app/src com o compilador que já vem no Windows, roda o autoteste e monta o instalador.
# -Saida outra pasta: compila para lá, para testar sem mexer no que está em output/.
param([string]$Saida)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$app = "$root\stages\02_app"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = if ($Saida) { $Saida } else { "$app\output" }
New-Item -ItemType Directory -Force $out | Out-Null
$common = '/nologo', '/codepage:65001', '/platform:x64', '/optimize+', '/warnaserror+', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll'
$core = 'Version', 'Say', 'Mouse', 'Games', 'Controller', 'Battery', 'Library', 'Look', 'Art', 'Widgets', 'MouseIcon', 'Shelf', 'BatteryCard', 'MainWindow', 'MousePage' | ForEach-Object { "$app\src\$_.cs" }

# Se o app estiver rodando desta pasta, fecha do jeito certo: ele salva o histórico e libera os arquivos.
function Get-Here { Get-Process mousenap -ErrorAction Ignore | Where-Object { $_.Path -eq "$out\mousenap.exe" } }
if (Get-Here) {
    & "$out\mousenap.exe" --sair
    for ($i = 0; $i -lt 20 -and (Get-Here); $i++) { Start-Sleep -Milliseconds 500 }
}

& $csc $common /target:exe "/out:$out\mousenap-cli.exe" $core "$app\src\Cli.cs"
if ($LASTEXITCODE) { throw 'mousenap-cli.exe não compilou' }
$ico = "$out\mousenap.ico"
& "$out\mousenap-cli.exe" icone $ico
& $csc $common /target:winexe "/win32icon:$ico" "/out:$out\mousenap.exe" $core "$app\src\Tray.cs"
if ($LASTEXITCODE) { throw 'mousenap.exe não compilou (se ele estiver aberto, saia pela bandeja primeiro)' }

$result = & "$out\mousenap-cli.exe" teste
$ok = $LASTEXITCODE -eq 0
$result
$verdict = if ($ok) { 'pass' } else { 'fail: autoteste' }
($verdict, '', 'Gerado por _tools/compilar.ps1:', '') + ($result | ForEach-Object { "    $_" }) | Out-File "$out\check.md" -Encoding utf8
if (-not $ok) { exit 1 }

& $csc $common /target:winexe "/win32icon:$ico" "/out:$out\mousenap-setup.exe" "/resource:$out\mousenap.exe,mousenap.exe" "/resource:$root\_shared\config-padrao.ini,config.ini" $core "$app\src\Setup.cs"
if ($LASTEXITCODE) { throw 'mousenap-setup.exe não compilou' }