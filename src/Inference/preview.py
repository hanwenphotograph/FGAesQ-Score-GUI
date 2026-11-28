import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from photos import decode


if __name__ == "__main__":
    image = decode(sys.argv[1], 1440)
    image.save(sys.stdout.buffer, format="JPEG", quality=88)
