# Contributing to QuickCap

Thank you for your interest in contributing to **QuickCap**! Whether you are fixing a bug, improving GPU/audio capture, refining package manifests, updating documentation, or translating the UI, your help is welcome.

Please read our [Code of Conduct](./CODE_OF_CONDUCT.md) before participating.

---

## Development Prerequisites

### Windows (Full Build, Test & Runtime)
- **OS**: Windows 10 (22H2) or Windows 11 (x64)
- **SDK**: [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`8.0.x`)
- **PowerShell**: PowerShell 7+ (`pwsh`) or Windows PowerShell 5.1
- **FFmpeg**: Automatically fetched into `./ffmpeg/ffmpeg.exe` via `scripts/download-ffmpeg.ps1`

### Linux / macOS (Cross-Platform Compilation Checks)
`QuickCap.csproj` and `QuickCap.Tests.csproj` enable `<EnableWindowsTargeting>true</EnableWindowsTargeting>`, allowing contributors on Linux and macOS to verify C# compilation (`dotnet build QuickCap.sln -c Release`) without a Windows machine. Executing the WinForms test suite (`dotnet test`) and running `QuickCap.exe` requires Windows (`Microsoft.WindowsDesktop.App`).

---

## Getting Started

1. **Fork & clone** the repository:
   ```bash
   git clone https://github.com/Tarik-ys/QuickCap.git
   cd QuickCap
   ```

2. **Download FFmpeg (Windows)**:
   ```powershell
   pwsh -File scripts/download-ffmpeg.ps1
   ```
   This fetches the official Windows x64 FFmpeg essentials archive (trying Gyan.dev first, with automatic fallback to the official `GyanD/codexffmpeg` and `BtbN/FFmpeg-Builds` GitHub mirrors), verifies the upstream SHA-256 checksum, and extracts `ffmpeg.exe` into `./ffmpeg/ffmpeg.exe` (ignored by Git).

3. **Restore and build**:
   ```bash
   dotnet restore QuickCap.sln
   dotnet build QuickCap.sln -c Release --no-restore
   ```

4. **Run xUnit tests (Windows)**:
   ```powershell
   # Standard test run (skips FFmpeg integration tests if ffmpeg.exe is not present)
   dotnet test QuickCap.sln -c Release --no-build --verbosity normal

   # Enforce FFmpeg integration tests (matches CI behavior)
   $env:QUICKCAP_REQUIRE_FFMPEG = "1"
   dotnet test QuickCap.sln -c Release --no-build --verbosity normal
   ```
   > **Note on Locale / Culture Tests**: QuickCap tests cover `en-US`, `tr-TR`, and `de-DE` cultures. If you write tests calling `LocalizationService.SetLanguage(...)` or changing `CultureInfo.CurrentUICulture`, always restore `"auto"` and the original culture inside a `finally` block or `IDisposable.Dispose()`.

5. **Build Portable or Slim Packages (Windows)**:
   ```powershell
   # Self-Contained Portable ZIP (includes .NET runtime + portable.flag + ffmpeg.exe)
   pwsh -File scripts/publish-portable.ps1 -Version "2.2.0"

   # Framework-Dependent Slim ZIP (~2 MB, excludes .NET runtime and ffmpeg.exe)
   pwsh -File scripts/publish-portable.ps1 -Slim -Version "2.2.0"

   # Measure idle RAM & published footprint
   pwsh -File scripts/benchmark-footprint.ps1
   ```

---

## Project Structure

- `QuickCap/Models/` — Settings (`AppSettings`), `CompressionPreset`, hotkey bindings, codec/quality/capture enums
- `QuickCap/Native/` — Win32 P/Invoke definitions (`Win32.cs`)
- `QuickCap/Services/` — `RecordingEngine`, `InstantReplayService`, `EncoderDetector`, `AudioCaptureService`, `MediaToolsService`, `FilenameTemplateService`, `StorageMaintenanceService`, `UpdateCheckService`, `LocalizationService`, `CliArguments`, `FfmpegLocator`
- `QuickCap/UI/` — Dark-themed WinForms controls, tray icon factory, HUD, settings, gallery, post-capture tools, window picker, and transparent overlays
- `QuickCap.Tests/` — xUnit test suite covering settings, encoders, media tools, hotkeys, Instant Replay, Win32 helpers, power-tool services (`PowerToolsTests.cs`), localization parity, and CLI diagnostics (`LocalizationAndCliTests.cs`)
- `packaging/` — Windows package manager manifests (`packaging/scoop/quickcap.json` and `packaging/winget/Tarik-ys.QuickCap.yaml`)
- `scripts/` — Clean parameterized PowerShell scripts for FFmpeg setup, portable packaging, and footprint benchmarking
- `docs/` — Self-contained GitHub Pages website

---

## Localization & the 3-Language Parity Invariant

