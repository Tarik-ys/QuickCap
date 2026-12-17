[CmdletBinding()]
param(
    [string]$DestinationDir = "",
    [string]$Url = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
    [switch]$Force,
    [switch]$SkipChecksum
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($DestinationDir)) {
    $DestinationDir = Join-Path $repoRoot "ffmpeg"
}

$ffmpegExe = Join-Path $DestinationDir "ffmpeg.exe"
if ((Test-Path $ffmpegExe) -and -not $Force) {
    $existingInfo = Get-Item $ffmpegExe
    $existingHash = (Get-FileHash -Path $ffmpegExe -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("FFmpeg already exists at {0} ({1:N2} MB, SHA256: {2})" -f $ffmpegExe, ($existingInfo.Length / 1MB), $existingHash)
    exit 0
}

New-Item -ItemType Directory -Path $DestinationDir -Force | Out-Null

try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 -bor [Net.SecurityProtocolType]::Tls13
}
catch {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
}

function Convert-ResponseContentToString {
    param([Parameter(Mandatory = $true)]$Response)
    $rawContent = $Response.Content
    if ($rawContent -is [byte[]]) {
        return [System.Text.Encoding]::UTF8.GetString($rawContent)
    }
    return [string]$rawContent
}

function Invoke-DownloadWithRetry {
    param(
        [Parameter(Mandatory = $true)][string]$DownloadUrl,
        [Parameter(Mandatory = $true)][string]$OutFile,
        [int]$MaxAttempts = 2
    )

    $headers = @{ "User-Agent" = "QuickCap-Build/2.1.0" }
    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        try {
            if (Test-Path $OutFile) {
                Remove-Item $OutFile -Force -ErrorAction SilentlyContinue
            }
            Invoke-WebRequest -Uri $DownloadUrl -OutFile $OutFile -Headers $headers -UseBasicParsing -TimeoutSec 180
            return
        }
        catch {
            if ($attempt -ge $MaxAttempts) {
                throw
            }
            Write-Warning "Download attempt $attempt failed for ${DownloadUrl}: $($_.Exception.Message). Retrying..."
            Start-Sleep -Seconds 2
        }
    }
}

function Verify-ZipSha256 {
    param(
        [Parameter(Mandatory = $true)][string]$ZipPath,
        [Parameter(Mandatory = $true)][string]$ExpectedSha256
    )

    $actualHash = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $expected = $ExpectedSha256.Trim().ToLowerInvariant()
    if ($actualHash -ne $expected) {
        throw "SHA256 verification failed for downloaded archive. Expected: $expected, Actual: $actualHash"
    }
    Write-Host "Verified archive SHA256: $actualHash"
}

function Try-DownloadFromPrimary {
    param(
        [string]$PrimaryUrl,
        [string]$OutFile,
        [bool]$VerifyChecksum
    )

    Write-Host "Downloading FFmpeg essentials archive from $PrimaryUrl ..."
    Invoke-DownloadWithRetry -DownloadUrl $PrimaryUrl -OutFile $OutFile

    if ($VerifyChecksum) {
        $checksumUrl = "$PrimaryUrl.sha256"
        try {
            $checksumResponse = Invoke-WebRequest -Uri $checksumUrl -Headers @{ "User-Agent" = "QuickCap-Build/2.1.0" } -UseBasicParsing -TimeoutSec 30
            $content = Convert-ResponseContentToString -Response $checksumResponse
            $expectedHash = ($content.Trim() -split '\s+')[0].ToLowerInvariant()
            if ($expectedHash -match '^[0-9a-f]{64}$') {
                Verify-ZipSha256 -ZipPath $OutFile -ExpectedSha256 $expectedHash
            }
            else {
                $zipHash = (Get-FileHash -Path $OutFile -Algorithm SHA256).Hash.ToLowerInvariant()
                Write-Warning "Checksum endpoint did not return a valid SHA256 digest. Archive SHA256: $zipHash"
            }
        }
        catch {
            if ($_.Exception.Message -like "SHA256 verification failed*") {
                throw
            }
            $zipHash = (Get-FileHash -Path $OutFile -Algorithm SHA256).Hash.ToLowerInvariant()
            Write-Warning "Could not fetch remote SHA256 from $checksumUrl ($($_.Exception.Message)). Archive SHA256: $zipHash"
        }
    }
}

