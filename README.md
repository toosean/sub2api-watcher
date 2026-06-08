# Sub2API Watcher

Windows tray desktop app for monitoring Sub2API usage across configured accounts.

## Tech Stack

- C# / .NET 8
- Avalonia 12 desktop UI
- CommunityToolkit.Mvvm
- xUnit tests

## Project Layout

```text
src/
  Sub2ApiWatcher.Core/   account models, usage models, providers, aggregation
  Sub2ApiWatcher.App/    Avalonia windows, tray service, config storage, refresh cache
tests/
  Sub2ApiWatcher.Core.Tests/
  Sub2ApiWatcher.App.Tests/
```

## Run

```powershell
dotnet restore .\Sub2ApiWatcher.sln
dotnet run --project .\src\Sub2ApiWatcher.App\Sub2ApiWatcher.App.csproj
```

The app starts in the Windows tray. Left-click the tray icon to open details. Right-click it for refresh, config, and quit actions.

## Test

```powershell
dotnet test .\Sub2ApiWatcher.sln
```

## Account Config

Accounts are loaded from:

```text
%AppData%\Sub2ApiWatcher\accounts.yaml
```

If the file is missing, the app creates a mock configuration:

```yaml
accounts:
  - id: mock-primary
    name: Mock Primary
    providerId: mock
    apiKey: dev-key-1
    enabled: true
```

The first version intentionally does not manage accounts in the UI. Edit the YAML file and restart the app to change accounts.

## Theme

The app defaults to the system theme. You can switch between System, Light, and Dark from the details window header. The preference is saved to:

```text
%AppData%\Sub2ApiWatcher\settings.yaml
```

## Provider Integration

Usage providers implement `IUsageProvider` in `Sub2ApiWatcher.Core.Providers`. A provider returns a `UsageSnapshot` containing cost, tokens, requests, optional progress data, status, and refresh time. Register new providers in `App.axaml.cs` alongside `MockUsageProvider`.

### Sub2API Provider

Sub2API accounts use the admin API key and match remote accounts by exact `name`:

```yaml
accounts:
  - id: sub2api-plus
    name: OpenAI Plus
    providerId: sub2api
    apiKey: <admin-api-key>
    enabled: true
    options:
      baseUrl: https://sub2api.mingji.me
      accountName: Lethanhcon.gquoc01@gmail.com
      timezone: Asia/Hong_Kong
      usageMode: auto
      window: five_hour
```

For `openai` `apikey` accounts, the provider reads direct billing stats. For `openai` `oauth` accounts, it reads subscription window stats and defaults to the `five_hour` window.
