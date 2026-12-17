## Summary

<!-- Briefly describe what this pull request changes and why. -->

Fixes #

## Type of Change

- [ ] Bug fix (non-breaking change fixing an issue)
- [ ] New feature (non-breaking change adding functionality)
- [ ] Localization / translation update (`LocalizationService.cs`)
- [ ] Documentation / GitHub workflow / website update
- [ ] Refactoring or performance improvement

## Checklist

- [ ] `dotnet build QuickCap.sln -c Release` succeeds with 0 errors
- [ ] `dotnet test QuickCap.sln -c Release` passes all xUnit tests
- [ ] All user-facing UI strings use `LocalizationService.T(...)` with proper English (`en`) and fallback handling (no hardcoded untranslated strings)
- [ ] No compiled binaries, archives, or local runtime files (`*.exe`, `*.dll`, `*.pdb`, `*.zip`, `bin/`, `obj/`, `ffmpeg/`, `data/`) are committed
- [ ] No personal paths, credentials, unfinished stubs, or placeholder values are included
