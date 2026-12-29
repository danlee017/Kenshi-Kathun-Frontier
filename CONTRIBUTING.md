# Как помочь Kenshi: Kathun Frontier

## Сообщить об ошибке

Поищите похожую тему в [Issues](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues). Если её нет, [откройте новую](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues/new). В заголовке укажите, где и что сломалось. Например, «Meitou — после сохранения настроек сбрасывается разрешение».

- Укажите версию Frontier Client, Windows, Kenshi и выбранный режим (Classic или Meitou). Для проблем с модами добавьте их версии и источник установки.
- Опишите шаги, ожидаемый результат и то, что произошло. Приложите короткий фрагмент из «Журнала» или снимок экрана. Скройте имена пользователей, личные пути и ключи доступа.
- Для ошибки в RU2 укажите экран или реплику, контекст, текущий текст и предлагаемый вариант. Если известен идентификатор записи, добавьте его. Для такой правки достаточно обращения в Issues.

## Предложить исправление

1. Создайте форк и отдельную ветку от актуальной `main`. Посвятите один pull request одной задаче.
2. Найдите нужный компонент в таблице ниже. Сохраните исходные кодировки и окончания строк. Для RU2 проверьте регистр ключей, маски и порядок подстановок.
3. Проверьте исправление и соседний сценарий. Для правок документации достаточно открыть изменённые ссылки и проверить инструкции.
4. Отправьте ветку в свой форк и [откройте pull request](https://github.com/danlee017/Kenshi-Kathun-Frontier/compare) в `danlee017/Kenshi-Kathun-Frontier` → `main`. Укажите номер Issue, если он есть, поведение до и после правки, выполненные проверки и что проверить не удалось.

| Задача | С чего начать |
| --- | --- |
| Запуск и подготовка .NET | [Bootstrap/Prepare.cs](Sources/Bootstrap/Prepare.cs) |
| Окно клиента и установка | [MainWindow.xaml](Sources/MainWindow.xaml), [MainWindow.cs](Sources/MainWindow.cs), [Setup.cs](Sources/Setup.cs) |
| Установка Classic и изоляция | [Загрузчик](Sources/ClassicRelease.cs), [FrontierProfile](Sources/FrontierProfile/README.md) |
| Перевод Classic | [Словарь](Sources/ClassicRussian.cs), [интерфейс и шрифты](Sources/ClassicInterface.cs) |
| Подготовка Meitou, Core и Simulation | [Интеграция](Sources/Meitou), [изменения модулей](Sources/MeitouSource/README.md) |
| Перевод RU2 | [Словарь, имена и интерфейс](Sources/MeitouSource/RU2/README.md), [помощник RU2Tool](Sources/MeitouSource/RU2Tool) |

## Проверить сборку

Используйте [чистую копию исходников RC14](https://github.com/danlee017/Kenshi-Kathun-Frontier/archive/refs/tags/v0.7.0-rc.14.zip) вне папок игры и профилей на Windows x64. Сохраните структуру каталогов и окончания строк. Потребуются PowerShell 7.2+, SDK .NET 11.0.101 и 10.0.404 x64, [официальный ZIP Meitou 0.47.1](https://github.com/VlcekM/MeitouClient/releases/tag/v0.47.1) и [набор для сборки FrontierProfile](Sources/FrontierProfile/README.md). Для компиляции файлы установленной игры не нужны.

1. Прочитайте [инструкцию Meitou](Sources/MeitouSource/README.md). Для проверки неизменённых модулей добавьте `-VerifyRelease` к команде сборки Meitou.
2. Соберите [FrontierProfile](Sources/FrontierProfile/README.md) в каталоге `Sources\FrontierProfile`. Сверьте его SHA-256 с `embedded.FrontierProfile` в манифесте. Оставьте DLL в `Sources\FrontierProfile\build`.
3. Из корня исходников выполните следующие команды для Meitou и клиента.

```powershell
$zip = Read-Host 'Полный путь к Meitou-0.47.1-win-x64.zip'
$sdk11 = Read-Host 'Полный путь к dotnet.exe из SDK 11.0.101'
$sdk10 = Read-Host 'Полный путь к dotnet.exe из SDK 10.0.404'
pwsh -NoProfile -File .\Sources\MeitouSource\Build.ps1 -Dotnet $sdk11 -ClientZip $zip
if ($LASTEXITCODE) { throw 'Не удалось собрать модули Meitou и RU2Tool' }

$feed = [IO.Directory]::CreateDirectory("$PWD\empty-feed").FullName
pwsh -NoProfile -File .\Sources\Build.ps1 -Sdk $sdk10 -Feed $feed -OutDir "$PWD\out\Launcher"
if ($LASTEXITCODE) { throw 'Не удалось собрать Frontier Client' }
```

Параметр `-VerifyRelease` сверяет четыре компонента Meitou и RU2Tool. Пять выходных файлов в `out` можно сравнить с таблицей `artifacts` в [MANIFEST.json](MANIFEST.json). Эта таблица описывает содержимое **опубликованного клиентского ZIP**. Исходники `Sources` совпадают с ZIP побайтно. Публичные инструкции, уведомления и манифест в репозитории учитывают позднейшее разрешение на выпуск.

Папка `out` содержит только файлы запуска. Для игры используйте [готовый RC14](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.14). Выпущенный клиент проверяет контрольные суммы комплекта и может отклонить изменённую сборку. Не отключайте проверки.

Не добавляйте игру, моды Workshop, готовые Meitou, RE_Kenshi и KEP, музыку, шрифты, сборки, сохранения, журналы и личные настройки. Перед отправкой проверьте список файлов в **Files changed**.

Сохраняйте авторство, [GPL-3.0-or-later](LICENSE), [дополнительное разрешение Meitou](Sources/MeitouSource/LICENSE-EXCEPTION.md) и [уведомления о сторонних материалах](NOTICES.md). Лицензия на код не даёт прав на чужие тексты и ресурсы. Для новых материалов укажите источник и основание для распространения.

Для соответствующей сборки RC14.1 используйте дополнительный параметр `-Channel1401` сценария `Sources/Build.ps1` и другой каталог вывода. Дельта восстанавливает только KenshiViewer.dll. Открытые ключи входят в исходники. Закрытые ключи для сборки не нужны.
