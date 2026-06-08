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
  Sub2ApiWatcher.Core/   Sub2API account models, usage models, HTTP usage service, aggregation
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

## Configuration

The app loads Sub2API connection settings and theme preferences from:

```text
%AppData%\Sub2ApiWatcher\settings.yaml
```

If the file is missing, the app creates a default configuration:

```yaml
themeMode: System
refreshIntervalMinutes: 5
sub2Api:
  baseUrl: https://sub2api.mingji.me/
  adminApiKey: ""
  timezone: Asia/Hong_Kong
  pageSize: 20
  window: five_hour
```

Set `sub2Api.adminApiKey` to a Sub2API admin API key. Accounts are loaded from Sub2API directly.

## Theme

The app defaults to the system theme. You can switch between System, Light, and Dark from the details window header.

### Sub2API Provider

The app requests active accounts from the Sub2API admin accounts endpoint and automatically follows all pages. For `openai` `apikey` accounts, it reads direct billing stats with the batch today-stats endpoint. For `openai` `oauth` accounts, it reads subscription window stats and defaults to the `five_hour` window with a `seven_day` fallback.
