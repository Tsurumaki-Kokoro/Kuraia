import gc
import io
import json
import os
import threading
from typing import Dict, List, Optional, Tuple

import numpy as np
import onnxruntime as ort
from fastapi import Depends, FastAPI, File, Form, Header, HTTPException, UploadFile
from PIL import Image

MODEL_DIR = os.getenv("TAGGER_MODEL_DIR", "/models/pixai-tagger-v1.0-ONNX")
MODEL_FILE = os.getenv("TAGGER_MODEL_FILE", "model.onnx")
CONFIG_FILE = os.getenv("TAGGER_CONFIG_FILE", "config.json")
MODEL_VERSION = os.getenv("TAGGER_MODEL_VERSION", "pixai-tagger-v1.0")
DEVICE_PREF = os.getenv("TAGGER_DEVICE", "auto").strip().lower()
GPU_MEM_LIMIT_MB = int(os.getenv("TAGGER_GPU_MEM_LIMIT_MB", "6144"))
INTRA_OP_THREADS = int(os.getenv("TAGGER_INTRA_OP_THREADS", "0"))
API_KEY = os.getenv("TAGGER_API_KEY", "").strip()

DEFAULT_THRESHOLDS: Dict[str, float] = {
    "general": 0.30,
    "character": 0.45,
    "copyright": 0.35,
    "style": 0.35,
    "meta": 0.30,
}

RATING_MAP: Dict[str, str] = {
    "rating:g": "general",
    "general": "general",
    "rating:s": "sensitive",
    "sensitive": "sensitive",
    "rating:q": "questionable",
    "questionable": "questionable",
    "rating:e": "explicit",
    "explicit": "explicit",
}

app = FastAPI(title="PixAI ONNX Tagger Service", version="1.0.0")

_lock = threading.Lock()
_session: Optional[ort.InferenceSession] = None
_config: Optional[dict] = None
_input_name: str = "pixel_values"
_output_name: str = "logits"
_input_size: int = 1008
_active_ep: str = "Lazy (Not loaded)"


def _verify_auth(authorization: Optional[str] = Header(default=None)) -> None:
    if not API_KEY:
        return
    expected = f"Bearer {API_KEY}"
    if authorization != expected:
        raise HTTPException(status_code=401, detail="Unauthorized")


def _model_paths() -> Tuple[str, str]:
    return (
        os.path.join(MODEL_DIR, MODEL_FILE),
        os.path.join(MODEL_DIR, CONFIG_FILE),
    )


def _check_ready() -> Tuple[bool, Optional[str]]:
    model_path, config_path = _model_paths()
    if not os.path.isfile(model_path):
        return False, f"ONNX model file not found: {model_path}"
    if not os.path.isfile(config_path):
        return False, f"Model config file not found: {config_path}"
    return True, None


def _ensure_loaded() -> Tuple[ort.InferenceSession, dict]:
    global _session, _config, _input_name, _output_name, _input_size, _active_ep

    if _session is not None and _config is not None:
        return _session, _config

    with _lock:
        if _session is not None and _config is not None:
            return _session, _config

        ready, reason = _check_ready()
        if not ready:
            raise HTTPException(status_code=503, detail=reason or "Model not ready")

        model_path, config_path = _model_paths()
        with open(config_path, "r", encoding="utf-8") as f:
            cfg = json.load(f)

        sess_opts = ort.SessionOptions()
        sess_opts.graph_optimization_level = ort.GraphOptimizationLevel.ORT_ENABLE_ALL
        sess_opts.enable_mem_pattern = False
        sess_opts.enable_cpu_mem_arena = False
        if INTRA_OP_THREADS > 0:
            sess_opts.intra_op_num_threads = INTRA_OP_THREADS

        available = ort.get_available_providers()
        providers = []
        use_cuda = DEVICE_PREF in ("auto", "cuda") and "CUDAExecutionProvider" in available
        if use_cuda:
            cuda_opts = {
                "gpu_mem_limit": str(GPU_MEM_LIMIT_MB * 1024 * 1024),
                "arena_extend_strategy": "kSameAsRequested",
            }
            providers.append(("CUDAExecutionProvider", cuda_opts))
        providers.append("CPUExecutionProvider")

        session = ort.InferenceSession(model_path, sess_options=sess_opts, providers=providers)
        active_providers = session.get_providers()
        _active_ep = "CUDA" if "CUDAExecutionProvider" in active_providers else "CPU"

        input_meta = session.get_inputs()[0]
        _input_name = input_meta.name
        if len(input_meta.shape) == 4 and isinstance(input_meta.shape[2], int) and input_meta.shape[2] > 0:
            _input_size = int(input_meta.shape[2])
        else:
            _input_size = int(cfg.get("img_size", 1008))

        _output_name = session.get_outputs()[0].name
        _session = session
        _config = cfg
        return _session, _config


