"""Remove baked-in checkerboard backgrounds from product photos.

The source PNGs from the stock site are indexed images with a drawn
white/light-grey checkerboard.  We flood fill the checker pattern from
the borders so that genuinely white areas *inside* a shoe stay opaque.
"""

from __future__ import annotations

import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

SRC = Path(r"C:\Users\marat\Desktop\ilnar\SneakerStore\wwwroot\images\products")
BACKUP = Path(r"C:\Users\marat\Desktop\ilnar\image-backups")
MAX_WIDTH = 900
PADDING = 12


def is_background(pixel: tuple[int, int, int, int]) -> bool:
    r, g, b, _ = pixel
    return min(r, g, b) >= 214 and max(r, g, b) - min(r, g, b) <= 14


def clean(path: Path) -> tuple[int, int, int, int]:
    image = Image.open(path).convert("RGBA")
    width, height = image.size
    pixels = image.load()
    visited = bytearray(width * height)
    queue: deque[tuple[int, int]] = deque()

    def push(x: int, y: int) -> None:
        index = y * width + x
        if visited[index]:
            return
        visited[index] = 1
        if is_background(pixels[x, y]):
            queue.append((x, y))

    for x in range(width):
        push(x, 0)
        push(x, height - 1)
    for y in range(height):
        push(0, y)
        push(width - 1, y)

    removed = 0
    while queue:
        x, y = queue.popleft()
        pixels[x, y] = (0, 0, 0, 0)
        removed += 1
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1),
                       (1, 1), (1, -1), (-1, 1), (-1, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < width and 0 <= ny < height:
                push(nx, ny)

    # Remove anti-aliasing speckles and detached soft shadows that
    # still contain the baked checkerboard.  Colourful large islands
    # (e.g. the second shoe in a pair) are kept.
    data = np.array(image).astype(np.int16)
    rgb = data[:, :, :3]
    mask = data[:, :, 3] > 8
    labels, count = ndimage.label(mask, structure=np.ones((3, 3), dtype=int))
    if count > 0:
        sizes = ndimage.sum(mask, labels, range(1, count + 1))
        largest_label = int(np.argmax(sizes)) + 1
        largest = float(sizes[largest_label - 1])
        keep = np.zeros(count + 1, dtype=bool)
        keep[largest_label] = True
        for label in range(1, count + 1):
            if label == largest_label:
                continue
            size = float(sizes[label - 1])
            if size < max(300.0, largest * 0.15):
                continue
            ys, xs = np.where(labels == label)
            colors = rgb[ys, xs]
            brightness = colors.mean()
            saturation = colors.max(axis=1) - colors.min(axis=1)
            if brightness > 190 and saturation.mean() < 30:
                continue  # desaturated shadow / reflection
            keep[label] = True
        data[:, :, 3] = np.where(keep[labels], data[:, :, 3], 0)

    # Trim the 1–2 px halo of background blended into the shoe edge.
    alpha = data[:, :, 3] > 24
    alpha = ndimage.binary_erosion(alpha, structure=np.ones((3, 3), dtype=bool), iterations=2)
    alpha = ndimage.binary_dilation(alpha, structure=np.ones((3, 3), dtype=bool), iterations=1)
    alpha = ndimage.gaussian_filter(alpha.astype(np.float32), sigma=0.55)
    data[:, :, 3] = np.clip(alpha * 255, 0, 255).astype(np.uint8)
    image = Image.fromarray(data.astype(np.uint8), "RGBA")

    # Crop away thin reflection trails: only rows/columns that contain a
    # meaningful slice of the shoe (not a 2–30 px checkerboard smear).
    alpha_values = np.array(image)[:, :, 3] > 16
    row_counts = alpha_values.sum(axis=1)
    col_counts = alpha_values.sum(axis=0)
    row_threshold = max(8, row_counts.max() * 0.12)
    col_threshold = max(8, col_counts.max() * 0.12)
    rows = np.where(row_counts >= row_threshold)[0]
    cols = np.where(col_counts >= col_threshold)[0]
    if rows.size and cols.size:
        top, bottom = int(rows[0]), int(rows[-1]) + 1
        left, right = int(cols[0]), int(cols[-1]) + 1
        left = max(0, left - PADDING // 3)
        top = max(0, top - PADDING // 3)
        right = min(image.width, right + PADDING // 3)
        bottom = min(image.height, bottom + PADDING // 3)
        image = image.crop((left, top, right, bottom))

    if image.width > MAX_WIDTH:
        ratio = MAX_WIDTH / image.width
        image = image.resize(
            (MAX_WIDTH, max(1, round(image.height * ratio))),
            Image.LANCZOS,
        )

    image.save(path, "PNG", optimize=True)
    return image.width, image.height, removed, width * height


def main() -> int:
    BACKUP.mkdir(parents=True, exist_ok=True)
    files = sorted(SRC.glob("*.png"))
    if not files:
        print("No PNG files found", file=sys.stderr)
        return 1

    for path in files:
        backup = BACKUP / path.name
        if not backup.exists():
            backup.write_bytes(path.read_bytes())
        w, h, removed, total = clean(path)
        print(f"{path.name:26} {w}x{h}  removed={removed / total:6.1%}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())