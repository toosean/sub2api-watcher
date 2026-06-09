# Configuration

Sub2API Watcher reads settings from:

```text
%AppData%\Sub2ApiWatcher\settings.yaml
```

If the file does not exist, the app creates it with empty secrets. Use [`../settings.example.yaml`](../settings.example.yaml) as a safe template.

Never commit real API keys, passwords, bearer tokens, account credentials, or private endpoint URLs.

## Schema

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

## Root Settings

- `themeMode`: `System`, `Light`, or `Dark`.
- `refreshIntervalMinutes`: refresh interval in minutes. Values below `1` are treated as `1`.

## Sub2API Settings

- `baseUrl`: absolute URL for the Sub2API server.
- `adminApiKey`: Sub2API admin API key. Required for live refreshes.
- `timezone`: Windows timezone ID used for date-range queries. Defaults to `Asia/Hong_Kong`.
- `pageSize`: page size for admin account discovery. Must be greater than `0`.
- `window`: preferred subscription usage window for OAuth accounts. Supported values are `five_hour` and `seven_day`; `five_hour` falls back to `seven_day` when needed.

## API Key Quota Usage

`apiKeyQuotaUsage.accounts` enables quota progress for specific `apikey` accounts. `accountName` must match the Sub2API account name exactly after trimming whitespace.

```yaml
sub2Api:
  apiKeyQuotaUsage:
    accounts:
      - accountName: Example Tu-Zi Account
        provider: tu-zi
        options: {}
      - accountName: Example Sub2API Account
        provider: sub2api
        options:
          baseUrl: https://sub2api.example/
          email: ""
          password: ""
```

### `tu-zi`

Uses the account API key returned by Sub2API as a bearer token for:

```text
https://api.tu-zi.com/reseller/v1/quota
```

No extra options are required.

### `sub2api`

Logs in to a Sub2API-compatible server to read credit balance.

Required options:

- `baseUrl`: absolute URL for the quota server.
- `email`: login email.
- `password`: login password.

## Secret Handling

The app avoids including known credential values in provider error messages, but local configuration is still sensitive. Keep `%AppData%\Sub2ApiWatcher\settings.yaml` private and redact it before sharing support reports.
