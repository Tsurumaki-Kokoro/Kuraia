# 面向 NVIDIA Tesla P4 (Pascal sm_61) 的 CUDA 11.8 + cuDNN 8 推理镜像
FROM nvidia/cuda:11.8.0-cudnn8-runtime-ubuntu22.04

ENV DEBIAN_FRONTEND=noninteractive \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    TAGGER_MODEL_DIR=/models/pixai-tagger-v1.0-ONNX \
    TAGGER_DEVICE=auto \
    TAGGER_GPU_MEM_LIMIT_MB=6144

RUN apt-get update && apt-get install -y --no-install-recommends \
    python3 \
    python3-pip \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY requirements.txt .
RUN pip3 install --upgrade pip && \
    pip3 install -r requirements.txt && \
    pip3 install onnxruntime-gpu==1.18.1

COPY app.py .

EXPOSE 8000
CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8000"]
