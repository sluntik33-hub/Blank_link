[← Blank_link](../README.md)

# Сборка клиента Blank_link

Для сборки нужны Windows x64 и .NET 8 SDK. Готовая версия доступна в [Releases](https://github.com/sluntik33-hub/Blank_link/releases/latest).

```powershell
dotnet build .\Blank_link.sln -c Release
dotnet publish .\Client\Client.csproj -c Release -r win-x64 --self-contained true -o .\dist
dotnet run --project .\DesktopTests -c Release
```

Запускайте тесты в интерактивном сеансе Windows. Для проверки входа тест создаёт временный ключ и профиль Windows-приложения. Живой бот и сетевой драйвер в тесте не используются.

| Каталог | Содержимое |
| --- | --- |
| `Client` | WPF-клиент, проверка входа, запуск профилей и анимация |
| `Contracts` | Проверка подписи, хранилище сеанса Windows и меню в трее |
| `Brand`, `BrandMaker`, `Client/ArtMaker` | Графика и генераторы |
| `DesktopTests` | Проверки интерфейса, авторизации и завершения процесса |

Имя официального бота и открытый ключ зашиты в `Client/OfficialBot.cs`. Данные пользователей и ключ подписи находятся на ПК владельца.
