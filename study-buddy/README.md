# Study Buddy

Track time spent studying on Windows. Start and stop a session from the widget, and use **Routine** to set a study focus and time goal for each day of the week. The widget compares recorded time with the day's goal. It also supports a custom transparent PNG mascot.

## Build and run

Run from this folder on 64-bit Windows using PowerShell. The build script compiles the app and runs its existing verification program.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
& '.\Study Buddy.exe'
```

The routine and study history are stored locally in `%LOCALAPPDATA%\Study Buddy\study-log.json`. The default mascot assets are included. Regenerating them with `PrepareArt.py` is optional and requires Python and Pillow.
