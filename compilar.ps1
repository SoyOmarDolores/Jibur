# Compila Jibur con el compilador de C# que ya trae Windows. No necesita instalar nada.
#   .\compilar.ps1            -> publicado\Jibur.exe
#   .\compilar.ps1 -Pruebas   -> ademas, verificacion\publicado\JiburPruebas.exe
#   .\compilar.ps1 -Salida C:\otra\carpeta   -> los deja ahi (por ejemplo, si el de dist esta abierto)
param([switch]$Pruebas, [switch]$SoloPruebas, [string]$Salida)
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $net 'csc.exe'
if (-not (Test-Path $csc)) { throw 'No se encuentra el compilador de .NET Framework 4 (csc.exe).' }
$dist = if ($Salida) { $Salida } else { Join-Path $raiz 'publicado' }
New-Item -ItemType Directory -Force $dist | Out-Null

$refs = 'System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Numerics.dll', 'System.Security.dll', 'System.ServiceProcess.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'System.Xaml.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll' | ForEach-Object { "/reference:$(Join-Path $net $_)" }
$comunes = @('/nologo', '/unsafe', '/optimize+', '/platform:x64', '/warn:4', '/nowarn:1591', '/utf8output', '/codepage:65001', "/win32manifest:$raiz\app.manifest") + $refs
$recursos = @(Get-ChildItem "$raiz\codigo" -Recurse -File -Include *.hlsl, *.xaml, *.ico, *.png, LICENCIAS.txt | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$fuentes = Get-ChildItem "$raiz\codigo" -Recurse -Filter *.cs | ForEach-Object FullName
$icono = Join-Path $raiz 'codigo\jibur.ico'

function Invoke-Csc([string[]]$opciones) {
    # Las opciones van en un archivo de respuesta: la linea de comandos se quedaria corta.
    $rsp = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllLines($rsp, ($opciones | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }))
        & $csc '/noconfig' "@$rsp"
        if ($LASTEXITCODE -ne 0) { throw "La compilacion ha fallado ($LASTEXITCODE)" }
    } finally { Remove-Item $rsp -ErrorAction SilentlyContinue }
}

if (-not $SoloPruebas) {
    $op = $comunes + $recursos + @('/target:winexe', "/out:$dist\Jibur.exe", '/main:Jibur.App.Program')
    if (Test-Path $icono) { $op += "/win32icon:$icono" }
    Invoke-Csc ($op + $fuentes)
    # Jibur compara su versión con la de este archivo en GitHub: si allí hay una mayor, avisa.
    if (-not $Salida) { [IO.File]::WriteAllText("$raiz\version.txt", ((Get-Item "$dist\Jibur.exe").VersionInfo.FileVersion -replace '^(\d+\.\d+).*', '$1')) }
    if (-not $Salida) {
        $readme = "$raiz\README.md"
        $texto = [IO.File]::ReadAllText($readme) -replace '(?<=<!--version-->)[^<]*', [IO.File]::ReadAllText("$raiz\version.txt")
        [IO.File]::WriteAllText($readme, $texto)
    }
    '{0}  {1:N0} KB' -f "$dist\Jibur.exe", ((Get-Item "$dist\Jibur.exe").Length / 1KB)
}
if ($Pruebas -or $SoloPruebas) {
    $dist = Join-Path $raiz 'verificacion\publicado'
    New-Item -ItemType Directory -Force $dist | Out-Null
    $test = Get-ChildItem "$raiz\verificacion" -Recurse -Filter *.cs | ForEach-Object FullName
    Invoke-Csc ($comunes + $recursos + @('/target:exe', "/out:$dist\JiburPruebas.exe", '/main:Jibur.Pruebas.Programa') + $fuentes + $test)
    '{0}  {1:N0} KB' -f "$dist\JiburPruebas.exe", ((Get-Item "$dist\JiburPruebas.exe").Length / 1KB)
}
