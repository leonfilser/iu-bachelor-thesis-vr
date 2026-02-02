using UnityEngine;

public class UIToggle : MonoBehaviour
{
    [Header("Show UI elements")]
    [SerializeField] private GameObject[] showTargets;

    [Header("Hide UI elements")]
    [SerializeField] private GameObject[] hideTargets;

    [Header("Toggle UI elements")]
    [SerializeField] private GameObject[] toggleTargets;

    public void Toggle()
    {
        // Show
        foreach (var go in showTargets)
        {
            if (!go) continue;
            go.SetActive(true);
        }

        // Hide
        foreach (var go in hideTargets)
        {
            if (!go) continue;
            go.SetActive(false);
        }

        // Toggle
        foreach (var go in toggleTargets)
        {
            if (!go) continue;
            go.SetActive(!go.activeSelf);
        }
    }
}
