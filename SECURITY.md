# Security Policy

## Supported Versions

Security fixes are handled on the default branch until the first tagged release. After the first public release, supported versions should be listed here.

## Reporting A Vulnerability

Please do not open a public issue with API keys, passwords, account credentials, private endpoint URLs, screenshots with account details, or complete local configuration files.

Report vulnerabilities privately to the project maintainer. If no private contact is published on the repository yet, open a minimal public issue that says a security report is available, without including sensitive details.

## Sensitive Data

Sub2API Watcher stores local settings in `%AppData%\Sub2ApiWatcher\settings.yaml`. That file can contain a Sub2API admin API key and provider credentials. Treat it as private.

When sharing logs, screenshots, or bug reports, redact:

- `sub2Api.adminApiKey`
- account API keys
- provider passwords
- bearer tokens
- account names when they are private
- private Sub2API base URLs
