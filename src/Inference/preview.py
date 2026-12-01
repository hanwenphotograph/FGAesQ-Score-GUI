import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from photos import decode


if __name__ == "__main__":
    if sys.argv[1] == "--batch":
        from preview_batch import preload

        preload(sys.stdin, sys.stdout.buffer)
    elif sys.argv[1] == "--sizes":
        from preview_batch import write_sizes

        write_sizes(sys.stdin, sys.stdout.buffer)
    else:
        image = decode(sys.argv[1], 1440)
        image.save(sys.stdout.buffer, format="JPEG", quality=88)
