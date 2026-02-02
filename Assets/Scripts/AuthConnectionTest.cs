using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ConnectionTest : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_InputField urlInput;
    [SerializeField] private Image statusIcon;

    [Header("Default Credentials")]
    [SerializeField] private string defaultEmail = "test@example.com";
    [SerializeField] private string defaultPassword = "Password123!";

    [Header("Services")]
    [SerializeField] private AuthController authController;

    private Coroutine running;

    public void OnClick_TestConnection()
    {
        if (running != null)
            StopCoroutine(running);

        running = StartCoroutine(TestConnectionRoutine());
    }

    private IEnumerator TestConnectionRoutine()
    {
        // Optional: "neutral" anzeigen während Test läuft
        SetIconColor(Color.gray);

        string baseUrl = urlInput != null ? urlInput.text : "";
        bool done = false;
        bool success = false;

        yield return authController.TryLoginAndCheckMe(
            baseUrl: baseUrl,
            email: defaultEmail,
            password: defaultPassword,
            onResult: result =>
            {
                success = result;
                done = true;
            }
        );

        // Warten bis Callback gesetzt wurde (Sicherheit)
        while (!done) yield return null;

        SetIconColor(success ? Color.green : Color.red);
        running = null;
    }

    private void SetIconColor(Color c)
    {
        if (statusIcon != null)
            statusIcon.color = c;
    }
}
