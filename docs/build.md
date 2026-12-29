# Сборка и проверка Blank_link 4.1

[← На главную](../README.md) · [Готовая сборка для Windows x64](https://github.com/sluntik33-hub/Blank_link/releases/download/v4.1.0/Blank_link-4.1-win-x64.zip)

Для запуска готового архива компилятор не нужен. Следующие команды предназначены для разработки.

## Структура

| Каталог | Назначение |
| --- | --- |
| Client | WPF, экран входа, настройки и профили |
| Access | SQLite, проверка логинов, токены сеансов и DPAPI |
| Telegram | Telegram Bot API, регистрация, права, список участников |
| Bot | Панель владельца и приём сообщений на ПК |
| Contracts | Общее меню в трее |
| Brand и BrandMaker | Знак, иконки и исходники генератора |
| Client/Art и Client/ArtMaker | Готовые иллюстрации и отдельный генератор |
| Tests и DesktopTests | Проверки бота, базы и окон приложения на временных данных |

## Сборка из корня

Используйте .NET 8 SDK на Windows x64. Для первого восстановления пакетов нужен доступ к NuGet. Подготовленные иллюстрации и локальный пакет сетевого модуля находятся в исходниках.

Выполняйте команды из корня репозитория в PowerShell.

```powershell
dotnet restore .\Blank_link.sln
dotnet build .\Blank_link.sln -c Release --no-restore
dotnet publish .\Client\Client.csproj -c Release -r win-x64 --self-contained true -o .\dist\client
dotnet publish .\Bot\Bot.csproj -c Release -r win-x64 --self-contained true -o .\dist\bot
dotnet run --project .\Tests\Tests.csproj -c Release
dotnet run --project .\DesktopTests\DesktopTests.csproj -c Release
```

Проверки запускайте из обычного интерактивного сеанса Windows. Бот в тестах подменён локальным имитатором, встроенный драйвер не запускается. Вместо него тест завершения использует собственный дочерний процесс ожидания в настоящем Windows Job Object.

## Диагностика

Из обычного PowerShell можно записать результаты в новые файлы. Указанные имена должны быть свободны. Проверка сети обращается к публичным адресам сервисов через текущее подключение. Остальные команды не обращаются в сеть и не меняют настройки пользователя.

```powershell
Start-Process -WindowStyle Hidden -FilePath .\dist\client\Blank_link.exe -Wait -ArgumentList '--verify-payload profiles.txt'
Start-Process -WindowStyle Hidden -FilePath .\dist\client\Blank_link.exe -Wait -ArgumentList '--verify-signin SignIn.png'
Start-Process -WindowStyle Hidden -FilePath .\dist\client\Blank_link.exe -Wait -ArgumentList '--verify-gallery Gallery'
Start-Process -WindowStyle Hidden -FilePath .\dist\client\Blank_link.exe -Wait -ArgumentList '--verify-network network.txt'
Start-Process -WindowStyle Hidden -FilePath .\dist\bot\Blank_link.Bot.exe -Wait -ArgumentList '--preview Bot.png'
```

Галерея содержит 18 видов главного окна, 18 видов предпросмотра, 36 вариантов силуэта с 12 эффектами в каждой из трёх тем. Для пересоздания логотипа и иконок выполните `dotnet run --project BrandMaker/BrandMaker.csproj -c Release -- Brand` из корня проекта.

## Проверка анимации

Тестовая сборка содержит дополнительные команды. Для последней команды укажите полный путь к локальному FFmpeg с поддержкой libx264. Эта утилита используется только для записи демонстрационного ролика. Файлы с указанными именами должны отсутствовать.

```powershell
dotnet run --project DesktopTests -c Release -- --render-bench
dotnet run --project DesktopTests -c Release -- --particles ShotsAgent gpu
dotnet run --project DesktopTests -c Release -- --particles ShotsAgentCpu cpu
dotnet run --project DesktopTests -c Release -- --particles ShotsPlanet belt
dotnet run --project DesktopTests -c Release -- --particles ShotsPlanetCpu beltcpu
dotnet run --project DesktopTests -c Release -- --film "C:\Tools\ffmpeg.exe" demo.mp4
```

Команда `--render-bench` измеряет отрисовку в невидимом тестовом окне без подключения. В ней нет времени композиции видимого рабочего стола и работы сетевого процесса. При записи ролика курсор и время анимации задаются тестом. Окно использует временное состояние интерфейса. Запись экрана пользователя не выполняется.