QuickCap uses a zero-dependency localization engine in [`QuickCap/Services/LocalizationService.cs`](./QuickCap/Services/LocalizationService.cs) with full dictionaries for **English (`en`)**, **Turkish (`tr`)**, and **German (`de`)**, plus automatic OS UI culture detection (`auto` → `tr*` / `de*` / fallback `en`).

### Strict 3-Language Parity Invariant (`LocalizationServiceTests`)
Every string across `EnglishStrings`, `TurkishStrings`, and `GermanStrings` is governed by a strict automated parity check in [`QuickCap.Tests/LocalizationAndCliTests.cs`](./QuickCap.Tests/LocalizationAndCliTests.cs) (`LocalizationServiceTests` / `LocalizationService.GetDictionaryForLanguage`):

1. **100% Identical Key Sets**: Every key present in `EnglishStrings` MUST exist in `TurkishStrings` and `GermanStrings` (and vice versa) with zero missing or orphaned keys.
2. **Non-Empty Translations**: No dictionary entry may be null, empty, or whitespace-only.
3. **Matching Format Arguments**: Composite format tokens (`{0}`, `{1}`, `{2}`, etc.) MUST match identically across `en`, `tr`, and `de` for every key so runtime `string.Format` calls never fail or drop arguments.
4. **Zero Hardcoded UI Strings**: All WinForms views (`SettingsForm`, `PostCaptureForm`, `RecordingsGalleryForm`, `RecordingHudForm`, `WindowPickerForm`, `AnnotationOverlayForm`) and tray menu items must resolve text through `LocalizationService.T(...)`.

### Adding or Updating a UI Language
1. **Inspect existing dictionaries**: Review `EnglishStrings`, `TurkishStrings`, and `GermanStrings` in `QuickCap/Services/LocalizationService.cs`.
2. **Register the language code**:
   - Add the ISO 639-1 constant and include it in `SupportedLanguages`, `NormalizeLanguage(...)`, `CurrentLanguage` (`auto` OS culture mapping), and `GetDictionaryForLanguage(...)`.
3. **Translate every key with format-token parity**:
   - Provide a complete `IReadOnlyDictionary<string, string>` matching every key in `EnglishStrings`.
   - Keep format tokens (`{0}`, `{1}`) intact and verify concise wording so labels fit cleanly inside the WinForms tray menu and `SettingsForm` without clipping.
4. **Update Settings UI & CLI Help**:
   - Add the language option to the Interface Language selector in `QuickCap/UI/SettingsForm.cs` and update `CliArguments.FormatHelp()` if adding a new `--lang` code.
5. **Verify parity tests**:
   - Extend the parity test coverage in `QuickCap.Tests/LocalizationAndCliTests.cs` (`LocalizationServiceTests`) to include the new language dictionary and verify all assertions pass.
6. **Submit a Translation issue or PR**:
   - Open a [Translation Contribution issue](https://github.com/Tarik-ys/QuickCap/issues/new?template=translation_contribution.yml) to coordinate before writing code.

---

## Zero-Telemetry & Package Manifest Guidelines

- **Strict Opt-In Network Policy (`UpdateCheckService`)**: Contributors must never add analytics SDKs, crash beacons, or automatic background update polling. [`QuickCap/Services/UpdateCheckService.cs`](./QuickCap/Services/UpdateCheckService.cs) is strictly opt-in: it makes zero network requests on startup or in the background and performs a single read-only `GET` to `https://api.github.com/repos/Tarik-ys/QuickCap/releases/latest` (with minimal `User-Agent` and `Accept` headers only) exclusively when the user clicks **Check for Updates...**.
- **Package Manifests (`packaging/`)**:
  - `packaging/scoop/quickcap.json` uses Scoop's portable schema with `persist: "data"`, `checkver`, and `autoupdate` tied to `SHA256SUMS.txt`. Validate edits with `python3 -m json.tool packaging/scoop/quickcap.json`.
  - `packaging/winget/Tarik-ys.QuickCap.yaml` follows WinGet `ManifestVersion: 1.6.0` (`ManifestType: singleton`) for the portable ZIP bundle (`quickcap` command alias). Validate YAML syntax cleanly and populate `InstallerSha256` from `SHA256SUMS.txt` when publishing to `winget-pkgs`.

---

## Pull Request Guidelines

- Follow `.editorconfig` formatting conventions (UTF-8, consistent C# indentation).
- Keep all code, identifiers, comments, and documentation in clean English.
- **Never commit binaries or local runtime artifacts**: `*.exe`, `*.dll`, `*.pdb`, `*.zip`, `bin/`, `obj/`, `publish/`, `publish-smoke/`, `ffmpeg/`, `data/`, or `TestResults/`.
- **Never introduce personal file paths, secrets, unfinished code stubs, or dummy values**.
- Ensure `dotnet build QuickCap.sln -c Release --no-incremental` completes with **0 warnings and 0 errors** and `dotnet test QuickCap.sln -c Release` passes before opening a pull request.
