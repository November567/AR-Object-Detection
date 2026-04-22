// ARModelSpawner.cs
// Shows a 3D model at the detected object's screen position.
//
// Setup:
//  1. Attach this script to any GameObject in the scene.
//  2. Assign the same DetectionClient GameObject to `detectionSource`.
//  3. Set the capture resolution to match CameraCapture (default 720x1280).
//  4. In the `Model Map` list, add one entry per label:
//       Label  = "bottle"
//       Prefab = drag your 3D prefab here
//  5. The model will appear floating in front of the camera at the
//     detected position when Play is pressed.

using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class LabelModelEntry
{
    public string label;
    public GameObject prefab;
    [Tooltip("Scale for this specific model. Overrides global Model Scale if > 0.")]
    public float scale = 0f;
    [Tooltip("Per-label position offset added on top of global offsets.")]
    public Vector3 positionOffset = Vector3.zero;
    [Tooltip("Initial rotation of the model in euler angles (X, Y, Z).")]
    public Vector3 rotation = Vector3.zero;
}

public class ARModelSpawner : MonoBehaviour
{
    [Header("References")]
    public DetectionClient detectionSource;
    public Camera arCamera; // assign Main Camera

    [Header("Model Map  (label → prefab)")]
    public List<LabelModelEntry> modelMap = new List<LabelModelEntry>();

    [Header("Spin")]
    [Tooltip("Degrees per second to spin the model when detected.")]
    public float spinSpeed = 90f;

    [Header("Placement")]
    [Tooltip("How far in front of the camera to place the model (metres).")]
    public float spawnDistance = 2.0f;

    [Tooltip("Move model down (negative) or up (positive).")]
    public float verticalOffset = -0.5f;

    [Tooltip("Move model left (negative) or right (positive).")]
    public float horizontalOffset = 0f;

    [Tooltip("Scale applied to every spawned model.")]
    public float modelScale = 0.3f;

    [Header("Capture resolution (must match CameraCapture)")]
    public int captureWidth  = 1920;
    public int captureHeight = 1080;

    // label → live instance
    private readonly Dictionary<string, GameObject> _active
        = new Dictionary<string, GameObject>();

    // label → prefab (built from modelMap for fast lookup)
    private readonly Dictionary<string, GameObject> _prefabLookup
        = new Dictionary<string, GameObject>();

    // label → per-label scale
    private readonly Dictionary<string, float> _scaleLookup
        = new Dictionary<string, float>();

    // label → per-label position offset
    private readonly Dictionary<string, Vector3> _offsetLookup
        = new Dictionary<string, Vector3>();

    // label → per-label rotation
    private readonly Dictionary<string, Quaternion> _rotationLookup
        = new Dictionary<string, Quaternion>();

    private void Start()
    {
        if (arCamera == null)
            arCamera = Camera.main;

        foreach (var entry in modelMap)
        {
            if (entry.prefab != null)
            {
                _prefabLookup[entry.label]   = entry.prefab;
                _scaleLookup[entry.label]    = entry.scale > 0 ? entry.scale : modelScale;
                _offsetLookup[entry.label]   = entry.positionOffset;
                _rotationLookup[entry.label] = Quaternion.Euler(entry.rotation);
            }
        }

        if (detectionSource != null)
            detectionSource.OnDetectionsReceived += OnDetectionsReceived;
    }

    private void OnDestroy()
    {
        if (detectionSource != null)
            detectionSource.OnDetectionsReceived -= OnDetectionsReceived;
    }

    // -----------------------------------------------------------------------

    private void Update()
    {
        // Spin all active models
        foreach (var kv in _active)
            if (kv.Value.activeSelf)
                kv.Value.transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
    }

    private int _frameWidth  = 1920;
    private int _frameHeight = 1080;

    private void OnDetectionsReceived(List<Detection> detections, int frameW, int frameH)
    {
        _frameWidth  = frameW;
        _frameHeight = frameH;

        // Track which labels are active this frame
        HashSet<string> seen = new HashSet<string>();

        foreach (var det in detections)
        {
            if (!_prefabLookup.ContainsKey(det.label)) continue;

            seen.Add(det.label);

            Vector3 worldPos = BboxCenterToWorld(det);
            if (_offsetLookup.TryGetValue(det.label, out Vector3 labelOffset))
                worldPos += labelOffset;

            if (_active.TryGetValue(det.label, out GameObject existing))
            {
                // Snap directly to detected position
                existing.transform.position = worldPos;
                existing.SetActive(true);
            }
            else
            {
                // Spawn new instance
                float s = _scaleLookup.TryGetValue(det.label, out float ls) ? ls : modelScale;
                Quaternion rot = _rotationLookup.TryGetValue(det.label, out Quaternion lr) ? lr : Quaternion.identity;
                GameObject go = Instantiate(_prefabLookup[det.label], worldPos, rot);
                go.transform.localScale = Vector3.one * s;
                _active[det.label] = go;
            }
        }

        // Hide models whose label wasn't detected this frame
        foreach (var kv in _active)
        {
            if (!seen.Contains(kv.Key))
                kv.Value.SetActive(false);
        }
    }

    // -----------------------------------------------------------------------
    // Convert bbox centre (image pixels) → world position in front of camera
    // Uses ScreenToWorldPoint so it matches exactly what BoundingBoxRenderer draws.
    // -----------------------------------------------------------------------
    private Vector3 BboxCenterToWorld(Detection det)
    {
        if (det.bbox == null || det.bbox.Length < 4)
            return arCamera.transform.position + arCamera.transform.forward * spawnDistance;

        // Bbox centre in image space
        float imgX = det.bbox[0] + det.bbox[2] * 0.5f;
        float imgY = det.bbox[1] + det.bbox[3] * 0.5f;

        // Image → screen pixel coords using actual frame size from server
        // Image Y is top-down; screen Y is bottom-up
        float screenX = (imgX / _frameWidth)  * Screen.width;
        float screenY = (1f - imgY / _frameHeight) * Screen.height;

        // Screen pixel + depth → world position
        Vector3 screenPoint = new Vector3(screenX, screenY, spawnDistance);
        Vector3 worldPos = arCamera.ScreenToWorldPoint(screenPoint);
        worldPos.y += verticalOffset;
        worldPos.x += horizontalOffset;
        return worldPos;
    }
}
