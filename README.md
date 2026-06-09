# Sub2API Watcher

Sub2API Watcher is a Windows tray desktop app for monitoring Sub2API usage across configured accounts. It keeps a compact status view in the tray, opens a details window on demand, and refreshes account usage on a configurable interval.

## Status

This project is prepared for an initial source release. Binary releases are expected to be Windows-only for now because the app targets `net8.0-windows` and uses a Windows tray implementation.

## Features

- Monitors active Sub2API accounts from the admin accounts endpoint.
- Shows usage totals for today, this month, and all time.
- Tracks OpenAI OAuth subscription windows from Sub2API usage data.
- Supports API key quota providers for Tu-Zi and Sub2API-compatible credit balance checks.
- Runs from the Windows tray with refresh, settings, theme, and quit actions.

## Screenshot

Add the first public screenshot under `docs/assets/` before publishing the GitHub release. Do not include screenshots that reveal account names, API keys, spending, or private endpoint URLs.

## Requirements

- Windows 10 or later.
- .NET 8 SDK for development from source.
- A Sub2API admin API key for live usage data.

## Install From Release

1. Download the latest Windows zip from the GitHub Releases page.
2. Extract it to a directory you control, such as `%LocalAppData%\Programs\Sub2ApiWatcher`.
3. Run `Sub2ApiWatcher.App.exe`.
4. Open `%AppData%\Sub2ApiWatcher\settings.yaml` and set `sub2Api.adminApiKey`.

No installer is required for the first release.

## Run From Source

```powershell
dotnet restore .\Sub2ApiWatcher.sln
dotnet run --project .\src\Sub2ApiWatcher.App\Sub2ApiWatcher.App.csproj
```

The app starts in the Windows tray. Left-click the tray icon to open details. Right-click it for refresh, config, and quit actions.

## Configuration

The app loads settings from:

```text
%AppData%\Sub2ApiWatcher\settings.yaml
```

If the file is missing, the app creates a default configuration with empty secrets. A complete example is available in [`settings.example.yaml`](settings.example.yaml). Never commit a real `adminApiKey`, account API key, password, or provider credential.

Minimal configuration:

```yaml
themeMode: System
refreshIntervalMinutes: 5
sub2Api:
  baseUrl: https://sub2api.mingji.me/
  adminApiKey: ""
  timezone: Asia/Hong_Kong
  pageSize: 20
  window: five_hour
  apiKeyQuotaUsage:
    accounts: []
```

For the full schema and provider options, see [`docs/configuration.md`](docs/configuration.md).

## Supported Providers

Sub2API Watcher requests active accounts from the Sub2API admin accounts endpoint and follows all pages automatically.

- `openai` `oauth` accounts use Sub2API subscription usage windows. The default window is `five_hour`, with a `seven_day` fallback.
- `openai` `apikey` accounts use Sub2API usage stats. Optional quota progress can be enabled per account through `apiKeyQuotaUsage.accounts`.
- Quota providers currently implemented: `tu-zi` and `sub2api`.

## Development

```powershell
dotnet build .\Sub2ApiWatcher.sln -c Release
dotnet test .\Sub2ApiWatcher.sln -c Release
```

Close any running copy of `Sub2ApiWatcher.App.exe` before building or testing. Windows can lock the app executable while it is running.

Publish a Windows self-contained zip payload with:

```powershell
dotnet publish .\src\Sub2ApiWatcher.App\Sub2ApiWatcher.App.csproj -c Release -r win-x64 --self-contained true
```

See [`docs/development.md`](docs/development.md) for project layout, refresh flow, and provider extension notes.

## Troubleshooting

- `Sub2API admin API key is required`: set `sub2Api.adminApiKey` in `%AppData%\Sub2ApiWatcher\settings.yaml`.
- Build fails because `Sub2ApiWatcher.App.exe` is in use: quit the tray app and rerun the command.
- Timezone errors: use a Windows-supported timezone ID such as `Asia/Hong_Kong` or `UTC`.
- Provider quota errors: confirm the account name in `apiKeyQuotaUsage.accounts` exactly matches the Sub2API account name.

## Security

Do not post API keys, passwords, account credentials, private endpoint URLs, screenshots with usage/account details, or full local settings files in issues. See [`SECURITY.md`](SECURITY.md).

## License

Sub2API Watcher is licensed under GPL-3.0-only. See [`LICENSE`](LICENSE).
