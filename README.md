# CoopHarbor

**Your server. Just play together.**

CoopHarbor is an open-source manager for dedicated game servers hosted by friends. Create a private session, manage settings, start and stop servers, and protect worlds with backups.

## Downloads and platform support

Use GitHub Releases. This repository is being prepared for its first release; no public binaries have been published yet.

| Platform | Package | Readiness |
|---|---|---|
| Windows x64 | CoopHarbor Setup | Desktop server manager; final candidate requires release acceptance |
| Linux x64 | CrossPlatform preview (ASP.NET Core Runtime 10.0) | Local web panel and dry-run launch planning; no real server execution yet |
| Linux ARM64 | CrossPlatform preview | Controller / planning only; native server compatibility not established |
| macOS Intel / Apple Silicon | CrossPlatform preview | Controller / planning only; native game server support varies |

CoopHarbor targets Valheim, ARK: Survival Ascended (not Survival Evolved), 7 Days to Die and Project Zomboid. Native game binaries, platform authentication, mods and server runtime requirements differ. See [platform limitations](docs/PLATFORMS.md).

## Privacy and safety

The manager keeps game worlds separate from application files. Diagnostics are collected locally and can be reviewed and exported. Do not post passwords, private IPs, Steam credentials, player names or private saves in Issues. Updates must use the official repository and integrity verification; do not install an unverifiable package.

See [security policy](SECURITY.md), [support instructions](docs/SUPPORT.md) and [contributing](CONTRIBUTING.md).

## License

MIT — Copyright © 2026 Макс Ефримов. Game names and trademarks belong to their respective owners; this is an independent project. No game executables, commercial assets, player data or Steam credentials are distributed here.
