using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;

class DailyCheckIn : Form {
    readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DailyCheckIn");
    XDocument data;
    DateTimePicker date = new DateTimePicker();
    TextBox[] notes = new TextBox[5];
    string[] keys = { "focus", "completed", "worked", "avoid", "tomorrow" };
    Label status = new Label();
    Label progress = new Label();
    CheckedListBox tasks = new CheckedListBox();
    TextBox newTask = new TextBox();
    TextBox goals = new TextBox();
    ListBox history = new ListBox();
    Timer timer = new Timer();
    bool loading = true, dirty;
    string active;
    string FilePath { get { return Path.Combine(folder, "journal.xml"); } }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("--self-test")) {
            var xml = new XDocument(new XElement("journal", new XElement("goals", "Learn & grow"), new XElement("day", new XAttribute("date", "2026-11-15"), new XElement("worked", "Focus < distractions"))));
            var copy = XDocument.Parse(xml.ToString());
            if (copy.Root.Element("goals").Value != "Learn & grow") throw new Exception("Round trip failed");
            string testFolder=Path.Combine(Path.GetTempPath(),"DailyCheckIn-test-"+Guid.NewGuid().ToString("N"));
            using(var app = new DailyCheckIn(testFolder)) { app.notes[0].Text="Focus & learn"; app.goals.Text="Goal"; app.tasks.Items.Add("Read",true); if(!app.Save()) throw new Exception("Save failed"); }
            using(var app = new DailyCheckIn(testFolder)) { if(app.notes[0].Text!="Focus & learn" || app.goals.Text!="Goal" || !app.tasks.GetItemChecked(0)) throw new Exception("Persistence failed"); app.notes[2].Text="Worked"; if(!app.Save() || !File.Exists(app.FilePath+".bak")) throw new Exception("Backup failed"); app.date.Value=DateTime.Today.AddDays(-1); if(app.notes[0].Text!="") throw new Exception("Date separation failed"); }
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self-test-result.txt"), "PASS: Windows form initialization, save/reopen, goals, task status, date separation and backup creation.");
            return;
        }
        bool first;
        using(var mutex = new System.Threading.Mutex(true, "Local\\DailyCheckInDesktop", out first)) {
            if (!first) { MessageBox.Show("Daily Check-in is already open."); return; }
            Application.Run(new DailyCheckIn());
        }
    }
    DailyCheckIn(string storageFolder = null) {
        if(storageFolder!=null) folder=storageFolder;
        Text = "Daily Check-in"; Size = new Size(960, 830); MinimumSize = new Size(760, 650);
        StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 10); BackColor = Color.FromArgb(245,247,250);
        Directory.CreateDirectory(folder);
        try { data = File.Exists(FilePath) ? XDocument.Load(FilePath) : new XDocument(new XElement("journal")); if(data.Root.Name != "journal") throw new Exception("Invalid journal format"); }
        catch(Exception e) { MessageBox.Show("Your saved journal could not be opened. It will not be overwritten.\n" + e.Message); throw; }
        var layout = new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(24), ColumnCount=1, RowCount=4 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45)); layout.RowStyles.Add(new RowStyle(SizeType.Percent,100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute,35)); Controls.Add(layout);
        layout.Controls.Add(new Label { Text="A little intention. A little reflection.", Font=new Font("Segoe UI",19,FontStyle.Bold), AutoSize=true },0,0);
        var bar = new FlowLayoutPanel { Dock=DockStyle.Fill };
        date.Format=DateTimePickerFormat.Custom; date.CustomFormat="ddd, dd MMM yyyy"; date.Width=210;
        bar.Controls.Add(date); bar.Controls.Add(Button("Today", delegate { date.Value=DateTime.Today; }));
        bar.Controls.Add(Button("Save now", delegate { Save(); })); bar.Controls.Add(Button("Export backup", Export)); layout.Controls.Add(bar,0,1);
        var tabs = new TabControl { Dock=DockStyle.Fill };
        var daily = new TabPage("Daily check-in") { AutoScroll=true, BackColor=Color.White };
        var body = new TableLayoutPanel { Dock=DockStyle.Top, AutoSize=true, ColumnCount=1, Padding=new Padding(14) };
        body.Controls.Add(new Label { Text="What do I need to do?", AutoSize=true, Font=new Font(Font,FontStyle.Bold) });
        var add = new FlowLayoutPanel { Height=40, Dock=DockStyle.Top }; newTask.Width=420;
        add.Controls.Add(newTask); add.Controls.Add(Button("Add task", AddTask)); body.Controls.Add(add);
        tasks.Dock=DockStyle.Top; tasks.Height=120; tasks.CheckOnClick=true; tasks.IntegralHeight=false; tasks.BorderStyle=BorderStyle.FixedSingle; body.Controls.Add(tasks);
        var taskBar = new FlowLayoutPanel { Height=36, Dock=DockStyle.Top }; taskBar.Controls.Add(Button("Remove selected", delegate { if(tasks.SelectedIndex>=0) { tasks.Items.RemoveAt(tasks.SelectedIndex); Changed(); UpdateProgress(); } }));
        progress.AutoSize=true; progress.Padding=new Padding(8,6,0,0); taskBar.Controls.Add(progress); body.Controls.Add(taskBar);
        string[] titles = { "My main focus today", "What I have done / wins", "What worked well?", "What should I avoid or do differently?", "One next step for tomorrow" };
        for(int i=0;i<notes.Length;i++) { body.Controls.Add(new Label { Text=titles[i], AutoSize=true, Margin=new Padding(0,12,0,4), Font=new Font(Font,FontStyle.Bold) }); notes[i]=new TextBox { Multiline=true, AcceptsReturn=true, ScrollBars=ScrollBars.Vertical, Dock=DockStyle.Top, Height=75 }; notes[i].TextChanged += delegate { Changed(); }; body.Controls.Add(notes[i]); }
        daily.Controls.Add(body); tabs.TabPages.Add(daily);
        var goalPage = new TabPage("My goals") { Padding=new Padding(20), BackColor=Color.White };
        goals.Multiline=true; goals.AcceptsReturn=true; goals.ScrollBars=ScrollBars.Vertical; goals.Dock=DockStyle.Fill;
        var hint = new Label { Text="Write your longer-term goals, why they matter, and the next milestone.\nThese goals stay with you across all days.", Dock=DockStyle.Top, Height=60 };
        goalPage.Controls.Add(goals); goalPage.Controls.Add(hint); tabs.TabPages.Add(goalPage);
        var past = new TabPage("Past check-ins") { Padding=new Padding(20), BackColor=Color.White };
        history.Dock=DockStyle.Fill; var pastHint = new Label { Text="Double-click a date to revisit or update its check-in.", Dock=DockStyle.Top, Height=40 }; past.Controls.Add(history); past.Controls.Add(pastHint); tabs.TabPages.Add(past);
        history.DoubleClick += delegate { if(history.SelectedItem!=null) { date.Value=DateTime.ParseExact(history.SelectedItem.ToString(), "yyyy-MM-dd", null); tabs.SelectedIndex=0; } };
        layout.Controls.Add(tabs,0,2); status.AutoSize=true; status.Padding=new Padding(0,9,0,0); layout.Controls.Add(status,0,3);
        goals.Text=(string)data.Root.Element("goals") ?? ""; goals.TextChanged += delegate { Changed(); };
        date.ValueChanged += delegate { if(!Save()) { loading=true; date.Value=DateTime.ParseExact(active,"yyyy-MM-dd",null); loading=false; return; } LoadDay(); };
        tasks.ItemCheck += delegate { if(!loading) { Changed(); if(IsHandleCreated) BeginInvoke((Action)UpdateProgress); } };
        newTask.KeyDown += delegate(object sender, KeyEventArgs e) { if(e.KeyCode==Keys.Enter) { AddTask(null,EventArgs.Empty); e.SuppressKeyPress=true; } };
        timer.Interval=900; timer.Tick += delegate { timer.Stop(); Save(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if(!Save()) e.Cancel=true; };
        LoadDay(); RefreshHistory();
    }
    Button Button(string title, EventHandler action) { var b=new Button { Text=title, AutoSize=true, Height=30, FlatStyle=FlatStyle.Flat, BackColor=Color.White }; b.Click+=action; return b; }
    void AddTask(object sender, EventArgs e) { if(string.IsNullOrWhiteSpace(newTask.Text)) return; tasks.Items.Add(newTask.Text.Trim()); newTask.Clear(); Changed(); UpdateProgress(); newTask.Focus(); }
    void Changed() { if(loading) return; dirty=true; status.Text="Unsaved changes..."; timer.Stop(); timer.Start(); }
    void UpdateProgress() { progress.Text=tasks.CheckedItems.Count + " / " + tasks.Items.Count + " tasks completed"; }
    void LoadDay() { loading=true; active=date.Value.ToString("yyyy-MM-dd"); var day=data.Root.Elements("day").FirstOrDefault(x=>(string)x.Attribute("date")==active); tasks.Items.Clear(); newTask.Clear(); for(int i=0;i<keys.Length;i++) notes[i].Text=day==null ? "" : (string)day.Element(keys[i]) ?? ""; if(day!=null) foreach(var task in day.Elements("task")) tasks.Items.Add(task.Value, (string)task.Attribute("done")=="true"); UpdateProgress(); dirty=false; loading=false; status.Text="Private on this PC  |  Changes save automatically"; }
    bool Save() {
        if(loading || !dirty) return true;
        try {
            var copy=new XDocument(data); copy.Root.SetElementValue("goals",goals.Text);
            var old=copy.Root.Elements("day").FirstOrDefault(x=>(string)x.Attribute("date")==active); if(old!=null) old.Remove();
            var day=new XElement("day",new XAttribute("date",active)); for(int i=0;i<keys.Length;i++) day.Add(new XElement(keys[i],notes[i].Text));
            for(int i=0;i<tasks.Items.Count;i++) day.Add(new XElement("task",new XAttribute("done",tasks.GetItemChecked(i)?"true":"false"),tasks.Items[i].ToString()));
            if(tasks.Items.Count>0 || notes.Any(x=>!string.IsNullOrWhiteSpace(x.Text))) copy.Root.Add(day);
            string temp=FilePath+".tmp"; copy.Save(temp); if(File.Exists(FilePath)) File.Replace(temp,FilePath,FilePath+".bak"); else File.Move(temp,FilePath);
            data=copy; dirty=false; status.Text="Saved at " + DateTime.Now.ToString("HH:mm:ss") + "  |  Private on this PC"; RefreshHistory(); return true;
        } catch(Exception e) { timer.Stop(); status.Text="Save failed. Your changes are still open. Click Save now to retry."; MessageBox.Show("Could not save your check-in.\n"+e.Message,"Save failed"); return false; }
    }
    void RefreshHistory() { history.Items.Clear(); foreach(var d in data.Root.Elements("day").OrderByDescending(x=>(string)x.Attribute("date"))) history.Items.Add((string)d.Attribute("date")); }
    void Export(object sender, EventArgs e) { if(!Save()) return; using(var dialog=new SaveFileDialog { Filter="Journal backup (*.xml)|*.xml", FileName="DailyCheckIn-backup-"+DateTime.Now.ToString("yyyy-MM-dd")+".xml" }) { if(dialog.ShowDialog()==DialogResult.OK) { try { data.Save(dialog.FileName); status.Text="Backup exported."; } catch(Exception ex) { MessageBox.Show(ex.Message,"Export failed"); } } } }
}
