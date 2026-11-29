# WavePair

Mirror the audio playing on your default Windows output to a second device. WavePair uses Windows audio loopback and works with devices that appear as Windows sound outputs, including paired Bluetooth speakers.

## Build

Run this from the app folder in PowerShell.

```powershell
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /target:winexe /optimize+ /out:WavePair.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll source\Program.cs source\WindowsAudio.cs source\Mirror.cs
```

## Use

1. Connect both outputs in Windows and set one as the default sound output.
2. Open `WavePair.exe`, click **Refresh speakers**, and select the default output as **Primary speaker**.
3. Select the other output as **Second speaker**, then click **Start mirroring**.
4. If the second speaker plays early, stop mirroring and add delay to it in small steps. If it already plays late at zero, try swapping the two outputs.

Bluetooth devices buffer audio independently, so tight synchronization depends on the devices. Protected audio may be unavailable to loopback. See the [original user guide](README.txt) for troubleshooting.
