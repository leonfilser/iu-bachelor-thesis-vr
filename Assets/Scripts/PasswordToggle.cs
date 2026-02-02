using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PasswordToggleTMP : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_InputField passwordField;
    [SerializeField] private Image eyeIcon;

    [Header("Sprites")]
    [SerializeField] private Sprite eyeOpenSprite;
    [SerializeField] private Sprite eyeClosedSprite;

    private bool isVisible = false;

    private void Start()
    {
        SetVisibility(false);
    }

    public void TogglePasswordVisibility()
    {
        SetVisibility(!isVisible);
    }

    private void SetVisibility(bool visible)
    {
        isVisible = visible;

        // Cursorposition merken (falls Feld gerade aktiv ist)
        int caretPos = passwordField.caretPosition;
        int selectionPos = passwordField.stringPosition;

        // ContentType umschalten
        passwordField.contentType = isVisible
            ? TMP_InputField.ContentType.Standard
            : TMP_InputField.ContentType.Password;

        // Anzeige aktualisieren
        passwordField.ForceLabelUpdate();

        // ✅ Wichtig: NICHT ActivateInputField() aufrufen -> verhindert Tastatur Pop-up
        // Cursor nur zurücksetzen, wenn Field schon fokussiert ist
        if (passwordField.isFocused)
        {
            passwordField.caretPosition = Mathf.Clamp(caretPos, 0, passwordField.text.Length);
            passwordField.stringPosition = Mathf.Clamp(selectionPos, 0, passwordField.text.Length);
        }

        // Icon umschalten
        if (eyeIcon != null)
            eyeIcon.sprite = isVisible ? eyeOpenSprite : eyeClosedSprite;
    }
}
