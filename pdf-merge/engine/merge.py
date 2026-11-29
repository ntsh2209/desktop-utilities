"""Local PDF merge worker. Input is an output path followed by source paths."""

import os
from pathlib import Path
import sys
import tempfile
from contextlib import ExitStack

from pypdf import PdfReader, PdfWriter


def merge(output, inputs):
    if len(inputs) < 2:
        raise ValueError("Add at least two PDF files.")
    if output.suffix.lower() != ".pdf":
        raise ValueError("The output filename must end in .pdf.")
    for source in inputs:
        if source.resolve() == output.resolve() or (
            output.exists() and source.exists() and output.samefile(source)
        ):
            raise ValueError("Choose a different filename. The destination is one of the input PDFs.")

    temp_name = None
    try:
        with ExitStack() as files:
            writer = PdfWriter()
            for index, source in enumerate(inputs, start=1):
                try:
                    stream = files.enter_context(source.open("rb"))
                    reader = PdfReader(stream)
                    if reader.is_encrypted:
                        raise ValueError("This PDF is encrypted. Add an unlocked copy.")
                    if not len(reader.pages):
                        raise ValueError("This PDF contains no pages.")
                    if reader.get_fields():
                        reader.add_form_topname(f"File {index}")
                    writer.append(reader)
                except Exception as error:
                    raise ValueError(f"{source.name}: {error}") from error
            with tempfile.NamedTemporaryFile(
                mode="wb", prefix=".pdfmerge-", suffix=".tmp", dir=output.parent, delete=False
            ) as target:
                temp_name = target.name
                writer.write(target)
            pages = len(writer.pages)
        os.replace(temp_name, output)
        temp_name = None
        return pages
    finally:
        if temp_name:
            Path(temp_name).unlink(missing_ok=True)


def main():
    try:
        paths = [Path(item) for item in sys.stdin.buffer.read().decode("utf-8").split("\n") if item]
        if not paths:
            raise ValueError("Choose where to save the merged PDF.")
        print(merge(paths[0], paths[1:]))
        return 0
    except Exception as error:
        message = str(error).replace("\r", " ").replace("\n", " ").strip()
        sys.stderr.buffer.write((message[:1200] + "\n").encode("utf-8", errors="replace"))
        return 1


if __name__ == "__main__":
    sys.exit(main())
