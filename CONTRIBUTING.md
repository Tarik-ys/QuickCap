# Contributing to QuickCap

Thank you for your interest in contributing to **QuickCap**! Whether you are fixing a bug, adding GPU/audio capabilities, improving documentation, or translating the UI, your help is welcome.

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
   This fetches the official Gyan.dev `ffmpeg-release-essentials.zip` archive, verifies its upstream `.sha256` digest when available, and extracts `ffmpeg.exe` to `./ffmpeg/ffmpeg.exe` (ignored by Git).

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
   > **Note on Locale / Culture Tests**: QuickCap tests cover both `en-US` and `tr-TR` cultures. If you write tests calling `LocalizationService.SetLanguage(...)` or changing `CultureInfo.CurrentCulture`, always restore `"auto"` and the original culture inside a `finally` block.

5. **Build Portable or Slim Packages (Windows)**:
   ```powershell
   # Self-Contained Portable ZIP (includes .NET runtime + ffmpeg.exe)
   pwsh -File scripts/publish-portable.ps1 -Version "2.1.0"

   # Framework-Dependent Slim ZIP (~2 MB, excludes .NET runtime and ffmpeg.exe)
   pwsh -File scripts/publish-portable.ps1 -Slim -Version "2.1.0"

   # Measure idle RAM & published footprint
   pwsh -File scripts/benchmark-footprint.ps1
   ```

---

## Project Structure

- `QuickCap/Models/` — Settings (`AppSettings`), hotkey bindings, codec/quality/capture enums
- `QuickCap/Native/` — Win32 P/Invoke definitions (`Win32.cs`)
- `QuickCap/Services/` — `RecordingEngine`, `InstantReplayService`, `EncoderDetector`, `AudioCaptureService`, `MediaToolsService`, `LocalizationService`, `CliArguments`, `FfmpegLocator`
- `QuickCap/UI/` — Dark-themed WinForms controls, tray icon factory, HUD, settings, gallery, post-capture tools, and transparent overlays
- `QuickCap.Tests/` — xUnit test suite covering settings, encoders, media tools, hotkeys, Instant Replay, Win32 helpers, localization, and CLI diagnostics
- `scripts/` — Clean parameterized PowerShell scripts for FFmpeg setup, portable packaging, and footprint benchmarking
- `docs/` — Self-contained GitHub Pages website

---

## Adding a New UI Language

QuickCap uses a zero-dependency localization engine in `QuickCap/Services/LocalizationService.cs` with complete dictionaries (`EnglishStrings`, `TurkishStrings`) and automatic fallback to English.

1. **Inspect existing keys**: Review `EnglishStrings` and `TurkishStrings` inside `QuickCap/Services/LocalizationService.cs`.
2. **Add your language code**:
   - Register the ISO 639-1 code (for example `"de"`, `"es"`, or `"ja"`) in `SupportedLanguages`, `NormalizeLanguage(...)`, and `ResolveLanguage(...)`.
   - Map `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` when `ConfiguredLanguage` is `"auto"`.
3. **Translate all keys**:
   - Add a matching `IReadOnlyDictionary<string, string>` table covering every key in `EnglishStrings`.
   - Keep format placeholders (`{0}`, `{1}`, etc.) intact and verify concise wording so labels fit cleanly inside the WinForms tray menu and `SettingsForm`.
4. **Update Settings UI**:
   - Expose the new language display name and code mapping inside the Interface Language selector in `QuickCap/UI/SettingsForm.cs`.
5. **Add unit test coverage**:
   - Update `QuickCap.Tests/LocalizationAndCliTests.cs` to verify key parity, placeholder parity, and fallback behavior for your language.
6. **Submit a Translation issue or PR**:
   - You can also open a [Translation Contribution issue](https://github.com/Tarik-ys/QuickCap/issues/new?template=translation_contribution.yml) to coordinate before writing code.

---

## Pull Request Guidelines

- Follow `.editorconfig` formatting conventions (UTF-8, consistent C# indentation).
- Keep all code, identifiers, comments, and documentation in clean English.
- **Never commit binaries or local runtime artifacts**: `*.exe`, `*.dll`, `*.pdb`, `*.zip`, `bin/`, `obj/`, `publish/`, `publish-smoke/`, `ffmpeg/`, `data/`, or `TestResults/`.
- **Never introduce personal file paths, secrets, unfinished code stubs, or placeholder values**.
- Ensure `dotnet build QuickCap.sln -c Release` and `dotnet test QuickCap.sln -c Release` pass with zero errors before opening a pull request.
