using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using PDFMerge;

internal static class Verify
{
    [STAThread]
    private static int Main(string[] args)
    {
        string directory = Path.GetFullPath(args[0]);
        string first = Path.Combine(directory, "B — first.pdf");
        string second = Path.Combine(directory, "A — second.pdf");
        string output = Path.Combine(directory, "Combined 日本語.pdf");
        string bad = Path.Combine(directory, "Bad.pdf");
        string locked = Path.Combine(directory, "Locked.pdf");
        Exception failure = null;
        Application.EnableVisualStyles();
        using (var window = new MergeWindow())
        {
            window.Shown += (sender, eventArgs) =>
            {
                try
                {
                    var files = (ListView)typeof(MergeWindow).GetField("files", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                    var merge = (Button)typeof(MergeWindow).GetField("merge", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                    var up = (Button)typeof(MergeWindow).GetField("up", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                    Assert(!merge.Enabled, "Empty merge disabled");
                    var data = new DataObject(DataFormats.FileDrop, new[] { first, second, first, Path.Combine(directory, "ignore.txt") });
                    var drag = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);
                    typeof(Control).GetMethod("OnDragEnter", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(files, new object[] { drag });
                    Assert(drag.Effect == DragDropEffects.Copy, "Explorer file drop accepted");
                    typeof(Control).GetMethod("OnDragDrop", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(files, new object[] { drag });
                    Assert(files.Items.Count == 2 && (string)files.Items[0].Tag == first && merge.Enabled, "Drop order and duplicate filtering");
                    files.Items[1].Selected = true;
                    up.PerformClick();
                    Assert((string)files.Items[0].Tag == second && files.Items[0].Text == "1", "Reordering updates list");
                    using (var image = new Bitmap(window.Width, window.Height))
                    {
                        window.DrawToBitmap(image, new Rectangle(Point.Empty, window.Size));
                        image.Save(Path.Combine(directory, "interface.png"));
                    }
                    string[] order = files.Items.Cast<ListViewItem>().Select(item => (string)item.Tag).ToArray();
                    Assert(MergeWorker.Run(output, order) == 3, "Merged page count");
                    byte[] success = File.ReadAllBytes(output);
                    ExpectFailure(output, new[] { first, bad }, "Bad.pdf");
                    ExpectFailure(output, new[] { first, locked }, "encrypted");
                    ExpectFailure(first, order, "destination");
                    Assert(success.SequenceEqual(File.ReadAllBytes(output)), "Failed merges preserve existing output");
                    Assert(Directory.GetFiles(directory, ".pdfmerge-*.tmp").Length == 0, "No temporary file left");
                    Console.WriteLine("PASS: file drop, reordering, Unicode paths, three-page merge, corrupt/encrypted inputs, and output safeguards.");
                }
                catch (Exception error) { failure = error; }
                finally { window.BeginInvoke(new Action(window.Close)); }
            };
            Application.Run(window);
        }
        if (failure == null) return 0;
        Console.Error.WriteLine(failure);
        return 1;
    }

    private static void ExpectFailure(string output, string[] inputs, string message)
    {
        try { MergeWorker.Run(output, inputs); }
        catch (IOException error)
        {
            Assert(error.Message.IndexOf(message, StringComparison.OrdinalIgnoreCase) >= 0, "Expected error: " + message);
            return;
        }
        throw new Exception("Expected merge to fail: " + message);
    }

    private static void Assert(bool result, string label)
    {
        if (!result) throw new Exception("Failed: " + label);
    }
}
