$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$refs = @(
    '/r:System.Runtime.Serialization.dll',
    "/r:$framework/WPF/WindowsBase.dll",
    "/r:$framework/WPF/PresentationFramework.dll",
    "/r:$framework/WPF/PresentationCore.dll",
    "/r:$framework/System.Xaml.dll"
)
$sources = @('.\StudyLog.cs', '.\StudyDesign.cs', '.\RoutineWindow.cs', '.\StudyWindow.cs')
$compiler = Join-Path $framework 'csc.exe'
& $compiler /nologo /warnaserror /optimize+ /target:winexe /main:StudyBuddyApp '/out:Study Buddy.exe' /win32icon:buddy.ico /resource:buddy.png,buddy.png /resource:buddy.ico,buddy.ico @refs @sources
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $compiler /nologo /warnaserror /target:exe /main:VerifyStudy /out:VerifyStudy.exe /resource:buddy.png,buddy.png /resource:buddy.ico,buddy.ico @refs @sources .\VerifyStudy.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
.\VerifyStudy.exe ([System.IO.Path]::GetTempPath())
exit $LASTEXITCODE
