<div align="center">
  <img src="windows/v0.1/assets/rockmen.svg" width="82" alt="CoopHarbor">
  <h1>CoopHarbor</h1>
  <p>Host a game server for your friends on your own PC.</p>
  <p><a href="https://github.com/Rockmentv1/CoopHarbor/releases">Download</a> · <a href="README.ru.md">Русский</a> · <a href="https://github.com/Rockmentv1/CoopHarbor/issues">Report a bug or suggest a game</a></p>
</div>

CoopHarbor is a free, open-source dedicated game server manager. Create a private multiplayer world, import an existing save, configure settings, and invite your friends without manually setting up each server.

## Games

<table>
  <tr>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/892970/Valheim/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/892970/df65cafab20dae97a243c7cc988e8bf959e4b906/header.jpg?t=1791544831" alt="Valheim" width="360"></a><br><b>Valheim</b><br>Build, explore and survive together.</td>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/2399830/ARK_Survival_Ascended/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/2399830/d934813ca531af0fce69fe36bc972f1c90d1aa19/header.jpg?t=1797457053" alt="ARK: Survival Ascended" width="360"></a><br><b>ARK: Survival Ascended</b><br>Host your tribe and a persistent world.</td>
  </tr>
  <tr>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/251570/7_Days_to_Die/"><img src="https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/251570/header.jpg?t=1797530681" alt="7 Days to Die" width="360"></a><br><b>7 Days to Die</b><br>Create a private survival world.</td>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/108600/Project_Zomboid/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/108600/header.jpg?t=1794338497" alt="Project Zomboid" width="360"></a><br><b>Project Zomboid</b><br>Set up a multiplayer sandbox.</td>
  </tr>
</table>

Four games are supported in the Windows app today. More games are planned; you can [suggest one on GitHub](https://github.com/Rockmentv1/CoopHarbor/issues).

## Download CoopHarbor

Windows 0.1.2 introduces a four-step installer that follows the Windows theme. Linux and macOS packages remain at 0.1.

Choose the package for your operating system and processor in [Releases](https://github.com/Rockmentv1/CoopHarbor/releases).

| System | Package |
| --- | --- |
| Windows x64 | `CoopHarbor-0.1.2-windows-x64.exe` |
| Linux x64 | `CoopHarbor-0.1-linux-x64.tar.gz` |
| Linux ARM64 | `CoopHarbor-0.1-linux-arm64.tar.gz` |
| macOS Intel | `CoopHarbor-0.1-macos-x64.tar.gz` |
| macOS Apple Silicon | `CoopHarbor-0.1-macos-arm64.tar.gz` |

Windows is the dedicated server manager. The Linux and macOS packages are experimental planning tools; they do not install or run game servers yet. Native operation on those systems has not been verified. See [platform notes](docs/PLATFORMS.md).

## How it works

1. **Choose a game.** CoopHarbor prepares the dedicated server files using SteamCMD.
2. **Create or import a world.** Pick a name, settings and a server folder. The simple mode covers the basics; advanced mode exposes additional game options.
3. **Start the server.** The app displays its status, console, address and connection details.
4. **Invite your friends.** Share the address and password. Friends on another network may need additional network setup; the app does not open ports automatically.
5. **Keep your world.** Back up and restore your saves separately from the app. Before importing an important world, keep an independent copy.

Game servers run on your own computer, not on a CoopHarbor cloud service. The app keeps the game-specific configuration and saves separate, so new game integrations can be added without having to redesign the whole app.

## What's included

- A guided setup, basic and advanced settings, a live console and copyable connection details.
- Import and backup tools, mod management where supported by the game.
- Light and dark themes, interactive help, local diagnostic reports and an update checker.
- Ten Windows interface languages: Russian, English, Simplified Chinese, Spanish, Hindi, Arabic, French, Portuguese, Japanese and German. Some advanced descriptions and native logs remain in their original language.

## Help and development

[Report a problem](docs/SUPPORT.md) · [Build from source](windows/README.md) · [Cross-platform project](cross-platform/README.md) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md)

CoopHarbor is developed by Макс Ефримов under the [MIT license](LICENSE). Game names and promotional images belong to their respective owners; the images above link to the official Steam store. The app does not bundle game binaries. The Windows installer is currently unsigned.
