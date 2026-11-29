using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class VerifyStudy
{
    [STAThread]
    private static int Main(string[] args)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test Local", TimeSpan.FromMinutes(330), "Test", "Test");
        var sunday = new DateTimeOffset(2026, 11, 22, 23, 45, 0, TimeSpan.FromMinutes(330));
        var monday = sunday.Date.AddDays(1);
        var data = new StudyLog { WeeklyTargetMinutes = 120 };
        data.Record(sunday, sunday.AddMinutes(30), zone);
        data.Record(sunday.AddMinutes(30), sunday.AddMinutes(45), zone);
        Require(data.GetDayTicks(sunday.Date) == TimeSpan.FromMinutes(15).Ticks, "Sunday log");
        Require(data.GetDayTicks(monday) == TimeSpan.FromMinutes(30).Ticks, "Monday log");
        Require(data.GetWeekTicks(monday) == TimeSpan.FromMinutes(30).Ticks, "weekly rollover");
        Require(data.AllTimeTicks() == TimeSpan.FromMinutes(45).Ticks, "all-time total");
        Require(data.CompletionPercent(data.GetWeekTicks(monday)) == 25, "percentage");
        data.Routine[0] = new DayPlan { Minutes = 90, Start = "19:30", Focus = "Linear algebra" };

        string testDirectory = Path.Combine(args[0], Guid.NewGuid().ToString("N"));
        string testFile = Path.Combine(testDirectory, "study-log.json");
        var store = new StudyStorage(testFile);
        store.Save(data);
        bool recovered;
        var read = store.Load(out recovered);
        Require(!recovered && read.GetWeekTicks(monday) == data.GetWeekTicks(monday), "restored time");
        Require(read.Routine[0].Start == "19:30" && read.Routine[0].Focus == "Linear algebra"
            && read.Routine[0].Minutes == 90 && read.WeeklyTargetMinutes == 120, "restored routine");
        read.WeeklyTargetMinutes = 180;
        store.Save(read);
        File.WriteAllText(testFile, "{corrupt");
        var fallback = store.Load(out recovered);
        Require(recovered && fallback.WeeklyTargetMinutes == 120, "backup recovery");

        var app = new Application();
        var demo = new StudyLog { WeeklyTargetMinutes = 600 };
        var now = DateTimeOffset.UtcNow;
        int localDay = StudyLog.DayIndex(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local).Date);
        demo.Record(now.AddMinutes(-180), now, TimeZoneInfo.Local);
        demo.Routine[localDay] = new DayPlan { Minutes = 240, Start = "19:30", Focus = "Linear algebra" };
        var window = new StudyWindow(demo, null);
        Require(window.Topmost && window.AllowsTransparency, "desktop mascot window");
        Render((FrameworkElement)window.Content, window.Width, Path.Combine(args[0], "preview.png"));
        var settings = new RoutineWindow(demo);
        Render((FrameworkElement)settings.Content, 552, Path.Combine(args[0], "routine.png"), true);
        settings.Close();
        window.Close();
        app.Shutdown();
        Console.WriteLine("Passed study totals, weekly rollover, goal percentage, local storage, recovery and layout.");
        return 0;
    }

    private static void Require(bool result, string text)
    {
        if (!result) throw new InvalidOperationException("Failed: " + text);
    }

    private static void Render(FrameworkElement element, double width, string output, bool opaque = false)
    {
        double height;
        element.Measure(new Size(width, double.PositiveInfinity));
        height = element.DesiredSize.Height;
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)width * 2, (int)Math.Ceiling(height) * 2, 192, 192, PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            Rect bounds = new Rect(0, 0, width, height);
            if (opaque) context.DrawRectangle(StudyDesign.Ink, null, bounds);
            context.DrawRectangle(new VisualBrush(element), null, bounds);
        }
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var file = File.Create(output)) encoder.Save(file);
    }
}
