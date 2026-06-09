# Development

## Project Layout

```text
src/
  Sub2ApiWatcher.Core/   Account models, usage models, HTTP usage services, aggregation
  Sub2ApiWatcher.App/    Avalonia app, tray service, windows, view models, refresh cache
tests/
  Sub2ApiWatcher.Core.Tests/
  Sub2ApiWatcher.App.Tests/
```

## Build And Test

```powershell
dotnet restore .\Sub2ApiWatcher.sln
dotnet build .\Sub2ApiWatcher.sln -c Release
dotnet test .\Sub2ApiWatcher.sln -c Release
```

Close the running tray app before building or testing. Windows can lock the app executable while `Sub2ApiWatcher.App.exe` is running.

## Publish

Create a Windows self-contained publish folder:

```powershell
dotnet publish .\src\Sub2ApiWatcher.App\Sub2ApiWatcher.App.csproj -c Release -r win-x64 --self-contained true
```

Zip the publish output for the first release. No installer is required for v1.

## Runtime Flow

- `App` wires dependencies, initializes the Windows tray service, starts `UsageRefreshService`, and keeps the app alive until explicit shutdown.
- `YamlSettingsStore` loads `%AppData%\Sub2ApiWatcher\settings.yaml` and creates a default file when missing.
- `UsageRefreshService` loads settings, fetches global stats and active accounts, publishes loading snapshots, then updates the cache as account usage requests finish.
- `UsageCache` stores snapshots and summaries per selected period for the view models.
- `Sub2ApiUsageService` owns Sub2API HTTP calls and delegates optional API key quota checks to `IApiKeyQuotaUsageQuery` implementations.

## Adding A Quota Provider

1. Add a class implementing `IApiKeyQuotaUsageQuery`.
2. Return a stable `Provider` string for configuration.
3. Read secrets only from `ApiKeyQuotaUsageRequest.ApiKey` or provider `Options`.
4. Avoid putting API keys, passwords, tokens, or raw credential payloads in exception messages.
5. Register the implementation in `App.BuildServices`.
6. Add tests for success mapping, HTTP/API failure behavior, missing options, and secret redaction.
7. Document the provider in `docs/configuration.md`.

## Assets

The app icon and tray icon are stored under `src/Sub2ApiWatcher.App/Assets`. Before a public release, confirm that these assets are original or GPL-compatible and document any attribution requirements in `NOTICE`.
