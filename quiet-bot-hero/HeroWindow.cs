using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

internal static class HeroApp
{
    [STAThread]
    private static void Main()
    {
        bool ownsInstance;
        using (var instance = new Mutex(true, @"Local\QuietBotMiniDesktopHero", out ownsInstance))
        {
            if (!ownsInstance) return;
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.Run(new HeroWindow(false));
            }
            finally { instance.ReleaseMutex(); }
        }
    }
}

internal sealed class HeroWindow : Window
{
    private const string PlayIcon = "M6,3 L19,11 L6,19 Z";
    private const string PauseIcon = "M5,3 H9 V19 H5 Z M13,3 H17 V19 H13 Z";
    private const string NextIcon = "M3,4 L15,11 L3,18 Z M17,4 H20 V18 H17 Z";
    private const string PreviousIcon = "M19,4 L7,11 L19,18 Z M2,4 H5 V18 H2 Z";
    private const string SearchIcon = "M9,2 A7,7 0 1 1 9,16 A7,7 0 1 1 9,2 Z M9,4 A5,5 0 1 0 9,14 A5,5 0 1 0 9,4 Z M14,13 L20,19 L18,21 L12,15 Z";
    private readonly ChromeMedia media = new ChromeMedia();
    private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    private readonly TextBlock caption;
    private readonly Button previous;
    private readonly Button toggle;
    private readonly Button next;
    private bool updating;
    private bool sending;
    private DateTime noticeUntil;

    internal HeroWindow(bool preview)
    {
        Title = "Quiet Bot Mini";
        Width = 204;
        Height = 266;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = true;
        Icon = LoadImage("hero.ico");
        WindowStartupLocation = WindowStartupLocation.Manual;
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 30);
        Top = Math.Max(workArea.Top, workArea.Bottom - Height - 26);

        var canvas = new Grid();
        canvas.RowDefinitions.Add(new RowDefinition { Height = new GridLength(200) });
        canvas.RowDefinitions.Add(new RowDefinition { Height = new GridLength(66) });
        Content = canvas;

        var sprite = new Image
        {
            Width = 186, Height = 187, Source = LoadImage("hero.png"),
            Cursor = Cursors.SizeAll, ToolTip = "Drag me. Right-click for options.",
            Stretch = Stretch.Uniform, RenderTransform = new TranslateTransform()
        };
        RenderOptions.SetBitmapScalingMode(sprite, BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(sprite, "Draggable caped superhero");
        sprite.MouseLeftButtonDown += (sender, args) =>
        {
            if (args.LeftButton == MouseButtonState.Pressed) DragMove();
        };
        canvas.Children.Add(sprite);
        if (!preview && SystemParameters.ClientAreaAnimation)
        {
            var hover = new DoubleAnimation(-3, 3, TimeSpan.FromSeconds(1.8))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase()
            };
            ((TranslateTransform)sprite.RenderTransform).BeginAnimation(TranslateTransform.YProperty, hover);
        }

        var tray = new Border
        {
            Background = ColorBrush("#182237"), BorderBrush = ColorBrush("#46536A"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(21),
            HorizontalAlignment = HorizontalAlignment.Center, Width = 192,
            Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(7, 5, 7, 4)
        };
        Grid.SetRow(tray, 1);
        canvas.Children.Add(tray);
        var stack = new StackPanel();
        tray.Child = stack;
        var transport = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(transport);
        previous = MakeButton("Previous", PreviousIcon, false);
        toggle = MakeButton("Play", PlayIcon, true);
        next = MakeButton("Next", NextIcon, false);
        var search = MakeButton("Search YouTube", SearchIcon, false);
        transport.Children.Add(previous);
        transport.Children.Add(toggle);
        transport.Children.Add(next);
        transport.Children.Add(search);
        AddSearchPanel(tray, search);
        previous.Click += async (sender, args) => await Send("previous");
        toggle.Click += async (sender, args) => await Send("toggle");
        next.Click += async (sender, args) => await Send("next");
        caption = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5,
            Foreground = ColorBrush("#E6EBF6"), TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center, Margin = new Thickness(3, 2, 3, 0),
            Text = preview ? "YouTube in Chrome" : "Finding Chrome playback…"
        };
        stack.Children.Add(caption);

