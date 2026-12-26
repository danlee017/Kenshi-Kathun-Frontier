# Как помочь Kenshi: Kathun Frontier

## Сообщить об ошибке

Поищите похожую тему в [Issues](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues). Если её нет, [откройте новую](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues/new). В заголовке укажите, где и что сломалось. Например, «Meitou — после сохранения настроек сбрасывается разрешение».

- Укажите версию Frontier Client, Windows, Kenshi и выбранный режим (в RC10 доступен только Meitou). Для проблем с модами добавьте их версии и источник установки.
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
| Подготовка Meitou, Core и Simulation | [Интеграция](Sources/Meitou), [изменения модулей](Sources/MeitouSource/README.md) |
| Перевод RU2 | [Словарь, имена и интерфейс](Sources/MeitouSource/RU2/README.md), [помощник RU2Tool](Sources/MeitouSource/RU2Tool) |

## Проверить сборку

Для сборки под Windows x64 нужны PowerShell 7.2+, SDK .NET 11.0.101 и 10.0.404 x64 и [официальный архив Meitou 0.47.1](https://github.com/VlcekM/MeitouClient/releases/tag/v0.47.1). Игровые данные для компиляции не требуются. Работайте в чистой копии вне папки игры и действующих профилей. Сохраните структуру `Sources` для обоих этапов.

Выполните команды в PowerShell из корня копии. Для своих изменений оставьте их как есть. Чтобы сверить **неизменённый RC10**, распакуйте [архив исходников выпуска](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/download/v0.7.0-rc.10/Kenshi-Kathun-Frontier-0.7.0-rc.10-source.zip) в пустую папку вне Git-репозитория и добавьте `-VerifyRelease` к первой команде `pwsh`.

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

Ключ `-VerifyRelease` проверяет четыре файла модулей и RU2Tool. Для чистой сборки RC10 сравните SHA-256 пяти файлов из `out` с разделом `artifacts` в [MANIFEST.json](MANIFEST.json). Манифест описывает опубликованный комплект. Его запись `README.md` соответствует [RC10.md](RC10.md) в репозитории.

Папка `out` содержит только файлы запуска. Для игры скачайте [полный комплект RC10](https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/tag/v0.7.0-rc.10). Для проверки установщика следуйте разделу «Автономная проверка установки» в [инструкции Meitou](Sources/MeitouSource/README.md). Используйте отдельную пустую папку. Выпущенный клиент проверяет хеши компонентов и может отклонить изменённую сборку. Не отключайте эти проверки.

## Что оставить за пределами PR

Не добавляйте игру, моды Workshop, готовые Meitou и RE07, музыку, шрифты, сборки, сохранения, журналы и личные настройки. Перед отправкой проверьте список файлов в **Files changed**.

Сохраняйте авторство, [GPL-3.0-or-later](LICENSE), [дополнительное разрешение Meitou](Sources/MeitouSource/LICENSE-EXCEPTION.md) и [уведомления о сторонних материалах](NOTICES.md). Лицензия на код не даёт прав на чужие тексты и ресурсы. Для новых материалов укажите источник и основание для распространения.
