// BoundingBoxRenderer.cs
// Draws bounding boxes and labels on a UI Canvas overlay.
//
// Setup in Unity:
//  1. Create a Canvas (Screen Space – Overlay, sort order 10).
//  2. Set Canvas Scaler to "Scale With Screen Size", ref 640x480.
//  3. Attach this script to the Canvas GameObject.
//  4. Assign the same GameObject that has DetectionClient to the
//     `detectionSource` field.
//  5. Assign a font to `labelFont` (or leave null for the default).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BoundingBoxRenderer : MonoBehaviour
{
    [Header("References")]
    [Tooltip("GameObject that has DetectionClient attached.")]
    public DetectionClient detectionSource;

    [Header("Box Style")]
    public Color boxColor   = new Color(0f, 1f, 0f, 0.8f);
    public Color labelColor = Color.white;
    public int   borderSize = 2;

    [Header("Label")]
    public Font  labelFont;
    public int   fontSize = 18;

    // The canvas RectTransform — boxes are sized relative to this
    private RectTransform _canvasRect;

    // Pool of active box/label pairs
    private readonly List<(RectTransform box, Text label)> _pool
        = new List<(RectTransform, Text)>();

    private void Awake()
    {
        _canvasRect = GetComponent<RectTransform>();
    }

    private void Start()
    {
        if (detectionSource == null)
        {
            Debug.LogError("[BoundingBoxRenderer] detectionSource is not assigned.");
            return;
        }
        detectionSource.OnDetectionsReceived += OnDetections;
    }

    private void OnDestroy()
    {
        if (detectionSource != null)
            detectionSource.OnDetectionsReceived -= OnDetections;
    }

    private void OnDetections(List<Detection> detections, int frameW, int frameH)
    {
        _frameWidth  = frameW;
        _frameHeight = frameH;
        DrawDetections(detections);
    }

    private int _frameWidth  = 1920;
    private int _frameHeight = 1080;

    // -----------------------------------------------------------------------
    // Public API
    // -----------------------------------------------------------------------

    public void DrawDetections(List<Detection> detections)
    {
        // Hide boxes that are no longer needed
        for (int i = 0; i < _pool.Count; i++)
        {
            bool active = i < detections.Count;
            _pool[i].box.gameObject.SetActive(active);
        }

        for (int i = 0; i < detections.Count; i++)
        {
            if (i >= _pool.Count)
                _pool.Add(CreateBoxAndLabel());

            UpdateBoxAndLabel(_pool[i], detections[i]);
        }
    }

    // -----------------------------------------------------------------------
    // Internal helpers
    // -----------------------------------------------------------------------

    // Server sends bbox in image-pixel coords (640x480).
    // We map those to canvas coords using the canvas reference resolution.
    private void UpdateBoxAndLabel(
        (RectTransform box, Text label) pair, Detection det)
    {
        if (det.bbox == null || det.bbox.Length < 4) return;

        int   px = det.bbox[0];
        int   py = det.bbox[1];
        int   pw = det.bbox[2];
        int   ph = det.bbox[3];

        // Scale from image space (640x480) to canvas space
        float cw = _canvasRect.rect.width;
        float ch = _canvasRect.rect.height;

        float scaleX = cw / _frameWidth;
        float scaleY = ch / _frameHeight;

        float cx = px * scaleX;
        // Unity UI Y origin is bottom-left; image Y origin is top-left
        float cy = ch - (py + ph) * scaleY;
        float bw = pw * scaleX;
        float bh = ph * scaleY;

        RectTransform box = pair.box;
        box.anchoredPosition = new Vector2(cx, cy);
        box.sizeDelta        = new Vector2(bw, bh);
        box.gameObject.SetActive(true);

        pair.label.text = $"{det.label}  {det.confidence:P0}";
    }

    private (RectTransform box, Text label) CreateBoxAndLabel()
    {
        // --- Outline box ---
        GameObject boxGO = new GameObject("BBox", typeof(RectTransform), typeof(Image));
        boxGO.transform.SetParent(transform, false);

        RectTransform rt = boxGO.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot     = Vector2.zero;

        Image img = boxGO.GetComponent<Image>();
        img.color  = boxColor;
        img.sprite = CreateBorderSprite();
        img.type   = Image.Type.Sliced;

        // --- Label text (anchored to top of box) ---
        GameObject labelGO = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGO.transform.SetParent(boxGO.transform, false);

        RectTransform labelRt = labelGO.GetComponent<RectTransform>();
        labelRt.anchorMin        = new Vector2(0f, 1f);
        labelRt.anchorMax        = new Vector2(1f, 1f);
        labelRt.pivot            = new Vector2(0f, 0f);
        labelRt.anchoredPosition = new Vector2(0f, 2f);
        labelRt.sizeDelta        = new Vector2(0f, fontSize + 4);

        Text txt = labelGO.GetComponent<Text>();
        txt.color     = labelColor;
        txt.fontSize  = fontSize;
        txt.font      = labelFont != null ? labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.alignment = TextAnchor.LowerLeft;

        return (rt, txt);
    }

    // Creates a simple transparent box with a 1-pixel coloured border
    private static Sprite CreateBorderSprite()
    {
        const int size   = 8;
        const int border = 2;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[]   px  = new Color[size * size];

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool onBorder = x < border || x >= size - border
                         || y < border || y >= size - border;
            px[y * size + x] = onBorder ? Color.white : Color.clear;
        }

        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Point;

        return Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            1f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
    }
}
