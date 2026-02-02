using TMPro;
using UnityEngine;

public class AuthButton : MonoBehaviour
{
    [Header("InputFields")]
    [SerializeField] private TMP_InputField emailInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private TMP_InputField shortcodeInput;

    [Header("AuthController")]
    [SerializeField] private AuthController auth;

    [Header("SuccessCanvas")]
    [SerializeField] private GameObject successCanvas;

    public void OnClick()
    {
        string email = emailInput ? emailInput.text.Trim() : "";
        string password = passwordInput ? passwordInput.text : "";
        string shortcode = shortcodeInput ? shortcodeInput.text.Trim() : "";

        Debug.Log($"AuthButtonEmail: {email}");
        Debug.Log($"AuthButtonPassword: {password}");
        Debug.Log($"AuthButtonShortcode: {shortcode}");
    }
}
