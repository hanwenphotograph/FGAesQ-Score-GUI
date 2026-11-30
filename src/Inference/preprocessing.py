from collections import deque
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from itertools import islice
from random import Random
from threading import local
from types import SimpleNamespace

from PIL import Image
import torch

from photos import load_photo
from patch_similarity import patch_differences
from utils.DiffToken import DiffToken


class InferenceDiffToken(DiffToken):
    def pair_differences(self, left_patches, right_patches):
        return patch_differences(left_patches, right_patches)


@dataclass(frozen=True)
class WorkItem:
    group_id: int
    photos: tuple[tuple[int, str], ...]


class Preprocessor:
    def __init__(self, positional_embedding):
        self.embedding = SimpleNamespace(visual=SimpleNamespace(positional_embedding=positional_embedding))
        self.local = local()

    def _processor(self, mode):
        processor = getattr(self.local, mode, None)
        if processor is None:
            processor = InferenceDiffToken(clip_model=self.embedding, patch_selection=mode, rng=Random())
            setattr(self.local, mode, processor)
        return processor

    @torch.inference_mode()
    def prepare(self, item, repeats=1):
        images, unavailable = [], []
        for _, path in item.photos:
            try:
                images.append(load_photo(path))
            except (OSError, ValueError, Image.DecompressionBombError):
                unavailable.append(path)
        if unavailable:
            return item, (), unavailable

        if len(images) == 1:
            processor = self._processor("random")
            samples = []
            for repeat in range(repeats):
                processor.rng.seed(repeat)
                samples.append(processor.process_image(images[0], is_train=False))
            return item, samples, unavailable

        first, second = (index for index, _ in item.photos)
        processor = self._processor("similarity")
        pair_id = f"{item.group_id}_{first}_{second}"
        samples = []
        for repeat in range(repeats):
            seed_id = pair_id if repeat == 0 else f"{pair_id}_{repeat}"
            tokens = processor.process_similarity_pair(*images, is_train=False, pair_id=seed_id)
            samples.extend((tokens[:3], tokens[3:]))
        return item, samples, unavailable


def preprocess_in_order(items, prepare, workers):
    if workers == 1:
        yield from map(prepare, items)
        return

    items = iter(items)
    with ThreadPoolExecutor(max_workers=workers, thread_name_prefix="fgaesq-preprocess") as pool:
        pending = deque(pool.submit(prepare, item) for item in islice(items, workers * 2))
        while pending:
            result = pending.popleft().result()
            if (item := next(items, None)) is not None:
                pending.append(pool.submit(prepare, item))
            yield result
