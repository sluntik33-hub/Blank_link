# Blank_link · заставка и портрет

Основной клиент собирается в один EXE для Windows x64. Сборка использует .NET 8 SDK и WPF. Команды выполняются из корня репозитория. Для запуска приложения After Effects не требуется.

```powershell
dotnet publish Client/Client.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist
```

Файл `Brand/Monogram.png` содержит выбранный оригинал BL. В `Brand/Logo.cs` описаны слои переплетения, а в `Client/IntroScore.cs` их движение. Готовые иконки и спрайты включены в проект. Следующие команды нужны для повторного экспорта графики и проверки анимаций.

```powershell
dotnet run --project BrandMaker -c Release -- Brand Client/Art AfterEffects
node DesktopTests/CheckAfterEffects.cjs AfterEffects/Blank_link.jsx
dotnet run --project DesktopTests -c Release -- --motion intro Gallery/Intro
dotnet run --project DesktopTests -c Release -- --motion intro-still Gallery/Reduced
dotnet run --project DesktopTests -c Release -- --motion download Gallery/Download
dotnet run --project DesktopTests -c Release -- --motion download-still Gallery/DownloadReduced
dotnet run --project DesktopTests -c Release -- --motion portrait Gallery/Portrait
dotnet run --project DesktopTests -c Release -- --motion gaze Gallery/Gaze
dotnet run --project DesktopTests -c Release -- --motion gaze-still Gallery/GazeReduced
```

Проверки рисуют окна вне экрана. Режимы `intro-film`, `download-film` и `master` сохраняют все кадры с шагом 1/60, 1/30 и 1/60 секунды соответственно. Проверка JSX в Node.js использует имитацию API и не заменяет импорт в After Effects.

После входа заставку можно пропустить щелчком или клавишей Esc. В трее используется тот же знак. При обновлении основные точки приходят со всех четырёх сторон. Освещение, движение и глубина рассчитываются в `UpdatePortrait.cs` по модели из `PortraitSurface.cs`. Данные о ходе скачивания поступают из `ReleaseUpdate.cs`. Режим предпросмотра имитирует прогресс и не устанавливает обновлений.

В «Настройках» щёлкните правой кнопкой мыши по «Обновлениям». В активном окне предпросмотра голова и взгляд будут следовать за курсором до нажатия Esc или крестика. Поворот и наклон рассчитывает `PortraitGaze.cs`. Режим `gaze-film` рисует в тестовых кадрах стрелку мыши по заданной траектории. Реальное положение курсора тест не меняет.
