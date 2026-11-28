import os

import torch


def configure_parallelism(device, work_count):
    cores = os.process_cpu_count() or 1
    if device == "cuda":
        workers = min(8, max(1, cores // 2), max(1, work_count))
        free_memory, _ = torch.cuda.mem_get_info()
        batch = max(2, min(32, free_memory // (384 * 1024 ** 2)))
        model_threads = 1 if workers > 1 else min(4, cores)
    else:
        workers = min(3, max(1, cores // 4), max(1, work_count))
        model_threads = max(1, min(5, cores // (workers + 1)))
        batch = min(8, model_threads * 2)

    torch.set_num_threads(model_threads)
    return workers, batch


class BatchInference:
    def __init__(self, model, device, capacity):
        self.model = model
        self.device = device
        self.capacity = capacity

    def score(self, entries):
        if len(entries) <= self.capacity:
            try:
                return self._forward(entries)
            except torch.OutOfMemoryError:
                if self.device != "cuda" or len(entries) < 2:
                    raise
                self.capacity = max(1, len(entries) // 2)
            torch.cuda.empty_cache()

        scores = []
        start = 0
        while start < len(entries):
            stop = start + self.capacity
            scores.extend(self.score(entries[start:stop]))
            start = stop
        return scores

    def _forward(self, entries):
        tensors = (torch.stack(values).to(self.device, non_blocking=self.device == "cuda")
                   for values in zip(*entries))
        return self.model(*tensors).flatten().tolist()
