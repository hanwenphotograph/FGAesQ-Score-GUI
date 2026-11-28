from collections import defaultdict
from itertools import combinations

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

    def score_groups(self, groups, series, tick):
        mappings = {index: dict(enumerate(paths, start=1))
                    for index, (_, paths) in enumerate(groups, start=1)}
        observations = defaultdict(list)
        inflight = preprocess_in_order(self.work_items(mappings, series),
                                       self.preprocessor.prepare, self.workers)
        entries, keys = [], []
        completed = 0

        def flush():
            nonlocal completed
            if entries:
                scores = self.inference.score(entries)
                for key, score in zip(keys, scores, strict=True):
                    observations[key].append(score)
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
                keys.extend((item.group_id, index) for index, _ in item.photos)
                entries.extend(tokens)
            completed += 1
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
            scores = apply_confidence_adjustment(observations, valid_groups)
        else:
            scores = {key: readings[0] for key, readings in observations.items()}

        output = defaultdict(dict)
        for (group_id, index), score in scores.items():
            output[group_id][mappings[group_id][index]] = float(score)
        return output

    def _score_unpaired_photos(self, groups, observations):
        for group_id, data in groups.items():
            paths = data["image_mapping"]
            if len(paths) != 1:
                continue
            index, path = next(iter(paths.items()))
            if (group_id, index) in observations:
                continue
            _, tokens, unavailable = self.preprocessor.prepare(WorkItem(group_id, ((index, path),)))
            self.failed.update(unavailable)
            if tokens:
                observations[(group_id, index)].extend(self.inference.score(tokens))
