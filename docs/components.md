[← Blank_link 4.1](../README.md) · [Сборка](build.md) · [Релиз](https://github.com/sluntik33-hub/Blank_link/releases/tag/v4.1.0)

# Сторонние компоненты

Клиент запускает сетевой модуль отдельным процессом. Локальная панель Telegram использует ту же библиотеку работы с аккаунтами, что и клиент. Тексты лицензий и уведомления о сторонних компонентах включены в папку **Компоненты** в ZIP для Windows.

## Сетевой модуль

| Компонент | Источник и материалы | Условия |
| --- | --- | --- |
| Flowseal 2.0.0 | [Релиз](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0), [встроенный архив](../Client/Flowseal.zip), [снимок проекта](../Client/upstream/Flowseal-source.zip) | [MIT и уведомления](../Client/Flowseal-LICENSE.txt) |
| Zapret2, winws2 | [Версия исходников](https://github.com/bol-van/zapret2/tree/038c97e5819df10f8e8c22a2f1fffe57f2f7379b), [архив](../Client/upstream/zapret2-source.zip) | [MIT](licenses/Zapret2-LICENSE.txt) |
| WinDivert | [Исходники 2.2.2](https://github.com/basil00/WinDivert/tree/v2.2.2), [архив проекта](../Client/upstream/WinDivert-source.zip), [обсуждение поставки в Flowseal](https://github.com/Flowseal/zapret-discord-youtube/pull/18202) | [Лицензии WinDivert](../Client/WinDivert-LICENSE.txt) |
| Cygwin DLL 3.4.10 | [Метка 3.4.10](https://github.com/cygwin/cygwin/tree/89a1e4a573d40b233011402f42630b970ff71291), [исходники в релизе](https://github.com/sluntik33-hub/Blank_link/releases/download/v4.1.0/cygwin-3.4.10-source.zip) | [Уведомление](licenses/Cygwin-CYGWIN_LICENSE.txt), [LGPL](licenses/Cygwin-COPYING.LIB.txt), [GPL](licenses/Cygwin-COPYING.txt), [сайт проекта](https://cygwin.com/licensing.html) |

Бинарные файлы в `Client/Flowseal.zip` поставляются вместе с профилями Flowseal. Исходники WinDivert выше относятся к базовому проекту. Данные об архиве, который проверяет клиент, находятся в [Package.cs](../Client/Package.cs). SHA-256 архива `72B8B9F728F115A448C0CE10E022E868564386881A1430558A57B66BA8328483`.

## .NET, база и шрифты

- .NET 8 и WPF — [лицензия](licenses/dotnet-LICENSE.txt) и [уведомления о сторонних компонентах](licenses/dotnet-THIRD-PARTY-NOTICES.txt).
- [Microsoft.Data.Sqlite.Core](licenses/Microsoft.Data.Sqlite-Core-LICENSE.txt) и [SQLitePCLRaw](licenses/SQLitePCLRaw-Apache-2.0.txt). Версии пакетов указаны в [Access.csproj](../Access/Access.csproj).
- [Onest](../Client/Fonts/Onest-OFL.txt) и [Unbounded](../Client/Fonts/Unbounded-OFL.txt) включены в приложение. Файлы шрифтов находятся в [Client/Fonts](../Client/Fonts).
- О создании визуальных эффектов рассказывает [описание графики](../Client/DESIGN.md). Для демонстрационного ролика использовался FFmpeg. В программу он не включён.
