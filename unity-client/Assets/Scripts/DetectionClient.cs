// DetectionClient.cs
// Sends a JPEG frame to the Python server and parses the JSON response.
// Attach this to any GameObject in the scene.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class Detection
{
    public string label;
    public float confidence;
    public int[] bbox; // [x, y, width, height] in image pixels
}

[Serializable]
public class DetectionResponse
{
    public List<Detection> detections;
    public int frame_width;
    public int frame_height;
}

public class DetectionClient : MonoBehaviour
{
    [Header("Server Settings")]
    [Tooltip("Address of the Python FastAPI server.")]
    public string serverUrl = "http://127.0.0.1:8000/detect";

    // Called by CameraCapture when a new frame is ready.
    // Passes detections + actual frame dimensions the server processed.
    public event Action<List<Detection>, int, int> OnDetectionsReceived;

    private bool _isBusy;

    public void SendFrame(byte[] jpegBytes)
    {
        // Drop the frame if the previous request is still in flight
        if (_isBusy) return;
        StartCoroutine(PostFrame(jpegBytes));
    }

    private IEnumerator PostFrame(byte[] jpegBytes)
    {
        _isBusy = true;

        WWWForm form = new WWWForm();
        form.AddBinaryData("image", jpegBytes, "frame.jpg", "image/jpeg");

        using (UnityWebRequest req = UnityWebRequest.Post(serverUrl, form))
        {
            req.timeout = 10;

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[DetectionClient] Request failed: {req.error}");
                _isBusy = false;
                yield break;
            }

            string json = req.downloadHandler.text;
            Debug.Log($"[DetectionClient] JSON: {json}");

            DetectionResponse response = JsonUtility.FromJson<DetectionResponse>(json);
            if (response != null && response.detections != null)
                OnDetectionsReceived?.Invoke(response.detections, response.frame_width, response.frame_height);
        }

        _isBusy = false;
    }
}
