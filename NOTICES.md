# Kenshi: Kathun Frontier · Frontier Client 0.7.0-rc.14

[Сборка и клиент от Dantos50](https://www.youtube.com/@dantos50) · 29 декабря 2026 г.

**Неофициальная фанатская сборка.** В RC14 использована локализация Frontier RU2 с дополнениями для Reworked 124. Dantos50 разрешил публикацию своего вклада в RU2. Разрешение или одобрение со стороны создателей оригинальных произведений и модов не заявляется. Их права сохраняются. По вопросам об авторстве, разрешениях, исправлении или удалении материала [создайте обращение в Issues](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues). Укажите компонент и ссылку на первоисточник. Не прикладывайте к открытому обращению личные данные и закрытые документы.

## Игра, моды и перевод

Нужны своя легальная [Kenshi от Lo-Fi Games](https://store.steampowered.com/app/233860/Kenshi/) и совместимые локальные копии модов. Их номера, версии и источники указаны в [манифесте](MANIFEST.json). За названиями из Workshop закреплены следующие авторы.

| Проект | Условия и проверенные сведения |
|---|---|
| [Project Kathun](https://steamcommunity.com/sharedfiles/filedetails/?id=2840444811) · Kitya | Автор указывает стороннюю музыку Джона Уильямса и звуки других игр. Разрешения на раздачу мода и производного перевода вне Workshop в описании не найдено. |
| [Commando Droid](https://steamcommunity.com/sharedfiles/filedetails/?id=3009349156) · SolYetti | Автор разрешает свободное использование своей работы. Это заявление касается его вклада. |
| [Project Kathun: Reworked](https://steamcommunity.com/sharedfiles/filedetails/?id=3027579385) · Pico и Shogun_Sorrow | Обе предыдущие работы указаны как зависимости. Разрешение на распространение адаптации текста в клиенте не подтверждено. |
| [KenshiExtensionPlugin](https://steamcommunity.com/sharedfiles/filedetails/?id=3638161797) · Lucius | Только Classic. Автор указывает GPLv3. Для этого набора зафиксирована [версия 0.18.0-beta3](https://github.com/Lucius64/KenshiExtensionPlugin/releases/tag/v0.18.0-beta3). |

[Frontier RU2](Sources/MeitouSource/RU2/manifest.json) для **Meitou** включает словарь FCS, имена, роли, группы, интерфейс, навыки и уведомления. В составе также есть русский перевод документа в полной длине. Тексты и ключи опираются на материалы Kenshi, модов и Meitou. Перевод использует идентификаторы записей, исходные строки для сопоставления и русские варианты. Отдельная лицензия на сторонние тексты этим не предоставляется. Явное согласие авторов Project Kathun и Reworked на распространение переводов за пределами Workshop не подтверждено. [Инструкция разработчика Kenshi](https://lofigames.com/phpBB3/viewtopic.php?p=55990) описывает создание переводов. [Пункты 2 и 6 соглашения Steam](https://store.steampowered.com/subscriber_agreement/) устанавливают условия для подписок, включая Workshop.

ZIP не содержит дистрибутива игры, готовых модов Workshop, банков звука, шрифтов, пользовательских настроек или сохранений. [LocalFix.cs](Sources/Mods/LocalFix.cs) создаёт технические правки в отдельных профилях. Для Meitou это LocalTurretNormal, LocalMoves и окно экипировки животного. Для Classic это LocalTurretNormal и исправление ссылок Dodge Strafe в копии ComDroid v4 для Reworked v124. Classic собирает из RU2 и файлов владельца локаль последнего мода. Номера записей и порядок модов сохраняются. Для Classic используются файлы исходного ZIP KEP 0.18.0-beta3, сверенные с выпуском автора. Настройки и регистрация создаются только внутри профиля. В Meitou добавлены отдельные проверки ID собеседника и подрасы, обновлён русский словарь. Никакие DLL KEP в Meitou не загружаются.

**Для записи.** [Lo-Fi Games разрешает монетизацию роликов по Kenshi](https://lofigames.com/contact-us/). Права на стороннюю музыку и звуки модов нужно установить отдельно. До этого исключите их из дорожки ролика.

## Код и изменения

Это предварительный выпуск для Windows x64. Библиотеки Meitou и установщик его интерфейса не загружаются в процесс Classic.

- Публичные исходники [MeitouClient 0.47.1](https://github.com/VlcekM/MeitouClient/tree/8b7f38c2a76755ebafa74a0a595fff2e6a778463) создали VlcekM и участники проекта. Условия исходного кода и доработок этих модулей — [GPL‑3.0‑or‑later](Sources/MeitouSource/LICENSE) с [дополнительным разрешением §7](Sources/MeitouSource/LICENSE-EXCEPTION.md) для перечисленных библиотек NVIDIA. Сохранены [сторонние уведомления](Sources/MeitouSource/THIRD_PARTY_NOTICES.md). Гарантии отсутствуют в пределах применимого права.
- В `Launcher/KenshiViewer.dll` входят изменённые Core и Simulation. В RC9 команда Frontier сохранила изоляцию каталогов и порядок пяти модов, подключила RU2, изменила вывод сообщений и имён. [Исходники и инструкции повторной сборки](Sources/MeitouSource/README.md) содержат сведения о прежних доработках, настройках и проверке результата.
- Для установки нужен [официальный ZIP 0.47.1 для Windows x64](https://github.com/VlcekM/MeitouClient/releases/expanded_assets/v0.47.1) с закреплённым SHA‑256. Помощник RU2Tool применяет к профильной копии `MeitouClient.dll` исправления интерфейса и вывода кириллицы. Сам клиент, его библиотеки Harmony и Mono.Cecil и встроенные ресурсы интерфейса берутся из этого ZIP. [Логотип Kenshi в Meitou](https://github.com/VlcekM/MeitouClient/blob/v0.47.1/THIRD_PARTY_NOTICES.md#kenshi-logo) исключён из GPL.
- Для Classic [официальный ZIP RE_Kenshi 0.3.5 loose](https://github.com/BFrizzleFoShizzle/RE_Kenshi/releases/expanded_assets/v0.3.5) предоставляет автор релиза. В архив входят [KenshiLib 0.5.0](https://github.com/BFrizzleFoShizzle/KenshiLib/releases/tag/v0.5.0), официальные инструменты совместимости и их уведомления. Frontier сверяет загрузку с SHA‑256. ZIP, сторонние библиотеки RE и KEP, патчи и EXE Kenshi в комплект клиента не входят. Для 1.0.68 клиент создаёт совместимую копию из установленной Steam-версии.
- Отдельный модуль [FrontierProfile](Sources/FrontierProfile/README.md) собран из прилагаемых исходников под GPLv3. Он использует API KenshiLib для профиля. [Уведомления для заголовков](Sources/FrontierProfile/NOTICES.txt) входят в комплект. Модуль не содержит реализации RE, KenshiLib, MD5, KEP или кода игры. Ранняя инициализация KenshiLib зависит от конкретной версии и не является гарантией поддержки со стороны автора.
- Для исходного кода Frontier Client в этом выпуске применяется [GNU GPL версии 3 или более поздней](LICENSE). Изменения кода Meitou сохраняют его лицензию и дополнительные разрешения. Исходники и сценарии сборки включены в папку Sources. Условия лицензии на код не предоставляют самостоятельных прав на тексты Kenshi и модов, графику, логотипы или товарные знаки.

## Запуск и оформление

`Frontier Client.exe` — собственное оконное приложение на системной .NET Framework. [Исходник](Sources/Bootstrap/Prepare.cs) входит в комплект. [Лаунчер](Sources/Build.ps1) использует WPF и .NET Desktop 10 x64. При отсутствии среды можно с согласия пользователя подготовить локальную 10.0.16 по [официальным адресам и SHA‑512 Microsoft](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json). SDK и среды исполнения в комплект Frontier не включены.

Для `Launcher/KenshiViewer.exe` и помощника RU2Tool использованы apphost из SDK 10.0.404 и 11.0.101 x64 соответственно. См. [условия .NET для Windows](https://github.com/dotnet/core/blob/main/license-information-windows.md), уведомления в `Sources/Dotnet` и `Sources/MeitouSource/RU2Tool` и текст MIT ниже.

Сохранены подготовленная с генератором изображений [панорама RC8](Sources/Assets/Frontier.png) и [оригинальный знак планеты](Sources/Assets/Mark.ps1). Сборка независимая. Упоминание Kenshi и Star Wars обозначает тематику и совместимость. Одобрение со стороны правообладателей не заявлено.

## Происхождение и границы

Kenshi принадлежит соответствующим правообладателям, разработчик — Lo-Fi Games. Star Wars и связанные обозначения принадлежат их правообладателям, в том числе Lucasfilm Ltd. Проект не аффилирован с ними. Имена модов и программ нужны для указания совместимости и авторства. Ссылки на Workshop ведут к работам их авторов.

Указание авторства не заменяет разрешения. Пометки о локальной сборке в материалах RU2 и на экране «О сборке» отражают происхождение проверенной версии RC9. Полное подтверждение прав на распространение производных текстов всех третьих лиц отсутствует. По вопросам прав и происхождения компонентов используйте [Issues проекта](https://github.com/danlee017/Kenshi-Kathun-Frontier/issues).

[Условия GPL](LICENSE) и [сведения об изменениях](Sources/MeitouSource/README.md) входят в поставку. Сценарий сборки использует точный официальный релиз Meitou как локальный источник ссылочных сборок. Они не входят в пакет Frontier Client. При изменении или передаче кода сохраните соответствующие исходники и уведомления. Проверка SHA-256 подтверждает совпадение файлов с опубликованными хешами. У EXE нет Authenticode. Канал обновлений проверяет подписи отдельных пакетов.

## Уведомление MIT для apphost .NET

```text
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Обновления клиента и модов

Для применения разницы используется системная библиотека Windows MSDelta. Она не поставляется с клиентом. Код проверки подписи, активации и возврата находится в Sources/Bootstrap, запросы выполняет Sources/ClientUpdate.cs. Для списка данных и кода используются разные ключи ECDSA P-256. В архив входят только открытые ключи. Полные исходники RC14 и обновления RC14.1 включены. Инструкция по сборке приведена в README.md. Моды из Steam Workshop и файлы игры в обновления не входят.
