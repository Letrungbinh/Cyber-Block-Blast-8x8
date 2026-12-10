$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$itchDir = Join-Path $projectRoot "Builds\WebGL_ItchIO"
$fallbackDir = Join-Path $projectRoot "Builds\WebGL"

$sourceDir = if (Test-Path (Join-Path $itchDir "index.html")) {
    $itchDir
} elseif (Test-Path (Join-Path $fallbackDir "index.html")) {
    Write-Host "[Luu y] Khong thay Builds\WebGL_ItchIO, dang dong goi tu Builds\WebGL." -ForegroundColor Yellow
    Write-Host "De tuong thich 100% voi itch.io, nen build bang menu '4. Build WebGL Release -> Builds/WebGL_ItchIO'." -ForegroundColor Yellow
    $fallbackDir
} else {
    Write-Host "Chua tim thay ban build WebGL. Hay build trong Unity 6 truoc!" -ForegroundColor Red
    exit 1
}

$zipPath = Join-Path $projectRoot "Builds\CyberBlockBlast8x8_ItchIO.zip"
if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path (Join-Path $sourceDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
$sizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
Write-Host "Da dong goi thanh cong: $zipPath ($sizeMb MB)" -ForegroundColor Green
Write-Host "index.html nam ngay goc file ZIP -> san sang upload len itch.io!" -ForegroundColor Cyan
Start-Process explorer.exe "/select,`"$zipPath`""
