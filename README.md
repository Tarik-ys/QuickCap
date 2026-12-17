<div align="center">

![QuickCap Banner](./assets/quickcap-banner.svg)

# QuickCap

**Ultra-lightweight, GPU-accelerated Windows screen recorder, Instant Replay buffer, and live annotation tool.**

[![CI](https://github.com/Tarik-ys/QuickCap/actions/workflows/ci.yml/badge.svg)](https://github.com/Tarik-ys/QuickCap/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Tarik-ys/QuickCap?display_name=tag&sort=semver)](https://github.com/Tarik-ys/QuickCap/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-10b981.svg)](./LICENSE)
[![.NET 8](https://img.shields.io/badge/.NET-8.0%20Windows%20x64-512BD4)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6)](https://github.com/Tarik-ys/QuickCap)
[![Zero Telemetry](https://img.shields.io/badge/Telemetry-Zero%20%2F%20100%25%20Offline-0ea5e9)](./SECURITY.md)

[Interactive Website](https://tarik-ys.github.io/QuickCap/) · [Download Releases](https://github.com/Tarik-ys/QuickCap/releases) · [Report a Bug](https://github.com/Tarik-ys/QuickCap/issues/new?template=bug_report.yml) · [Contribute Translations](https://github.com/Tarik-ys/QuickCap/issues/new?template=translation_contribution.yml)

</div>

---

## Why QuickCap?

Most desktop recorders ship an entire Chromium runtime, web UI framework, or heavy studio compositor that idles at hundreds of megabytes of RAM just to stay resident in your system tray.

**QuickCap** is built natively on **.NET 8 WinForms (x64)** with tuned non-server workstation GC settings, **D3D11 Desktop Duplication (`ddagrab`)**, **NAudio WASAPI**, and **FFmpeg** hardware encoding. It stays virtually invisible in the tray until you hit a global hotkey.

### Resource Footprint Comparison

| Recorder | Idle Tray RAM | Slim App Footprint | GPU Zero-Copy (`ddagrab`) | Telemetry / Accounts |
| --- | --- | --- | --- | --- |
| **QuickCap** | **~20–30 MB** | **~2 MB** (Slim) | **Yes** (NVENC / AMF / QSV) | **Zero (100% Offline)** |
| OBS Studio | ~180–350 MB | ~130+ MB installed | Yes (Heavy scene graph) | Optional crash/update checks |
| Electron-based Recorders | ~250–600+ MB | ~150–300 MB | Rarely (Chromium overhead) | Often requires login/cloud sync |

> Measure your own system's exact footprint anytime with `pwsh -File scripts/benchmark-footprint.ps1`.

---

## Key Features

- **5 Capture Modes + Instant Replay**:
  - **Full Screen Recording** (`Ctrl+Shift+R`): Primary, active-cursor, or virtual-desktop multi-monitor capture up to 240 FPS.
  - **Region Recording** (`Ctrl+Shift+A`): Snappy dark-dimmed region selector with automatic even-dimension alignment.
  - **Single Window Recording** (`Ctrl+Shift+W`): Pick any visible window cleanly.
  - **Quick GIF** (`Ctrl+Shift+G`): High-efficiency palette-optimized GIF capture with configurable FPS and max width.
  - **Region Screenshot** (`Ctrl+Shift+S`): Instant PNG save plus automatic Windows clipboard copy.
  - **Instant Replay Ring Buffer** (`Ctrl+Shift+B`): Continuously records rolling 2-second segments (`10s` to `300s` / 5 minutes) and muxes the last buffer to MP4 on demand.
- **Automatic Hardware Encoder Detection**:
  - Probes and caches available encoders across **NVIDIA NVENC** (`h264_nvenc`, `hevc_nvenc`, `av1_nvenc`), **AMD AMF** (`h264_amf`, `hevc_amf`, `av1_amf`), **Intel QuickSync** (`h264_qsv`, `hevc_qsv`, `av1_qsv`), and CPU fallback (`libx264`, `libx265`).
  - Automatic capture backend fallback order: `DdaZeroCopy` → `DdaSoftware` → `GdiGrab`.
- **Dual-Track Audio & Mic Noise Gate**:
  - Simultaneous **WASAPI system loopback** and **microphone** capture via NAudio.
  - Independent gain controls (`0%`–`200%`), configurable **Microphone Noise Gate** (`-60` to `-15 dB`), optional **Multi-Track Audio**, and instant mute toggle (`Ctrl+Shift+M`).
- **Live Screen Drawing & Keystroke Overlays**:
  - **Live Annotation Overlay** (`Ctrl+Shift+D`): Draw freehand strokes, arrows, highlights, and shapes directly over your screen during recording with undo support.
  - **Keystroke & Click Overlay** (`Ctrl+Shift+K`): Displays pressed shortcuts and animated mouse-click ripples for tutorials and bug demos.
- **Post-Capture Quick Tools & Gallery**:
  - Frame-accurate **Trim** (lossless stream copy or re-encode), **Compression Presets** (`Discord 8 MB`, `Discord 25 MB`, `Web / WhatsApp 720p`, `High Efficiency`), **MP4-to-GIF** export, and a built-in **Recordings Gallery**.
- **True Portable Mode & Bilingual UI**:
  - Run from a USB drive via `--portable`, `portable.flag`, or colocated `settings.json` / `data\settings.json`.
  - Built-in **English (`en`)** and **Turkish (`tr`)** localization (`auto` OS detection or explicit `--lang`).

---

## Architecture Overview

```mermaid
flowchart LR
    A["WinForms Tray / Global Hotkeys"] --> B["RecordingEngine / InstantReplayService"]
    A --> O["Live Overlays (Annotation & Keystrokes)"]
    B --> C["EncoderDetector (NVENC / AMF / QSV / x264)"]
    B --> D["AudioCaptureService (NAudio WASAPI + Noise Gate)"]
    C --> E["FFmpeg Pipeline (ddagrab / gdigrab -> MP4 / MKV / GIF)"]
    D --> E
    E --> F["Post-Capture Quick Tools & Recordings Gallery"]
```

---

## Default Global Shortcuts

All 10 shortcuts are customizable (or unbound) in **Settings → Hotkeys**.

| Shortcut | Action | Description |
| --- | --- | --- |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>R</kbd> | Full Screen Record | Start or stop full-screen recording |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>A</kbd> | Region Record | Select a custom screen region to record |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>W</kbd> | Window Record | Pick a specific application window to record |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>G</kbd> | Quick GIF | Select a region and capture directly to GIF |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>S</kbd> | Region Screenshot | Capture PNG screenshot and copy to clipboard |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>B</kbd> | Save Instant Replay | Save the rolling replay buffer (`10s`–`5m`) to MP4 |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>P</kbd> | Pause / Resume | Pause or resume the active recording |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>M</kbd> | Mute / Unmute Mic | Toggle microphone mute mid-recording |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>D</kbd> | Live Annotation | Toggle on-screen drawing overlay and toolbar |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>K</kbd> | Keystroke Overlay | Toggle live keycap badges and click ripples |

---

## CLI Flags

QuickCap supports scriptable CLI switches for diagnostics, portable launches, and language overrides:

| Flag | Description |
| --- | --- |
| `--version`, `-v` | Print QuickCap version and exit cleanly (`0`). |
| `--help`, `-h` | Print CLI usage instructions and available flags, then exit (`0`). |
| `--portable` | Force portable mode (`./data/settings.json`), ignoring `%APPDATA%`. |
| `--diagnostics` | Emit structured JSON diagnostics (version, OS, .NET runtime, portable state, language, FFmpeg path/status, detected encoders, working set MB) and exit (`0`). |
| `--lang <en\|tr\|auto>` | Override UI language (`en`, `tr`, or `auto`; also supports `--lang=<val>`). |

Example diagnostics check in PowerShell:

```powershell
.\QuickCap.exe --diagnostics
```

---

## Quick Start

### Option 1: Portable ZIP (Zero Install — Recommended)
Includes the self-contained `.NET 8` Windows runtime, `QuickCap.exe`, `portable.flag`, and `ffmpeg.exe`.
1. Download `QuickCap-<version>-win-x64-portable.zip` from [GitHub Releases](https://github.com/Tarik-ys/QuickCap/releases).
2. Verify the archive checksum against `SHA256SUMS.txt` (see [SECURITY.md](./SECURITY.md)).
3. Extract anywhere and launch `QuickCap.exe`.

### Option 2: Slim ZIP (~2 MB)
Ideal if you already have the **.NET 8 Desktop Runtime (x64)** and **FFmpeg** installed on `PATH` (or placed at `./ffmpeg/ffmpeg.exe`).
1. Download `QuickCap-<version>-win-x64-slim.zip` from [GitHub Releases](https://github.com/Tarik-ys/QuickCap/releases).
2. Extract and run `QuickCap.exe`.

### Option 3: Build from Source

Prerequisites: [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and PowerShell (`pwsh`) on Windows 10/11 x64.

```powershell
git clone https://github.com/Tarik-ys/QuickCap.git
cd QuickCap

# Fetch official Windows x64 ffmpeg.exe into ./ffmpeg/
pwsh -File scripts/download-ffmpeg.ps1

# Build & run xUnit tests
dotnet restore QuickCap.sln
dotnet build QuickCap.sln -c Release --no-restore
dotnet test QuickCap.sln -c Release --no-build --verbosity normal

# Package Portable ZIP & Slim ZIP into ./publish/
pwsh -File scripts/publish-portable.ps1 -Version "2.1.0"
pwsh -File scripts/publish-portable.ps1 -Slim -Version "2.1.0"
```

> Linux/macOS contributors can compile-check the solution using `dotnet build QuickCap.sln -c Release` thanks to `<EnableWindowsTargeting>true</EnableWindowsTargeting>`.

---

## Localization & Contributing

QuickCap natively supports **English (`en`)** and **Turkish (`tr`)**, selectable from **Settings → General → Language** or via `--lang`.

Want to translate QuickCap into your language or contribute a feature?
- Read [CONTRIBUTING.md](./CONTRIBUTING.md) for the step-by-step guide to adding a language to `QuickCap/Services/LocalizationService.cs`.
- Open a [Translation Contribution](https://github.com/Tarik-ys/QuickCap/issues/new?template=translation_contribution.yml) or [Feature Request](https://github.com/Tarik-ys/QuickCap/issues/new?template=feature_request.yml).
- Review our [Security Policy](./SECURITY.md) and [Code of Conduct](./CODE_OF_CONDUCT.md).

---

## License

QuickCap is open-source software licensed under the [MIT License](./LICENSE) — Copyright © 2026 [Tarik-ys](https://github.com/Tarik-ys).
