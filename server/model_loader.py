"""
model_loader.py
Loads YOLO-World via the ultralytics package (built-in since v8.0.196).
Optimised for low latency: resize before inference, fast preprocessing only.
"""

from __future__ import annotations

import logging
from typing import List, Dict, Any

import cv2
import numpy as np

logger = logging.getLogger(__name__)

# Detection classes the model is prompted with
CLASSES: List[str] = [
    "bottle", "laptop", "keyboard", "glasses", "cup", "book", "phone",
]

# Minimum confidence threshold
CONF_THRESHOLD = 0.30

# YOLO native inference size — resizing to this before predict() saves time
INFER_SIZE = 640


def load_model():
    """
    Load YOLOv8l-WorldV2 and set custom class prompts.
    Returns (model, "yolo_world").
    """
    from ultralytics import YOLOWorld

    model = YOLOWorld("yolov8l-worldv2.pt")
    model.set_classes(CLASSES)
    logger.info("YOLO-World loaded  classes=%s", CLASSES)
    return model, "yolo_world"


def preprocess(image_bgr: np.ndarray) -> np.ndarray:
    """
    Fast preprocessing pipeline (no resize — ultralytics handles that internally):
    1. Bilateral filter  — edge-preserving denoise
    2. CLAHE             — local contrast enhancement
    3. Sharpen           — unsharp mask
    """
    # 1. Bilateral filter — fast edge-preserving denoise
    denoised = cv2.bilateralFilter(image_bgr, d=5, sigmaColor=50, sigmaSpace=50)

    # 2. CLAHE on L channel
    lab      = cv2.cvtColor(denoised, cv2.COLOR_BGR2LAB)
    l, a, b  = cv2.split(lab)
    clahe    = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
    l        = clahe.apply(l)
    enhanced = cv2.cvtColor(cv2.merge((l, a, b)), cv2.COLOR_LAB2BGR)

    # 3. Unsharp mask sharpen
    blurred   = cv2.GaussianBlur(enhanced, (0, 0), sigmaX=3)
    sharpened = cv2.addWeighted(enhanced, 1.5, blurred, -0.5, 0)

    return sharpened


def run_inference(model, model_type: str, image_bgr: np.ndarray) -> List[Dict[str, Any]]:
    """
    Preprocess → infer.
    ultralytics handles resize/letterbox internally and returns bboxes
    in the original image coordinate space — no manual scaling needed.
    Returns a list of dicts:
        {"label": str, "confidence": float, "bbox": [x, y, w, h]}
    bbox is in original image pixels, top-left origin.
    """
    processed = preprocess(image_bgr)

    output = model.predict(processed, conf=CONF_THRESHOLD, verbose=False)

    results: List[Dict[str, Any]] = []
    for box in output[0].boxes:
        class_id        = int(box.cls[0])
        label           = model.names[class_id]
        conf            = round(float(box.conf[0]), 3)
        x1, y1, x2, y2 = box.xyxy[0].tolist()
        results.append({
            "label":      label,
            "confidence": conf,
            "bbox":       [int(x1), int(y1), int(x2 - x1), int(y2 - y1)],
        })

    logger.info("Detections: %d  input_shape=%s", len(results), processed.shape)
    return results
