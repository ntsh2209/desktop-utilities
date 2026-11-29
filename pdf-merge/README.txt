PDF Merge for Windows
=====================

1. Extract the entire ZIP into a folder on a 64-bit Windows 10 or 11 PC.
2. Open PDF Merge.exe. Drag two or more PDF files from File Explorer into
   the app, or use Browse PDFs.
3. Check the order in the list. Select a file and use Move up or Move down
   if needed. You can remove files from the list without deleting them.
4. Click Merge & save, choose a filename, then click Open merged PDF if
   you want to review the result.

The app works offline and leaves its input files untouched. Password-protected
PDFs need an unlocked copy. A merged copy does not retain the validity of
digital signatures on the originals.

Keep the engine folder beside the executable. It contains the bundled Python
runtime and pypdf, so you do not need to install Python. Third-party license
notices are in engine.

Desktop app source is included in source/PDFMerge.cs. The merge worker is
engine/merge.py.
