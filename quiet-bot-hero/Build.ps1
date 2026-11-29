$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$metadata = Join-Path $env:WINDIR 'System32/WinMetadata'
$refs = @(
    "/r:$framework/WPF/WindowsBase.dll"
    "/r:$framework/WPF/PresentationCore.dll"
    "/r:$framework/WPF/PresentationFramework.dll"
    "/r:$framework/System.Xaml.dll"
    "/r:$framework/System.Runtime.dll"
    "/r:$framework/System.Runtime.WindowsRuntime.dll"
    "/r:$metadata/Windows.Foundation.winmd"
    "/r:$metadata/Windows.Media.winmd"
)
$compiler = Join-Path $framework 'csc.exe'
& $compiler /nologo /optimize+ /target:winexe '/out:Quiet Bot Hero.exe' /win32icon:hero.ico /resource:hero.png,hero.png /resource:hero.ico,hero.ico @refs ChromeMedia.cs HeroWindow.cs YouTubeAddress.cs
exit $LASTEXITCODE
