# Perbarui ikon dengan berkas sumber yang disediakan, bukan SVG lama.
# Contoh: powershell -ExecutionPolicy Bypass -File installer/update-app-icon.ps1 -Ico <ikon.ico> -Png <ikon-256.png>
param(
    [Parameter(Mandatory = $true)][string]$Ico,
    [Parameter(Mandatory = $true)][string]$Png
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$icoSource = (Resolve-Path -LiteralPath $Ico).Path
$pngSource = (Resolve-Path -LiteralPath $Png).Path
if ([IO.Path]::GetExtension($icoSource) -ine '.ico' -or [IO.Path]::GetExtension($pngSource) -ine '.png') {
    throw 'Berikan berkas .ico dan .png yang sesuai.'
}
$icoTarget = Join-Path $repo 'src\SimrsGramedika.UI\Assets\app.ico'
$pngTarget = Join-Path $repo 'src\SimrsGramedika.UI\Assets\app.png'
$linuxTarget = Join-Path $repo 'installer\linux\simrs-gramedika.png'
if ($icoSource -ne $icoTarget) { Copy-Item -LiteralPath $icoSource -Destination $icoTarget -Force }
if ($pngSource -ne $pngTarget) { Copy-Item -LiteralPath $pngSource -Destination $pngTarget -Force }
Copy-Item -LiteralPath $pngTarget -Destination $linuxTarget -Force
