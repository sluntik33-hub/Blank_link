[← Blank_link](../README.md)

# Сборка клиента Blank_link

Для сборки нужны Windows x64 и .NET 8 SDK. Готовая версия доступна в [Releases](https://github.com/sluntik33-hub/Blank_link/releases/latest).

```powershell
dotnet build .\Blank_link.sln -c Release
dotnet publish .\Client\Client.csproj -c Release -r win-x64 --self-contained true -o .\dist
dotnet run --project .\DesktopTests -c Release
dotnet run --project .\DesktopTests -c Release -- --profile-checks .\out\profiles
```

Запускайте тесты в интерактивном сеансе Windows. Для проверки входа тест создаёт временный ключ и профиль Windows-приложения. Живой бот и сетевой драйвер в тесте не используются. Параметр `--profile-checks` проверяет 22 варианта, расчёт мест, формат жалобы и меню ALT в трёх темах. Эта команда обращается к узлам диагностики и сохраняет примеры интерфейса с тестовыми значениями.

| Каталог | Содержимое |
| --- | --- |
| `Client` | WPF-клиент, проверка входа, запуск профилей и анимация |
| `Contracts` | Проверка подписи, хранилище сеанса Windows и меню в трее |
| `Brand`, `BrandMaker`, `Client/ArtMaker` | Графика и генераторы |
| `DesktopTests` | Проверки интерфейса, авторизации и завершения процесса |

Имя официального бота и открытый ключ зашиты в `Client/OfficialBot.cs`. Данные пользователей и ключ подписи находятся на ПК владельца.

## Проверка интерфейса и плеера

[Как проверить интро и повороты головы](motion.md). Тесты визуальных эффектов рисуют кадры вне экрана. Отдельный тест плеера использует установленный Chrome или Edge с выключенным звуком и требует доступа к SoundCloud. Параметр `offline-pair` запрещает запросы к основному сайту и API внутри тестовой вкладки.

```powershell
dotnet run --project BrowserTest -c Release -- chrome offline-pair
dotnet run --project BrowserTest -c Release -- msedge offline-pair
```

## Публикация обновления

Соберите ZIP с файлом `Blank_link/Blank_link.exe`. На компьютере владельца подпишите выпуск командой из PowerShell 7.

```powershell
.\tools\Sign-Release.ps1 -Version 4.8.0 -Archive .\Blank_link-4.8-win-x64.zip -Output .\update-v1.json
```

В тег `v4.8.0` загрузите архив и `update-v1.json`, затем отметьте выпуск как Latest. Для следующей версии подставьте новый номер. Для x.y.0 в имени ZIP укажите x.y, для остальных версий — все три числа. Закрытый ключ подписи хранится в Windows CNG на ПК владельца.
