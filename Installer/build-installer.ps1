$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

# 1) Publicar la aplicacion (un solo .exe con .NET incluido)
Push-Location $root
dotnet publish src/Engine.UI/Engine.UI.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
if ($LASTEXITCODE -ne 0) { Pop-Location; throw "Fallo dotnet publish" }
Pop-Location

# 2) Buscar el compilador de Inno Setup
$roots = @("$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles)
$iscc = $roots |
    ForEach-Object { Get-ChildItem $_ -Filter "Inno Setup*" -Directory -ErrorAction SilentlyContinue } |
    ForEach-Object { Join-Path $_.FullName "ISCC.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $iscc) { throw "No encuentro Inno Setup. Instalalo desde https://jrsoftware.org/isdl.php" }

# 3) Crear el instalador
& $iscc "$PSScriptRoot\ControllerEngine.iss"
if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del instalador" }

Write-Host ""
Write-Host "Listo. Instalador en: $PSScriptRoot\Output"