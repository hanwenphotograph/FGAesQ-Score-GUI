import sys
from pathlib import Path

import clip
import torch

sys.path.insert(0, str(Path(__file__).resolve().parent / "upstream"))

from utils.FGAesQ import FGAesQ


def select_device(preference):
    if preference == "cpu":
        return "cpu"
    try:
        if torch.cuda.is_available():
            torch.empty(1, device="cuda").zero_()
            torch.cuda.synchronize()
            return "cuda"
    except (RuntimeError, OSError):
        if preference == "cuda":
            raise
    if preference == "cuda":
        raise RuntimeError("CUDA 不可用，请更新 NVIDIA 驱动或选择仅 CPU。")
    return "cpu"


def load_checkpoint(checkpoint, device):
    # The official checkpoint includes the entire CLIP state. Use it to initialize
    # CLIP locally, so the first inference never needs a second weights download.
    state = torch.load(checkpoint, map_location="cpu", weights_only=True, mmap=True)
    backbone_state = {
        key.removeprefix("clip_model."): value
        for key, value in state.items()
        if key.startswith("clip_model.")
    }
    backbone = clip.model.build_model(backbone_state).float()
    model = FGAesQ(clip_model=backbone)
    model.load_state_dict(state, strict=True)
    return model.eval().to(device)
