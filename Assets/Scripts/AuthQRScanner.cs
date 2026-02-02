using System;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using TMPro;

public class AuthQRScanner : MonoBehaviour
{
    [Header("Optional UI (zeigt Payload an)")]
    [SerializeField] private TMP_Text payloadText;

    /// <summary>Letzter erkannter Payload.</summary>
    public string LastPayload { get; private set; }

    /// <summary>Feuert, sobald ein QR Payload erkannt wurde.</summary>
    public event Action<string> PayloadDetected;

    public void Clear()
    {
        LastPayload = null;
        if (payloadText != null)
            payloadText.text = string.Empty;
    }

    public void OnTrackableAdded(MRUKTrackable trackable)
    {
        Debug.Log($"Trackable of type {trackable.TrackableType} added");

        if (trackable.TrackableType == OVRAnchor.TrackableType.QRCode &&
            !string.IsNullOrEmpty(trackable.MarkerPayloadString))
        {
            string payload = trackable.MarkerPayloadString.Trim();

            Debug.Log($"QR Payload: {payload}");

            LastPayload = payload;

            if (payloadText != null)
                payloadText.text = payload;

            PayloadDetected?.Invoke(payload);
        }
    }

    public void OnTrackableRemoved(MRUKTrackable trackable)
    {
        Debug.Log($"Trackable of type {trackable.TrackableType} removed");

        if (trackable.TrackableType == OVRAnchor.TrackableType.QRCode && payloadText != null)
            payloadText.text = string.Empty;
    }
}