        var menu = new ContextMenu();
        var pin = new MenuItem { Header = "Always on top", IsCheckable = true, IsChecked = true };
        pin.Click += (sender, args) => { Topmost = pin.IsChecked; };
        var close = new MenuItem { Header = "Close Quiet Bot Mini" };
        close.Click += (sender, args) => Close();
        menu.Items.Add(pin);
        menu.Items.Add(close);
        sprite.ContextMenu = menu;
        tray.ContextMenu = menu;

        if (!preview)
        {
            EnableControls(false, false, false);
            timer.Tick += async (sender, args) => await Refresh();
            Loaded += async (sender, args) => { timer.Start(); await Refresh(); };
            Closed += (sender, args) => timer.Stop();
        }
    }

    private static BitmapFrame LoadImage(string name)
    {
        using (var image = typeof(HeroWindow).Assembly.GetManifestResourceStream(name))
            return BitmapFrame.Create(image, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    private void AddSearchPanel(Border tray, Button search)
    {
        var panel = new Border
        {
            Width = 282, Padding = new Thickness(12), CornerRadius = new CornerRadius(15),
            Background = ColorBrush("#182237"), BorderBrush = ColorBrush("#59647A"),
            BorderThickness = new Thickness(1)
        };
        var stack = new StackPanel();
        panel.Child = stack;
        var hint = new TextBlock
        {
            Text = "Search YouTube or paste a video link",
            Foreground = ColorBrush("#F7FAFF"), FontSize = 12, Margin = new Thickness(0, 0, 0, 7)
        };
        stack.Children.Add(hint);
        var row = new DockPanel();
        stack.Children.Add(row);
        var submit = MakeButton("Open in Chrome", PlayIcon, true);
        submit.Width = 32;
        submit.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(submit, Dock.Right);
        row.Children.Add(submit);
        var query = new TextBox
        {
            MaxLength = 2048, FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 0, 7, 0),
            Foreground = ColorBrush("#F7FAFF"), Background = ColorBrush("#26344E"),
            BorderBrush = ColorBrush("#8190A9"), CaretBrush = Brushes.White
        };
        AutomationProperties.SetName(query, hint.Text);
        row.Children.Add(query);
        var error = new TextBlock
        {
            Foreground = ColorBrush("#FFE0A0"), FontSize = 11, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed
        };
        stack.Children.Add(error);
        var popup = new Popup
        {
            AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Top,
            PlacementTarget = tray, VerticalOffset = -5, Child = panel
        };

        Action open = () =>
        {
            string address = YouTubeAddress.FromInput(query.Text);
            if (address == null)
            {
                error.Text = "Enter a search or a YouTube video link.";
                error.Visibility = Visibility.Visible;
                query.Focus();
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo("chrome.exe", "\"" + address + "\"")
                {
                    UseShellExecute = true
                });
                popup.IsOpen = false;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                error.Text = "Couldn’t open Google Chrome.";
                error.Visibility = Visibility.Visible;
            }
        };
        submit.Click += (sender, args) => open();
        query.TextChanged += (sender, args) => { error.Visibility = Visibility.Collapsed; };
        panel.PreviewKeyDown += (sender, args) =>
        {
            if (args.Key == Key.Enter && query.IsKeyboardFocusWithin)
            {
                args.Handled = true;
                open();
            }
            else if (args.Key == Key.Escape)
            {
                args.Handled = true;
                popup.IsOpen = false;
                search.Focus();
            }
        };
        popup.Opened += (sender, args) => Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!popup.IsOpen) return;
            query.Focus();
            query.SelectAll();
        }));
        search.Click += (sender, args) => { popup.IsOpen = !popup.IsOpen; };
        Closed += (sender, args) => { popup.IsOpen = false; };
    }

    private static Brush ColorBrush(string color)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private static Button MakeButton(string label, string geometry, bool primary)
    {
        var button = new Button
        {
            Width = primary ? 44 : 35, Height = 34, Margin = new Thickness(3, 1, 3, 1),
            Cursor = Cursors.Hand, Background = ColorBrush(primary ? "#FFC957" : "#26344E"),
            Foreground = ColorBrush(primary ? "#231A12" : "#F7FAFF"),
            Content = new Path { Data = Geometry.Parse(geometry), Stretch = Stretch.Uniform,
                Width = 15, Height = 15, Fill = ColorBrush(primary ? "#231A12" : "#F7FAFF") }
        };
        NameButton(button, label);
        var template = new ControlTemplate(typeof(Button));
        var background = new FrameworkElementFactory(typeof(Border));
        background.Name = "ButtonBorder";
        background.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        background.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        background.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        background.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        background.AppendChild(content);
        template.VisualTree = background;

        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty,
            ColorBrush(primary ? "#FFDA82" : "#405372"), "ButtonBorder"));
        var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.White, "ButtonBorder"));
        var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, 0.38, "ButtonBorder"));
        template.Triggers.Add(hover);
        template.Triggers.Add(focus);
        template.Triggers.Add(disabled);
        button.Template = template;
        return button;
    }

    private static void NameButton(Button button, string label)
    {
        if (Equals(button.ToolTip, label)) return;
        button.ToolTip = label;
        AutomationProperties.SetName(button, label);
    }

    private void EnableControls(bool canPrevious, bool canToggle, bool canNext)
    {
        previous.IsEnabled = canPrevious;
        toggle.IsEnabled = canToggle;
        next.IsEnabled = canNext;
    }

    private void ShowStatus(string message)
    {
        if (DateTime.UtcNow < noticeUntil || caption.Text == message) return;
        caption.ToolTip = message;
        caption.Text = message;
    }

    private async Task Refresh()
    {
        if (updating || sending) return;
        updating = true;
        try
        {
            var session = await media.FindSession();
            if (session == null)
            {
                EnableControls(false, false, false);
                ShowStatus("Play a video in Chrome");
                return;
            }
            var info = session.GetPlaybackInfo();
            var controls = info.Controls;
            bool playing = info.PlaybackStatus == Status.Playing;
            EnableControls(controls.IsPreviousEnabled || controls.IsPlaybackPositionEnabled,
                controls.IsPlayPauseToggleEnabled || (playing ? controls.IsPauseEnabled : controls.IsPlayEnabled),
                controls.IsNextEnabled);
            NameButton(previous, controls.IsPreviousEnabled ? "Previous" : "Restart video");
            NameButton(toggle, playing ? "Pause" : "Play");
            ((Path)toggle.Content).Data = Geometry.Parse(playing ? PauseIcon : PlayIcon);
            ShowStatus(await ChromeMedia.ReadTitle(session));
        }
        catch (Exception)
        {
            EnableControls(false, false, false);
            ShowStatus("Chrome controls unavailable");
        }
        finally { updating = false; }
    }

    private async Task Send(string action)
    {
        if (sending) return;
        sending = true;
        try
        {
            var session = await media.FindSession();
            if (session == null || !await ChromeMedia.Send(session, action))
                ShowTemporaryStatus("This action is unavailable");
        }
        catch (Exception) { ShowTemporaryStatus("Chrome didn’t respond"); }
        finally { sending = false; }
        await Refresh();
    }

    private void ShowTemporaryStatus(string message)
    {
        noticeUntil = DateTime.MinValue;
        ShowStatus(message);
        noticeUntil = DateTime.UtcNow.AddSeconds(2.5);
    }
}
