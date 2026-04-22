// CameraCapture.cs
// Captures a frame from the webcam every `captureInterval` seconds
// and passes it to DetectionClient.
// Attach to the same GameObject as DetectionClient.
// Optionally assign a RawImage UI element to preview the camera feed.

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(DetectionClient))]
public class CameraCapture : MonoBehaviour
{
    [Header("Capture Settings")]
    [Tooltip("Seconds between each detection request.")]
    public float captureInterval = 1.0f;

    [Tooltip("Webcam device index (0 = default camera).")]
    public int cameraIndex = 0;

    [Tooltip("Optional: assign a RawImage to show the live camera feed.")]
    public RawImage previewImage;

    // Capture resolution — Full HD landscape
    private const int CaptureWidth  = 1920;
    private const int CaptureHeight = 1080;

    private WebCamTexture _webcam;
    private DetectionClient _client;
    private Texture2D _snapshot;
    private bool _isRunning;

    private void Start()
    {
        _client = GetComponent<DetectionClient>();
        StartCamera();
    }

    private void Update()
    {
        // Correct vertical flip once the webcam reports its actual orientation.
        if (previewImage == null || _webcam == null || !_webcam.isPlaying) return;

        float scaleY = _webcam.videoVerticallyMirrored ? -1f : 1f;
        previewImage.uvRect = new Rect(0f, scaleY == -1f ? 1f : 0f, 1f, scaleY);
    }

    private void OnDestroy()
    {
        StopCamera();
    }

    private void StartCamera()
    {
        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogError("[CameraCapture] No webcam found.");
            return;
        }

        string deviceName = devices[Mathf.Clamp(cameraIndex, 0, devices.Length - 1)].name;
        _webcam = new WebCamTexture(deviceName, CaptureWidth, CaptureHeight, 30);
        _webcam.Play();

        if (previewImage != null)
        {
            previewImage.texture = _webcam;
            // WebCamTexture on Windows is often flipped vertically.
            // videoVerticallyMirrored is set once the camera starts streaming,
            // so we apply the fix in Update() instead (see below).
        }

        _snapshot = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);
        _isRunning = true;

        StartCoroutine(CaptureLoop());
        Debug.Log($"[CameraCapture] Started camera: {deviceName}");
    }

    private void StopCamera()
    {
        _isRunning = false;
        if (_webcam != null && _webcam.isPlaying)
            _webcam.Stop();
    }

    private IEnumerator CaptureLoop()
    {
        // Wait until the webcam feed is actually streaming
        while (!_webcam.didUpdateThisFrame)
            yield return null;

        while (_isRunning)
        {
            yield return new WaitForSeconds(captureInterval);

            if (!_webcam.isPlaying) continue;

            byte[] jpegBytes = GrabJpeg();
            if (jpegBytes != null)
                _client.SendFrame(jpegBytes);
        }
    }

    private byte[] GrabJpeg()
    {
        try
        {
            // Copy current webcam frame into Texture2D
            _snapshot.SetPixels(_webcam.GetPixels());
            _snapshot.Apply();

            // Quality 85 — good balance between detail and transfer speed
            return _snapshot.EncodeToJPG(85);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[CameraCapture] Frame grab failed: {ex.Message}");
            return null;
        }
    }
}
