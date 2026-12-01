from concurrent.futures import ThreadPoolExecutor
from io import BytesIO
from itertools import batched
import json
import os
import struct

from PIL import ExifTags, Image

from photos import decode


def encode_preview(path):
    try:
        image = decode(path, 2560)
        with BytesIO() as buffer:
            image.save(buffer, format="JPEG", quality=90)
            return image.size, buffer.getvalue()
    except (OSError, ValueError, Image.DecompressionBombError):
        return (0, 0), b""


def preload(source, output):
    paths = json.load(source)
    workers = min(4, os.process_cpu_count() or 1)
    with ThreadPoolExecutor(max_workers=workers) as pool:
        for batch in batched(paths, workers):
            for (width, height), data in pool.map(encode_preview, batch):
                output.write(struct.pack("<III", len(data), width, height))
                output.write(data)
                output.flush()


def oriented_size(path):
    try:
        with Image.open(path) as image:
            width, height = image.size
            if image.getexif().get(ExifTags.Base.Orientation) in (5, 6, 7, 8):
                return height, width
            return width, height
    except (OSError, ValueError, SyntaxError, Image.DecompressionBombError):
        return 0, 0


def write_sizes(source, output):
    for path in json.load(source):
        output.write(struct.pack("<II", *oriented_size(path)))
