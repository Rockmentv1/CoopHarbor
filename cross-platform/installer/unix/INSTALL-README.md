# CoopHarbor CrossPlatform 0.1.2 — installation preview

These archives install an experimental, framework-dependent **read-only planner/controller**, not a working Linux/macOS game-server host. Linux x64 can produce dry plans; ARM64 and macOS are controller-only. ARK: Survival Ascended Linux remains blocked. No games, SteamCMD, firewall changes, services, ports, drivers or dependencies are installed automatically.

1. Download the matching OS/CPU archive and verify SHA256SUMS-Unix.txt against a trusted release.
2. Install the matching ASP.NET Core Runtime 10.0 from https://dotnet.microsoft.com/download/dotnet/10.0. Both Microsoft.NETCore.App and Microsoft.AspNetCore.App 10.0 are required.
3. Extract the archive and run `./install.sh --check` from its extracted folder.
4. Run `./install.sh` as your regular user (without sudo). Default: `~/.local/share/coopharbor-preview-0.1.2-cp`; optionally use `./install.sh --parent /path/to/existing/directory`. The destination must be new.
5. Run `~/.local/share/coopharbor-preview-0.1.2-cp/coopharbor-preview diagnose` or `self-test`. For local browser preview, run `.../coopharbor-preview serve 5089`, then open `http://127.0.0.1:5089`; Ctrl+C stops it. `diagnostics` is local; `check-update` is an explicit GitHub check, not automatic installation.
6. Uninstall with `.../uninstall.sh`. Unknown data is preserved; changed bundled files cause refusal instead of deletion. Stop the optional local preview manually before uninstalling.

Linux x64/ARM64/macOS Intel/Apple Silicon archives are separate. Native execution and game join have NOT been tested on those platforms; the packaging scripts were tested under a Windows POSIX-shell fixture with mocked platform/runtime checks. Do not equate packaging success with native server support.
