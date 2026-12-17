# Security Policy

## Supported Versions

Security updates are provided for the latest release line of **QuickCap**:

| Version | Supported |
| --- | --- |
| `2.2.x` | Yes |
| `2.1.x` | Upgrade to `2.2.x` |
| `< 2.1.0` | No |

## Reporting a Vulnerability

If you discover a security vulnerability in QuickCap, please **do not** open a public GitHub issue.

Instead, report it privately via **GitHub Security Advisories**:

- [Report a vulnerability on Tarik-ys/QuickCap](https://github.com/Tarik-ys/QuickCap/security/advisories/new)

Please include as much of the following as possible:

- A clear description of the vulnerability and potential impact
- Step-by-step reproduction instructions or a minimal proof of concept
- Your QuickCap version, Windows version, and output of `QuickCap.exe --diagnostics` (with any sensitive paths redacted)
- Suggested remediation or patch, if available

Maintainers aim to acknowledge private reports within **48 hours** and coordinate a fix and release advisory before public disclosure.

## Zero-Telemetry & Privacy Guarantee

QuickCap is designed with strict local-first privacy:

- **Zero Telemetry & No Background Polling**: QuickCap contains no analytics SDKs, crash-reporting beacons, usage metrics, background update timers, or network listeners.
- **Strictly Opt-In Update Check (`UpdateCheckService`)**: QuickCap makes **zero outbound network connections** during startup, recording, Instant Replay buffering, or idle tray operation. Only when the user explicitly clicks **Check for Updates...** in the system tray menu does `UpdateCheckService` issue a single read-only HTTPS `GET` request to the public GitHub Releases API (`https://api.github.com/repos/Tarik-ys/QuickCap/releases/latest`):
  - Sends only minimal standard headers (`User-Agent: QuickCap/<version>` and `Accept: application/vnd.github+json`).
  - Transmits zero device IDs, OS fingerprints, configuration files, or user identifiers.
  - Never automatically downloads or executes updates; if a newer tag is published, QuickCap informs the user and opens the official GitHub Releases page only upon confirmation.
- **100% Offline Capture & Media Pipeline**: Recording, Instant Replay buffering, WASAPI audio capture, live annotation overlays, filename templating (`FilenameTemplateService`), storage quota pruning (`StorageMaintenanceService`), and post-capture trimming or MP3 audio extraction (`MediaToolsService`) run completely offline on your machine.
- **Local-Only Configuration, Path Safety & Buffers**:
  - Standard installs store `settings.json`, encoder cache, and logs in `%APPDATA%\QuickCap\`.
  - Portable mode (`--portable`, `portable.flag`, Scoop `persist: "data"`, or colocated `settings.json` / `data\settings.json`) keeps configuration inside the application directory.
  - `FilenameTemplateService.SanitizeSegment` strips path separators, traversal sequences (`..`), and invalid filename characters while guarding Windows reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`).
  - `StorageMaintenanceService.PruneOldRecordings` operates strictly within the configured media directory, excludes active/newly created files, and runs only when both `AutoCleanupOldRecordings` is enabled and `MaxStorageMb > 0`.
  - Instant Replay buffers reside strictly in temporary local segments and are deleted cleanly when Instant Replay stops or exits.

## Verifying Release Archives & FFmpeg Binaries (SHA-256)

Official GitHub Releases for `Tarik-ys/QuickCap` are built cleanly on GitHub-hosted `windows-latest` runners and include a `SHA256SUMS.txt` checksum manifest (and each release archive also includes an internal `SHA256SUMS.txt` covering every file inside the ZIP).

### Verify a Downloaded Release Archive

Run in PowerShell from the folder containing your downloaded `.zip` and `SHA256SUMS.txt`:

```powershell
Get-FileHash .\QuickCap-*-win-x64*.zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Confirm the computed lowercase SHA-256 hash matches the corresponding entry in `SHA256SUMS.txt`.

### Verify FFmpeg When Building from Source

QuickCap does not commit binary executables (`ffmpeg.exe`, `*.dll`, `*.exe`) to Git. When building locally or in CI, `scripts/download-ffmpeg.ps1` downloads the official Windows x64 FFmpeg essentials archive over HTTPS (TLS 1.2/1.3) — using Gyan.dev as primary source with automatic fallback to the official `GyanD/codexffmpeg` and `BtbN/FFmpeg-Builds` GitHub releases — verifies the upstream SHA-256 checksum, and extracts only `ffmpeg.exe` into `./ffmpeg/ffmpeg.exe`.

You can inspect the hash of the extracted binary at any time:

```powershell
Get-FileHash .\ffmpeg\ffmpeg.exe -Algorithm SHA256
```

Compare the hash against the official checksum or your trusted build manifest before distributing or running builds in sensitive environments.
