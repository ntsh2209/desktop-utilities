using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WavePair
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow());
        }
    }

    internal sealed class MainWindow : Form
    {
        private static readonly Color Ink = Color.FromArgb(23, 36, 56);
        private static readonly Color Muted = Color.FromArgb(70, 91, 112);
        private static readonly Color Accent = Color.FromArgb(14, 96, 96);
        private readonly ComboBox primary = SpeakerPicker();
        private readonly ComboBox secondary = SpeakerPicker();
        private readonly NumericUpDown delay = new NumericUpDown
        {
            Maximum = 500, Increment = 5, Width = 72, AccessibleName = "Extra delay on second speaker in milliseconds"
        };
        private readonly Button refresh = new Button { Text = "Refresh speakers", AutoSize = true };
        private readonly Button start = new Button { Text = "Start mirroring", AutoSize = true };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(10) };
        private CancellationTokenSource cancellation;
        private bool closing;

        internal MainWindow()
        {
            Text = "WavePair";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(245, 248, 250);
            ForeColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(590, 505);
            MinimumSize = new Size(560, 540);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(23, 18, 23, 18), AutoScroll = true
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var title = Caption("WavePair");
            title.Font = new Font("Segoe UI", 25, FontStyle.Bold);
            AddRow(layout, title);
            AddRow(layout, Caption("Play Windows audio through two speakers.", Muted, 6));

            var settings = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14)
            };
            var bluetooth = new LinkLabel
            {
                Text = "Pair Bluetooth speakers", AutoSize = true, LinkColor = Accent, Margin = new Padding(0, 0, 16, 0)
            };
            var sound = new LinkLabel
            {
                Text = "Open Windows Sound settings", AutoSize = true, LinkColor = Accent,
                Margin = new Padding(0)
            };
            bluetooth.LinkClicked += (sender, args) => OpenSettings("ms-settings:bluetooth", "Settings → Bluetooth & devices");
            sound.LinkClicked += (sender, args) => OpenSettings("ms-settings:sound", "Settings → System → Sound");
            settings.Controls.Add(bluetooth);
            settings.Controls.Add(sound);
            AddRow(layout, settings);

            primary.AccessibleName = "Primary speaker";
            secondary.AccessibleName = "Second speaker";
            AddRow(layout, Caption("Primary speaker · Windows sound output"));
            AddRow(layout, primary);
            AddRow(layout, Caption("Second speaker · mirrored audio"));
            AddRow(layout, secondary);

            var timing = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, WrapContents = false,
                Margin = new Padding(0, 3, 0, 0)
            };
            timing.Controls.Add(new Label
            {
                Text = "Extra delay on second speaker", AutoSize = true, Margin = new Padding(0, 4, 9, 0)
            });
            timing.Controls.Add(delay);
            timing.Controls.Add(new Label { Text = "ms", AutoSize = true, Margin = new Padding(3, 4, 0, 0) });
            AddRow(layout, timing);
            AddRow(layout, Caption("If the second speaker plays early, stop and add delay before restarting.", Muted, 11));

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, WrapContents = false,
                Margin = new Padding(0, 0, 0, 10)
            };
            ConfigureButton(start, true);
            ConfigureButton(refresh, false);
            actions.Controls.Add(start);
            actions.Controls.Add(refresh);
            AddRow(layout, actions);

            status.Margin = new Padding(0);
            status.BackColor = Color.FromArgb(228, 240, 240);
            AddRow(layout, status);

            refresh.Click += (sender, args) => RefreshSpeakers();
            start.Click += async (sender, args) => await StartOrStop();
            primary.SelectedIndexChanged += (sender, args) => UpdateStart();
            secondary.SelectedIndexChanged += (sender, args) => UpdateStart();
            Shown += (sender, args) => RefreshSpeakers();
            FormClosing += (sender, args) =>
            {
                if (cancellation == null)
                    return;
                args.Cancel = true;
                closing = true;
                cancellation.Cancel();
            };
        }

        private static ComboBox SpeakerPicker()
        {
            return new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10), IntegralHeight = false, DropDownHeight = 190
            };
        }

        private static Label Caption(string text, Color? color = null, int bottom = 4)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = color ?? Ink, Margin = new Padding(0, 0, 0, bottom)
            };
        }

        private static void AddRow(TableLayoutPanel layout, Control control)
        {
            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(control, 0, row);
        }

        private static void ConfigureButton(Button button, bool prominent)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Accent;
            button.BackColor = prominent ? Accent : Color.White;
            button.ForeColor = prominent ? Color.White : Accent;
            button.Padding = new Padding(12, 5, 12, 5);
            button.Margin = new Padding(0, 0, 10, 0);
        }

        private void OpenSettings(string uri, string settingsPath)
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
            catch (Exception)
            {
                ShowStatus("Open " + settingsPath + " manually.", true);
            }
        }

        private void RefreshSpeakers()
        {
            var priorSecond = secondary.SelectedItem as Endpoint;
            primary.Items.Clear();
            secondary.Items.Clear();
            try
            {
                var endpoints = WindowsAudio.GetOutputs();
                foreach (var endpoint in endpoints)
                {
                    primary.Items.Add(endpoint);
                    secondary.Items.Add(endpoint);
                    if (endpoint.IsDefault)
                        primary.SelectedItem = endpoint;
                }
                if (primary.SelectedItem == null && primary.Items.Count > 0)
                    primary.SelectedIndex = 0;
                if (priorSecond != null)
                {
                    foreach (var endpoint in endpoints)
                        if (endpoint.Id == priorSecond.Id && endpoint != primary.SelectedItem)
                            secondary.SelectedItem = endpoint;
                }
                ShowStatus(endpoints.Count < 2
                    ? "Connect both speakers in Windows Bluetooth settings, then refresh."
                    : "Choose your two speakers. Set the primary as the Windows sound output.");
            }
            catch (Exception error) { ShowStatus("Could not list Windows audio outputs. " + error.Message, true); }
            UpdateStart();
        }

        private void UpdateStart()
        {
            var first = primary.SelectedItem as Endpoint;
            var second = secondary.SelectedItem as Endpoint;
            start.Enabled = cancellation != null || (first != null && second != null && first.Id != second.Id);
        }

        private void ShowStatus(string text, bool error = false)
        {
            status.Text = text;
            status.ForeColor = error ? Color.FromArgb(134, 44, 28) : Ink;
            status.BackColor = error ? Color.FromArgb(252, 232, 226) : Color.FromArgb(228, 240, 240);
        }

        private async Task StartOrStop()
        {
            if (cancellation != null)
            {
                cancellation.Cancel();
                start.Enabled = false;
                ShowStatus("Stopping…");
                return;
            }
            var first = (Endpoint)primary.SelectedItem;
            var second = (Endpoint)secondary.SelectedItem;
            var session = new CancellationTokenSource();
            cancellation = session;
            int delayMs = (int)delay.Value;
            primary.Enabled = secondary.Enabled = delay.Enabled = refresh.Enabled = false;
            start.Text = "Stop mirroring";
            ShowStatus("Opening both speakers…");

            var progress = new Progress<string>(message =>
            {
                if (cancellation == session && !session.IsCancellationRequested)
                    ShowStatus(message);
            });
            IProgress<string> updates = progress;
            try
            {
                await Task.Run(() => Mirror.Run(first.Id, second.Id, delayMs, session.Token,
                    () => updates.Report("Listening on the primary speaker. Play audio to hear both."),
                    active => updates.Report(active == 1 ? "Mirroring the primary speaker to the second speaker."
                        : "Listening on the primary speaker. Play audio to hear both."), true));
                ShowStatus("Mirroring stopped.");
            }
            catch (Exception error) { ShowStatus(error.Message, true); }
            finally
            {
                cancellation = null;
                session.Dispose();
                if (closing)
                    Close();
                else
                {
                    primary.Enabled = secondary.Enabled = delay.Enabled = refresh.Enabled = true;
                    start.Text = "Start mirroring";
                    UpdateStart();
                }
            }
        }
    }
}
