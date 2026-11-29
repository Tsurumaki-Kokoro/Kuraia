import asyncio
from concurrent.futures import ThreadPoolExecutor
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
GPU_BATCH_SIZE_CONFIG = os.getenv("TAGGER_GPU_BATCH_SIZE", os.getenv("TAGGER_MAX_BATCH_SIZE", "auto")).strip().lower()
ENABLE_MEM_PATTERN = os.getenv("TAGGER_ENABLE_MEM_PATTERN", "false").strip().lower() in ("1", "true", "yes")
PREPROCESS_WORKERS = max(2, min(32, int(os.getenv("TAGGER_PREPROCESS_WORKERS", str(max(4, min(16, os.cpu_count() or 4)))))))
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

app = FastAPI(title="PixAI ONNX Tagger Service", version="1.0.2")

_lock = threading.Lock()
_preprocess_executor = ThreadPoolExecutor(max_workers=PREPROCESS_WORKERS)
_session: Optional[ort.InferenceSession] = None
_config: Optional[dict] = None
_input_name: str = "pixel_values"
_output_name: str = "logits"
_input_size: int = 1008
_input_dtype = np.float32
_supports_dynamic_batch: bool = False
_effective_gpu_batch_size: int = 1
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


def _resolve_gpu_batch_size(active_ep: str, supports_dynamic_batch: bool, input_dtype) -> int:
    if not supports_dynamic_batch or active_ep != "CUDA":
        return 1

    try:
        parsed = int(GPU_BATCH_SIZE_CONFIG)
        if parsed > 0:
            return max(1, min(32, parsed))
    except ValueError:
        pass

    # Auto mode:
    # FP16 halves activation footprint and uses Tensor Cores on Ampere+;
    # FP32 1008x1008 attention matrices need ~1.6 GiB per item, so cap 8GB cards at batch=1.
    if input_dtype == np.float16:
        if GPU_MEM_LIMIT_MB >= 12288:
            return 4
        if GPU_MEM_LIMIT_MB >= 6144:
            return 2
        return 1

    return 2 if GPU_MEM_LIMIT_MB >= 12288 else 1


def _is_oom_error(ex: Exception) -> bool:
    msg = str(ex).lower()
    return (
        "bfc_arena" in msg
        or "available memory" in msg
        or "out of memory" in msg
        or "allocateraw" in msg
    )


def _reset_session_locked() -> None:
    global _session, _config, _active_ep
    _session = None
    _config = None
    _active_ep = "Lazy (Not loaded)"
    gc.collect()


def _load_locked() -> Tuple[ort.InferenceSession, dict, int, object]:
    global _session, _config, _input_name, _output_name, _input_size, _input_dtype, _supports_dynamic_batch, _effective_gpu_batch_size, _active_ep

    if _session is not None and _config is not None:
        return _session, _config, _input_size, _input_dtype

    ready, reason = _check_ready()
    if not ready:
        raise HTTPException(status_code=503, detail=reason or "Model not ready")

    model_path, config_path = _model_paths()
    with open(config_path, "r", encoding="utf-8") as f:
        cfg = json.load(f)

    sess_opts = ort.SessionOptions()
    sess_opts.graph_optimization_level = ort.GraphOptimizationLevel.ORT_ENABLE_ALL
    sess_opts.enable_mem_pattern = ENABLE_MEM_PATTERN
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
    _input_dtype = np.float16 if "float16" in (input_meta.type or "").lower() else np.float32
    _supports_dynamic_batch = len(input_meta.shape) == 4 and (
        not isinstance(input_meta.shape[0], int) or input_meta.shape[0] <= 0
    )

    if len(input_meta.shape) == 4 and isinstance(input_meta.shape[2], int) and input_meta.shape[2] > 0:
        _input_size = int(input_meta.shape[2])
    else:
        _input_size = int(cfg.get("img_size", 1008))

    _output_name = session.get_outputs()[0].name
    _effective_gpu_batch_size = _resolve_gpu_batch_size(_active_ep, _supports_dynamic_batch, _input_dtype)
    _session = session
    _config = cfg
    return _session, _config, _input_size, _input_dtype


def _ensure_loaded() -> Tuple[ort.InferenceSession, dict, int, object]:
    if _session is not None and _config is not None:
        return _session, _config, _input_size, _input_dtype

    with _lock:
        return _load_locked()


def _preprocess_image(raw_bytes: bytes, target_size: int, input_dtype=np.float32) -> np.ndarray:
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
        tensor = np.expand_dims(arr, axis=0)
        if input_dtype == np.float16:
            tensor = tensor.astype(np.float16)
        return tensor


def _run_single_with_recovery_locked(single: np.ndarray) -> np.ndarray:
    session = _session
    if session is None:
        session, _, _, _ = _load_locked()

    try:
        out = session.run([_output_name], {_input_name: single})[0]
        return np.asarray(out, dtype=np.float32).reshape(-1)
    except Exception as ex:
        if not _is_oom_error(ex):
            raise
        _reset_session_locked()
        session, _, _, _ = _load_locked()
        out = session.run([_output_name], {_input_name: single})[0]
        return np.asarray(out, dtype=np.float32).reshape(-1)


