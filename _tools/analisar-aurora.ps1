# Acha no LAMZU Aurora instalado os scripts com os comandos do mouse e os analisa com o REA.
# Só lê o Aurora: nada dele é executado nem modificado. Tudo vai para uma pasta temporária nova.
param(
    [string]$Aurora = 'C:\LAMZU Aurora',
    [string]$VersaoRea = '7.2.0',
    [string]$PastaRea = "$env:TEMP\lamzu-rea-$VersaoRea"  # reaproveitada entre rodadas
)
$ErrorActionPreference = 'Stop'
$asar = Join-Path $Aurora 'resources\app.asar'
if (-not (Test-Path $asar)) { throw "Aurora não encontrado em $Aurora" }
$tmp = Join-Path $env:TEMP ('lamzu-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory "$tmp\fonte" | Out-Null

node "$PSScriptRoot\extrair-asar.js" $asar "$tmp\fonte" | Out-Null
if ($LASTEXITCODE) { throw 'a extração falhou' }
$files = @(Get-ChildItem "$tmp\fonte\web\static\js\*.js" | Where-Object { Select-String -Path $_ -SimpleMatch -Pattern '"setHyperMode"' -Quiet })  # quem define, não quem chama
if (-not $files) { throw "setHyperMode não existe mais nesta versão; procure o novo nome em $tmp\fonte" }

$rea = "$PastaRea\node_modules\.bin\rea.cmd"
if (-not (Test-Path $rea)) {
    New-Item -ItemType Directory -Force $PastaRea | Out-Null
    '{"private":true}' | Out-File "$PastaRea\package.json" -Encoding ascii
    npm.cmd install "rea-agents@$VersaoRea" --prefix $PastaRea --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE) { throw 'npm falhou' }
}
# Só os arquivos que importam: o app inteiro leva vários minutos.
$sources = @('--source-path', 'main.js') + ($files | ForEach-Object { '--source-path'; "web/static/js/$($_.Name)" })
& $rea analyze-javascript-application $asar @sources --semantic-analysis structure-only --json | Out-File "$tmp\rea.json" -Encoding utf8
if ($LASTEXITCODE) { throw 'REA falhou' }

"Versão do Aurora: $((Get-Item "$Aurora\LAMZU Aurora.exe").VersionInfo.ProductVersion)"
"SHA-256 do app.asar: $((Get-FileHash $asar).Hash.ToLower())"
"Relatório do REA: $tmp\rea.json"
'Comandos do modo competitivo em:'
$files.FullName
