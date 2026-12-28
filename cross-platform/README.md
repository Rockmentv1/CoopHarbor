# CoopHarbor for Linux, macOS and Windows

An early, read-only preview of the cross-platform interface. Linux x64 can prepare a server installation plan; ARM64 and macOS can use the planning interface. The preview does not install or launch games.

**Requirements:** ASP.NET Core Runtime 10.0 for your OS and architecture. The packages use managed .NET assemblies rather than a native launcher. No SDK or administrator rights are needed.

Download the matching Linux or macOS archive from Releases and verify it against SHA256SUMS. The Windows preview can be built from source; the Windows release installer is the separate desktop game-server manager. Extract the archive and open a terminal in the extracted directory:

```sh
dotnet CoopHarbor.CrossPlatform.dll diagnose
dotnet CoopHarbor.CrossPlatform.dll self-test
dotnet CoopHarbor.CrossPlatform.dll serve 5089
```

Open [localhost:5089](http://127.0.0.1:5089/) to view the interface. Ctrl+C stops it.

To prepare a Valheim server plan for Linux x64:

```sh
dotnet CoopHarbor.CrossPlatform.dll plan valheim Friends /srv/coopharbor linux-x64 2456
```

You can view a separately running preview over an existing SSH connection:

```sh
ssh -N -L 5089:127.0.0.1:5089 user@YOUR_SERVER
```

The service listens only on loopback. It does not expose a public server or set up SSH. Diagnostics stay local. The update check only reads release information from GitHub.

Native Linux and macOS execution, game hosting and client connections are not verified. Windows version 0.1 is the dedicated-server manager; the cross-platform preview is a separate package.

[Runtime download](https://dotnet.microsoft.com/download/dotnet/10.0) · [MIT license](LICENSE)
## Русский

Это ранняя кроссплатформенная версия для просмотра и подготовки плана запуска сервера. Linux x64 поддерживает планы для Valheim, 7 Days to Die и Project Zomboid; macOS и ARM64 пока работают только как интерфейс планирования. Установка и запуск игр недоступны.

Установите ASP.NET Core Runtime 10.0 для своей ОС и архитектуры. Распакуйте подходящий архив, выполните команды выше. Веб-интерфейс откроется по адресу http://127.0.0.1:5089/. Для остановки нажмите Ctrl+C.

На Linux и macOS запуск ещё не проверен. Диагностика хранится локально; обновления автоматически не устанавливаются.