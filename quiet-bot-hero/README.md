# Quiet Bot Hero

A floating Windows widget that controls the active Chrome media session. Drag the mascot to move the widget, use the pin to control whether it stays on top, and use the playback controls while Chrome is playing a video. The search panel opens YouTube searches or supported video links in Chrome.

## Build and run

Use a 64-bit Windows 10 or 11 installation with the Windows Media Control API and desktop Chrome. Run from this folder in PowerShell.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
& '.\Quiet Bot Hero.exe'
```

Available playback buttons depend on what the active Chrome media session supports. If the widget cannot find a session, open a regular YouTube video in Chrome and start playback.
