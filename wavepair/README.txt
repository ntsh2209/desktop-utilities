WavePair for Windows 10 and 11
=============================

Extract the ZIP, then open WavePair.exe. The app runs with standard Windows
audio drivers and requires no installation or administrator rights.

1. Pair and connect both speakers in Windows Bluetooth settings. Both must
   appear as output devices in Settings > System > Sound.
2. Under Output in Windows Sound settings, select the first speaker. This is
   where your PC will play its audio normally.
3. In WavePair, click Refresh speakers. Select that same output as Primary
   speaker and the other device as Second speaker. Use the stereo playback
   entry if Windows lists both a stereo and a hands-free entry.
4. Click Start mirroring and play audio on the PC. Leave WavePair running.
   Stop mirroring or close WavePair to return to playback on the primary alone.

If you hear an echo
-------------------
Bluetooth speakers can have different buffering and playback delays. Start
with zero extra delay. If the second speaker plays early, stop mirroring, add
delay to the second speaker in 5 or 10 ms steps, and start again. If the second
already plays late at zero, try swapping which device is the Windows output.
WavePair cannot make a speaker play earlier or guarantee tight sync on two
independent Bluetooth devices.

If you hear only one speaker
----------------------------
Confirm each speaker plays individually and that Windows keeps both connected.
Restart mirroring after changing devices or reconnecting. In Windows Volume
mixer, set the audio app's output to Default or to your primary speaker. Use
shared-mode playback. Protected content may be unavailable to Windows loopback.

Source and rebuild
------------------
The source folder contains the three C# files used for the supplied executable.
Using the Windows .NET Framework 4.x compiler, run this from the extracted
folder in PowerShell:

  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /out:WavePair.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll source\Program.cs source\WindowsAudio.cs source\Mirror.cs
