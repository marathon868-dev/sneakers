"""Create clean transparent product cut-outs with rembg.

The stock PNGs ship with a painted checkerboard; a plain colour key
leaves shadows and fringes.  rembg's U2-Net segmentation gives a clean
alpha channel for every shoe.
"""

from pathlib import Path

from PIL import Image
from rembg import remove

SRC = Path(r"C:\Users\marat\Desktop\ilnar\image-backups")
DST = Path(r"C:\Users\marat\Desktop\ilnar\SneakerStore\wwwroot\images\products")
MAX_WIDTH = 900
PADDING = 14


def main() -> int:
    DST.mkdir(parents=True, exist_ok=True)
    files = sorted(SRC.glob("*.png"))
    for path in files:
        image = Image.open(path).convert("RGBA")
        cutout = remove(image, post_process_mask=True)

        bbox = cutout.getchannel("A").getbbox()
        if bbox:
            left, top, right, bottom = bbox
            cutout = cutout.crop((
                max(0, left - PADDING),
                max(0, top - PADDING),
                min(cutout.width, right + PADDING),
                min(cutout.height, bottom + PADDING),
            ))

        if cutout.width > MAX_WIDTH:
            ratio = MAX_WIDTH / cutout.width
            cutout = cutout.resize(
                (MAX_WIDTH, max(1, round(cutout.height * ratio))),
                Image.LANCZOS,
            )

        cutout.save(DST / path.name, "PNG", optimize=True)
        print(f"{path.name:26} {cutout.width}x{cutout.height}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())