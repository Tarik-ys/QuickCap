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

$tempZip = Join-Path ([System.IO.Path]::GetTempPath()) ("quickcap-ffmpeg-" + [System.Guid]::NewGuid().ToString("N") + ".zip")
$tempExtract = Join-Path $DestinationDir ("ffmpeg.exe.tmp." + [System.Guid]::NewGuid().ToString("N"))

try {
    $prevProgress = $ProgressPreference
    $ProgressPreference = "SilentlyContinue"
    try {
        Write-Host "Downloading FFmpeg essentials archive from $Url ..."
        Invoke-WebRequest -Uri $Url -OutFile $tempZip -UseBasicParsing

        $zipHash = (Get-FileHash -Path $tempZip -Algorithm SHA256).Hash.ToLowerInvariant()
        if (-not $SkipChecksum) {
            $checksumUrl = "$Url.sha256"
            try {
                $checksumResponse = Invoke-WebRequest -Uri $checksumUrl -UseBasicParsing
                $rawContent = $checksumResponse.Content
                if ($rawContent -is [byte[]]) {
                    $rawContent = [System.Text.Encoding]::UTF8.GetString($rawContent)
                }
                $expectedHash = ($rawContent.ToString().Trim() -split '\s+')[0].ToLowerInvariant()
                if ($expectedHash -match '^[0-9a-f]{64}$') {
                    if ($zipHash -ne $expectedHash) {
                        throw "SHA256 verification failed for downloaded archive. Expected: $expectedHash, Actual: $zipHash"
                    }
                    Write-Host "Verified archive SHA256: $zipHash"
                }
                else {
                    Write-Warning "Checksum endpoint did not return a valid SHA256 digest. Archive SHA256: $zipHash"
                }
            }
            catch {
                if ($_.Exception.Message -like "SHA256 verification failed*") {
                    throw
                }
                Write-Warning "Could not fetch remote SHA256 from $checksumUrl ($($_.Exception.Message)). Archive SHA256: $zipHash"
            }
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
            throw "Could not find ffmpeg.exe inside archive $Url."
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
