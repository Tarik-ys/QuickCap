# Security Policy

## Supported Versions

Security updates are provided for the latest release line of **QuickCap**:

| Version | Supported |
| --- | --- |
| `2.1.x` | Yes |
| `2.0.x` | Upgrade to `2.1.x` |
| `< 2.0.0` | No |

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

- **Zero Telemetry**: QuickCap contains no analytics SDKs, crash-reporting beacons, update checkers, or background network listeners.
- **No Outbound Connections at Runtime**: Recording, Instant Replay buffering, audio capture, annotation overlays, and post-capture editing run 100% offline on your machine.
- **Local-Only Configuration & Buffers**:
  - Standard installs store `settings.json`, encoder cache, and logs in `%APPDATA%\QuickCap\`.
  - Portable mode (`--portable`, `portable.flag`, or colocated `settings.json` / `data\settings.json`) keeps configuration inside the application directory.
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

QuickCap does not commit binary executables (`ffmpeg.exe`, `*.dll`, `*.exe`) to Git. When building locally or in CI, `scripts/download-ffmpeg.ps1` downloads the official `ffmpeg-release-essentials.zip` archive from Gyan.dev over HTTPS (TLS 1.2/1.3), automatically verifies the upstream `.sha256` digest published at `ffmpeg-release-essentials.zip.sha256`, and extracts only `ffmpeg.exe` into `./ffmpeg/ffmpeg.exe`.

You can inspect the hash of the extracted binary at any time:

```powershell
Get-FileHash .\ffmpeg\ffmpeg.exe -Algorithm SHA256
```

Compare the hash against the official checksum or your trusted build manifest before distributing or running builds in sensitive environments.
