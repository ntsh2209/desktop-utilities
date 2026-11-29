# PDF Merge

Combine two or more PDFs offline. Add files by dragging them in or using **Browse PDFs**, adjust their order, then choose **Merge and save**. The originals stay intact. Unlock password-protected inputs before merging. Digital signatures on originals do not carry over to the merged copy.

## Build and run

Use 64-bit Windows, Python 3.12 with pip, and Windows PowerShell. From this folder, run the setup below. It creates a local Python environment and installs the PDF library into that environment.

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ '/out:PDF Merge.exe' /r:System.Windows.Forms.dll /r:System.Drawing.dll source\PDFMerge.cs
& '.\PDF Merge.exe'
```

Keep the `engine` folder and the `.venv` folder beside the executable. Once the dependency is installed, merging runs locally. The app can also use an embeddable Python installation at `engine\python.exe` when pypdf is available to that interpreter.
