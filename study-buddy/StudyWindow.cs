using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

internal static class StudyBuddyApp
{
    [STAThread]
    private static void Main()
    {
        bool ownsInstance;
        using (var instance = new Mutex(true, @"Local\QuietStudyBuddyDesktop", out ownsInstance))
        {
            if (!ownsInstance) return;
            try
            {
                string dataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Study Buddy", "study-log.json");
                var storage = new StudyStorage(dataPath);
                bool recovered;
                var log = storage.Load(out recovered);
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.Run(new StudyWindow(log, storage, recovered));
            }
            finally { instance.ReleaseMutex(); }
        }
    }
}

internal sealed class StudyWindow : Window
{
    private readonly StudyLog log;
    private readonly StudyStorage storage;
    private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    private readonly TextBlock liveTime;
    private readonly TextBlock completion;
    private readonly TextBlock weeklyHours;
    private readonly TextBlock today;
    private readonly TextBlock plan;
    private readonly TextBlock allTime;
    private readonly TextBlock notice;
    private readonly ProgressBar progress;
    private readonly Button startStop;
    private DateTimeOffset? startedAt;
    private DateTimeOffset? countedThrough;
    private DateTimeOffset lastSaveAttempt;
    private bool dirty;

    internal StudyWindow(StudyLog log, StudyStorage storage, bool recovered = false)
    {
        this.log = log;
        this.storage = storage;
        Title = "Study Buddy";
        Width = 276;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        Icon = LoadImage("buddy.ico");
        WindowStartupLocation = WindowStartupLocation.Manual;
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 26);
        Top = workArea.Top + 26;

        var root = new StackPanel();
        Content = root;
        var mascot = new Image
        {
            Source = LoadMascot(), Height = 145, Width = 178, Stretch = Stretch.Uniform,
            Cursor = Cursors.SizeAll, Margin = new Thickness(0, 0, 0, -4),
            ToolTip = "Drag to move · Right-click for options"
        };
        AutomationProperties.SetName(mascot, "Study Buddy mascot");
        RenderOptions.SetBitmapScalingMode(mascot, BitmapScalingMode.HighQuality);
        mascot.MouseLeftButtonDown += (sender, args) =>
        {
            if (args.LeftButton == MouseButtonState.Pressed) DragMove();
        };
        root.Children.Add(mascot);

        var card = new Border
        {
            Padding = new Thickness(14, 11, 14, 12), CornerRadius = new CornerRadius(16),
            Background = StudyDesign.Ink, BorderBrush = StudyDesign.Outline, BorderThickness = new Thickness(1)
        };
        root.Children.Add(card);
        var stack = new StackPanel();
        card.Child = stack;
        liveTime = StudyDesign.Text("Timer off", 12, StudyDesign.Muted, true);
        stack.Children.Add(Row(StudyDesign.Text("Study Buddy", 15, StudyDesign.Paper, true), liveTime));

