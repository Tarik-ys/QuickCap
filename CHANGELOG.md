# Changelog

All notable changes to **QuickCap** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.4.0] - 2026-12-31

### Performance & Optimizations
- **`FrozenDictionary` Localization (`LocalizationService`)**: Converted `en`, `tr`, and `de` lookup dictionaries to `FrozenDictionary<string, string>` (`System.Collections.Frozen`) for faster O(1) lookups and lower memory overhead with 100% key and placeholder parity.
- **`[GeneratedRegex]` Source Generators**: Replaced `new Regex(..., RegexOptions.Compiled)` fields in `MediaToolsService`, `InstantReplayService`, and `FilenameTemplateService` with compile-time `[GeneratedRegex]` partial methods to reduce startup JIT/IL overhead and speed up matching.
- **Zero-Alloc / Low-Alloc Hot Paths**:
  - `FilenameTemplateService`: Switched invalid character checks to SIMD-accelerated `SearchValues<char>`, fast-path skipping `StringBuilder` allocations on clean inputs, and avoided unnecessary substring copies.
  - `RecordingProfileService`: Replaced repeated `Path.GetInvalidFileNameChars()` and LINQ `.Where(...).ToArray()` allocations with static `SearchValues<char>` and stack-allocated `Span<char>` key normalization.
  - `StorageMaintenanceService`: Removed LINQ `.Sum()`, `.OrderBy().ThenBy()`, and `.ToLowerInvariant()` allocations in favor of direct loops, in-place `List.Sort`, and ordinal case-insensitive extension checks.
  - `EncoderDetector`: Replaced closure-based `FirstOrDefault` in `GetDisplayName` with a zero-alloc `foreach` loop.
  - `AudioCaptureService`: Switched `ReadSample` and `WriteS16` hot paths to inlined `BinaryPrimitives` little-endian reads/writes.
- **Lazy Tray Icons (`QuickCapApplicationContext`)**: Create only `TrayIconStatus.Ready` eagerly at startup and lazily allocate non-initial GDI status icons on first transition via `GetOrCreateStatusIcon`, disposing all created icons cleanly in `Dispose(bool)`.
- **Tests**: Added `PerformanceOptimizationTests` covering `FrozenDictionary`, `[GeneratedRegex]`, `StereoFloatRingBuffer`, lazy tray icon caching, and `SearchValues`/`Span<char>` behavior.

### Changed
- Version bumped to `2.4.0` across `QuickCap.csproj`, `AssemblyInfo.cs`, CLI fallback, docs, banner, and packaging manifests.

## [2.3.0] - 2026-12-31

### Added
- **Recording Profiles (`RecordingProfile`, `RecordingProfileService`)**: four built-in presets (`Gameplay`, `Tutorial`, `BugReport`, `CleanScreen`) covering FPS, quality, encoder speed preset, system audio, microphone, cursor capture, HUD visibility, auto-stop and filename template. Custom profiles persist in `AppSettings.CustomProfiles` (max 20) with strict validation (name/template sanitization, clamped values, built-in name protection) and size-limited JSON export/import helpers.
- **Profile switching UI/CLI**: tray **Recording profile** submenu, Settings selector card, `--profile <name>` and `--list-profiles` CLI flags; `--diagnostics` now reports `activeProfile`, `autoStopSeconds` and `availableProfiles`.
- **Timed Auto-Stop (`RecordingTimerService`)**: `AppSettings.AutoStopSeconds` (`0` = unlimited, positive values clamped to `10..86400`), `--duration <sec>` session override, `RecordingEngine.Remaining` / `IsAutoStopDue`, clean stop through the normal finalization path and a remaining-time readout in `RecordingHudForm`.
- **WebM export preset (`CompressionPreset.WebmVp9`)**: `libvpx-vp9` + `libopus` (or `-an` for silent sources), even-dimension-safe scaling, invariant-culture argument building, and a new Post-Capture preset writing `.webm` files.
- **i18n**: 17 new keys with strict `en` / `tr` / `de` key and `{0}` placeholder parity.
- **Tests**: new `ProfilesAndTimerTests` and `RealFfmpegExportTests` (real FFmpeg WebM + MP3 export under `tr-TR`).

