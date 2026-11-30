from collections import defaultdict
from functools import partial
from itertools import combinations
from statistics import mean, pvariance

from inference_batch import BatchInference
from model import load_checkpoint
from inference_series import apply_confidence_adjustment
from preprocessing import Preprocessor, WorkItem, preprocess_in_order


class PhotoScorer:
    def __init__(self, checkpoint, device, workers, capacity):
        model = load_checkpoint(checkpoint, device)
        positional = model.clip_model.visual.positional_embedding.detach().cpu()
        self.preprocessor = Preprocessor(positional)
        self.inference = BatchInference(model, device, capacity)
        self.workers = workers
        self.failed = set()

    @staticmethod
    def work_items(groups, series):
        for group_id, paths in groups.items():
            if series and len(paths) > 1:
                items = combinations(paths.items(), 2)
            else:
                items = ((photo,) for photo in paths.items())
            yield from (WorkItem(group_id, photos) for photos in items)

    def score_groups(self, groups, series, repeats, tick):
        mappings = {index: dict(enumerate(paths, start=1))
                    for index, (_, paths) in enumerate(groups, start=1)}
        observations = [defaultdict(list) for _ in range(repeats)]
        inflight = preprocess_in_order(self.work_items(mappings, series),
                                       partial(self.preprocessor.prepare, repeats=repeats), self.workers)
        entries, keys = [], []
        completed = 0

        def flush():
            nonlocal completed
            if entries:
                scores = self.inference.score(entries)
                for (repeat, key), score in zip(keys, scores, strict=True):
                    observations[repeat][key].append(score)
                keys.clear()
                entries.clear()
            if completed:
                tick(completed)
                completed = 0

        for item, tokens, unavailable in inflight:
            if len(entries) + len(tokens) > self.inference.capacity:
                flush()
            self.failed.update(unavailable)
            if tokens:
                keys.extend((repeat, (item.group_id, index)) for repeat in range(repeats) for index, _ in item.photos)
                entries.extend(tokens)
            completed += repeats
            if len(entries) >= self.inference.capacity or completed >= self.inference.capacity:
                flush()
        flush()

        valid_groups = {
            group_id: {"image_mapping": {index: path for index, path in paths.items()
                                         if path not in self.failed}}
            for group_id, paths in mappings.items()
        }

        if series:
            self._score_unpaired_photos(valid_groups, observations)
            passes = [apply_confidence_adjustment(readings, valid_groups) for readings in observations]
        else:
            passes = [{key: samples[0] for key, samples in readings.items()} for readings in observations]

        output = defaultdict(dict)
        for group_id, index in passes[0]:
            key = (group_id, index)
            samples = [float(scores[key]) for scores in passes]
            output[group_id][mappings[group_id][index]] = (mean(samples), pvariance(samples) if repeats > 1 else None)
        return output

    def _score_unpaired_photos(self, groups, observations):
        for group_id, data in groups.items():
            paths = data["image_mapping"]
            if len(paths) != 1:
                continue
            index, path = next(iter(paths.items()))
            if (group_id, index) in observations[0]:
                continue
            _, tokens, unavailable = self.preprocessor.prepare(WorkItem(group_id, ((index, path),)), len(observations))
            self.failed.update(unavailable)
            if tokens:
                for readings, score in zip(observations, self.inference.score(tokens), strict=True):
                    readings[(group_id, index)].append(score)
