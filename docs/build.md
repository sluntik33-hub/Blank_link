[← Blank_link](../README.md)

# Сборка клиента Blank_link

Для сборки нужны Windows x64 и .NET 8 SDK. Готовая версия доступна в [Releases](https://github.com/sluntik33-hub/Blank_link/releases/latest).

```powershell
dotnet build .\Blank_link.sln -c Release
dotnet publish .\Client\Client.csproj -c Release -r win-x64 --self-contained true -o .\dist
dotnet run --project .\DesktopTests -c Release
dotnet run --project .\DesktopTests -c Release -- --profile-checks .\out\profiles
dotnet run --project .\DesktopTests -c Release -- --photo-checks .\out\photos
dotnet run --project .\DesktopTests -c Release -- --live-photos .\out\live.csv
dotnet run --project .\DesktopTests -c Release -- --photo-performance .\out\performance.json
.\dist\Blank_link.exe --verify-wallpapers .\out\wallpapers.txt
```

Запускайте тесты в интерактивном сеансе Windows. Для проверки входа тест создаёт временный ключ и профиль Windows-приложения. Живой бот и сетевой драйвер в тесте не используются. Параметр `--profile-checks` проверяет 22 варианта, расчёт мест, формат жалобы и меню ALT в трёх темах. Эта команда обращается к узлам диагностики и сохраняет примеры интерфейса с тестовыми значениями.

Параметр `--photo-checks` проверяет 111 изображений и их миниатюры, движение между двумя кадрами, три размера окна, все темы, поиск и переключение между галереей и классикой. В каталоге результатов появятся PNG и таблица `photos.csv`. Для проверки готового EXE укажите новое имя файла отчёта.

Параметр `--live-photos` последовательно включает все 111 работ в одном экземпляре движка. Он сравнивает пиксели после семи реальных тиков таймера, проверяет паузу и возобновление без открытия окон.

Параметр `--photo-performance` открывает изолированное окно WPF. В ходе замера оставьте фокус на тесте, он сам свернёт и восстановит окно. Отчёт охватывает процесс интерфейса без драйвера, игры и нагрузки диспетчера окон. Убедитесь, что все строки получили статус `pass`.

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
.\tools\Sign-Release.ps1 -Version 4.9.1 -Archive .\Blank_link-4.9.1-win-x64.zip -Output .\update-v1.json
```

В тег `v4.9.1` загрузите архив и `update-v1.json`, затем отметьте выпуск как Latest. Для следующей версии подставьте новый номер. Для x.y.0 в имени ZIP укажите x.y, для остальных версий — все три числа. Закрытый ключ подписи хранится в Windows CNG на ПК владельца.

После публикации можно проверить установку с GitHub на временной копии предыдущего выпуска. Укажите версию последнего релиза и путь к старому EXE. Команда загружает архив, проверяет подпись и контрольные суммы, заменяет только временную копию и удаляет временные файлы.

```powershell
dotnet run --project .\DesktopTests -c Release -- --release-download 4.9.1 .\previous\Blank_link.exe
```