### Changed
- Version bumped to `2.3.0` across `QuickCap.csproj`, `AssemblyInfo.cs`, docs, banner and packaging manifests.
- `SupportedLanguages_And_Translations_WorkForAllCoreKeys` now pins `en-US` UI culture so it no longer fails on non-English machines.
## [2.2.0] - 2026-12-17

### Added
- **3-Language Global i18n (`EN` / `TR` / `DE`) & 100% Localized UI**: Added full German (`de` — Deutsch) localization alongside English (`en`) and Turkish (`tr`) in `LocalizationService`, including automatic German OS culture detection (`de*` → `de`) and full `LocalizationService.T(...)` coverage across every WinForms dialog and overlay (`PostCaptureForm`, `RecordingsGalleryForm`, `RecordingHudForm`, `WindowPickerForm`, `AnnotationOverlayForm`, `SettingsForm`, and system tray menus).
- **Configurable Filename Templates (`FilenameTemplateService`)**: Added customizable capture naming templates (`QuickCap_{date}_{time}_{mode}` default) supporting `{date}`, `{time}`, `{datetime}`, `{mode}`, `{app}`, `{fps}`, and `{encoder}` tokens, strict segment sanitization (`SanitizeSegment`) blocking path traversal and Windows reserved names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`), and collision-safe path generation (`BuildUniquePath`).
- **Storage Quota & Auto-Pruning (`StorageMaintenanceService`)**: Added live media directory statistics (`ComputeStats` across `.mp4`, `.mkv`, `.webm`, `.gif`, and `.png`) displayed inside `RecordingsGalleryForm`, plus optional `MaxStorageMb` quota enforcement and `AutoCleanupOldRecordings` oldest-first pruning (`PruneOldRecordings`) while excluding active or newly saved captures.
- **Opt-In Zero-Telemetry Update Checker (`UpdateCheckService`)**: Added a user-initiated **Check for Updates...** system tray action that issues an explicit, on-demand HTTPS `GET` request to the public GitHub Releases API (`https://api.github.com/repos/Tarik-ys/QuickCap/releases/latest`) only when clicked, with zero background polling, tracking headers, or analytics.
- **Discord 10 MB Compression Preset & Extract Audio (MP3)**: Added `CompressionPreset.Discord10MB` (~9.5 MB payload target) and one-click **Extract Audio (MP3)** (`MediaToolsService.BuildExtractAudioArgs` / `ExtractAudioAsync` supporting `libmp3lame` MP3 and AAC) directly in `PostCaptureForm`.
- **Scoop & WinGet Package Manifests**: Added `packaging/scoop/quickcap.json` (portable manifest with `persist: "data"`, `checkver`, and `autoupdate`) and `packaging/winget/Tarik-ys.QuickCap.yaml` (`ManifestVersion: 1.6.0` portable ZIP singleton manifest registering the `quickcap` command alias).
- **Interactive GitHub Pages Power Tools (`docs/index.html` & `assets/quickcap-banner.svg`)**: Upgraded the website with a 3-language live switcher (`EN` / `TR` / `DE`), an interactive **Filename Template Builder**, a **Bitrate & Storage Estimator** with Discord fit indicator, Scoop/WinGet install tabs, and a refreshed `v2.2` SVG banner.
- **Power Tools & i18n Parity xUnit Coverage**: Added `QuickCap.Tests/PowerToolsTests.cs` and strict 3-language key and format-argument (`{0}`, `{1}`) parity assertions across `en`, `tr`, and `de` in `QuickCap.Tests/LocalizationAndCliTests.cs`.

### Changed
- Updated `AppSettings` and `SettingsForm` with `FilenameTemplate`, `MaxStorageMb` (clamped `100`–`1,048,576` MB when positive, `0` = unlimited), `AutoCleanupOldRecordings`, and German (`Deutsch`) language selection.
- Updated `CliArguments` (`--lang <en|tr|de|auto>`), `BuildDiagnosticsReport` (exposing `filenameTemplate`, `maxStorageMb`, and `autoCleanupOldRecordings`), `QuickCap.csproj`, and `Properties/AssemblyInfo.cs` to `2.2.0`.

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
