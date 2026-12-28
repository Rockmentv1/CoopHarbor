# Platform support

CoopHarbor 0.1 manages servers on Windows x64. The Linux and macOS packages are experimental planning tools; they do not install or run game servers yet. A matching build of CoopHarbor does not make a game's dedicated server compatible with that platform.

| Game | Windows x64 | Linux x64 | Linux ARM64 | macOS |
| --- | --- | --- | --- | --- |
| Valheim | Native | Native | Unconfirmed | Server depot exists; needs testing |
| ARK: Survival Ascended | Native | No native server found | Unconfirmed | No native server found |
| 7 Days to Die | Native | Native | Unconfirmed | No native server found |
| Project Zomboid | Native | Native | Unconfirmed | Server depot exists; Build 42 and CPU compatibility need testing |

The table describes game server availability, not tested CoopHarbor support. Native Linux/macOS execution of this release is not verified. Compatibility layers such as Wine, Proton, Box64 and Rosetta require separate testing.

On Windows, previous development builds have passed real join tests for individual games. The final 0.1 installer, all game modes and real join/save flows still need acceptance testing. The 7 Days to Die Steam-only diagnostic does not establish that the normal EOS/EAC mode works.

Game server references: [Valheim](https://www.valheimgame.com/support/a-guide-to-dedicated-servers/), [7 Days to Die](https://support.7daystodie.com/hc/en-us/articles/48451066199188-System-Requirements-for-Dedicated-Server), [Project Zomboid](https://projectzomboid.com/blog/news/), [Steam depot data for ASA](https://steamdb.info/app/2430930/depots/).
