[← Blank_link 4.9.1](../README.md) · [Сборка](build.md) · [Релиз](https://github.com/sluntik33-hub/Blank_link/releases/latest)

# Сторонние компоненты

Клиент запускает сетевой модуль отдельным процессом. Тексты лицензий и уведомления о сторонних компонентах включены в папку **Компоненты** в ZIP для Windows.

## Фоны

В папке `Client/Wallpapers` находятся 111 изображений из коллекции проекта. Файлы `Margins` содержат сгенерированные верхние и нижние края для семи панорам. Права на исходные работы остаются у их авторов.

## Сетевой модуль

| Компонент | Источник и материалы | Условия |
| --- | --- | --- |
| Flowseal 2.0.0 | [Релиз](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0), [встроенный архив](../Client/Flowseal.zip), [снимок проекта](../Client/upstream/Flowseal-source.zip) | [MIT и уведомления](../Client/Flowseal-LICENSE.txt) |
| Zapret2, winws2 | [Версия исходников](https://github.com/bol-van/zapret2/tree/038c97e5819df10f8e8c22a2f1fffe57f2f7379b), [архив](../Client/upstream/zapret2-source.zip) | [MIT](licenses/Zapret2-LICENSE.txt) |
| WinDivert | [Исходники 2.2.2](https://github.com/basil00/WinDivert/tree/v2.2.2), [архив проекта](../Client/upstream/WinDivert-source.zip), [обсуждение поставки в Flowseal](https://github.com/Flowseal/zapret-discord-youtube/pull/18202) | [Лицензии WinDivert](../Client/WinDivert-LICENSE.txt) |
| Cygwin DLL 3.4.10 | [Метка 3.4.10](https://github.com/cygwin/cygwin/tree/89a1e4a573d40b233011402f42630b970ff71291), [исходники в релизе](https://github.com/sluntik33-hub/Blank_link/releases/download/v4.9.1/cygwin-3.4.10-source.zip) | [Уведомление](licenses/Cygwin-CYGWIN_LICENSE.txt), [LGPL](licenses/Cygwin-COPYING.LIB.txt), [GPL](licenses/Cygwin-COPYING.txt), [сайт проекта](https://cygwin.com/licensing.html) |

Бинарные файлы в `Client/Flowseal.zip` поставляются вместе с профилями ALT4–ALT14 из Flowseal. [Адаптация правил для клиента](profiles.md). Исходники WinDivert выше относятся к базовому проекту. Данные об архиве, который проверяет клиент, находятся в [Package.cs](../Client/Package.cs). SHA-256 архива `680189E80476E34CA42A7893F40E313D4DD29438C47611E50059CE7DECFEFA2C`.

## .NET и шрифты

- .NET 8 и WPF — [лицензия](licenses/dotnet-LICENSE.txt) и [уведомления о сторонних компонентах](licenses/dotnet-THIRD-PARTY-NOTICES.txt).
- [Onest](../Client/Fonts/Onest-OFL.txt) и [Unbounded](../Client/Fonts/Unbounded-OFL.txt) включены в приложение. Файлы шрифтов находятся в [Client/Fonts](../Client/Fonts).
- О создании визуальных эффектов рассказывает [описание графики](../Client/DESIGN.md). Для демонстрационного ролика использовался FFmpeg. В программу он не включён.
