"""
app.py  —  AR Object Detection Server
Receives a camera frame from Unity, runs YOLO-World, returns detections.

Run with:
    uvicorn app:app --host 0.0.0.0 --port 8000 --reload
"""

from __future__ import annotations

import io
import logging
from typing import List

import cv2
import numpy as np
from fastapi import FastAPI, File, UploadFile, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

from model_loader import CLASSES, load_model, run_inference

# ---------------------------------------------------------------------------
# Logging
# ---------------------------------------------------------------------------
logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s  %(levelname)-8s  %(message)s",
)
logger = logging.getLogger(__name__)

# ---------------------------------------------------------------------------
# App setup
# ---------------------------------------------------------------------------
app = FastAPI(title="AR Object Detection", version="1.0.0")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

# Load model once at startup
logger.info("Loading detection model…")
_model, _model_type = load_model()
logger.info("Model ready  (type=%s)", _model_type)


# ---------------------------------------------------------------------------
# Response schema
# ---------------------------------------------------------------------------
class Detection(BaseModel):
    label: str
    confidence: float
    bbox: List[int]  # [x, y, width, height]  — top-left origin, pixels


class DetectionResponse(BaseModel):
    detections: List[Detection]
    frame_width: int
    frame_height: int


# ---------------------------------------------------------------------------
# Endpoints
# ---------------------------------------------------------------------------
@app.get("/health")
def health():
    return {"status": "ok", "model": _model_type, "classes": CLASSES}


@app.post("/detect", response_model=DetectionResponse)
async def detect(image: UploadFile = File(...)):
    """
    Accept a JPEG/PNG image, run YOLO-World, return detected objects.

    Unity sends frames as multipart/form-data with field name 'image'.
    """
    if not image.content_type.startswith("image/"):
        raise HTTPException(status_code=415, detail="File must be an image.")

    raw = await image.read()
    if len(raw) == 0:
        raise HTTPException(status_code=400, detail="Empty image file.")

    # Decode bytes → OpenCV BGR array
    arr = np.frombuffer(raw, dtype=np.uint8)
    frame = cv2.imdecode(arr, cv2.IMREAD_COLOR)
    if frame is None:
        raise HTTPException(status_code=422, detail="Could not decode image.")

    logger.info(arr)
    logger.info(frame.shape)
    logger.info("Received frame  size=%dx%d  bytes=%d",
                frame.shape[1], frame.shape[0], len(raw))

    detections = run_inference(_model, _model_type, frame)

    response = DetectionResponse(
        detections=[Detection(**d) for d in detections],
        frame_width=frame.shape[1],
        frame_height=frame.shape[0],
    )
    logger.info("Response JSON: %s", response.model_dump_json())
    return response
