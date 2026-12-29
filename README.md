# Kenshi: Kathun Frontier

**[Скачать Frontier Client RC13 для Windows x64 · 19,1 МиБ](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/download/v0.7.0-rc.13/Kenshi-Kathun-Frontier-0.7.0-rc.13-win-x64.zip)**

[Страница выпуска](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.13) · [SHA-256](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/download/v0.7.0-rc.13/Kenshi-Kathun-Frontier-0.7.0-rc.13-win-x64.zip.sha256) · [Установка и помощь](RC13.md) · [Исходники](https://github.com/danlee017/Kenshi-Kathun-Frontier/archive/refs/tags/v0.7.0-rc.13.zip)

**Исправлена установка с Project Kathun Reworked 124.** Если прежний клиент остановился на `RecruitPrisonersSW.mod`, дождитесь обновления мода в Steam и скачайте RC13 целиком. Встроенный индекс RC12 рассчитан на версию 121. Замена одного MANIFEST.json не исправит старый лаунчер.

Неофициальная сборка [Dantos50](https://www.youtube.com/@dantos50). Русский перевод Frontier RU2 включён в оба режима.

| Режим | Что понадобится | Где меняется графика |
| --- | --- | --- |
| **Meitou** · выбран по умолчанию | Установленная Kenshi и три мода. После подготовки локальных файлов запуск возможен без Steam. | В клиенте, **Экран и графика** |
| **Classic** · RC | Лицензия Kenshi в Steam, запущенный Steam и те же три мода. Клиент предложит официальные RE_Kenshi 0.3.5 и KEP 0.18.0-beta3. | В окне запуска Kenshi и самой игре |

## Как начать

1. Установите свою [Kenshi](https://store.steampowered.com/app/233860/Kenshi/) с русской локализацией. Подготовьте [Project Kathun](https://steamcommunity.com/sharedfiles/filedetails/?id=2840444811), [Commando Droid](https://steamcommunity.com/sharedfiles/filedetails/?id=3009349156) и [Project Kathun Reworked](https://steamcommunity.com/sharedfiles/filedetails/?id=3027579385).
2. Для **Classic** оставьте KEP в режиме **Авто**. Клиент получит [авторскую версию 0.18.0-beta3](https://github.com/Lucius64/KenshiExtensionPlugin/releases/tag/v0.18.0-beta3) в отдельном профиле. Workshop 0.17.3 не содержит нужных условий диалогов. Для Meitou KEP не требуется.
3. Распакуйте весь архив `Kenshi-Kathun-Frontier-0.7.0-rc.13-win-x64.zip` в новую папку с коротким путём латиницей, например `D:\Frontier13`. Оставьте 20 ГиБ на каждый режим. Сохраните прежний клиент и его папку отдельно.
4. Запустите **Frontier Client.exe**. При необходимости нажмите **Подготовить .NET**. Выберите папку Kenshi или `data`, нужный режим и нажмите **Установить**. Недостающие пути к модам можно указать вручную. Источники и контрольные суммы указаны в [манифесте](MANIFEST.json).
5. Нажмите **Играть**. Начните новую игру, например «Инженер дроидов». У каждого режима собственные настройки и сохранения. Не переносите в него слоты из других сборок.

**Для Classic** клиент принимает оригинальные Steam EXE 1.0.68 и 1.0.65 при совпадении остальных файлов. На 1.0.68 средство совместимости из [официального архива RE_Kenshi 0.3.5](https://github.com/BFrizzleFoShizzle/RE_Kenshi/releases/tag/v0.3.5) создаёт копию 1.0.65 только внутри профиля. Установщик не правит исходную игру и Workshop. Ставить RE в папку Steam вручную не требуется.

## Что проверено

На одном ПК с Windows и Steam 1.0.68 в обоих режимах проверены установка, новая игра «Инженер дроидов», выход, перезапуск и загрузка сохранения. В Classic проверены дополнительные условия и действия KEP, переведённые реплики при встрече с боевым дроидом и покупка, которая осталась в инвентаре после перезапуска. В RU2 теперь 16 288 полей, в том числе 9 689 реплик.

Это предварительный выпуск. Другие ПК, GOG, длительная игра и все варианты диалогов не проверены. [Подробности и ограничения](RC13.md#проверка-и-ограничения).

> Dantos50 разрешил выпуск после проверки. ZIP сохранён без перепаковки. Внутренние пометки «локальный тест» и `-local-` отражают дату подготовки. Не распространяйте установленный профиль с файлами игры, модов и сохранениями.

## Авторы и предыдущие версии

Kenshi — Lo-Fi Games. Project Kathun — Kitya. Commando Droid — SolYetti. Project Kathun Reworked — Pico и Shogun_Sorrow. MeitouClient — VlcekM и участники проекта. RE_Kenshi и KenshiLib — BFrizzleFoShizzle и участники проектов. Kenshi Extension Plugin — Lucius. Frontier Client, интеграция и RU2 — Dantos50.

Игра, готовые моды Workshop, полный клиент Meitou и библиотеки RE и KEP в ZIP не входят. Включены исходники, изменения модулей Meitou, модуль FrontierProfile, перевод и уведомления. Dantos50 разрешил публикацию своего вклада в RU2. Отдельное разрешение авторов Project Kathun и Reworked на распространение производных переводов вне Workshop не подтверждено. Права сторонних авторов сохраняются.

[Условия и авторство](NOTICES.md) · [Лицензия на код](LICENSE) · [Как собрать и предложить исправление](CONTRIBUTING.md) · [Сообщить об ошибке](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues)

[Релиз RC12](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.12) и [его инструкция](RC12.md) остаются доступны. В видеогайде показан [RC9](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.9). Его [инструкция](RC9.md) и [RC10 с отключённым Classic](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.10) остаются доступны. [Инструкция RC10](RC10.md).
