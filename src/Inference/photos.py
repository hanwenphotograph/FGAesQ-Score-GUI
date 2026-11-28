from functools import lru_cache

from PIL import Image, ImageOps


def decode(path, max_edge):
    with Image.open(path) as source:
        if source.format == "JPEG":
            source.draft("RGB", (max_edge * 2, max_edge * 2))
        oriented = ImageOps.exif_transpose(source)
        oriented.thumbnail((max_edge, max_edge), Image.Resampling.LANCZOS)
        return oriented.convert("RGB")


@lru_cache(maxsize=12)
def load_photo(path):
    return decode(path, 2048)
