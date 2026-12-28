# Platform support

Compilation of the manager is not proof that the dedicated game server runs on that platform.

| Game | Windows x64 native | Linux x64 native depot | Linux ARM64 | macOS |
|---|---|---|---|---|
| Valheim (896660) | Yes | Yes | Not confirmed | Mac depot exists; validate Intel/Apple Silicon before local hosting |
| ARK: Survival Ascended (2430930) | Yes | No native server depot identified | Not confirmed | No native server depot identified |
| 7 Days to Die (294420) | Yes | Yes | Not confirmed | No native dedicated-server depot identified |
| Project Zomboid (380870) | Yes | Yes | Not confirmed | Mac depot exists; CPU and current B42 operation require testing |

Linux/ARM/macOS CoopHarbor packages are **preview planning/controller builds only**, not functioning game server managers at release preparation. The Windows manager has previously completed separate real game join tests, but each build and game mode needs its own acceptance test. 7DTD EOS/EAC normal operation is not equivalent to the isolated Steam-only diagnostic.

Wine/Proton/Box64/Rosetta are not guaranteed solutions. Test fresh installation, successful native server readiness, real client join, save/restore, mods and updates on each platform before marking support complete.

References: [Valheim server guide](https://www.valheimgame.com/support/a-guide-to-dedicated-servers/), [7DTD server requirements](https://support.7daystodie.com/hc/en-us/articles/48451066199188-System-Requirements-for-Dedicated-Server), [Project Zomboid developer news](https://projectzomboid.com/blog/news/), [Steam depot data (Valheim)](https://steamdb.info/app/896660/depots/), [ASA](https://steamdb.info/app/2430930/depots/), [7DTD](https://steamdb.info/app/294420/depots/), [PZ](https://steamdb.info/app/380870/depots/).

## Future CoopHarbor OS

Recommended: a minimal Debian/Ubuntu Server-based VM/appliance with an independent service, per-game data volumes, resource limits, backups and a local/SSH-tunneled web panel. Do not install game containers on the Proxmox hypervisor itself. No OS image is shipped in this release.