function Try-DownloadFromGyanGitHubMirror {
    param(
        [string]$OutFile,
        [bool]$VerifyChecksum
    )

    $apiUrl = "https://api.github.com/repos/GyanD/codexffmpeg/releases/latest"
    Write-Host "Falling back to Gyan.dev GitHub mirror ($apiUrl)..."
    $headers = @{
        "User-Agent" = "QuickCap-Build/2.1.0"
        "Accept" = "application/vnd.github+json"
    }
    $releaseResp = Invoke-WebRequest -Uri $apiUrl -Headers $headers -UseBasicParsing -TimeoutSec 30
    $release = (Convert-ResponseContentToString -Response $releaseResp) | ConvertFrom-Json
    $asset = $release.assets | Where-Object { $_.name -like "*-essentials_build.zip" } | Select-Object -First 1
    if ($null -eq $asset -or [string]::IsNullOrWhiteSpace($asset.browser_download_url)) {
        throw "No *-essentials_build.zip asset found in GyanD/codexffmpeg latest release."
    }

    Write-Host "Downloading $($asset.name) from $($asset.browser_download_url) ..."
    Invoke-DownloadWithRetry -DownloadUrl $asset.browser_download_url -OutFile $OutFile

    if ($VerifyChecksum) {
        $digestProp = $asset.PSObject.Properties["digest"]
        if ($null -ne $digestProp -and [string]$digestProp.Value -match '^sha256:([0-9a-fA-F]{64})$') {
            Verify-ZipSha256 -ZipPath $OutFile -ExpectedSha256 $Matches[1]
        }
        else {
            $zipHash = (Get-FileHash -Path $OutFile -Algorithm SHA256).Hash.ToLowerInvariant()
            Write-Warning "Release asset digest unavailable on GyanD/codexffmpeg metadata. Archive SHA256: $zipHash"
        }
    }
}

function Try-DownloadFromBtbNMirror {
    param(
        [string]$OutFile,
        [bool]$VerifyChecksum
    )

    $assetName = "ffmpeg-master-latest-win64-gpl.zip"
    $btbnUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/$assetName"
    $checksumUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/checksums.sha256"
    Write-Host "Falling back to BtbN FFmpeg-Builds GitHub release ($btbnUrl)..."
    Invoke-DownloadWithRetry -DownloadUrl $btbnUrl -OutFile $OutFile

    if ($VerifyChecksum) {
        $checksumResp = Invoke-WebRequest -Uri $checksumUrl -Headers @{ "User-Agent" = "QuickCap-Build/2.1.0" } -UseBasicParsing -TimeoutSec 30
        $checksumText = Convert-ResponseContentToString -Response $checksumResp
        $expectedHash = $null
        foreach ($line in ($checksumText -split '\r?\n')) {
            if ($line -match '^\s*([0-9a-fA-F]{64})\s+\*?([^\s]+)\s*$') {
                if ($Matches[2].Equals($assetName, [System.StringComparison]::OrdinalIgnoreCase)) {
                    $expectedHash = $Matches[1]
                    break
                }
            }
        }
        if ([string]::IsNullOrWhiteSpace($expectedHash)) {
            throw "Could not find SHA256 entry for $assetName in $checksumUrl."
        }
        Verify-ZipSha256 -ZipPath $OutFile -ExpectedSha256 $expectedHash
    }
}

$tempZip = Join-Path ([System.IO.Path]::GetTempPath()) ("quickcap-ffmpeg-" + [System.Guid]::NewGuid().ToString("N") + ".zip")
$tempExtract = Join-Path $DestinationDir ("ffmpeg.exe.tmp." + [System.Guid]::NewGuid().ToString("N"))

try {
    $prevProgress = $ProgressPreference
    $ProgressPreference = "SilentlyContinue"
    try {
        $verifyChecksum = -not $SkipChecksum
        $errors = New-Object System.Collections.Generic.List[string]
        $downloaded = $false

        $sources = @(
            { Try-DownloadFromPrimary -PrimaryUrl $Url -OutFile $tempZip -VerifyChecksum $verifyChecksum },
            { Try-DownloadFromGyanGitHubMirror -OutFile $tempZip -VerifyChecksum $verifyChecksum },
            { Try-DownloadFromBtbNMirror -OutFile $tempZip -VerifyChecksum $verifyChecksum }
        )

        foreach ($downloadSource in $sources) {
            try {
                & $downloadSource
                $downloaded = $true
                break
            }
            catch {
                $errors.Add($_.Exception.Message)
                Write-Warning "Mirror failed: $($_.Exception.Message)"
            }
        }

        if (-not $downloaded) {
            throw ("All FFmpeg download sources failed:`n - " + ($errors -join "`n - "))
        }
    }
    finally {
        $ProgressPreference = $prevProgress
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($tempZip)
    try {
        $entry = $archive.Entries | Where-Object { $_.FullName -match '(?i)(^|[\\/])ffmpeg\.exe$' } | Select-Object -First 1
        if ($null -eq $entry) {
            throw "Could not find ffmpeg.exe inside downloaded FFmpeg archive."
        }

        Write-Host "Extracting $($entry.FullName) to $ffmpegExe ..."
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $tempExtract, $true)
    }
    finally {
        $archive.Dispose()
    }

    if (Test-Path $ffmpegExe) {
        Remove-Item $ffmpegExe -Force
    }
    Move-Item -Path $tempExtract -Destination $ffmpegExe -Force

    $fileInfo = Get-Item $ffmpegExe
    $exeHash = (Get-FileHash -Path $ffmpegExe -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ("Ready: {0} ({1:N2} MB, SHA256: {2})" -f $ffmpegExe, ($fileInfo.Length / 1MB), $exeHash)
}
finally {
    if (Test-Path $tempZip) {
        Remove-Item $tempZip -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $tempExtract) {
        Remove-Item $tempExtract -Force -ErrorAction SilentlyContinue
    }
}
