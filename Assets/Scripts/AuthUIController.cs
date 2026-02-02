using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class AuthUIController : MonoBehaviour
{
    // Interface: Dein externes UI Toggle Script kann das implementieren
    public interface IScenarioCompletedHandler
    {
        void HandleScenarioCompleted(int scenarioNumber);
    }

    [Header("References")]
    public AuthApiClient api;

    [Header("System Info UI (Container)")]
    public GameObject systemInfoRoot;
    public Image systemInfoBackground;
    public TextMeshProUGUI statusText;

    [Header("Next Scenario Button")]
    public GameObject nextScenarioButtonRoot;

    [Header("Debug")]
    public bool debugToConsole = true;

    [Header("Auto Hide")]
    [Tooltip("Auto-Hide Dauer fuer normale Meldungen (Sekunden)")]
    public float autoHideSeconds = 5f;

    [Header("Connection Test UI")]
    public TMP_InputField baseUrlInput;

    [Header("Scenario 1 (R1) - Register UI")]
    public TMP_InputField regDisplayNameInput;
    public TMP_InputField regEmailInput;
    public TMP_InputField regPasswordInput;
    public TMP_InputField regConfirmPasswordInput;

    [Header("Scenario 1 - Login UI (legacy / optional)")]
    public TMP_InputField login1EmailInput;
    public TMP_InputField login1PasswordInput;

    [Header("Scenario 2 (A1) - Login UI")]
    public TMP_InputField login2EmailInput;
    public TMP_InputField login2PasswordInput;

    [Header("Scenario 3 (A2) - Shortcode UI")]
    public TMP_InputField shortcodeInput;

    [Header("Scenario 4 (A3) - QR Scan Login")]
    [Tooltip("Das GameObject, auf dem das MRUK (Script) liegt (Root). Wird an/aus geschaltet.")]
    public GameObject mrukRoot;

    [Tooltip("Dein Scanner-Skript, das am MRUK Trackable Added/Removed haengt.")]
    public AuthQRScanner qrScanner;

    [Tooltip("Timeout fuer QR Scan in Sekunden.")]
    public float qrScanTimeoutSeconds = 20f;

    [Header("Scenario 4 (A3) - UI Toggle on Success")]
    [Tooltip("Wird nach QR-Erkennung ausgeblendet (z.B. QR-Scan-UI).")]
    public GameObject qrSuccessHideObject;

    [Tooltip("Wird nach QR-Erkennung eingeblendet (z.B. Confirm-UI).")]
    public GameObject qrSuccessShowObject;

    [Header("Scenario 4 (A3) - UI Toggle on Timeout")]
    [Tooltip("Wird angezeigt, wenn der QR Scan Timeout erreicht (z.B. Timeout-Panel).")]
    public GameObject qrTimeoutShowObject;

    [Tooltip("Wird beim Timeout optional ausgeblendet (z.B. QR-Scan-UI).")]
    public GameObject qrTimeoutHideObject;

    [Header("Scenario Completed - External UI Toggle")]
    [Tooltip("Optional: anderes Script, das nach Szenario-Erfolg automatisch ausgefuehrt wird (muss IScenarioCompletedHandler implementieren).")]
    public MonoBehaviour externalScenarioCompletedHandler;

    [Tooltip("Wenn true, wird externalScenarioCompletedHandler nach erfolgreichem Szenario aufgerufen.")]
    public bool callExternalHandlerOnScenarioCompleted = true;

    [Tooltip("Optional: UnityEvent ohne Parameter (z.B. um per Inspector UI zu togglen).")]
    public UnityEvent onScenarioCompleted;

    [System.Serializable]
    public class IntUnityEvent : UnityEvent<int> { }

    [Tooltip("Optional: UnityEvent MIT Szenario-Nummer (z.B. fuer Toggle-Manager).")]
    public IntUnityEvent onScenarioCompletedWithNumber = new IntUnityEvent();

    [Header("Scenario Cleanup")]
    [Tooltip("Wenn true: loescht nach erfolgreichem Szenario automatisch den Nutzeraccount.")]
    public bool autoDeleteAccountAfterScenarioComplete = false;

    [Header("Tokens (Debug / Prototyp)")]
    [TextArea(1, 2)] public string accessToken;
    [TextArea(1, 2)] public string refreshToken;

    [Header("Current User (Runtime)")]
    public int currentUserId = -1;
    public string currentUserEmail;
    public string currentUserDisplayName;

    private const string DEFAULT_TEST_EMAIL = "test@example.com";
    private const string DEFAULT_TEST_PASSWORD = "Password123!";

    // Fix: wir merken uns zusaetzlich, ob es ein Error war
    private string _lastStatus = null;
    private bool _lastWasError = false;

    private Coroutine _autoHideCoroutine;
    private bool _currentStatusPersistent = false;

    private Coroutine _qrScanCoroutine;

    // QR Confirm Flow (neu)
    private string _qrPendingCode = null;
    private bool _qrWaitingForConfirm = false;
    private Coroutine _qrConfirmLoginCoroutine;

    // Farben
    private readonly Color _bgSuccess = new Color(0.20f, 0.75f, 0.35f, 1f);
    private readonly Color _bgError = new Color(0.85f, 0.25f, 0.25f, 1f);
    private readonly Color _textColor = Color.white;

    private void Awake()
    {
        if (api == null) api = GetComponent<AuthApiClient>();

        if (api != null && baseUrlInput != null && !string.IsNullOrEmpty(baseUrlInput.text))
            api.baseUrl = baseUrlInput.text.Trim();

        HideSystemInfoImmediate();
        SetNextScenarioButtonVisible(false);

        DebugLog("Awake");
    }

    // -------------------------
    // Szenario Label Mapping
    // -------------------------

    private string GetScenarioLabel(int scenarioNumber)
    {
        switch (scenarioNumber)
        {
            case 1: return "R1"; // Registrierung in VR
            case 2: return "A1"; // Anmeldung E-Mail/Passwort in VR
            case 3: return "A2"; // Anmeldung per Kurzcode
            case 4: return "A3"; // Anmeldung per QR-Code
            default: return "S" + scenarioNumber;
        }
    }

    // -------------------------
    // Sichtbarkeit
    // -------------------------

    private void SetNextScenarioButtonVisible(bool visible)
    {
        if (nextScenarioButtonRoot != null)
            nextScenarioButtonRoot.SetActive(visible);
    }

    private void ShowSystemInfoImmediate()
    {
        if (systemInfoRoot != null)
            systemInfoRoot.SetActive(true);
    }

    private void HideSystemInfoImmediate()
    {
        if (systemInfoRoot != null)
            systemInfoRoot.SetActive(false);
    }

    private bool IsSystemInfoVisible()
    {
        return systemInfoRoot != null && systemInfoRoot.activeSelf;
    }

    private void RestartAutoHideTimer()
    {
        if (_autoHideCoroutine != null)
            StopCoroutine(_autoHideCoroutine);

        _autoHideCoroutine = StartCoroutine(AutoHideAfterSeconds(autoHideSeconds));
    }

    private IEnumerator AutoHideAfterSeconds(float seconds)
    {
        yield return new WaitForSeconds(seconds);

        if (!_currentStatusPersistent)
            HideSystemInfoImmediate();

        _autoHideCoroutine = null;
    }

    // -------------------------
    // Status / Debug
    // -------------------------

    private void DebugLog(string msg)
    {
        if (debugToConsole) Debug.Log("[AuthUI] " + msg);
    }

    private void SetStatus(string msg, bool isError, bool persistent = false, bool force = false)
    {
        if (statusText == null) return;

        msg = (msg ?? "").Replace("\n", " ").Replace("\r", " ").Trim();

        bool isVisible = IsSystemInfoVisible();
        if (!force && isVisible && _lastStatus == msg && _lastWasError == isError)
            return;

        _lastStatus = msg;
        _lastWasError = isError;
        _currentStatusPersistent = persistent;

        ShowSystemInfoImmediate();

        if (systemInfoBackground != null)
            systemInfoBackground.color = isError ? _bgError : _bgSuccess;

        statusText.text = msg;
        statusText.color = _textColor;

        if (!persistent)
            RestartAutoHideTimer();
        else if (_autoHideCoroutine != null)
        {
            StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = null;
        }
    }

    // -------------------------
    // Helper: Inputs leeren
    // -------------------------

    private void ClearLoginFields()
    {
        if (login1EmailInput != null) login1EmailInput.text = "";
        if (login1PasswordInput != null) login1PasswordInput.text = "";

        if (login2EmailInput != null) login2EmailInput.text = "";
        if (login2PasswordInput != null) login2PasswordInput.text = "";
    }

    private void ClearRegisterFields()
    {
        if (regDisplayNameInput != null) regDisplayNameInput.text = "";
        if (regEmailInput != null) regEmailInput.text = "";
        if (regPasswordInput != null) regPasswordInput.text = "";
        if (regConfirmPasswordInput != null) regConfirmPasswordInput.text = "";
    }

    // -------------------------
    // Scenario Completed Helper
    // -------------------------

    private void MarkScenarioCompleted(int scenarioNumber, string successPrefix = null)
    {
        if (!string.IsNullOrWhiteSpace(successPrefix))
            SetStatus(successPrefix + " - Szenario erfolgreich abgeschlossen!", false, persistent: false, force: true);
        else
            SetStatus("Szenario erfolgreich abgeschlossen!", false, persistent: false, force: true);

        SetNextScenarioButtonVisible(true);

        TriggerScenarioCompletedActions(scenarioNumber);

        if (autoDeleteAccountAfterScenarioComplete)
        {
            StartCoroutine(DeleteCurrentAccountRoutine(scenarioNumber));
        }
    }

    private void TriggerScenarioCompletedActions(int scenarioNumber)
    {
        if (callExternalHandlerOnScenarioCompleted && externalScenarioCompletedHandler != null)
        {
            if (externalScenarioCompletedHandler is IScenarioCompletedHandler handler)
            {
                handler.HandleScenarioCompleted(scenarioNumber);
                DebugLog("External Handler called for scenario " + scenarioNumber);
            }
            else
            {
                DebugLog("External Handler assigned, but it does NOT implement IScenarioCompletedHandler.");
            }
        }

        if (onScenarioCompleted != null)
            onScenarioCompleted.Invoke();

        if (onScenarioCompletedWithNumber != null)
            onScenarioCompletedWithNumber.Invoke(scenarioNumber);
    }

    public void DeleteCurrentAccountFromApi()
    {
        StartCoroutine(DeleteCurrentAccountRoutine(-1));
    }

    private IEnumerator DeleteCurrentAccountRoutine(int scenarioNumber)
    {
        if (api == null)
        {
            SetStatus("Account-Loeschung: API Client fehlt", true, persistent: false, force: true);
            yield break;
        }

        if (currentUserId <= 0)
        {
            SetStatus("Account-Loeschung: Keine UserId vorhanden", true, persistent: false, force: true);
            yield break;
        }

        if (string.IsNullOrEmpty(accessToken))
        {
            SetStatus("Account-Loeschung: Kein AccessToken vorhanden", true, persistent: false, force: true);
            yield break;
        }

        SetStatus("Account wird geloescht...", false, persistent: true, force: true);

        bool done = false;
        bool ok = false;
        string msg = null;

        yield return StartCoroutine(api.DeleteUser(currentUserId, accessToken, (success, resultMsg) =>
        {
            ok = success;
            msg = resultMsg;
            done = true;
        }));

        while (!done) yield return null;

        if (!ok)
        {
            SetStatus("Account-Loeschung fehlgeschlagen: " + msg, true, persistent: false, force: true);
            yield break;
        }

        accessToken = "";
        refreshToken = "";
        currentUserId = -1;
        currentUserEmail = "";
        currentUserDisplayName = "";

        PlayerPrefs.DeleteKey("accessToken");
        PlayerPrefs.DeleteKey("refreshToken");
        PlayerPrefs.Save();

        SetStatus("Account geloescht", false, persistent: false, force: true);
    }

    // -------------------------
    // Connection Test
    // -------------------------

    public void OnConnectionTest()
    {
        DebugLog("Button: Verbindungstest");

        SetStatus("Verbindungstest laeuft...", false);
        SetNextScenarioButtonVisible(false);

        StartCoroutine(api.Login(
            new AuthApiClient.LoginRequest { email = DEFAULT_TEST_EMAIL, password = DEFAULT_TEST_PASSWORD },
            (ok, resp, err) =>
            {
                if (!ok)
                {
                    SetStatus("Verbindungstest fehlgeschlagen", true);
                    return;
                }

                SaveTokens(resp);
                SetStatus("Verbindung OK", false);
            }
        ));
    }

    // -------------------------
    // Szenario R1 - Register (Scenario 1)
    // -------------------------

    public void OnRegisterScenario1()
    {
        if (api == null)
        {
            SetStatus("API Client fehlt", true);
            return;
        }

        string displayName = regDisplayNameInput != null ? regDisplayNameInput.text.Trim() : "";
        string email = regEmailInput != null ? regEmailInput.text.Trim() : "";
        string pw = regPasswordInput != null ? regPasswordInput.text : "";
        string pw2 = regConfirmPasswordInput != null ? regConfirmPasswordInput.text : "";

        if (string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pw))
        {
            SetStatus("Bitte DisplayName, E-Mail und Passwort angeben", true);
            return;
        }

        if (pw != pw2)
        {
            SetStatus("Passwoerter stimmen nicht ueberein", true);
            return;
        }

        SetStatus("R1: Registrierung laeuft...", false);
        SetNextScenarioButtonVisible(false);

        var req = new AuthApiClient.RegisterRequest
        {
            email = email,
            password = pw,
            displayName = displayName
        };

        StartCoroutine(api.Register(req, (ok, msg) =>
        {
            if (!ok)
            {
                SetStatus("R1: Registrierung fehlgeschlagen: " + msg, true, persistent: false, force: true);
                return;
            }

            // Neu: Loginfelder NICHT befuellen
            ClearLoginFields();

            // Optional: Registerfelder leeren (kann hilfreich sein)
            ClearRegisterFields();

            // Szenario R1 ist erfolgreich abgeschlossen, sobald registriert wurde
            MarkScenarioCompleted(1, successPrefix: "Registrierung erfolgreich");
        }));
    }

    // -------------------------
    // Szenario A1 - Login (Scenario 2)
    // -------------------------

    public void OnLoginScenario2()
    {
        LoginInternal(login2EmailInput?.text, login2PasswordInput?.text, 2);
    }

    // Optional/Legacy
    public void OnLoginScenario1()
    {
        LoginInternal(login1EmailInput?.text, login1PasswordInput?.text, 1);
    }

    private void LoginInternal(string email, string pw, int scenarioNumber)
    {
        string label = GetScenarioLabel(scenarioNumber);

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pw))
        {
            SetStatus(label + ": Bitte E-Mail und Passwort eingeben", true);
            return;
        }

        SetStatus(label + ": Anmeldung laeuft...", false);
        SetNextScenarioButtonVisible(false);

        StartCoroutine(api.Login(
            new AuthApiClient.LoginRequest { email = email.Trim(), password = pw },
            (ok, resp, err) =>
            {
                if (!ok)
                {
                    SetStatus(label + ": Login fehlgeschlagen: " + err, true, persistent: false, force: true);
                    return;
                }

                SaveTokens(resp);
                MarkScenarioCompleted(scenarioNumber, successPrefix: "Login erfolgreich");
            }
        ));
    }

    // -------------------------
    // Szenario A2 - Shortcode Login (Scenario 3)
    // -------------------------

    public void OnShortcodeLoginScenario3()
    {
        string label = GetScenarioLabel(3);
        string code = shortcodeInput != null ? shortcodeInput.text.Trim() : "";

        if (string.IsNullOrEmpty(code) || code.Length != 6)
        {
            SetStatus(label + ": Ungueltiger Kurzcode", true);
            return;
        }

        SetStatus(label + ": Kurzcode-Login laeuft...", false);
        SetNextScenarioButtonVisible(false);

        StartCoroutine(api.LoginWithShortcode(code, (ok, resp, err) =>
        {
            if (!ok)
            {
                SetStatus(label + ": Kurzcode-Login fehlgeschlagen: " + err, true, persistent: false, force: true);
                return;
            }

            SaveTokens(resp);
            MarkScenarioCompleted(3, successPrefix: "Login erfolgreich");
        }));
    }

    // -------------------------
    // Szenario A3 - QR Scan (Scenario 4)
    // Besonderheit: QR gefunden -> NICHT direkt bestanden
    // Stattdessen muss ein Button geklickt werden, der final anmeldet
    // -------------------------

    public void OnQrScanLoginScenario4()
    {
        if (api == null)
        {
            SetStatus("API Client fehlt", true);
            return;
        }

        if (mrukRoot == null || qrScanner == null)
        {
            SetStatus("MRUK Root oder QR Scanner nicht zugewiesen", true);
            return;
        }

        // Reset Confirm State
        _qrPendingCode = null;
        _qrWaitingForConfirm = false;

        // UI Reset (Success/Confirm)
        if (qrSuccessHideObject != null) qrSuccessHideObject.SetActive(true);
        if (qrSuccessShowObject != null) qrSuccessShowObject.SetActive(false);

        // Timeout UI Reset
        if (qrTimeoutShowObject != null) qrTimeoutShowObject.SetActive(false);
        if (qrTimeoutHideObject != null) qrTimeoutHideObject.SetActive(true);

        if (_qrScanCoroutine != null)
            StopCoroutine(_qrScanCoroutine);

        _qrScanCoroutine = StartCoroutine(QrScanRoutineOnly());
    }

    // NEU: Diese Routine scannt nur und zeigt Confirm UI an (macht KEINEN Login)
    private IEnumerator QrScanRoutineOnly()
    {
        string label = GetScenarioLabel(4);

        SetNextScenarioButtonVisible(false);

        mrukRoot.SetActive(true);
        qrScanner.Clear();

        SetStatus(label + ": Suche nach QR Code...", false, persistent: true, force: true);

        bool gotPayload = false;
        string payload = null;

        void OnPayloadDetected(string p)
        {
            if (gotPayload) return;
            gotPayload = true;
            payload = p;
        }

        qrScanner.PayloadDetected += OnPayloadDetected;

        float startTime = Time.time;

        while (!gotPayload && (Time.time - startTime) < qrScanTimeoutSeconds)
            yield return null;

        qrScanner.PayloadDetected -= OnPayloadDetected;

        // Timeout
        if (!gotPayload || string.IsNullOrEmpty(payload))
        {
            mrukRoot.SetActive(false);

            if (qrTimeoutHideObject != null) qrTimeoutHideObject.SetActive(false);
            if (qrTimeoutShowObject != null) qrTimeoutShowObject.SetActive(true);

            SetStatus(label + ": Kein QR Code gefunden (Timeout)", true, persistent: false, force: true);
            _qrScanCoroutine = null;
            yield break;
        }

        payload = payload.Trim();

        // Payload muss 6-stellig sein
        if (payload.Length != 6 || !IsAllDigits(payload))
        {
            mrukRoot.SetActive(false);

            if (qrTimeoutHideObject != null) qrTimeoutHideObject.SetActive(false);
            if (qrTimeoutShowObject != null) qrTimeoutShowObject.SetActive(true);

            SetStatus(label + ": QR Payload ist kein gueltiger 6-stelliger Code", true, persistent: false, force: true);
            _qrScanCoroutine = null;
            yield break;
        }

        // QR wurde gefunden -> Confirm UI anzeigen, aber noch NICHT einloggen
        mrukRoot.SetActive(false);

        _qrPendingCode = payload;
        _qrWaitingForConfirm = true;

        // Scan UI ausblenden, Confirm UI einblenden
        if (qrSuccessHideObject != null) qrSuccessHideObject.SetActive(false);
        if (qrSuccessShowObject != null) qrSuccessShowObject.SetActive(true);

        // Timeout UI sicherheitshalber aus
        if (qrTimeoutShowObject != null) qrTimeoutShowObject.SetActive(false);
        if (qrTimeoutHideObject != null) qrTimeoutHideObject.SetActive(true);

        SetStatus(label + ": QR Code erkannt. Bitte bestaetigen.", false, persistent: false, force: true);

        _qrScanCoroutine = null;
    }

    // Diese Funktion wird vom Confirm Button aufgerufen
    public void OnConfirmQrLoginScenario4()
    {
        string label = GetScenarioLabel(4);

        if (!_qrWaitingForConfirm || string.IsNullOrEmpty(_qrPendingCode))
        {
            SetStatus(label + ": Kein QR Code zum Bestaetigen vorhanden", true, persistent: false, force: true);
            return;
        }

        if (_qrConfirmLoginCoroutine != null)
            StopCoroutine(_qrConfirmLoginCoroutine);

        _qrConfirmLoginCoroutine = StartCoroutine(QrConfirmLoginRoutine(_qrPendingCode));
    }

    private IEnumerator QrConfirmLoginRoutine(string code)
    {
        string label = GetScenarioLabel(4);

        SetStatus(label + ": Anmeldung laeuft...", false, persistent: true, force: true);

        bool requestDone = false;
        bool ok = false;
        AuthApiClient.LoginResponse resp = null;
        string err = null;

        yield return StartCoroutine(api.LoginWithShortcode(code, (success, r, e) =>
        {
            ok = success;
            resp = r;
            err = e;
            requestDone = true;
        }));

        while (!requestDone) yield return null;

        if (!ok)
        {
            SetStatus(label + ": Login fehlgeschlagen: " + err, true, persistent: false, force: true);
            _qrConfirmLoginCoroutine = null;
            yield break;
        }

        SaveTokens(resp);

        _qrWaitingForConfirm = false;
        _qrPendingCode = null;

        // Confirm UI bleibt sichtbar oder kann hier umgeschaltet werden.
        // Wenn du willst: Confirm UI aus und z.B. Success Panel an, dann hier togglen.

        MarkScenarioCompleted(4, successPrefix: "Login erfolgreich");

        _qrConfirmLoginCoroutine = null;
    }

    private bool IsAllDigits(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] < '0' || s[i] > '9') return false;
        }
        return true;
    }

    // -------------------------
    // Token / Reset
    // -------------------------

    private void SaveTokens(AuthApiClient.LoginResponse resp)
    {
        if (resp == null) return;

        accessToken = resp.accessToken;
        refreshToken = resp.refreshToken;

        if (resp.user != null)
        {
            currentUserId = resp.user.id;
            currentUserEmail = resp.user.email;
            currentUserDisplayName = resp.user.displayName;
        }

        PlayerPrefs.SetString("accessToken", accessToken);
        PlayerPrefs.SetString("refreshToken", refreshToken);
        PlayerPrefs.Save();

        DebugLog("Tokens gespeichert (UserId=" + currentUserId + ")");
    }

    public void ResetScenarioUiState()
    {
        _currentStatusPersistent = false;
        _lastStatus = null;
        _lastWasError = false;

        // Optional: Felder leeren, damit man "sauber" startet
        ClearLoginFields();

        HideSystemInfoImmediate();
        SetNextScenarioButtonVisible(false);
    }
}
