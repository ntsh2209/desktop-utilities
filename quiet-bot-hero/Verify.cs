using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class Verify
{
    [STAThread]
    private static int Main(string[] args)
    {
        const string youtube = "https://www.youtube.com";
        CheckAddress("  jazz café & rain  ", youtube + "/results?search_query=jazz%20caf%C3%A9%20%26%20rain");
        CheckAddress("https://youtu.be/dQw4w9WgXcQ?t=42", youtube + "/watch?v=dQw4w9WgXcQ&t=42");
        CheckAddress("youtube.com/shorts/dQw4w9WgXcQ", youtube + "/watch?v=dQw4w9WgXcQ");
        CheckAddress("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLdemo&si=tracking",
            youtube + "/watch?v=dQw4w9WgXcQ&list=PLdemo");
        CheckAddress("https://www.youtube.com/playlist?list=PLdemo", youtube + "/playlist?list=PLdemo");
        CheckAddress("https://youtube.com.example/watch?v=dQw4w9WgXcQ", null);
        CheckAddress("https://www.youtube.com@unknown.example/watch?v=dQw4w9WgXcQ", null);
        CheckAddress("file:///C:/example", null);
        CheckAddress(" ", null);
        var app = new Application();
        var window = new HeroWindow(true);
        var child = (FrameworkElement)window.Content;
        var size = new Size(window.Width, window.Height);
        child.Measure(size);
        child.Arrange(new Rect(size));
        child.UpdateLayout();
        if (child.RenderSize != size || !window.Topmost || !window.AllowsTransparency)
            return 1;
        var bitmap = new RenderTargetBitmap((int)size.Width * 2, (int)size.Height * 2, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(child);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(args[0])) encoder.Save(stream);
        Console.WriteLine("Ready: transparent hero window rendered with playback and search controls. Search and direct-link routing passed.");
        window.Close();
        app.Shutdown();
        return 0;
    }

    private static void CheckAddress(string input, string expected)
    {
        string actual = YouTubeAddress.FromInput(input);
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
            throw new InvalidOperationException("Unexpected address for " + input + ": " + actual);
    }
}