        completion = StudyDesign.Text("", 27, StudyDesign.Gold, true);
        weeklyHours = StudyDesign.Text("", 12, StudyDesign.Muted);
        var goal = Row(completion, weeklyHours);
        goal.Margin = new Thickness(0, 5, 0, 2);
        stack.Children.Add(goal);
        progress = new ProgressBar
        {
            Height = 7, Maximum = 100, Foreground = StudyDesign.Gold, Background = StudyDesign.Surface,
            BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 10)
        };
        AutomationProperties.SetName(progress, "Weekly study goal completion");
        stack.Children.Add(progress);

        today = StudyDesign.Text("", 12, StudyDesign.Paper);
        allTime = StudyDesign.Text("", 12, StudyDesign.Paper);
        stack.Children.Add(Row(today, allTime));
        plan = StudyDesign.Text("", 11, StudyDesign.Muted);
        plan.TextTrimming = TextTrimming.CharacterEllipsis;
        plan.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(plan);

        var buttons = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        startStop = StudyDesign.Button("Start study", true);
        startStop.Margin = new Thickness(0, 0, 4, 0);
        startStop.Click += (sender, args) => ToggleTimer();
        buttons.Children.Add(startStop);
        var configure = StudyDesign.Button("Goal & routine", false);
        AutomationProperties.SetName(configure, "Goal and routine");
        configure.Margin = new Thickness(4, 0, 0, 0);
        configure.Click += (sender, args) => EditPlan();
        Grid.SetColumn(configure, 1);
        buttons.Children.Add(configure);
        stack.Children.Add(buttons);
        notice = StudyDesign.Text("", 11, StudyDesign.Gold);
        notice.Margin = new Thickness(0, 6, 0, 0);
        notice.TextWrapping = TextWrapping.Wrap;
        notice.Visibility = Visibility.Collapsed;
        stack.Children.Add(notice);

        var menu = new ContextMenu();
        var pin = new MenuItem { Header = "Always on top", IsCheckable = true, IsChecked = true };
        pin.Click += (sender, args) => { Topmost = pin.IsChecked; };
        var close = new MenuItem { Header = "Close Study Buddy" };
        close.Click += (sender, args) => Close();
        menu.Items.Add(pin);
        if (storage != null)
        {
            var import = new MenuItem { Header = "Use a transparent PNG…" };
            import.Click += (sender, args) => ImportMascot(mascot);
            menu.Items.Add(import);
        }
        menu.Items.Add(close);
        mascot.ContextMenu = menu;
        card.ContextMenu = menu;

        UpdateDisplay(DateTimeOffset.UtcNow);
        if (recovered) ShowNotice("The last saved log couldn’t be read. Check your hours.");
        if (storage != null)
        {
            timer.Tick += (sender, args) => Tick();
            Loaded += (sender, args) => { timer.Start(); SystemEvents.PowerModeChanged += OnPowerModeChanged; };
            Closing += OnClosing;
            Closed += (sender, args) => { timer.Stop(); SystemEvents.PowerModeChanged -= OnPowerModeChanged; };
        }
    }

    private static DockPanel Row(UIElement left, TextBlock right)
    {
        var row = new DockPanel();
        right.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);
        return row;
    }

    private static BitmapFrame LoadImage(string name)
    {
        using (var data = typeof(StudyWindow).Assembly.GetManifestResourceStream(name))
            return BitmapFrame.Create(data, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    private BitmapSource LoadMascot()
    {
        try
        {
            if (storage != null && File.Exists(storage.MascotPath))
                return ReadMascot(storage.MascotPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (NotSupportedException) { }
        catch (FileFormatException) { }
        return LoadImage("buddy.png");
    }

    private static BitmapSource ReadMascot(string path)
    {
        using (var stream = File.OpenRead(path))
        {
            if (stream.Length > 12 * 1024 * 1024)
                throw new IOException("Choose a PNG smaller than 12 MB.");
            var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.Default);
            var source = decoder.Frames[0];
            if (source.PixelWidth > 2048 || source.PixelHeight > 2048)
                throw new IOException("Choose a PNG up to 2048 pixels wide and high.");
            var image = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int stride = image.PixelWidth * 4;
            var pixels = new byte[stride * image.PixelHeight];
            image.CopyPixels(pixels, stride, 0);
            bool transparent = false;
            bool visible = false;
            for (int i = 3; i < pixels.Length && !(transparent && visible); i += 4)
            {
                transparent |= pixels[i] < 250;
                visible |= pixels[i] > 20;
            }
            if (!transparent || !visible)
                throw new IOException("Choose a PNG with a visible character and a transparent background.");
            var copy = BitmapSource.Create(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            copy.Freeze();
            return copy;
        }
    }

    private void ImportMascot(Image mascot)
    {
        var select = new OpenFileDialog
        {
            Title = "Choose a transparent mascot", Filter = "PNG images (*.png)|*.png",
            CheckFileExists = true
        };
        if (select.ShowDialog(this) != true) return;
        try
        {
            var image = ReadMascot(select.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(storage.MascotPath));
            string pending = storage.MascotPath + ".tmp";
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(pending)) png.Save(file);
            if (File.Exists(storage.MascotPath)) File.Replace(pending, storage.MascotPath, null);
            else File.Move(pending, storage.MascotPath);
            mascot.Source = image;
        }
        catch (IOException error) { MessageBox.Show(this, error.Message, "Study Buddy"); }
        catch (UnauthorizedAccessException) { MessageBox.Show(this, "Couldn’t save the mascot image.", "Study Buddy"); }
        catch (NotSupportedException) { MessageBox.Show(this, "Couldn’t read that PNG.", "Study Buddy"); }
        catch (FileFormatException) { MessageBox.Show(this, "Couldn’t read that PNG.", "Study Buddy"); }
    }

    private void ToggleTimer()
    {
        var now = DateTimeOffset.UtcNow;
        if (startedAt.HasValue)
        {
            Pause(now);
            return;
        }
        startedAt = countedThrough = now;
        UpdateDisplay(now);
    }

    private void Pause(DateTimeOffset now)
    {
        Capture(now);
        startedAt = countedThrough = null;
        Flush(now);
        UpdateDisplay(now);
    }

    private void Capture(DateTimeOffset now)
    {
        if (!countedThrough.HasValue || now <= countedThrough.Value) return;
        log.Record(countedThrough.Value, now, TimeZoneInfo.Local);
        countedThrough = now;
        dirty = true;
    }

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        Capture(now);
        if (now - lastSaveAttempt >= TimeSpan.FromSeconds(10)) Flush(now);
        UpdateDisplay(now);
    }

    private bool Flush(DateTimeOffset now)
    {
        if (!dirty || storage == null) return true;
        lastSaveAttempt = now;
        try
        {
            storage.Save(log);
            dirty = false;
            if (notice.Text == "Couldn’t save the study log. Retrying…") ShowNotice("");
            return true;
        }
        catch (IOException) { ShowNotice("Couldn’t save the study log. Retrying…"); }
        catch (UnauthorizedAccessException) { ShowNotice("Couldn’t save the study log. Retrying…"); }
        return false;
    }

    private void EditPlan()
    {
        var dialog = new RoutineWindow(log) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        log.WeeklyTargetMinutes = dialog.WeeklyTargetMinutes;
        log.Routine = dialog.Routine;
        dirty = true;
        var now = DateTimeOffset.UtcNow;
        Flush(now);
        UpdateDisplay(now);
    }

    private void OnClosing(object sender, CancelEventArgs args)
    {
        var now = DateTimeOffset.UtcNow;
        Capture(now);
        if (!Flush(now) && MessageBox.Show(this, "The latest changes haven’t been saved. Close anyway?",
            "Study Buddy", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            args.Cancel = true;
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode != PowerModes.Suspend || Dispatcher.HasShutdownStarted) return;
        Dispatcher.Invoke(new Action(() =>
        {
            if (startedAt.HasValue) Pause(DateTimeOffset.UtcNow);
        }));
    }

    private void UpdateDisplay(DateTimeOffset now)
    {
        var date = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).Date;
        long week = log.GetWeekTicks(date);
        var percent = log.CompletionPercent(week);
        bool hasTarget = log.WeeklyTargetMinutes > 0;
        completion.Text = hasTarget ? percent.ToString("0.#", CultureInfo.CurrentCulture) + "%" : "Set a goal";
        completion.FontSize = hasTarget ? 27 : 21;
        weeklyHours.Text = FormatHours(week) + (hasTarget ? " / " +
            FormatHours(TimeSpan.FromMinutes(log.WeeklyTargetMinutes).Ticks) : "") + " this week";
        progress.Value = Math.Min(100, percent);
        allTime.Text = "All time  " + FormatHours(log.AllTimeTicks());
        var routine = log.Routine[StudyLog.DayIndex(date)];
        today.Text = "Today  " + FormatHours(log.GetDayTicks(date));
        if (routine.Minutes > 0) today.Text += " / " + FormatHours(TimeSpan.FromMinutes(routine.Minutes).Ticks);
        string description = string.IsNullOrWhiteSpace(routine.Start) ? "" : routine.Start;
        if (!string.IsNullOrWhiteSpace(routine.Focus))
            description += (description.Length > 0 ? "  ·  " : "") + routine.Focus;
        if (description.Length == 0)
            description = routine.Minutes > 0 ? "Today’s study plan" : "No routine set for today";
        plan.Text = description;
        plan.ToolTip = description;
        var duration = startedAt.HasValue ? now - startedAt.Value : TimeSpan.Zero;
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        liveTime.Text = startedAt.HasValue ?
            (duration.TotalHours >= 1 ? ((long)duration.TotalHours).ToString("0") + ":" : "") +
                duration.ToString(@"mm\:ss", CultureInfo.InvariantCulture) : "Timer off";
        liveTime.Foreground = startedAt.HasValue ? StudyDesign.Gold : StudyDesign.Muted;
        startStop.Content = startedAt.HasValue ? "Pause study" : "Start study";
    }

    private static string FormatHours(long ticks)
    {
        long minutes = ticks / TimeSpan.TicksPerMinute;
        if (minutes < 60) return minutes.ToString(CultureInfo.CurrentCulture) + "m";
        long hours = minutes / 60;
        return hours.ToString(CultureInfo.CurrentCulture) + "h" +
            (minutes % 60 > 0 ? " " + (minutes % 60).ToString(CultureInfo.CurrentCulture) + "m" : "");
    }

    private void ShowNotice(string text)
    {
        notice.Text = text;
        notice.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
