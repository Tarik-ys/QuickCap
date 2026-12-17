[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$Slim,
    [string]$OutputDir = "",
    [string]$Version = "2.1.0"
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$cleanVersion = $Version.Trim().TrimStart('v', 'V')
if ([string]::IsNullOrWhiteSpace($cleanVersion)) {
    $cleanVersion = "2.1.0"
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot "publish"
}
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

$variant = if ($Slim) { "slim" } else { "portable" }
$stagingDir = Join-Path $OutputDir ("staging-$Runtime-$variant")
if (Test-Path $stagingDir) {
    Remove-Item $stagingDir -Recurse -Force
}
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

$projectPath = Join-Path $repoRoot "QuickCap.csproj"
$selfContained = if ($Slim) { "false" } else { "true" }
$zipName = "QuickCap-$cleanVersion-$Runtime-$variant.zip"
$zipPath = Join-Path $OutputDir $zipName

try {
    Write-Host "Publishing QuickCap $cleanVersion ($variant, $Runtime, $Configuration)..."
    & dotnet publish $projectPath `
        -c $Configuration `
        -r $Runtime `
        --self-contained $selfContained `
        -p:PublishSingleFile=false `
        -p:Version=$cleanVersion `
        -o $stagingDir

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $iconSource = Join-Path $repoRoot "app.ico"
    if (Test-Path $iconSource) {
        Copy-Item -Path $iconSource -Destination (Join-Path $stagingDir "app.ico") -Force
    }

    $flagPath = Join-Path $stagingDir "portable.flag"
    [System.IO.File]::WriteAllText($flagPath, "QuickCap portable mode marker`r`n", [System.Text.UTF8Encoding]::new($false))

    if (-not $Slim) {
        $ffmpegSource = Join-Path $repoRoot "ffmpeg\ffmpeg.exe"
        if (-not (Test-Path $ffmpegSource)) {
            throw "FFmpeg binary not found at $ffmpegSource. Run scripts/download-ffmpeg.ps1 first."
        }
        $ffmpegDestDir = Join-Path $stagingDir "ffmpeg"
        New-Item -ItemType Directory -Path $ffmpegDestDir -Force | Out-Null
        Copy-Item -Path $ffmpegSource -Destination (Join-Path $ffmpegDestDir "ffmpeg.exe") -Force
    }

    $variantNoteEn = if ($Slim) {
        "Slim build: requires .NET 8 Desktop Runtime (x64) and ffmpeg.exe (in ./ffmpeg or PATH)."
    } else {
        "Full Portable build: self-contained .NET 8 runtime + bundled ffmpeg/ffmpeg.exe (zero install)."
    }
    $variantNoteTr = if ($Slim) {
        "Slim surum: .NET 8 Desktop Runtime (x64) ve ffmpeg.exe (./ffmpeg veya PATH icinde) gerektirir."
    } else {
        "Tam Portable surum: gomulu .NET 8 calisma zamani + ffmpeg/ffmpeg.exe icerir (kurulum gerektirmez)."
    }

    $readmeLines = @(
        "QuickCap $cleanVersion ($variant - $Runtime)"
        "================================================================"
        ""
        "[EN] Quick Start"
        "  - $variantNoteEn"
        "  - Run QuickCap.exe from any folder. Because 'portable.flag' is present,"
        "    settings and logs are stored locally inside './data'."
        "  - CLI options: --help | --version | --diagnostics | --portable | --lang <en|tr|auto>"
        "  - Default Hotkeys: Ctrl+Shift+R (Full Screen), Ctrl+Shift+A (Region),"
        "    Ctrl+Shift+W (Window), Ctrl+Shift+G (GIF), Ctrl+Shift+S (Screenshot),"
        "    Ctrl+Shift+B (Save Instant Replay), Ctrl+Shift+P (Pause/Resume),"
        "    Ctrl+Shift+M (Mic Mute), Ctrl+Shift+D (Annotate), Ctrl+Shift+K (Keystrokes)"
        ""
        "[TR] Hizli Baslangic"
        "  - $variantNoteTr"
        "  - QuickCap.exe dosyasini istediginiz klasorden calistirin. 'portable.flag' sayesinde"
        "    ayarlar ve kayit gunlukleri './data' klasorunde saklanir."
        "  - Komut satiri: --help | --version | --diagnostics | --portable | --lang <en|tr|auto>"
        "  - Varsayilan Kisayollar: Ctrl+Shift+R (Tam Ekran), Ctrl+Shift+A (Bolge),"
        "    Ctrl+Shift+W (Pencere), Ctrl+Shift+G (GIF), Ctrl+Shift+S (Ekran Goruntusu),"
        "    Ctrl+Shift+B (Anlik Tekrar), Ctrl+Shift+P (Duraklat), Ctrl+Shift+M (Mikrofon),"
        "    Ctrl+Shift+D (Cizim), Ctrl+Shift+K (Tus Gostergesi)"
        ""
        "License: MIT | https://github.com/Tarik-ys/QuickCap"
    )
    $readmePath = Join-Path $stagingDir "README_PORTABLE.txt"
    [System.IO.File]::WriteAllText($readmePath, ($readmeLines -join "`r`n") + "`r`n", [System.Text.UTF8Encoding]::new($false))

    $checksumLines = Get-ChildItem -Path $stagingDir -File -Recurse |
        Where-Object { $_.Name -ne "SHA256SUMS.txt" } |
        Sort-Object FullName |
        ForEach-Object {
            $rel = $_.FullName.Substring($stagingDir.Length).TrimStart('\', '/').Replace('\', '/')
            $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $rel"
        }
    $stagingSumsPath = Join-Path $stagingDir "SHA256SUMS.txt"
    [System.IO.File]::WriteAllText($stagingSumsPath, ($checksumLines -join "`r`n") + "`r`n", [System.Text.UTF8Encoding]::new($false))

    if (Test-Path $zipPath) {
        Remove-Item $zipPath -Force
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stagingDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $zipFiles = Get-ChildItem -Path $OutputDir -Filter "*.zip" -File | Sort-Object Name
    $outputSums = $zipFiles | ForEach-Object {
        $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $($_.Name)"
    }
    $outputSumsPath = Join-Path $OutputDir "SHA256SUMS.txt"
    [System.IO.File]::WriteAllText($outputSumsPath, ($outputSums -join "`r`n") + "`r`n", [System.Text.UTF8Encoding]::new($false))

    $zipInfo = Get-Item $zipPath
    $zipSha = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("Created {0} ({1:N2} MB, SHA256: {2})" -f $zipPath, ($zipInfo.Length / 1MB), $zipSha)
}
finally {
    if (Test-Path $stagingDir) {
        Remove-Item $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