def _run_inference_batch(tensors: List[np.ndarray]) -> List[np.ndarray]:
    global _effective_gpu_batch_size

    if not tensors:
        return []

    with _lock:
        if _session is None:
            _load_locked()

        gpu_bs = _effective_gpu_batch_size if _supports_dynamic_batch else 1
        results: List[np.ndarray] = []

        if gpu_bs > 1 and len(tensors) > 1:
            idx = 0
            while idx < len(tensors):
                chunk = tensors[idx : idx + gpu_bs]
                if gpu_bs > 1 and len(chunk) > 1:
                    try:
                        batch_input = np.concatenate(chunk, axis=0)
                        outputs = _session.run([_output_name], {_input_name: batch_input})[0]
                        for row in outputs:
                            results.append(np.asarray(row, dtype=np.float32).reshape(-1))
                        idx += len(chunk)
                        continue
                    except Exception as ex:
                        # Permanently step down to single-tensor GPU execution if batched run fails or OOMs.
                        _effective_gpu_batch_size = 1
                        gpu_bs = 1
                        if _is_oom_error(ex):
                            _reset_session_locked()
                            _load_locked()

                for single in chunk:
                    results.append(_run_single_with_recovery_locked(single))
                idx += len(chunk)
        else:
            for single in tensors:
                results.append(_run_single_with_recovery_locked(single))

        return results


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


def _parse_thresholds(category_thresholds: str) -> Dict[str, float]:
    try:
        parsed_thresholds = json.loads(category_thresholds) if category_thresholds else {}
        return {str(k).lower(): float(v) for k, v in parsed_thresholds.items()}
    except Exception as ex:
        raise HTTPException(status_code=400, detail=f"Invalid category_thresholds: {ex}") from ex


@app.get("/health")
def health():
    ready, reason = _check_ready()
    return {
        "ready": ready,
        "reason": reason,
        "modelVersion": MODEL_VERSION,
        "executionProvider": _active_ep,
        "availableProviders": ort.get_available_providers(),
        "gpuBatchSize": _effective_gpu_batch_size,
        "gpuBatchConfig": GPU_BATCH_SIZE_CONFIG,
        "enableMemPattern": ENABLE_MEM_PATTERN,
        "maxBatchSize": _effective_gpu_batch_size,
        "supportsDynamicBatch": _supports_dynamic_batch,
        "inputDtype": "float16" if _input_dtype == np.float16 else "float32",
        "preprocessWorkers": PREPROCESS_WORKERS,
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

    thresholds = _parse_thresholds(category_thresholds)
    loop = asyncio.get_running_loop()

    _, cfg, input_size, input_dtype = await asyncio.to_thread(_ensure_loaded)
    tensor = await loop.run_in_executor(_preprocess_executor, _preprocess_image, raw_bytes, input_size, input_dtype)
    scores_list = await asyncio.to_thread(_run_inference_batch, [tensor])
    return await asyncio.to_thread(_postprocess, scores_list[0], cfg, thresholds, max_tags)


@app.post("/predict-batch", dependencies=[Depends(_verify_auth)])
async def predict_batch(
    files: List[UploadFile] = File(...),
    category_thresholds: str = Form(default="{}"),
    max_tags: int = Form(default=60),
):
    if not files:
        raise HTTPException(status_code=400, detail="No image files uploaded")

    thresholds = _parse_thresholds(category_thresholds)
    raw_items = await asyncio.gather(*(f.read() for f in files))

    loop = asyncio.get_running_loop()
    _, cfg, input_size, input_dtype = await asyncio.to_thread(_ensure_loaded)

    async def preprocess_one(raw_bytes: bytes) -> Tuple[Optional[np.ndarray], Optional[str]]:
        if not raw_bytes:
            return None, "Empty image upload"
        try:
            tensor = await loop.run_in_executor(
                _preprocess_executor, _preprocess_image, raw_bytes, input_size, input_dtype
            )
            return tensor, None
        except Exception as ex:
            return None, str(ex)

    preprocessed = await asyncio.gather(*(preprocess_one(raw) for raw in raw_items))

    valid_indices: List[int] = []
    valid_tensors: List[np.ndarray] = []
    errors: Dict[int, str] = {}
    for idx, (tensor, err) in enumerate(preprocessed):
        if tensor is not None:
            valid_indices.append(idx)
            valid_tensors.append(tensor)
        else:
            errors[idx] = err or "Failed to preprocess image"

    scores_list = await asyncio.to_thread(_run_inference_batch, valid_tensors) if valid_tensors else []

    def build_results() -> List[dict]:
        output_by_idx: Dict[int, dict] = {}
        for pos, orig_idx in enumerate(valid_indices):
            item_res = _postprocess(scores_list[pos], cfg, thresholds, max_tags)
            output_by_idx[orig_idx] = {"ok": True, **item_res}

        ordered: List[dict] = []
        for idx in range(len(raw_items)):
            if idx in output_by_idx:
                ordered.append(output_by_idx[idx])
            else:
                ordered.append({"ok": False, "error": errors.get(idx, "Unknown error")})
        return ordered

    results = await asyncio.to_thread(build_results)
    return {"results": results}


@app.post("/unload", dependencies=[Depends(_verify_auth)])
def unload():
    with _lock:
        _reset_session_locked()
    return {"unloaded": True}
