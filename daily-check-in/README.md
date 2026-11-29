# Daily Check-In

Keep a daily task list and journal on Windows. Record your focus, completed work, what helped, what to avoid, and your next step. The date picker and Past check-ins show earlier entries. Use My goals for longer-term goals.

## Build and run

In PowerShell, from this folder, compile and open the app.

```powershell
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /target:winexe /optimize+ /out:DailyCheckIn.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.Linq.dll DailyCheckIn.cs
.\DailyCheckIn.exe
```

Changes save automatically. The journal is stored as plain XML at `%LOCALAPPDATA%\DailyCheckIn\journal.xml`, with the previous saved copy at `journal.xml.bak`. Use **Export backup** to save a copy elsewhere. For restore instructions, see the [original user guide](README.txt).
