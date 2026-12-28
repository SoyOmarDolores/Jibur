# Compila los dos programas que usan "JiburPruebas.exe nodo" y "JiburPruebas.exe tailscale", y los deja en verificacion\laboratorio\dist:
# OficialPrueba.exe, el cliente oficial de Tailscale, y RedPrueba.exe, una red de Tailscale entera dentro de este equipo. No
# forman parte de Jibur ni hacen falta para compilarlo.
#   .\verificacion\laboratorio\compilar.ps1 -Go C:\go\bin\go.exe     necesita Go 1.27 o posterior (https://go.dev/dl); baja lo que falte
# sin.txt son las piezas de Tailscale que no hacen falta para probar y se dejan fuera.
param([string]$Go = 'go', [string]$Salida)
$ErrorActionPreference = 'Stop'
$dist = if ($Salida) { $Salida } else { Join-Path $PSScriptRoot 'publicado' }
New-Item -ItemType Directory -Force $dist | Out-Null
$env:CGO_ENABLED = '0'; $env:GOOS = 'windows'; $env:GOARCH = 'amd64'
$tags = ((Get-Content "$PSScriptRoot\sin.txt") -split '\s+' | Where-Object { $_ } | ForEach-Object { "ts_omit_$_" }) -join ','

function Invoke-Go { & $Go @args; if ($LASTEXITCODE -ne 0) { throw "Go ha fallado ($LASTEXITCODE)" } }

Push-Location $PSScriptRoot
try {
    Invoke-Go vet -tags $tags ./cliente
    Invoke-Go build -trimpath -tags $tags -ldflags '-s -w' -o (Join-Path $dist 'OficialPrueba.exe') ./cliente
    Invoke-Go build -trimpath -ldflags '-s -w' -o (Join-Path $dist 'RedPrueba.exe') ./central
} finally { Pop-Location }
Get-ChildItem $dist -Filter *.exe | ForEach-Object { '{0}  {1:N1} MB' -f $_.FullName, ($_.Length / 1MB) }