def _preprocess_image(raw_bytes: bytes, target_size: int) -> np.ndarray:
    with Image.open(io.BytesIO(raw_bytes)) as img:
        if img.mode in ("RGBA", "LA") or (img.mode == "P" and "transparency" in img.info):
            rgba = img.convert("RGBA")
            canvas = Image.new("RGBA", rgba.size, (255, 255, 255, 255))
            canvas.alpha_composite(rgba)
            rgb = canvas.convert("RGB")
        else:
            rgb = img.convert("RGB")

        w, h = rgb.size
        scale = min(target_size / h, target_size / w)
        new_w = max(1, int(w * scale))
        new_h = max(1, int(h * scale))
        if new_w != w or new_h != h:
            rgb = rgb.resize((new_w, new_h), Image.Resampling.BILINEAR)

        padded = Image.new("RGB", (target_size, target_size), (0, 0, 0))
        left = (target_size - new_w) // 2
        top = (target_size - new_h) // 2
        padded.paste(rgb, (left, top))

        arr = np.asarray(padded, dtype=np.float32)
        arr = (arr / 255.0) * 2.0 - 1.0
        arr = np.transpose(arr, (2, 0, 1))
        return np.expand_dims(arr, axis=0)


def _postprocess(scores: np.ndarray, cfg: dict, thresholds: Dict[str, float], max_tags: int) -> dict:
    sample = scores[: min(256, len(scores))]
    if np.any(sample < 0.0) or np.any(sample > 1.0):
        probs = 1.0 / (1.0 + np.exp(-np.clip(scores, -80.0, 80.0)))
    else:
        probs = scores

    tags_list: List[str] = cfg.get("tags", [])
    splits = cfg.get("tags_split") or [["general", len(tags_list)]]
    cfg_best = cfg.get("category_best_threshold") or {}

    predicted: List[dict] = []
    rating: Optional[str] = None
    best_rating_score = -1.0

    offset = 0
    for category, count in splits:
        if offset >= len(probs):
            break
        slice_len = min(int(count), len(probs) - offset)
        cat_lower = str(category).lower()

        if cat_lower == "rating":
            for i in range(slice_len):
                idx = offset + i
                score = float(probs[idx])
                if score > best_rating_score:
                    best_rating_score = score
                    mapped = RATING_MAP.get(tags_list[idx].strip().lower())
                    if mapped:
                        rating = mapped
            offset += slice_len
            continue

        thresh = float(thresholds.get(cat_lower, cfg_best.get(cat_lower, DEFAULT_THRESHOLDS.get(cat_lower, 0.30))))
        for i in range(slice_len):
            idx = offset + i
            score = float(probs[idx])
            if score >= thresh:
                predicted.append(
                    {
                        "name": tags_list[idx],
                        "category": cat_lower,
                        "confidence": round(score, 6),
                    }
                )
        offset += slice_len

    predicted.sort(key=lambda t: t["confidence"], reverse=True)
    if max_tags > 0:
        predicted = predicted[:max_tags]

    return {"tags": predicted, "rating": rating, "caption": None}


@app.get("/health")
def health():
    ready, reason = _check_ready()
    return {
        "ready": ready,
        "reason": reason,
        "modelVersion": MODEL_VERSION,
        "executionProvider": _active_ep,
        "availableProviders": ort.get_available_providers(),
    }


@app.post("/predict", dependencies=[Depends(_verify_auth)])
async def predict(
    file: UploadFile = File(...),
    category_thresholds: str = Form(default="{}"),
    max_tags: int = Form(default=60),
):
    raw_bytes = await file.read()
    if not raw_bytes:
        raise HTTPException(status_code=400, detail="Empty image upload")

    try:
        parsed_thresholds = json.loads(category_thresholds) if category_thresholds else {}
        thresholds = {str(k).lower(): float(v) for k, v in parsed_thresholds.items()}
    except Exception as ex:
        raise HTTPException(status_code=400, detail=f"Invalid category_thresholds: {ex}") from ex

    session, cfg = _ensure_loaded()
    tensor = _preprocess_image(raw_bytes, _input_size)

    with _lock:
        outputs = session.run([_output_name], {_input_name: tensor})

    scores = np.asarray(outputs[0], dtype=np.float32).reshape(-1)
    return _postprocess(scores, cfg, thresholds, max_tags)


@app.post("/unload", dependencies=[Depends(_verify_auth)])
def unload():
    global _session, _config, _active_ep
    with _lock:
        _session = None
        _config = None
        _active_ep = "Lazy (Not loaded)"
    gc.collect()
    return {"unloaded": True}
