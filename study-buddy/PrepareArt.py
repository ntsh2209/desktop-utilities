from pathlib import Path
import sys

from PIL import Image

source = Path(sys.argv[1])
art = Image.open(source).convert("RGBA")
alpha = art.getchannel("A")
if alpha.getextrema() != (0, 255):
    raise ValueError("The study mascot must have a transparent background.")

bounds = alpha.point(lambda value: 255 if value >= 100 else 0).getbbox()
if bounds is None:
    raise ValueError("No foreground was found.")
left, top, right, bottom = bounds
art = art.crop((max(0, left - 6), max(0, top - 6), min(art.width, right + 6), min(art.height, bottom + 6)))
art.thumbnail((512, 512), Image.Resampling.LANCZOS)
art.save("buddy.png", optimize=True)

icon = Image.new("RGBA", (256, 256))
art.thumbnail((244, 244), Image.Resampling.LANCZOS)
icon.alpha_composite(art, ((256 - art.width) // 2, (256 - art.height) // 2))
icon.save("buddy.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
