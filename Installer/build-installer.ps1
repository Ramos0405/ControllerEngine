param(
    [string]$Version = "0.1.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

# 1) Publicar la aplicacion (un solo .exe con .NET incluido)
Push-Location $root
dotnet publish src/Engine.UI/Engine.UI.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true "-p:Version=$Version" -o publish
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
& $iscc "/DMyAppVersion=$Version" "$PSScriptRoot\ControllerEngine.iss"
if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del instalador" }

# 4) Huella SHA-256 (la aplicacion la comprueba antes de instalar una actualizacion)
$setup = Join-Path $PSScriptRoot "Output\ControllerEngine-Setup-$Version.exe"
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLower()
"$hash  $(Split-Path $setup -Leaf)" | Set-Content "$setup.sha256" -Encoding ascii

Write-Host ""
Write-Host "Listo. Version $Version en: $PSScriptRoot\Output"