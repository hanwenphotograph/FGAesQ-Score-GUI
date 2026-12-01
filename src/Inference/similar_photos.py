from bisect import bisect_left, bisect_right
from dataclasses import dataclass
from datetime import datetime, timedelta
from time import monotonic

import numpy as np
from PIL import ExifTags, Image
from scipy.fft import dctn
from scipy.spatial import cKDTree

from photos import decode
from similarity_alignment import ALIGNMENT_EDGE, AlignmentImage, aligned_distance


THUMBNAIL_SIZE = 32
MAX_COLOR_DISTANCE = 0.16
MAX_ASPECT_CHANGE = 1.12
MAX_HASH_DISTANCE = 12
MAX_BURST_GAP = timedelta(seconds=12)
MAX_BURST_COLOR_DISTANCE = 0.23
MAX_BURST_HASH_DISTANCE = 24
MAX_ALIGNMENT_GAP = timedelta(seconds=60)


@dataclass(frozen=True)
class Fingerprint:
    path: str
    aspect: float
    colors: np.ndarray
    coarse_colors: np.ndarray
    bits: int
    captured_at: datetime | None
    alignment: AlignmentImage


def capture_time(image):
    try:
        exif = image.getexif().get_ifd(ExifTags.IFD.Exif)
        return datetime.strptime(exif.get(ExifTags.Base.DateTimeOriginal), "%Y:%m:%d %H:%M:%S")
    except (OSError, TypeError, ValueError):
        return None


def fingerprint(path):
    image = decode(path, ALIGNMENT_EDGE)
    thumbnail = image.resize((THUMBNAIL_SIZE, THUMBNAIL_SIZE))
    colors = np.asarray(thumbnail, dtype=np.float32) / 255
    coarse = colors.reshape(8, 4, 8, 4, 3).mean(axis=(1, 3)).flatten()
    low_frequencies = dctn(np.asarray(thumbnail.convert("L"), dtype=np.float32),
                           norm="ortho")[:8, :8].flatten()[1:]
    bits = int.from_bytes(np.packbits(low_frequencies > np.median(low_frequencies)).tobytes())
    return Fingerprint(path, image.width / image.height, colors, coarse, bits, capture_time(image),
                       AlignmentImage(np.asarray(image.convert("L"))))


def matched_distance(left, right):
    gap = abs(left.captured_at - right.captured_at) if left.captured_at and right.captured_at else None
    if max(left.aspect, right.aspect) <= MAX_ASPECT_CHANGE * min(left.aspect, right.aspect):
        distance = float(np.mean(np.square(left.colors - right.colors)))
        hash_distance = (left.bits ^ right.bits).bit_count()
        if distance <= MAX_COLOR_DISTANCE ** 2 and (hash_distance <= MAX_HASH_DISTANCE or distance <= 0.035 ** 2):
            return distance
        if (gap is not None and gap <= MAX_BURST_GAP and distance <= MAX_BURST_COLOR_DISTANCE ** 2
                and hash_distance <= MAX_BURST_HASH_DISTANCE):
            return distance
    if gap is not None and gap <= MAX_ALIGNMENT_GAP:
        return aligned_distance(left.alignment, right.alignment)
    return None


def candidate_pairs(fingerprints):
    coarse = np.stack([photo.coarse_colors for photo in fingerprints])
    tree = cKDTree(coarse)
    # Block averaging can only reduce RMS distance, so this search covers the thumbnail rules.
    radius = MAX_BURST_COLOR_DISTANCE * np.sqrt(coarse.shape[1]) + 1e-6
    by_time = sorted((photo.captured_at, index) for index, photo in enumerate(fingerprints)
                     if photo.captured_at is not None)
    timestamps = [timestamp for timestamp, _ in by_time]
    for index, photo in enumerate(fingerprints):
        nearby = {other for other in tree.query_ball_point(coarse[index], radius) if other > index}
        if (timestamp := photo.captured_at) is not None:
            first = bisect_left(timestamps, -MAX_ALIGNMENT_GAP, key=lambda value: value - timestamp)
            last = bisect_right(timestamps, MAX_ALIGNMENT_GAP, key=lambda value: value - timestamp)
            nearby.update(other for _, other in by_time[first:last] if other > index)
        yield index, nearby


def group_similar(fingerprints):
    if len(fingerprints) < 2:
        return
    neighbors = [{index} for index in range(len(fingerprints))]
    matches = []
    for index, candidates in candidate_pairs(fingerprints):
        for other_index in candidates:
            distance = matched_distance(fingerprints[index], fingerprints[other_index])
            if distance is not None:
                neighbors[index].add(other_index)
                neighbors[other_index].add(index)
                matches.append((distance, index, other_index))

    groups = {index: {index} for index in range(len(fingerprints))}
    membership = list(groups)
    # An anchor must directly match every group member, even when two members differ in framing.
    matches.sort()
    for _, left, right in matches:
        left, right = membership[left], membership[right]
        if left == right:
            continue
        if len(groups[left]) < len(groups[right]):
            left, right = right, left
        combined = groups[left] | groups[right]
        if any(combined <= neighbors[photo] for photo in combined):
            groups[left] = combined
            for photo in groups.pop(right):
                membership[photo] = left

    for group in sorted(groups.values(), key=min):
        if len(group) > 1:
            yield [fingerprints[photo].path for photo in sorted(group)]


def find_groups(stars, emit):
    total = len(stars)
    if total < 2:
        return [], 0
    fingerprints = []
    last_update, skipped = 0.0, 0
    for completed, path in enumerate(sorted(stars, key=str.casefold), start=1):
        try:
            fingerprints.append(fingerprint(path))
        except (OSError, ValueError, Image.DecompressionBombError):
            skipped += 1
        now = monotonic()
        if completed == total or now - last_update >= 0.12:
            emit("progress", message="提取照片特征", completed=completed, total=total)
            last_update = now
    emit("status", message="正在识别相似照片…")
    groups = [(max(stars[path] for path in paths), paths) for paths in group_similar(fingerprints)]
    groups.sort(key=lambda group: group[0], reverse=True)
    return groups, skipped
