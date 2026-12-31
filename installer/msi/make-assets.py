"""Optional artwork regeneration. Requires Pillow; build uses checked-in assets."""
from pathlib import Path
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = HERE / "assets"
OUT.mkdir(exist_ok=True)
mark = Image.open(ROOT / "docs/branding/contextspool-mark-1024.png").convert("RGBA")
mark = mark.crop(mark.getbbox())
icon = Image.open(ROOT / "docs/branding/contextspool.ico")
icon.save(OUT / "contextspool.ico", sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
banner = Image.new("RGB", (493, 58), "#f1f7f5")
ImageDraw.Draw(banner).line((0, 57, 492, 57), fill="#168871")
small = mark.copy()
small.thumbnail((44, 44), Image.Resampling.LANCZOS)
banner.paste(small, (435, 7), small)
banner.save(OUT / "banner.bmp")
dialog = Image.new("RGB", (493, 312), "white")
draw = ImageDraw.Draw(dialog)
for y in range(312):
    draw.line((0, y, 163, y), fill=(10 + y//40, 28 + y//22, 36 + y//24))
large = mark.copy()
large.thumbnail((122, 122), Image.Resampling.LANCZOS)
dialog.paste(large, ((164-large.width)//2, (312-large.height)//2), large)
draw.line((163, 0, 163, 311), fill="#168871", width=2)
dialog.save(OUT / "dialog.bmp")
license_text = (ROOT / "LICENSE").read_text(encoding="utf-8")
def escape_rtf(text):
    return text.replace("\\", "\\\\").replace("{", "\\{").replace("}", "\\}").replace("\n", "\\par\n")
(OUT / "license.rtf").write_text("{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0 Segoe UI;}}\\f0\\fs18 " + escape_rtf(license_text) + "}", encoding="ascii")
