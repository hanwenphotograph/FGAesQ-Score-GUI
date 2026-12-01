from dataclasses import dataclass
from functools import cached_property

import numpy as np
from scipy.ndimage import map_coordinates
from skimage.feature import SIFT, match_descriptors
from skimage.measure import ransac
from skimage.transform import SimilarityTransform


ALIGNMENT_EDGE = 512
MIN_INLIERS = 10


@dataclass(frozen=True)
class AlignmentImage:
    pixels: np.ndarray

    @cached_property
    def features(self):
        if min(self.pixels.shape) < 24:
            return None
        detector = SIFT(upsampling=1, n_octaves=4)
        try:
            detector.detect_and_extract(self.pixels)
        except RuntimeError:  # No features in a flat image.
            return None
        return detector.positions[:, ::-1], detector.descriptors

    @cached_property
    def sample_points(self):
        height, width = self.pixels.shape
        grid = np.meshgrid(np.linspace(0, width - 1, 48), np.linspace(0, height - 1, 48))
        return np.column_stack([axis.ravel() for axis in grid])


def aligned_distance(left, right):
    # Use the smaller frame as the sampling domain, including for a portrait/landscape pair.
    if left.pixels.size > right.pixels.size:
        left, right = right, left
    left_features, right_features = left.features, right.features
    if left_features is None or right_features is None:
        return None
    left_points, left_descriptors = left_features
    right_points, right_descriptors = right_features
    pairs = match_descriptors(left_descriptors, right_descriptors, max_ratio=0.8)
    if len(pairs) < MIN_INLIERS:
        return None

    points = left_points[pairs[:, 0]], right_points[pairs[:, 1]]
    transform, inliers = ransac(points, SimilarityTransform, min_samples=2, residual_threshold=4,
                               max_trials=120, stop_probability=0.995, rng=0)
    if transform is None:
        return None
    count = int(inliers.sum())
    dense_match = count >= 24 and count >= len(pairs) / 3
    if count < MIN_INLIERS or (count < 0.45 * len(pairs) and not dense_match):
        return None

    supports = [np.unique(values[inliers], axis=0) for values in points]
    if any(len(support) < MIN_INLIERS for support in supports):
        return None
    spans = np.array([np.ptp(support, axis=0) / image.pixels.shape[::-1]
                      for support, image in zip(supports, (left, right))])
    if spans.min() < 0.10 or spans.prod(axis=1).min() < 0.045:
        return None
    return overlapping_distance(left, right, transform, spans.min() >= 0.20)


def overlapping_distance(left, right, transform, widespread):
    sample_points = left.sample_points
    mapped = transform(sample_points)
    overlap = ((mapped >= 0) & (mapped <= np.asarray(right.pixels.shape[::-1]) - 1)).all(axis=1)
    fraction = overlap.mean()
    # Estimate overlap in both frames, even when one is a close crop of the other.
    if fraction < 0.42 or fraction * left.pixels.size * transform.scale ** 2 / right.pixels.size < 0.25:
        return None

    a = map_coordinates(left.pixels, sample_points[overlap, ::-1].T, output=np.float32, order=1)
    b = map_coordinates(right.pixels, mapped[overlap, ::-1].T, output=np.float32, order=1)
    difference = (a - b) / 255
    deviation = np.abs(difference - np.median(difference))
    distance = float(np.mean(np.square(deviation)))
    # Moving people or foliage may change part of an otherwise well-aligned scene.
    if distance <= 0.16 ** 2 or (widespread and distance <= 0.23 ** 2 and np.median(deviation) <= 0.09):
        return distance
    return None
