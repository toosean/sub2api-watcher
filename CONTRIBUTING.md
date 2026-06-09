# Contributing

Thanks for helping improve Sub2API Watcher.

## Development Setup

Use Windows with the .NET 8 SDK installed.

```powershell
dotnet restore .\Sub2ApiWatcher.sln
dotnet build .\Sub2ApiWatcher.sln -c Release
dotnet test .\Sub2ApiWatcher.sln -c Release
```

Close any running copy of the tray app before building or testing, because Windows can lock `Sub2ApiWatcher.App.exe`.

## Branches And Pull Requests

- Create a focused branch for each change.
- Keep unrelated formatting and refactors out of feature or bug-fix PRs.
- Add or update tests when behavior changes.
- Update README or docs when user-visible behavior, configuration, or provider support changes.
- Do not commit real `settings.yaml`, API keys, passwords, account credentials, screenshots with private data, or local build artifacts.

## PR Checklist

- The change builds with `dotnet build .\Sub2ApiWatcher.sln -c Release`.
- Tests pass with `dotnet test .\Sub2ApiWatcher.sln -c Release`.
- New configuration fields are documented in `docs/configuration.md`.
- New quota providers are documented in `docs/development.md`.
- No secrets or private account data are included.
