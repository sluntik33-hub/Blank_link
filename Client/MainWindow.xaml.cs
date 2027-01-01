using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class MainWindow : Window
{
    private readonly Package package;
    private readonly Engine engine;
    private ProfileRow[] rows;
    private readonly bool preview;
    private readonly bool animatePreview;
    private Edition edition;
    private CancellationTokenSource? operation;
    private Task? work;
    private ProfileRow? discordRecommendation;
    private ProfileRow? youtubeRecommendation;
    private ProfileRow? soundCloudRecommendation;
    private CancellationTokenSource? soundCloudProbe;
    private bool testing;
    private bool closing;
    private bool canClose;
    private double spinSpeed;
    private readonly Geometry cancelGlyph = Geometry.Parse("M3,2 L17,16 M17,2 L3,16");
    private readonly Geometry testGlyph;
    private bool MotionEnabled => (!preview || animatePreview) && !paused && intro is null && !closing && IsActive && IsVisible && WindowState != WindowState.Minimized &&
        SystemParameters.ClientAreaAnimation;
    private bool Busy => operation is not null;
    private ProfileRow? Selected => Profiles.SelectedItem as ProfileRow;

    internal MainWindow(Edition? previewTheme = null,LocalSession? account=null,EventWaitHandle? wake=null,bool animatePreview=false)
    {
        InitializeComponent();
        testGlyph = TestIcon.Data;
        preview = previewTheme.HasValue;
        this.animatePreview = preview && animatePreview;
        if (!preview) FitDisplay();
        edition = previewTheme ?? Palette.Read();
        paused = !preview && Palette.ReadInt("MotionPaused")==1;
        int styleId = preview ? 0 : Palette.ReadInt("Scene");
        visualStyle = StyleInfo.All.FirstOrDefault(x=>(int)x.Id==styleId) ?? StyleInfo.All[0];
        InitializeWallpapers();
        Palette.Apply(Resources, edition, IsPhotoMode ? null : visualStyle);
        var selectedTheme = edition switch
        {
            Edition.Light => LightTheme,
            Edition.Rgb => RgbTheme,
            _ => DarkTheme
        };
        selectedTheme.IsChecked = true;
        package = new Package(!preview);
        engine = new Engine(package.Bin);
        SceneBox.ItemsSource=StyleInfo.All;
        SceneBox.SelectedItem=visualStyle;
        LoadDial();
        rows = package.Profiles.Select(p => new ProfileRow(p)).ToArray();
        if (!preview) rows = Ranking.Restore(rows,package.Candidates);
        Resources["ProfileRowHeight"] = 47d;
        CountLabel.Text = rows.Length.ToString();
        DisplayOrder();
        Profiles.SelectedIndex = 0;
        engine.Exited += () => Dispatcher.BeginInvoke(() =>
        {
            if (!closing) Render();
        });
        Activated += (_,_) => SyncScene();
        Deactivated += (_,_) => SyncScene();
        StateChanged += (_,_) => SyncScene();
        IsVisibleChanged += (_,_)=>SyncScene();
        if (!preview)
        {
            EnableTray(account??throw new InvalidOperationException("Сначала войдите в Blank_link."),wake);
            PrepareEntry(SystemParameters.ClientAreaAnimation);
            WatchReleases();
            SystemParameters.StaticPropertyChanged += MotionChanged;
            Closed += (_,_) => SystemParameters.StaticPropertyChanged -= MotionChanged;
        }
        Render();
    }

    private void ResizeProfileRows(object sender, SizeChangedEventArgs e)
    {
        if (rows is not { Length: > 0 }) return;
        // Reserve two DIPs for item margins and round down to device pixels.
        double dpi = VisualTreeHelper.GetDpi(Profiles).DpiScaleY;
        double height = (Math.Floor(e.NewSize.Height * dpi / rows.Length) - 2 * Math.Round(dpi)) / dpi;
        height = Math.Clamp(height, 34, 52);
        if (!height.Equals(Resources["ProfileRowHeight"])) Resources["ProfileRowHeight"] = height;
    }

    private void FitDisplay()
    {
        var area = SystemParameters.WorkArea;
        double width = Math.Max(640,area.Width-16), height = Math.Max(440,area.Height-16);
        double factor = Math.Min(1,Math.Min(width/MinWidth,height/MinHeight));
        if (factor<1)
        {
            ((FrameworkElement)Content).LayoutTransform=new ScaleTransform(factor,factor);
            MinWidth *= factor;
            MinHeight *= factor;
        }
        Width = Math.Min(Width,width);
        Height = Math.Min(Height,height);
    }

    private void ThemeChanged(object sender, RoutedEventArgs e)
    {
        var next = sender == LightTheme ? Edition.Light : sender == RgbTheme ? Edition.Rgb : Edition.Dark;
        if (next == edition) return;
        edition = next;
        Palette.Apply(Resources, edition, IsPhotoMode ? null : visualStyle);
        LoadDial();
        if(settingsOpen && !IsPhotoMode)UpdateSamples();
        SyncScene();
        if (!preview && !Palette.Save(edition))
            SetStatus("Тема изменена до закрытия окна. Windows запретила сохранение настройки.", true);
    }

    private void MotionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation) && !closing)
            Dispatcher.BeginInvoke(SyncScene);
    }

    private void SyncScene()
    {
        var state=testing ? LinkPhase.Testing : Busy ? LinkPhase.Starting :
            engine.Running ? LinkPhase.Running : LinkPhase.Idle;
        if(settingsOpen)state=LinkPhase.Idle;
        PowerLabel.Text=settingsOpen?"Запустить":testing ? "Проверка" : Busy ? "Запуск…" : engine.Running ? "Остановить" : "Запустить";
        bool play=PresentScenes(state);
        UpdateSymbols(state);
        double speed = play ? state==LinkPhase.Testing ? 2.3 : state==LinkPhase.Idle ? 12.6 : 6.3 : 0;
        Glint.Opacity=speed==0?0:state==LinkPhase.Idle?.48:.93;
        if (spinSpeed == speed) return;
        spinSpeed = speed;
        if(speed==0) { Spin.BeginAnimation(RotateTransform.AngleProperty,null); return; }
        var loop = new DoubleAnimation(0,360,TimeSpan.FromSeconds(speed))
            { RepeatBehavior=RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(loop,24);
        Spin.BeginAnimation(RotateTransform.AngleProperty,loop);
    }

    private void PowerFeedback(object sender, MouseEventArgs e)
    {
        double target = !MotionEnabled || !Power.IsMouseOver || !Power.IsEnabled ? 1 :
            e.LeftButton == MouseButtonState.Pressed ? .962 : 1.035;
        var transition = new DoubleAnimation(target,TimeSpan.FromMilliseconds(MotionEnabled ? target<1?75:165 : 0))
            { EasingFunction=new QuadraticEase{ EasingMode=EasingMode.EaseOut } };
        SwitchScale.BeginAnimation(ScaleTransform.ScaleXProperty,transition);
        SwitchScale.BeginAnimation(ScaleTransform.ScaleYProperty,transition);
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (engine is null) return;
        if (!Busy && Selected is { } row)
            SetStatus(row.Error ?? "", row.Error is not null);
        Render();
        if (MotionEnabled && !Busy) Motion.Ease(SelectionLabel,OpacityProperty,.45,1,190);
    }

    private void SetStatus(string text, bool error = false)
    {
        TestStatus.Text = text;
        TestStatus.ToolTip = text;
        TestStatus.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        TestStatus.SetResourceReference(ForegroundProperty, error ? "Alert" : "Sub");
    }

    private void Render()
    {
        if (!engine.Running && engine.Current is not null && !Busy)
        {
            CancelSoundCloudCheck();
            SetStatus("Подключение прервано. Проверьте профиль и повторите запуск.", true);
            engine.Stop();
        }

        bool running = engine.Running;
        bool activeSelection = running && engine.Current == Selected?.Profile;
        SelectionLabel.Caption = Selected?.Name ?? "Профили";
        SelectionLabel.ToolTip = Selected?.Profile.Description;
        VariantCaption.Text = Selected?.Variant ?? "Вариант";
        VariantButton.Visibility = testing ? Visibility.Collapsed : Visibility.Visible;
        VariantButton.IsEnabled = !Busy && Selected!=null && !running;
        VariantButton.ToolTip=running ? "Для смены варианта остановите профиль." : "Выбрать основной или резервный вариант";
        EngineState.Text = testing ? "Проверка соединения" : Busy ? "Изменение подключения…" :
            !running ? "Отключено" : activeSelection ? "Профиль активен" : $"Работает «{engine.Current?.DisplayName}»";
        EngineState.ToolTip = running ? $"PID {engine.Pid}" : null;
        shell?.Text(testing?"Blank_link · проверка":running?"Blank_link · "+engine.Current?.Name:"Blank_link · отключено");
        Indicator.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, running ? "Status" : "Sub");
        PowerLabel.Text = testing ? "Проверка" : Busy ? "Запуск…" : running ? "Остановить" : "Запустить";
        AutomationProperties.SetName(Power, PowerLabel.Text);
        SyncScene();
        Power.IsEnabled = settingsOpen || (!Busy && Selected is not null);
        Profiles.IsEnabled = !Busy;
        TestButton.IsEnabled = !Busy || testing;
        TestCaption.Text = testing ? "Отменить тест" : "Тест профилей";
        TestIcon.Data = testing ? cancelGlyph : testGlyph;

        TestButton.ToolTip = testing ? "Прервать проверку" : "Сравнить доступность трёх сервисов";
        var row = Selected;
        var result = row?.Result;
        SetMetric(DiscordMetric, result?.DiscordReady == true ? result.DiscordTcp : null);
        SetMetric(YouTubeMetric, result?.YouTubeMilliseconds);
        DiscordInfo.Text = result is null ? "TCP до шлюза" : result.GatewayOk == false ? "Шлюз недоступен" : $"TCP · доступно {result.Discord}/4";
        YouTubeInfo.Text = result is null ? "Отклик HTTPS" : $"Доступность {result.YouTube}/4";
        if (row?.Error is not null)
            DiscordInfo.Text = YouTubeInfo.Text = "Ошибка проверки";

        var sound = row?.SoundCloud;
        bool checking = activeSelection && (testing || soundCloudProbe is not null);
        DiscordBlock.ToolTip = "TCP до шлюза Discord. Сервер звонка может отличаться." + (result==null ? "" : "\n"+result.Stability);
        YouTubeBlock.ToolTip = "Время ответа HTTPS для YouTube";
        SoundCloudInfo.Text = checking ? "Проверяем…" : row?.Error is not null ? "Ошибка проверки"
            : sound is null ? "Доступность" : sound.Complete ? "Все узлы доступны" : "Есть сбои";
        SoundCloudBlock.ToolTip = sound?.Detail ?? "Проверка сайта, API, плеера и аудиосервера при запуске";
        AutomationProperties.SetHelpText(SoundCloudCount,(string)SoundCloudBlock.ToolTip);
        SoundCloudCount.Text = checking || sound is null ? "—" : $"{sound.Count}/4";
        SoundCloudCount.SetResourceReference(ForegroundProperty,
            checking || sound is null ? "Ink" : sound.Complete ? "Status" : "Alert");
        ShowBest(DiscordBest, discordRecommendation);
        ShowBest(YouTubeBest, youtubeRecommendation);
        ShowBest(SoundCloudBest, soundCloudRecommendation);
    }

    private static void SetMetric(TextBlock label, double? ms)
    {
        string value = ProfileRow.Duration(ms);
        if (label.Text == value) return;
        label.Inlines.Clear();
        if (ms is null) { label.Text = value; return; }
        label.Inlines.Add(new System.Windows.Documents.Run(value[..^3]));
        var units = new System.Windows.Documents.Run(" мс") { FontSize = 15, FontWeight = FontWeights.Medium };
        units.SetResourceReference(ForegroundProperty,"Sub");
        label.Inlines.Add(units);
    }

    private void ShowBest(Button button, ProfileRow? row)
    {
        button.Visibility = row is not null && !Busy ? Visibility.Visible : Visibility.Collapsed;
        if (row != button.Tag)
        {
            button.Tag = row;
            button.Content = row?.Name;
        }
        if (row is null) { button.ToolTip = null; return; }
        string service = button == YouTubeBest ? "YouTube" : button == DiscordBest ? "Discord" : "SoundCloud";
        AutomationProperties.SetName(button,$"Выбрать профиль «{row.Name}» для {service}");

        var basis = button == YouTubeBest ? "Доступность, затем время ответа HTTPS и его разброс"
            : button == SoundCloudBest ? "Все четыре узла доступны. Выбор по времени проверки."
            : "Проверка шлюза и API, затем стабильность TCP и задержка";
        button.ToolTip = $"Лучший профиль для {service} — {row.Name}\n{basis}\n{row.Hint}";
    }

    private async void PowerClick(object sender, RoutedEventArgs e)
    {
        if (checkingConflicts || Busy || preview || settingsOpen || Selected is not { } row || !CheckSession()) return;
        await StartOperation(async token =>
        {
            if (engine.Running)
            {
                CancelSoundCloudCheck();
                engine.Stop();
                SetStatus("");
            }
            else
            {
                SetStatus("");
                await ResolveConflicts(false);
                token.ThrowIfCancellationRequested();
                RejectForeignEngine();
                await engine.StartAsync(row.Profile, token);
                _ = CheckSoundCloudAsync(row);
            }
        });
    }

    private async void TestClick(object sender, RoutedEventArgs e)
    {
        if (testing)
        {
            operation?.Cancel();
            return;
        }
        if (checkingConflicts || Busy || preview || !CheckSession()) return;

        CancelSoundCloudCheck();
        testing = true;
        await StartOperation(TestAllAsync);
    }

    private Task StartOperation(Func<CancellationToken, Task> action)
    {
        operation = new CancellationTokenSource();
        Render();
        work = RunAsync(action, operation.Token);
        return work;
    }

    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken token)
    {
        try { await action(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            SetStatus("Проверка отменена. Доступны результаты завершённых замеров.");
        }
        catch (Exception error) { SetStatus(error.Message, true); }
        finally
        {
            testing = false;
            operation?.Dispose();
            operation = null;
            Progress.Visibility = Visibility.Collapsed;
            Render();
        }
    }

    private Task TestAllAsync(CancellationToken token) => TestAllAsync(token,null);

    private async Task TestAllAsync(CancellationToken token, Action<string>? report)
    {
        // A web probe cannot tell if a native, PTB or browser call is in progress.
        // Confirm *before* stopping anything, including a third-party profile.
        var parent = OwnedWindows.OfType<DiagnosticDialog>().FirstOrDefault(w=>w.IsVisible) as Window ?? this;
        if(MessageBox.Show(parent,"Во время теста подключение на всём ПК будет переключаться. Звонок или игра могут прерваться. После теста вернём прежний профиль.\n\nНачать проверку?",
            "Проверка профилей",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
        {
            report?.Invoke("Тест профилей: пропущен пользователем");
            SetStatus("Подключение оставлено без изменений.");
            return;
        }
        token.ThrowIfCancellationRequested();
        await ResolveConflicts(false);
        token.ThrowIfCancellationRequested();
        RejectForeignEngine(engine.Pid);
        Strategy? previous = engine.Running ? engine.Current : null;
        var originalSelection = Selected;
        var originalVariants = rows.ToDictionary(row=>row, row=>row.Profile);
        int failures = 0;
        bool completed = false;
        try
        {
            engine.Stop();
            RejectForeignEngine();
            SetStatus("Проверяем прямое соединение…");
            Progress.Maximum = package.Candidates.Length + 1;
            Progress.Value = 0;
            Progress.Visibility = Visibility.Visible;
            var baseline = await NetworkTest.MeasureAsync(token);
            token.ThrowIfCancellationRequested();
            report?.Invoke("Напрямую: "+baseline.Summary+" · "+baseline.EndpointDetail+" · "+baseline.Stability+" · "+baseline.SoundCloud.Detail+" · "+baseline.SoundCloud.ProbeDetails);
            Progress.Value = 1;
            foreach (var row in rows) row.Reset();
            RankProfiles();
            int progress=0;
            foreach (var row in rows)
            {
                Choose(row);
                foreach (var option in package.Candidates.Where(p=>p.Name==row.Name))
                {
                    token.ThrowIfCancellationRequested();
                    SetStatus(ProfileTestStatus(++progress, package.Candidates.Length, row.Name));
                    RejectForeignEngine();
                    try
                    {
                        await engine.StartAsync(option, token);
                        Render();
                        var result = await NetworkTest.MeasureAsync(token);
                        token.ThrowIfCancellationRequested();
                        if (!engine.Running)
                            throw new InvalidOperationException("Соединение прервано во время проверки.");
                        row.Remember(option,result);
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        string reason = Diagnostics.SafeError(error);
                        failures++;
                        row.Remember(option,null,reason);
                    }
                    finally
                    {
                        engine.Stop();
                        Progress.Value = progress + 1;
                    }
                    row.SelectBest();
                }
                report?.Invoke(row.ReportLine());
            }

            token.ThrowIfCancellationRequested();
            if (rows.Any(r => r.Result?.Total > 0))
            {
                rows = Ranking.Sort(rows);
                DisplayOrder();
                bool saved = Ranking.Save(rows);
                var winner = rows[0];
                string text = Ranking.Available(winner.Result)
                    ? $"Первое место — {winner.Name}"
                    : "Ни один профиль не прошёл проверку всех сервисов";
                if (failures > 0) text += $". Ошибок — {failures}";
                if (!saved) text += ". Порядок сохранён до закрытия окна";
                SetStatus(text, !saved || !Ranking.Available(winner.Result));
                TestStatus.ToolTip = $"Напрямую    {baseline.Summary}";
            }
            completed = true;
        }
        finally
        {
            engine.Stop();
            // Partial results remain available, but a cancelled sweep must not change a manual choice.
            if (!completed || !rows.Any(r=>r.Result?.Total>0))
                foreach (var (row, variant) in originalVariants)
                    if (row.Profile!=variant) row.Select(variant);
            RankProfiles();
            if (previous is not null && !closing)
            {
                Choose(rows.First(row => row.Name == previous.Name));
                try
                {
                    RejectForeignEngine();
                    await engine.StartAsync(previous, CancellationToken.None);
                    if (!closing && Selected?.Profile == previous) _ = CheckSoundCloudAsync(Selected);
                    else if (!closing) SetStatus($"Восстановлен {previous.DisplayName}. Для смены варианта остановите профиль.");
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException($"Не удалось вернуть профиль {previous.Name}. {error.Message}", error);
                }
            }
            else if (!closing)
            {
                var best = completed && rows[0].Result?.Total > 0 ? rows[0] : null;
                Choose(best ?? originalSelection);
                if (completed && best is null)
                    SetStatus("Тест завершён без успешных профилей. Проверьте соединение и подсказки в таблице.", true);
            }
        }
        if (completed && !closing) Profiles.ScrollIntoView(rows[0]);
    }

    private void DisplayOrder()
    {
        for (int i = 0; i < rows.Length; i++) rows[i].Position = i + 1;
        Profiles.ItemsSource = rows;
    }

    internal static string ProfileTestStatus(int current, int total, string name) =>
        $"Проверка {current} из {total} · {name}";

    private void RankProfiles()
    {
        discordRecommendation = ProfileRow.BestForDiscord(rows);
        youtubeRecommendation = ProfileRow.BestForYouTube(rows);
        soundCloudRecommendation = ProfileRow.BestForSoundCloud(rows);
    }

    private void CancelSoundCloudCheck()
    {
        var previous = soundCloudProbe;
        soundCloudProbe = null;
        previous?.Cancel();
    }

    private async Task CheckSoundCloudAsync(ProfileRow row)
    {
        CancelSoundCloudCheck();
        using var probe = new CancellationTokenSource();
        soundCloudProbe = probe;
        try
        {
            var status = await SoundCloud.CheckAsync(probe.Token);
            if (closing || soundCloudProbe != probe || !engine.Running || engine.Current != row.Profile)
                return;
            row.UpdateSoundCloud(status);
            RankProfiles();
            if (!status.Complete)
                SetStatus($"SoundCloud · {status.Count}/4. Настройки → SoundCloud → Плеер или проверка DNS.", true);
        }
        catch (OperationCanceledException) when (probe.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (soundCloudProbe == probe && !closing)
                SetStatus($"Не удалось проверить SoundCloud. {Diagnostics.SafeError(error)}", true);
        }
        finally
        {
            if (soundCloudProbe == probe)
            {
                soundCloudProbe = null;
                if (!closing) Render();
            }
        }
    }

    private void Choose(ProfileRow? row)
    {
        if (row is null) return;
        Profiles.SelectedItem = row;
        Profiles.ScrollIntoView(row);
    }

    private void SelectRecommended(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ProfileRow row }) return;
        Choose(row);
        if (engine.Running && engine.Current != row.Profile)
            SetStatus("Остановите работающий профиль, затем запустите выбранный.");
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeWindow(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void ExitWindow(object sender, RoutedEventArgs e) => Close();

    private static void RejectForeignEngine(int? ownedPid=null)
    {
        var processes = Process.GetProcessesByName("winws2").Concat(Process.GetProcessesByName("winws")).ToArray();
        bool conflict=processes.Any(process=>process.Id!=ownedPid);
        foreach (var process in processes) process.Dispose();
        if (conflict)
            throw new InvalidOperationException("Сетевой модуль уже запущен. Закройте его перед запуском профиля.");
    }

    private async void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (canClose) return;
        e.Cancel = true;
        if (closing) return;
        if(!quit && shell!=null)
        {
            shell.Hide();
            return;
        }
        closing = true;
        checkTimer?.Stop();
        shell?.Dispose();
        shell=null;
        SyncScene();
        CancelSoundCloudCheck();
        operation?.Cancel();
        await Dispatcher.Yield();
        if (work is not null) await work;
        try { engine.Dispose(); }
        catch (Exception error) { MessageBox.Show(error.Message, "Blank_link"); }
        finally { package.Dispose(); }

        canClose = true;
        Close();
    }
}
