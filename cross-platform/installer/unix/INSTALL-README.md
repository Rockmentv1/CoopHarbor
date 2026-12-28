# Linux and macOS installation

This is a read-only planning interface, not a game host.

1. Choose the archive for your operating system and CPU. Verify its checksum against `SHA256SUMS-Unix.txt`.
2. Install [ASP.NET Core Runtime 10.0](https://dotnet.microsoft.com/download/dotnet/10.0). Both Microsoft.NETCore.App and Microsoft.AspNetCore.App 10.0 are required.
3. Extract the archive, open a terminal in the extracted folder and run:

```sh
./install.sh --check
./install.sh
~/.local/share/coopharbor-preview-0.1-cp/coopharbor-preview serve 5089
```

Open http://127.0.0.1:5089/ in your browser. Ctrl+C stops the preview. Use `--parent /path/to/existing/directory` to choose another installation parent.

To remove the app, stop the preview and run `~/.local/share/coopharbor-preview-0.1-cp/uninstall.sh`. Unknown files are kept; changed bundled files cause removal to stop.

Installation requires no administrator rights. Native execution and game connections have not been tested on Linux or macOS.

## Русский

Выберите архив по ОС и архитектуре процессора. Сверьте SHA-256 и установите ASP.NET Core Runtime 10.0. Распакуйте архив, выполните команды выше от обычного пользователя.

Это версия для планирования, она не запускает игровые серверы. Для удаления остановите интерфейс (Ctrl+C) и выполните `uninstall.sh`. Посторонние файлы сохраняются.

Запуск на Linux/macOS ещё не проверен.