from dataclasses import dataclass
from time import monotonic

import numpy as np
from PIL import Image
from scipy.fft import dctn
from scipy.spatial import cKDTree

from photos import decode


THUMBNAIL_SIZE = 32
MAX_COLOR_DISTANCE = 0.16
MAX_ASPECT_CHANGE = 1.12
MAX_HASH_DISTANCE = 12


@dataclass(frozen=True)
class Fingerprint:
    path: str
    aspect: float
    colors: np.ndarray
    coarse_colors: np.ndarray
    bits: int


def fingerprint(path):
    image = decode(path, 256)
    thumbnail = image.resize((THUMBNAIL_SIZE, THUMBNAIL_SIZE))
    colors = np.asarray(thumbnail, dtype=np.float32) / 255
    coarse = colors.reshape(8, 4, 8, 4, 3).mean(axis=(1, 3)).flatten()
    low_frequencies = dctn(np.asarray(thumbnail.convert("L"), dtype=np.float32),
                           norm="ortho")[:8, :8].flatten()[1:]
    bits = int.from_bytes(np.packbits(low_frequencies > np.median(low_frequencies)).tobytes())
    return Fingerprint(path, image.width / image.height, colors, coarse, bits)


def matches(left, right):
    if max(left.aspect, right.aspect) > MAX_ASPECT_CHANGE * min(left.aspect, right.aspect):
        return False
    distance = np.mean(np.square(left.colors - right.colors))
    return distance <= MAX_COLOR_DISTANCE ** 2 and (
        (left.bits ^ right.bits).bit_count() <= MAX_HASH_DISTANCE or distance <= 0.035 ** 2
    )


def group_similar(fingerprints):
    if len(fingerprints) < 2:
        return
    coarse = np.stack([photo.coarse_colors for photo in fingerprints])
    tree = cKDTree(coarse)
    # Block averaging can only reduce RMS distance, so this search includes every possible match.
    radius = MAX_COLOR_DISTANCE * np.sqrt(coarse.shape[1]) + 1e-6
    assigned = set()
    for index, photo in enumerate(fingerprints):
        if index in assigned:
            continue
        group = [photo]
        for other_index in tree.query_ball_point(coarse[index], radius, return_sorted=True):
            if other_index <= index or other_index in assigned:
                continue
            other = fingerprints[other_index]
            # Require similarity to every member to avoid joining separate scenes through a chain.
            if all(matches(member, other) for member in group):
                group.append(other)
                assigned.add(other_index)
        if len(group) > 1:
            yield [member.path for member in group]


def find_groups(photos, emit):
    by_stars = {}
    for photo in photos:
        by_stars.setdefault(photo["stars"], []).append(photo["path"])
    buckets = [(stars, sorted(paths, key=str.casefold)) for stars, paths in sorted(by_stars.items(), reverse=True)
               if len(paths) > 1]
    total = sum(len(paths) for _, paths in buckets)
    completed, last_update, skipped = 0, 0.0, 0
    groups = []
    for stars, paths in buckets:
        fingerprints = []
        for path in paths:
            try:
                fingerprints.append(fingerprint(path))
            except (OSError, ValueError, Image.DecompressionBombError):
                skipped += 1
            completed += 1
            now = monotonic()
            if completed == total or now - last_update >= 0.12:
                emit("progress", message="提取同星级照片特征", completed=completed, total=total)
                last_update = now
        emit("status", message=f"正在识别 {stars} 星相似照片…")
        groups.extend((stars, group) for group in group_similar(fingerprints))
    return groups, skipped
