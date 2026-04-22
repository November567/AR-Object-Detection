# AR Object Recognition — Unity + YOLO-World

A minimal demo that streams webcam frames from Unity to a Python/FastAPI server running YOLO-World, then draws bounding boxes and labels back in the Unity scene.

```
Unity Camera → HTTP POST (JPEG) → Python Server → YOLO-World → JSON → Unity Overlay
```

---

## Project Structure

```
/AR detection
├── server/
│   ├── app.py            # FastAPI server — /detect endpoint
│   ├── model_loader.py   # YOLO-World loader (falls back to YOLOv8n)
│   └── requirements.txt
│
└── unity-client/
    └── Assets/Scripts/
        ├── CameraCapture.cs        # Grabs a frame every second
        ├── DetectionClient.cs      # HTTP POST + JSON parse
        └── BoundingBoxRenderer.cs  # Draws boxes + labels on a UI Canvas
```

---

## 1 — Python Server Setup

### Requirements
- Python 3.10 or 3.11
- A CUDA GPU is recommended; CPU inference works but is slower.

### Install dependencies

```bash
cd server
python -m venv venv

# Windows
venv\Scripts\activate
# macOS / Linux
source venv/bin/activate

pip install -r requirements.txt
```

> **Note:** If the `inference` package (Roboflow) fails to install or load
> YOLO-World, the server automatically falls back to **YOLOv8n** (downloaded
> from Ultralytics on first run). Add `ultralytics` to requirements.txt if
> you want only the fallback:
> ```
> pip install ultralytics
> ```

### Run the server

```bash
uvicorn app:app --host 0.0.0.0 --port 8000 --reload
```

The server starts at **http://127.0.0.1:8000**.
Health check: open http://127.0.0.1:8000/health in a browser — you should see:
```json
{"status": "ok", "model": "yolo_world"}
```

---

## 2 — Test the API Without Unity

Use `curl` to verify the server works before opening Unity.

### Linux / macOS / Git Bash
```bash
curl -X POST http://127.0.0.1:8000/detect \
     -F "image=@/path/to/test_image.jpg"
```

### PowerShell
```powershell
$response = Invoke-RestMethod `
    -Uri "http://127.0.0.1:8000/detect" `
    -Method Post `
    -Form @{ image = Get-Item "C:\path\to\test_image.jpg" }
$response | ConvertTo-Json -Depth 5
```

### Expected response
```json
{
  "detections": [
    {
      "label": "bottle",
      "confidence": 0.91,
      "bbox": [120, 80, 200, 300]
    },
    {
      "label": "cup",
      "confidence": 0.78,
      "bbox": [340, 60, 90, 150]
    }
  ]
}
```

`bbox` format: **[x, y, width, height]** in pixels, top-left origin.

---

## 3 — Unity Project Setup

### Requirements
- Unity 2022.3 LTS or newer (6.x also works)
- No extra packages needed — the scripts use only built-in UnityEngine APIs.

### Steps

1. **Create a new Unity project** (3D or 2D — either works).

2. **Copy the scripts** from `unity-client/Assets/Scripts/` into your project's
   `Assets/Scripts/` folder.

3. **Scene setup:**

   a. Create an empty GameObject called **DetectionManager**.
      Add `CameraCapture` and `DetectionClient` components to it.

   b. Create a **UI → Canvas** (Screen Space – Overlay).
      Set Canvas Scaler to *Scale With Screen Size*, Reference Resolution **640 × 480**.
      Add a `BoundingBoxRenderer` component to the Canvas.

   c. *(Optional)* Add a **UI → Raw Image** to the Canvas to show the live camera feed.
      Assign it to the `Preview Image` field on `CameraCapture`.

4. **Wire up references:**
   - On `BoundingBoxRenderer`, drag the **DetectionManager** GameObject
     into the `Detection Source` field.
   - On `CameraCapture`, drag the Raw Image into `Preview Image` (optional).

5. **Confirm the server URL** on `DetectionClient`:
   - Default: `http://127.0.0.1:8000/detect`
   - Change to your machine's LAN IP (e.g. `http://192.168.1.5:8000/detect`)
     if Unity runs on a different device than the server.

6. **Press Play** — the camera starts, frames are sent every second, and
   bounding boxes appear on screen.

---

## 4 — Detection Classes

The server is prompted with these classes by default (edit `model_loader.py` to change):

```python
["bottle", "laptop", "keyboard", "mouse", "cup", "book", "phone"]
```

---

## 5 — Tuning

| Setting | Where | Default |
|---|---|---|
| Capture interval | `CameraCapture.captureInterval` | 1.0 s |
| JPEG quality | `CameraCapture.GrabJpeg()` | 75 |
| Confidence threshold | `model_loader.CONF_THRESHOLD` | 0.30 |
| Camera index | `CameraCapture.cameraIndex` | 0 |
| Server URL | `DetectionClient.serverUrl` | localhost:8000 |

---

## Troubleshooting

| Problem | Fix |
|---|---|
| `No webcam found` in Unity | Allow camera access; check device index |
| `Request failed: Cannot connect` | Make sure the Python server is running |
| Empty detections | Lower `CONF_THRESHOLD`; point camera at target objects |
| Slow inference | Use GPU; reduce JPEG quality or increase interval |
| YOLO-World install fails | Use the YOLOv8n fallback (`pip install ultralytics`) |
