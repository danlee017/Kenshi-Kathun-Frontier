# Kenshi: Kathun Frontier

**[Скачать Frontier Client RC14 для Windows x64 · 19,2 МиБ](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/download/v0.7.0-rc.14/Kenshi-Kathun-Frontier-0.7.0-rc.14-win-x64.zip)**

[Страница выпуска](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.14) · [SHA-256](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/download/v0.7.0-rc.14/Kenshi-Kathun-Frontier-0.7.0-rc.14-win-x64.zip.sha256) · [Установка и помощь](RC14.md) · [Исходники](https://github.com/danlee017/Kenshi-Kathun-Frontier/archive/refs/tags/v0.7.0-rc.14.zip)

**Для RC13 и предыдущих версий скачайте RC14 один раз.** Распакуйте в новую папку. Закройте игры и лаунчер. Из RC13 можно скопировать папку `Viewer05` целиком, пока в новом каталоге нет другой Viewer05. В ней оба профиля с настройками и сохранениями. Для двух редакций потребуется ещё около 32 ГиБ и место под сейвы. Сохраните прежний каталог для возврата. Подробности в [инструкции](RC14.md#переход-с-rc13).

Далее используйте **Обновить клиент** в верхней строке. Лаунчер проверит подписанный список совместимости и предложит обновление программы с указанием размера. При обновлении в пределах RC14 передаётся разница между версиями. Размер зависит от изменений. Игра и профили остаются на месте. Если самопроверка не прошла, загрузчик возвращает предыдущую версию.

**Ошибка на RecruitPrisonersSW.mod** появилась при переходе Project Kathun Reworked на версию 124. Исправление RC13 сохранено. Дождитесь загрузки в Steam.

Неофициальная сборка [Dantos50](https://www.youtube.com/@dantos50). Русский перевод Frontier RU2 включён в оба режима.

| Режим | Что понадобится | Где меняется графика |
| --- | --- | --- |
| **Meitou** · выбран по умолчанию | Установленная Kenshi и три мода. После подготовки локальных файлов запуск возможен без Steam. | В клиенте, **Экран и графика** |
| **Classic** · RC | Лицензия Kenshi в Steam, запущенный Steam и те же три мода. Клиент предложит официальные RE_Kenshi 0.3.5 и KEP 0.18.0-beta3. | В окне запуска Kenshi и самой игре |

## Как начать

1. Установите свою [Kenshi](https://store.steampowered.com/app/233860/Kenshi/) с русской локализацией. Откройте [коллекцию из трёх модов](https://steamcommunity.com/sharedfiles/filedetails/?id=3865838831) в Steam. Выберите «Подписаться на все» и **добавьте к существующим**. Не заменяйте подписки. Можно получить моды по отдельности — [Project Kathun](https://steamcommunity.com/sharedfiles/filedetails/?id=2840444811), [Commando Droid](https://steamcommunity.com/sharedfiles/filedetails/?id=3009349156) и [Project Kathun Reworked](https://steamcommunity.com/sharedfiles/filedetails/?id=3027579385).
2. Для **Classic** оставьте KEP в режиме **Авто**. Клиент получит [авторскую версию 0.18.0-beta3](https://github.com/Lucius64/KenshiExtensionPlugin/releases/tag/v0.18.0-beta3) в отдельном профиле. Workshop 0.17.3 не содержит нужных условий диалогов. Для Meitou KEP не требуется.
3. Распакуйте весь архив `Kenshi-Kathun-Frontier-0.7.0-rc.14-win-x64.zip` в новую папку с коротким путём латиницей, например `D:\Frontier14`. Оставьте 20 ГиБ на каждый режим. Сохраните прежний клиент и его папку отдельно.
4. Запустите **Frontier Client.exe**. При необходимости нажмите **Подготовить .NET**. Выберите папку Kenshi или `data`, нужный режим и нажмите **Установить**. Недостающие пути к модам можно указать вручную. Источники и контрольные суммы указаны в [манифесте](MANIFEST.json).
5. Нажмите **Играть**. Начните новую игру, например «Инженер дроидов». У каждого режима собственные настройки и сохранения. Не переносите в него слоты из других сборок.

**Для Classic** клиент принимает оригинальные Steam EXE 1.0.68 и 1.0.65 при совпадении остальных файлов. На 1.0.68 средство совместимости из [официального архива RE_Kenshi 0.3.5](https://github.com/BFrizzleFoShizzle/RE_Kenshi/releases/tag/v0.3.5) создаёт копию 1.0.65 только внутри профиля. Установщик не правит исходную игру и Workshop. Ставить RE в папку Steam вручную не требуется.

## Что изменилось

- [Обновление RC14.1](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/frontier-updates-v1) показывает версию списка совместимости после проверки. Исходники обеих версий входят в комплект.
- При первой установке через Steam клиент обнаруживает загрузку модов и проверяет 3471 файл. Ручной выбор каталогов и ZIP сохранён. Лаунчер не подписывает вас от имени Steam.
- Classic и Meitou используют RU2 с 16 288 полями, включая 9689 реплик. У каждой редакции свои настройки и сохранения.

Предварительный выпуск. Проверка на одном ПК не гарантирует работу на других конфигурациях. GOG, длительная игра и все варианты диалогов не проверены. Не распространяйте готовый профиль с игрой, модами и сохранениями.

## Авторы и предыдущие версии

Kenshi — Lo-Fi Games. Project Kathun — Kitya. Commando Droid — SolYetti. Project Kathun Reworked — Pico и Shogun_Sorrow. MeitouClient — VlcekM и участники проекта. RE_Kenshi и KenshiLib — BFrizzleFoShizzle и участники проектов. Kenshi Extension Plugin — Lucius. Frontier Client, интеграция и RU2 — Dantos50.

Игра, готовые моды Workshop, полный клиент Meitou и библиотеки RE и KEP в ZIP не входят. Включены исходники, изменения модулей Meitou, модуль FrontierProfile, перевод и уведомления. Dantos50 разрешил публикацию своего вклада в RU2. Отдельное разрешение авторов Project Kathun и Reworked на распространение производных переводов вне Workshop не подтверждено. Права сторонних авторов сохраняются.

[Условия и авторство](NOTICES.md) · [Лицензия на код](LICENSE) · [Как собрать и предложить исправление](CONTRIBUTING.md) · [Сообщить об ошибке](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues)

[RC13](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.13) и [его инструкция](RC13.md) сохранены. [Релиз RC12](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.12) и [его инструкция](RC12.md) остаются доступны. В видеогайде показан [RC9](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.9). Его [инструкция](RC9.md) и [RC10 с отключённым Classic](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.10) остаются доступны. [Инструкция RC10](RC10.md).
