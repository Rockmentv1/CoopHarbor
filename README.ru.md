<div align="center">
  <img src="windows/v0.1/assets/rockmen.svg" width="82" alt="CoopHarbor">
  <h1>CoopHarbor</h1>
  <p>Свой игровой сервер для друзей на собственном компьютере.</p>
  <p><a href="https://github.com/Rockmentv1/CoopHarbor/releases">Скачать</a> · <a href="README.md">English</a> · <a href="https://github.com/Rockmentv1/CoopHarbor/issues">Сообщить об ошибке или предложить игру</a></p>
</div>

CoopHarbor: бесплатный менеджер выделенных игровых серверов с открытым исходным кодом. Создайте приватный мир, перенесите уже существующее сохранение, настройте игру и пригласите друзей. Не нужно вручную настраивать каждый сервер.

## Игры

<table>
  <tr>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/892970/Valheim/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/892970/df65cafab20dae97a243c7cc988e8bf959e4b906/header.jpg?t=1791544831" alt="Valheim" width="360"></a><br><b>Valheim</b><br>Стройте, исследуйте мир и выживайте вместе.</td>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/2399830/ARK_Survival_Ascended/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/2399830/d934813ca531af0fce69fe36bc972f1c90d1aa19/header.jpg?t=1797457053" alt="ARK: Survival Ascended" width="360"></a><br><b>ARK: Survival Ascended</b><br>Свой мир для племени и друзей.</td>
  </tr>
  <tr>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/251570/7_Days_to_Die/"><img src="https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/251570/header.jpg?t=1797530681" alt="7 Days to Die" width="360"></a><br><b>7 Days to Die</b><br>Персональный сервер выживания.</td>
    <td width="50%" align="center"><a href="https://store.steampowered.com/app/108600/Project_Zomboid/"><img src="https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/108600/header.jpg?t=1794338497" alt="Project Zomboid" width="360"></a><br><b>Project Zomboid</b><br>Многопользовательская песочница.</td>
  </tr>
</table>

Сейчас в Windows-версии доступны четыре игры. В дальнейшем список будет расширяться. Предложить следующую игру можно в [Issues на GitHub](https://github.com/Rockmentv1/CoopHarbor/issues).

## Скачать CoopHarbor 0.1

Выберите файл для своей операционной системы и процессора в разделе [Releases](https://github.com/Rockmentv1/CoopHarbor/releases).

| Система | Файл |
| --- | --- |
| Windows x64 | `CoopHarbor-0.1-windows-x64.exe` |
| Linux x64 | `CoopHarbor-0.1-linux-x64.tar.gz` |
| Linux ARM64 | `CoopHarbor-0.1-linux-arm64.tar.gz` |
| macOS Intel | `CoopHarbor-0.1-macos-x64.tar.gz` |
| macOS Apple Silicon | `CoopHarbor-0.1-macos-arm64.tar.gz` |

Windows: менеджер выделенных серверов. Пакеты Linux и macOS пока предназначены для экспериментального планирования: они не устанавливают и не запускают игровые серверы самостоятельно. Нативный запуск на этих системах не проверен. Подробнее в [описании платформ](docs/PLATFORMS.md).

## Как это работает

1. **Выберите игру.** CoopHarbor подготовит файлы выделенного сервера через SteamCMD.
2. **Создайте или импортируйте мир.** Укажите название, настройки и папку. Для обычной игры достаточно простого режима, а для более тонкой настройки есть расширенный.
3. **Запустите сервер.** Приложение покажет его состояние, консоль и данные подключения.
4. **Пригласите друзей.** Передайте адрес и пароль. Для подключения из другой сети может понадобиться дополнительная настройка сети; порты автоматически не открываются.
5. **Сохраните прогресс.** Создавайте резервные копии миров отдельно от программы. Перед импортом важного сохранения сделайте дополнительную копию.

Сервер работает на вашем компьютере, а не в облаке CoopHarbor. Настройки и данные каждой игры хранятся отдельно. Такой подход позволяет добавлять новые игры, не переделывая всё приложение.

## Возможности

- Пошаговое создание сервера, простые и расширенные настройки, консоль, копирование адреса и пароля.
- Импорт миров, резервные копии и управление модами там, где это поддерживает сама игра.
- Светлая и тёмная темы, интерактивная помощь, локальная диагностика и проверка обновлений.
- Десять языков интерфейса Windows: русский, английский, упрощённый китайский, испанский, хинди, арабский, французский, португальский, японский и немецкий. Часть расширенных настроек и игровые журналы остаются на исходном языке.

## Обратная связь

[Как сообщить об ошибке](docs/SUPPORT.md) · [Сборка из исходников](windows/README.md) · [Кроссплатформенная версия](cross-platform/README.md) · [Участие в проекте](CONTRIBUTING.md)

Автор: Макс Ефримов. Исходный код открыт под лицензией [MIT](LICENSE). Названия игр и промоматериалы принадлежат правообладателям; изображения выше ведут на официальные страницы Steam. Игровые файлы в установщик не входят. Установщик Windows пока без цифровой подписи.
