from contextlib import redirect_stdout
import json
from pathlib import Path
import sys
from time import monotonic
import traceback

sys.path.insert(0, str(Path(__file__).resolve().parent))

output = sys.stdout


def emit(kind, **fields):
    print(json.dumps({"type": kind, **fields}, ensure_ascii=False, allow_nan=False),
          file=output, flush=True)


def clean_groups(request):
    groups = [(str(group["name"]), list(dict.fromkeys(group["paths"]))) for group in request["groups"]]
    if request["mode"] == "single":
        return [("独立评分", list(dict.fromkeys(path for _, paths in groups for path in paths)))]
    return groups


def rank(request, checkpoint):
    groups = clean_groups(request)
    series = request["mode"] == "series"
    by_group, failed = score(groups, series, request["device"], checkpoint,
                             "同组逐对比较" if series else "独立评分")
    rows = []
    for group_id, (name, _) in enumerate(groups, start=1):
        ordered = sorted(by_group[group_id].items(), key=lambda item: item[1], reverse=True)
        rows.extend({"group": name, "rank": index, "path": path, "score": value}
                    for index, (path, value) in enumerate(ordered, start=1))

    emit("result", rows=rows, skipped=len(failed))


def review(request, checkpoint):
    from similar_photos import find_groups

    groups, skipped = find_groups(request["photos"], emit)
    reviews = []
    if groups:
        scoring_groups = [(str(index), paths) for index, (_, paths) in enumerate(groups, start=1)]
        by_group, failed = score(scoring_groups, True, request["device"], checkpoint, "AI 组内比较")
        skipped += len(failed)
        for index, (stars, paths) in enumerate(groups, start=1):
            scores = by_group[index]
            ordered = sorted(scores, key=scores.get, reverse=True)
            photos = [{"path": path, "rank": rank, "score": scores[path]}
                      for rank, path in enumerate(ordered, start=1)]
            photos.extend({"path": path} for path in paths if path not in scores)
            reviews.append({"id": index, "stars": stars, "photos": photos})
    emit("result", reviewGroups=reviews, skipped=skipped)


def score(groups, series, preference, checkpoint, progress_message):
    import torch
    from model import select_device
    from inference_batch import configure_parallelism
    from scoring import PhotoScorer

    total = sum(len(paths) * (len(paths) - 1) // 2 if series and len(paths) > 1 else len(paths)
                for _, paths in groups)
    device = select_device(preference)
    workers, batch = configure_parallelism(device, total)
    device_label = torch.cuda.get_device_name(0) if device == "cuda" else "CPU"
    emit("device", message=device_label)
    emit("performance", message=f"预处理并行 {workers} · 批次上限 {batch}")
    emit("status", message="正在加载 FGAesQ 权重…")
    scorer = PhotoScorer(checkpoint, device, workers, batch)

    completed = 0
    last_update = 0.0

    def tick(count):
        nonlocal completed, last_update
        completed += count
        now = monotonic()
        if completed == total or now - last_update >= 0.12:
            emit("progress", message=progress_message,
                 completed=completed, total=total)
            last_update = now

    with torch.inference_mode():
        by_group = scorer.score_groups(groups, series, tick)
    return by_group, scorer.failed


def main():
    try:
        emit("status", message="正在启动本地推理…")
        with redirect_stdout(sys.stderr):
            request = json.load(sys.stdin)
            run = review if request.get("operation") == "review" else rank
            run(request, sys.argv[1])
        return 0
    except Exception as error:
        traceback.print_exc(file=sys.stderr)
        emit("error", message=str(error) or type(error).__name__)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
