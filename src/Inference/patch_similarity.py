"""Compute the upstream per-channel SSIM over independent 32 px patches."""

from itertools import islice

import numpy as np
from scipy.ndimage import uniform_filter
import torch


def patch_differences(left_patches, right_patches):
    pairs = zip(left_patches, right_patches)
    differences = []
    while chunk := tuple(islice(pairs, 96)):
        left, right = (torch.stack(patches).numpy() for patches in zip(*chunk))
        differences.extend(_ssim_differences(left, right))
    return differences


def _ssim_differences(left, right):
    # This matches skimage's float32 SSIM defaults for data_range=1.
    window = (1, 1, 7, 7)
    left_mean = uniform_filter(left, size=window)
    right_mean = uniform_filter(right, size=window)
    mean_left_sq = left_mean * left_mean
    mean_right_sq = right_mean * right_mean
    mean_product = left_mean * right_mean
    sample_covariance = 49 / 48
    left_variance = sample_covariance * (uniform_filter(left * left, size=window) - mean_left_sq)
    right_variance = sample_covariance * (uniform_filter(right * right, size=window) - mean_right_sq)
    covariance = sample_covariance * (uniform_filter(left * right, size=window) - mean_product)
    c1 = 0.01 ** 2
    c2 = 0.03 ** 2
    ssim = ((2 * mean_product + c1) * (2 * covariance + c2)
            / ((mean_left_sq + mean_right_sq + c1) * (left_variance + right_variance + c2)))
    # skimage removes the three padded pixels on each side before averaging.
    channel_means = ssim[..., 3:-3, 3:-3].mean(axis=(-2, -1), dtype=np.float64)
    return np.clip(1 - channel_means.mean(axis=1), 0, 1).tolist()
