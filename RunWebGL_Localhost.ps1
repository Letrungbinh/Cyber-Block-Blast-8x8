param(
    [string]$BuildDir = "",
    [int]$StartPort = 8080,
    [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $brotliDir = Join-Path $projectRoot "Builds\WebGL"
    $itchDir = Join-Path $projectRoot "Builds\WebGL_ItchIO"
    if (Test-Path (Join-Path $brotliDir "index.html")) {
        $BuildDir = $brotliDir
    } elseif (Test-Path (Join-Path $itchDir "index.html")) {
        $BuildDir = $itchDir
    } else {
        Write-Host ""
        Write-Host "[CHUA CO BAN BUILD WEBGL]" -ForegroundColor Yellow
        Write-Host "Hay vao Unity 6 Editor -> menu 'Cyber Block Blast > WebGL > 3. Build WebGL Release -> Builds/WebGL'" -ForegroundColor Cyan
        Write-Host "Sau khi build xong, chay lai RunWebGL_Localhost.bat!" -ForegroundColor White
        Write-Host ""
        exit 1
    }
}

$rootFull = [System.IO.Path]::GetFullPath($BuildDir).TrimEnd('\') + '\'
$listener = $null
$boundPort = 0

for ($port = $StartPort; $port -lt ($StartPort + 20); $port++) {
    $tryListener = New-Object System.Net.HttpListener
    $tryListener.Prefixes.Add("http://localhost:$port/")
    try {
        $tryListener.Start()
        $listener = $tryListener
        $boundPort = $port
        break
    } catch {
        $tryListener.Close()
    }
}

if ($null -eq $listener) {
    Write-Host "Khong the mo cong localhost tu $StartPort den $($StartPort + 19)." -ForegroundColor Red
    exit 1
}

$url = "http://localhost:$boundPort/"
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "  CYBER BLOCK BLAST 8x8 - LOCAL WEBGL SERVER" -ForegroundColor Yellow
Write-Host "  Thu muc: $BuildDir" -ForegroundColor Gray
Write-Host "  Dia chi: $url" -ForegroundColor Green
Write-Host "  Ho tro : Brotli (.br), Gzip (.gz), WASM (application/wasm)" -ForegroundColor Gray
Write-Host "  Nhan Ctrl + C de dung server." -ForegroundColor DarkGray
Write-Host "==========================================================" -ForegroundColor Cyan

if (-not $NoBrowser) {
    Start-Process $url
}

function Get-MimeType([string]$filePath) {
    $lower = $filePath.ToLowerInvariant()
    if ($lower.EndsWith(".br")) { $lower = $lower.Substring(0, $lower.Length - 3) }
    elseif ($lower.EndsWith(".gz")) { $lower = $lower.Substring(0, $lower.Length - 3) }

    if ($lower.EndsWith(".html") -or $lower.EndsWith(".htm")) { return "text/html; charset=utf-8" }
    if ($lower.EndsWith(".js")) { return "application/javascript; charset=utf-8" }
    if ($lower.EndsWith(".wasm")) { return "application/wasm" }
    if ($lower.EndsWith(".data") -or $lower.EndsWith(".unityweb")) { return "application/octet-stream" }
    if ($lower.EndsWith(".json")) { return "application/json; charset=utf-8" }
    if ($lower.EndsWith(".css")) { return "text/css; charset=utf-8" }
    if ($lower.EndsWith(".png")) { return "image/png" }
    if ($lower.EndsWith(".jpg") -or $lower.EndsWith(".jpeg")) { return "image/jpeg" }
    if ($lower.EndsWith(".svg")) { return "image/svg+xml" }
    if ($lower.EndsWith(".ico")) { return "image/x-icon" }
    return "application/octet-stream"
}

try {
    while ($listener.IsListening) {
        $context = $listener.GetContext()
        $req = $context.Request
        $res = $context.Response

        try {
            $rawPath = [System.Uri]::UnescapeDataString($req.Url.AbsolutePath)
            if ($rawPath -eq "/" -or [string]::IsNullOrEmpty($rawPath)) {
                $rawPath = "/index.html"
            }

            $rel = $rawPath.TrimStart('/').Replace('/', '\')
            $candidate = [System.IO.Path]::GetFullPath((Join-Path $rootFull $rel))

            if (-not $candidate.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $candidate -PathType Leaf)) {
                $res.StatusCode = 404
                $notFoundBytes = [System.Text.Encoding]::UTF8.GetBytes("404 Not Found: $rawPath")
                $res.ContentType = "text/plain; charset=utf-8"
                $res.ContentLength64 = $notFoundBytes.Length
                $res.OutputStream.Write($notFoundBytes, 0, $notFoundBytes.Length)
                $res.Close()
                continue
            }

            $lowerFile = $candidate.ToLowerInvariant()
            $res.ContentType = Get-MimeType $candidate
            $res.AddHeader("Cache-Control", "no-cache")

            if ($lowerFile.EndsWith(".br")) {
                $res.AddHeader("Content-Encoding", "br")
            } elseif ($lowerFile.EndsWith(".gz")) {
                $res.AddHeader("Content-Encoding", "gzip")
            }

            $bytes = [System.IO.File]::ReadAllBytes($candidate)
            $res.StatusCode = 200
            $res.ContentLength64 = $bytes.Length
            $res.OutputStream.Write($bytes, 0, $bytes.Length)
            $res.Close()
        } catch {
            try { $res.Abort() } catch {}
        }
    }
} finally {
    $listener.Stop()
    $listener.Close()
}
