# Changelog

All notable changes to **QuickCap** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.0] - 2026-12-17

### Added
- **Bilingual Localization (`EN` / `TR`)**: Added `LocalizationService` supporting English (`en`), Turkish (`tr`), and automatic OS culture detection (`auto`), with a Settings UI language selector and localized tray menus, hotkey labels, and notices.
- **CLI Flags & JSON Diagnostics**: Added `CliArguments` support for `--version` (`-v`), `--help` (`-h`), `--portable`, `--diagnostics`, and `--lang <en|tr|auto>` (`--lang=<val>`), outputting structured environment, FFmpeg, encoder, and working-set diagnostics JSON.
- **Portable Build & Setup Automation**: Added parameterized PowerShell scripts (`scripts/download-ffmpeg.ps1`, `scripts/publish-portable.ps1`, `scripts/benchmark-footprint.ps1`) supporting both Self-Contained Portable ZIP and Framework-Dependent Slim ZIP (`-Slim`) packages with `SHA256SUMS.txt` manifests.
- **Automated Windows CI, Release & Pages Workflows**: Added `.github/workflows/ci.yml`, `.github/workflows/release.yml`, and `.github/workflows/pages.yml` targeting `windows-latest` builds/tests, tagged release artifacts, and GitHub Pages documentation deployment.
- **Open-Source Governance & Community Assets**: Added MIT `LICENSE`, `README.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, GitHub Issue/PR templates (including translation contributions), SVG brand banner (`assets/quickcap-banner.svg`), and interactive GitHub Pages site (`docs/index.html`).
- **Expanded xUnit Test Suite**: Added comprehensive unit tests for localization fallback, language persistence, CLI flag parsing, and structured diagnostics JSON output.

### Changed
- Updated `QuickCap.csproj` and `QuickCap.Tests.csproj` with `<EnableWindowsTargeting>true</EnableWindowsTargeting>` for cross-platform compilation checks, MIT metadata, and clean `v2.1.0` assembly versioning.
- Updated `AppSettings` and `HotkeyBinding` to support portable overrides, persistent language configuration, and localized `"Unassigned"` / `"Atanmadı"` display formatting.

## [2.0.0] - 2026-12-01

### Added
- **Automatic GPU Hardware Encoder Detection**: Added `EncoderDetector` probing and caching across NVIDIA NVENC (`h264_nvenc`, `hevc_nvenc`, `av1_nvenc`), AMD AMF (`h264_amf`, `hevc_amf`, `av1_amf`), Intel QuickSync (`h264_qsv`, `hevc_qsv`, `av1_qsv`), and CPU fallback (`libx264`, `libx265`).
- **D3D11 Zero-Copy Capture Pipeline**: Added `DdaZeroCopy` (`ddagrab` GPU pipeline), `DdaSoftware` (`hwdownload`), and `GdiGrab` automatic fallback hierarchy.
- **Instant Replay Ring Buffer**: Added continuous circular segment buffering (`10s`–`300s`) with instant MP4 muxing via `Ctrl+Shift+B`.
- **Live Screen Annotation & Keystroke Overlays**: Added transparent live drawing overlay (`Ctrl+Shift+D`) and keystroke/click ripple HUD (`Ctrl+Shift+K`).
- **Dual-Track Audio & Microphone Noise Gate**: Added NAudio WASAPI loopback and microphone capture with independent gain controls, `-60` to `-15 dB` noise gate, and optional multi-track audio output.
- **Post-Capture Quick Tools & Gallery**: Added frame-accurate lossless/re-encoded video trimming, compression presets, MP4-to-GIF conversion, and a built-in recordings gallery.
- **Portable Mode & Single-Binary FFmpeg Resolution**: Added `portable.flag` and `./data` settings resolution alongside automatic `./ffmpeg/ffmpeg.exe` discovery.
