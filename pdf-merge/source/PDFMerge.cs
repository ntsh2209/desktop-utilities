using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PDFMerge
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MergeWindow());
        }
    }

    internal static class MergeWorker
    {
        internal static int Run(string output, string[] sources)
        {
            string appFolder = AppDomain.CurrentDomain.BaseDirectory;
            string runtime = Path.Combine(appFolder, "engine");
            string interpreter = Path.Combine(runtime, "python.exe");
            if (!File.Exists(interpreter))
                interpreter = Path.Combine(appFolder, ".venv", "Scripts", "python.exe");
            var settings = new ProcessStartInfo
            {
                FileName = interpreter,
                Arguments = "-I -B -X utf8 merge.py",
                WorkingDirectory = runtime,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var process = Process.Start(settings))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                byte[] payload = Encoding.UTF8.GetBytes(output + "\n" + string.Join("\n", sources));
                using (var input = process.StandardInput.BaseStream)
                    input.Write(payload, 0, payload.Length);
                process.WaitForExit();
                string errors = stderr.GetAwaiter().GetResult();
                string result = stdout.GetAwaiter().GetResult();
                int pages;
                if (process.ExitCode == 0 && int.TryParse(result.Trim(), out pages))
                    return pages;
                var detail = errors.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
                throw new IOException(detail ?? "The merge engine could not finish.");
            }
        }
    }

    internal sealed class MergeWindow : Form
    {
        private static readonly Color Ink = Color.FromArgb(28, 41, 58);
        private static readonly Color Muted = Color.FromArgb(78, 94, 112);
        private static readonly Color Accent = Color.FromArgb(155, 58, 38);
        private static readonly Color Paper = Color.FromArgb(249, 248, 246);
        private readonly ListView files = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            AccessibleName = "PDF files in merge order", Margin = new Padding(0)
        };
        private readonly Button add = ActionButton("Browse PDFs…");
        private readonly Button up = ActionButton("Move up");
        private readonly Button down = ActionButton("Move down");
        private readonly Button remove = ActionButton("Remove");
        private readonly Button clear = ActionButton("Clear list");
        private readonly Button merge = ActionButton("Merge and save…", true);
        private readonly Button open = ActionButton("Open merged PDF");
        private readonly Label status = new Label
        {
            AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(10),
            Margin = new Padding(0), AutoEllipsis = true
        };
        private readonly ToolTip tooltip = new ToolTip();
        private readonly Panel dropZone;
        private bool busy;
        private string lastOutput;

        internal MergeWindow()
        {
            Text = "PDF Merge";
            Font = new Font("Segoe UI", 10);
            ForeColor = Ink;
            BackColor = Paper;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(760, 560);
            MinimumSize = new Size(670, 515);
            StartPosition = FormStartPosition.CenterScreen;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(24)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            var title = new Label
            {
                Text = "PDF Merge", AutoSize = true, ForeColor = Ink,
                Font = new Font("Segoe UI", 26, FontStyle.Bold), Margin = new Padding(0, 0, 0, 14)
            };
            layout.Controls.Add(title, 0, 0);

            dropZone = new Panel
            {
                BackColor = Color.FromArgb(250, 234, 224), Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 13), Padding = new Padding(12)
            };
            var dropContents = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0)
            };
            dropContents.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dropContents.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dropContents.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            dropZone.Controls.Add(dropContents);
            dropContents.Controls.Add(new Label
            {
                Text = "Drop PDFs here", AutoSize = true, Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI", 15, FontStyle.Bold), Margin = new Padding(0)
            }, 0, 0);
            add.Anchor = AnchorStyles.Right;
            add.Margin = new Padding(0);
            dropContents.Controls.Add(add, 1, 0);
            layout.Controls.Add(dropZone, 0, 1);

            files.Columns.Add("#", 40);
            files.Columns.Add("PDF file", 245);
            files.Columns.Add("Folder", 300);
            files.ShowItemToolTips = true;
            files.SizeChanged += (sender, args) =>
            {
                int width = Math.Max(300, files.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
                files.Columns[1].Width = (int)((width - 40) * 0.43);
                files.Columns[2].Width = width - 40 - files.Columns[1].Width;
            };
            layout.Controls.Add(files, 0, 2);
            layout.Controls.Add(ButtonRow(up, down, remove, clear), 0, 3);
            layout.Controls.Add(ButtonRow(merge, open), 0, 4);
            layout.Controls.Add(status, 0, 5);

            add.Click += (sender, args) => Browse();
            up.Click += (sender, args) => MoveSelection(-1);
            down.Click += (sender, args) => MoveSelection(1);
            remove.Click += (sender, args) => RemoveSelected();
            clear.Click += (sender, args) =>
            {
                files.Items.Clear();
                UpdateButtons();
                ShowCount();
            };
            merge.Click += async (sender, args) => await SaveMerged();
            open.Click += (sender, args) => OpenResult();
            files.SelectedIndexChanged += (sender, args) => UpdateButtons();
            files.KeyDown += (sender, args) =>
            {
                if (!busy && args.KeyCode == Keys.Delete)
                {
                    RemoveSelected();
                    args.SuppressKeyPress = true;
                }
            };
            FormClosing += (sender, args) =>
            {
                if (busy)
                {
                    args.Cancel = true;
                    SetStatus("Please wait for the merge to finish before closing.");
                }
            };
            EnableFileDrop(this);
            UpdateButtons();
            ShowCount();
        }

        private static Button ActionButton(string caption, bool primary = false)
        {
            var button = new Button
            {
                Text = caption, AutoSize = true, FlatStyle = FlatStyle.Flat,
                ForeColor = primary ? Color.White : Ink, BackColor = primary ? Accent : Color.White,
                Padding = new Padding(12, 4, 12, 4), Margin = new Padding(0, 0, 8, 0)
            };
            button.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(207, 207, 202);
            return button;
        }

        private static FlowLayoutPanel ButtonRow(params Button[] actions)
        {
            var row = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 9, 0, 0)
            };
            row.Controls.AddRange(actions);
            return row;
        }

        private void EnableFileDrop(Control target)
        {
            target.AllowDrop = true;
            target.DragEnter += (sender, args) =>
            {
                if (busy || args.Data == null || !args.Data.GetDataPresent(DataFormats.FileDrop))
                    return;
                args.Effect = DragDropEffects.Copy;
                dropZone.BackColor = Color.FromArgb(248, 215, 197);
            };
            target.DragLeave += (sender, args) => dropZone.BackColor = Color.FromArgb(250, 234, 224);
            target.DragDrop += (sender, args) =>
            {
                dropZone.BackColor = Color.FromArgb(250, 234, 224);
                if (!busy && args.Data != null && args.Data.GetData(DataFormats.FileDrop) is string[])
                    AddFiles((string[])args.Data.GetData(DataFormats.FileDrop));
            };
            foreach (Control child in target.Controls)
                EnableFileDrop(child);
        }

        private void Browse()
        {
            using (var dialog = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf", Multiselect = true, Title = "Add PDF files", CheckFileExists = true
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    AddFiles(dialog.FileNames);
            }
        }

        private void AddFiles(string[] paths)
        {
            var seen = new HashSet<string>(files.Items.Cast<ListViewItem>().Select(item => (string)item.Tag),
                StringComparer.OrdinalIgnoreCase);
            int ignored = 0;
            foreach (string path in paths)
            {
                if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(path) || !seen.Add(path))
                {
                    ignored++;
                    continue;
                }
                var item = new ListViewItem((files.Items.Count + 1).ToString()) { Tag = path, ToolTipText = path };
                item.SubItems.Add(Path.GetFileName(path));
                item.SubItems.Add(Path.GetDirectoryName(path));
                files.Items.Add(item);
            }
            UpdateButtons();
            ShowCount(ignored);
        }

        private int Selection
        {
            get { return files.SelectedIndices.Count == 0 ? -1 : files.SelectedIndices[0]; }
        }

        private void MoveSelection(int direction)
        {
            int index = Selection;
            int destination = index + direction;
            if (index < 0 || destination < 0 || destination >= files.Items.Count)
                return;
            var item = files.Items[index];
            files.Items.RemoveAt(index);
            files.Items.Insert(destination, item);
            NumberRows();
            files.Focus();
            item.Selected = item.Focused = true;
            item.EnsureVisible();
            UpdateButtons();
        }

        private void RemoveSelected()
        {
            int index = Selection;
            if (index < 0)
                return;
            files.Items.RemoveAt(index);
            NumberRows();
            if (files.Items.Count > 0)
                files.Items[Math.Min(index, files.Items.Count - 1)].Selected = true;
            UpdateButtons();
            ShowCount();
        }

        private void NumberRows()
        {
            for (int index = 0; index < files.Items.Count; index++)
                files.Items[index].Text = (index + 1).ToString();
        }

        private void UpdateButtons()
        {
            int selected = Selection;
            add.Enabled = files.Enabled = !busy;
            up.Enabled = !busy && selected > 0;
            down.Enabled = !busy && selected >= 0 && selected < files.Items.Count - 1;
            remove.Enabled = !busy && selected >= 0;
            clear.Enabled = !busy && files.Items.Count > 0;
            merge.Enabled = !busy && files.Items.Count >= 2;
            open.Visible = lastOutput != null;
            open.Enabled = !busy && lastOutput != null;
        }

        private void SetStatus(string message, bool error = false, string detail = null)
        {
            status.Text = message;
            tooltip.SetToolTip(status, detail ?? message);
            status.ForeColor = error ? Accent : Muted;
            status.BackColor = error ? Color.FromArgb(250, 234, 224) : Color.FromArgb(237, 239, 240);
        }

        private void ShowCount(int ignored = 0)
        {
            int count = files.Items.Count;
            string text = count < 2 ? "Add at least two PDFs."
                : count + " PDFs ready. Pages will follow the order shown above.";
            if (ignored > 0)
                text += " Skipped " + ignored + " duplicate or unsupported " + (ignored == 1 ? "item." : "items.");
            SetStatus(text);
        }

        private async Task SaveMerged()
        {
            if (busy || files.Items.Count < 2)
                return;
            string[] inputs = files.Items.Cast<ListViewItem>().Select(item => (string)item.Tag).ToArray();
            string output;
            using (var dialog = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf", DefaultExt = "pdf", AddExtension = true,
                FileName = "Merged.pdf", InitialDirectory = Path.GetDirectoryName(inputs[0]), OverwritePrompt = true,
                Title = "Save merged PDF", CheckPathExists = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                output = dialog.FileName;
            }
            busy = true;
            UpdateButtons();
            SetStatus("Merging " + inputs.Length + " PDFs…");
            try
            {
                int pages = await Task.Run(() => MergeWorker.Run(output, inputs));
                lastOutput = output;
                SetStatus("Saved " + Path.GetFileName(output) + " · " + pages + (pages == 1 ? " page" : " pages"), detail: output);
            }
            catch (Exception error)
            {
                SetStatus("Merge failed. " + error.Message, true);
            }
            finally
            {
                busy = false;
                UpdateButtons();
            }
        }

        private void OpenResult()
        {
            try { Process.Start(new ProcessStartInfo(lastOutput) { UseShellExecute = true }); }
            catch (Exception error) { SetStatus("Could not open the PDF. " + error.Message, true); }
        }
    }
}
