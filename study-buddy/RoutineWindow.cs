using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed class RoutineWindow : Window
{
    private static readonly string[] Days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    private readonly TextBox weeklyHours;
    private readonly TextBox[] minutes = new TextBox[7];
    private readonly TextBox[] starts = new TextBox[7];
    private readonly TextBox[] focuses = new TextBox[7];
    private readonly TextBlock error;
    internal int WeeklyTargetMinutes { get; private set; }
    internal DayPlan[] Routine { get; private set; }

    internal RoutineWindow(StudyLog log)
    {
        Title = "Study Buddy · Goal and routine";
        Width = 570;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Background = StudyDesign.Ink;
        var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
        Content = root;
        root.Children.Add(StudyDesign.Text("Goal and routine", 21, StudyDesign.Paper, true));
        var targetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 13, 0, 5) };
        targetRow.Children.Add(StudyDesign.Text("Weekly target", 13, StudyDesign.Paper, true));
        weeklyHours = Input("Weekly target in hours", 7);
        weeklyHours.Text = log.WeeklyTargetMinutes == 0 ? "" :
            (log.WeeklyTargetMinutes / 60m).ToString("0.##", CultureInfo.CurrentCulture);
        weeklyHours.Width = 68;
        weeklyHours.Margin = new Thickness(9, 0, 7, 0);
        targetRow.Children.Add(weeklyHours);
        targetRow.Children.Add(StudyDesign.Text("hours", 13, StudyDesign.Muted));
        root.Children.Add(targetRow);
        var explanation = StudyDesign.Text("Your week runs Monday to Sunday. The routine repeats each week.",
            12, StudyDesign.Muted);
        explanation.Margin = new Thickness(0, 0, 0, 12);
        root.Children.Add(explanation);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(101) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(77) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(106) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int row = 0; row < 8; row++)
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(row == 0 ? 26 : 33) });
        Place(grid, StudyDesign.Text("Day", 12, StudyDesign.Muted, true), 0, 0);
        Place(grid, StudyDesign.Text("Minutes", 12, StudyDesign.Muted, true), 0, 1);
        Place(grid, StudyDesign.Text("Start (HH:mm)", 12, StudyDesign.Muted, true), 0, 2);
        Place(grid, StudyDesign.Text("Focus (optional)", 12, StudyDesign.Muted, true), 0, 3);
        for (int i = 0; i < Days.Length; i++)
        {
            var day = Days[i];
            var plan = log.Routine[i];
            Place(grid, StudyDesign.Text(day, 13, StudyDesign.Paper), i + 1, 0);
            minutes[i] = Input(day + " study minutes", 4);
            starts[i] = Input(day + " start time", 5);
            focuses[i] = Input(day + " focus", 64);
            minutes[i].Text = plan.Minutes > 0 ? plan.Minutes.ToString(CultureInfo.CurrentCulture) : "";
            starts[i].Text = plan.Start ?? "";
            focuses[i].Text = plan.Focus ?? "";
            Place(grid, minutes[i], i + 1, 1);
            Place(grid, starts[i], i + 1, 2);
            Place(grid, focuses[i], i + 1, 3);
        }
        root.Children.Add(grid);

        error = StudyDesign.Text("", 12, StudyDesign.Gold);
        error.TextWrapping = TextWrapping.Wrap;
        error.Visibility = Visibility.Collapsed;
        root.Children.Add(error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 9, 0, 0) };
        var cancel = StudyDesign.Button("Cancel", false);
        var save = StudyDesign.Button("Save", true);
        cancel.IsCancel = true;
        cancel.Margin = new Thickness(0, 0, 8, 0);
        save.IsDefault = true;
        save.Click += (sender, args) => Save();
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        root.Children.Add(buttons);
        Loaded += (sender, args) => { weeklyHours.Focus(); weeklyHours.SelectAll(); };
    }

    private static TextBox Input(string name, int maxLength)
    {
        var box = new TextBox
        {
            FontSize = 13, MaxLength = maxLength, Background = StudyDesign.Surface,
            Foreground = StudyDesign.Paper, CaretBrush = StudyDesign.Paper, BorderBrush = StudyDesign.Outline,
            Padding = new Thickness(6, 0, 6, 0), Height = 28, VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(box, name);
        return box;
    }

    private static void Place(Grid grid, FrameworkElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        element.Margin = new Thickness(0, 0, column == 3 ? 0 : 8, 0);
        element.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(element);
    }

    private void Save()
    {
        decimal target = 0;
        string targetText = weeklyHours.Text.Trim();
        if (targetText.Length > 0 &&
            ((!decimal.TryParse(targetText, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out target)
             && !decimal.TryParse(targetText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out target))
             || target < 0 || target > 168 || (target > 0 && target * 60 < 1)))
        {
            ShowError("Enter a weekly goal from 0 to 168 hours. A goal above zero must be at least one minute.", weeklyHours);
            return;
        }

        var result = new DayPlan[Days.Length];
        for (int i = 0; i < Days.Length; i++)
        {
            int duration = 0;
            string durationText = minutes[i].Text.Trim();
            if (durationText.Length > 0 &&
                (!int.TryParse(durationText, out duration) || duration < 0 || duration > 1440))
            {
                ShowError(Days[i] + " needs a number from 0 to 1440 minutes.", minutes[i]);
                return;
            }
            string startText = starts[i].Text.Trim();
            DateTime start;
            if (startText.Length > 0)
            {
                if (!DateTime.TryParseExact(startText, new[] { "H:mm", "HH:mm" },
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out start))
                {
                    ShowError("Enter " + Days[i] + "’s start time as HH:mm, for example 19:30.", starts[i]);
                    return;
                }
                startText = start.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            result[i] = new DayPlan { Minutes = duration, Start = startText, Focus = focuses[i].Text.Trim() };
        }
        WeeklyTargetMinutes = (int)Math.Round(target * 60, MidpointRounding.AwayFromZero);
        Routine = result;
        DialogResult = true;
    }

    private void ShowError(string message, TextBox input)
    {
        error.Text = message;
        error.Visibility = Visibility.Visible;
        input.Focus();
        input.SelectAll();
    }
}
