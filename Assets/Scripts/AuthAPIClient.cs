using System;
using System.Text;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class AuthApiClient : MonoBehaviour
{
    [Header("API")]
    [Tooltip("z.B. http://152.53.132.106:3000")]
    public string baseUrl = "http://152.53.132.106:3000";

    // -------------------------
    // DTOs (minimal)
    // -------------------------

    [Serializable]
    public class RegisterRequest
    {
        public string email;
        public string password;
        public string displayName;
    }

    [Serializable]
    public class LoginRequest
    {
        public string email;
        public string password;
    }

    [Serializable]
    public class ShortcodeLoginRequest
    {
        public string code;
    }

    [Serializable]
    public class LoginResponse
    {
        public UserDto user;
        public string accessToken;
        public string refreshToken;
        public string tokenType;
        public int expiresIn;
    }

    [Serializable]
    public class UserDto
    {
        public int id;
        public string email;
        public string displayName;
    }

    // Für Fehler vom NestJS (häufig: { "message": "...", "statusCode": 401, "error": "Unauthorized" })
    [Serializable]
    private class ApiError
    {
        public string message;
        public int statusCode;
        public string error;
    }

    // -------------------------
    // Public API Calls
    // -------------------------

    public IEnumerator Register(RegisterRequest req, Action<bool, string> done)
    {
        yield return SendJson("/auth/register", "POST", req, null, (ok, body) =>
        {
            if (!ok)
            {
                done(false, ExtractErrorMessage(body));
                return;
            }
            done(true, "Registrierung erfolgreich");
        });
    }

    public IEnumerator Login(LoginRequest req, Action<bool, LoginResponse, string> done)
    {
        yield return SendJson("/auth/login", "POST", req, null, (ok, body) =>
        {
            if (!ok)
            {
                done(false, null, ExtractErrorMessage(body));
                return;
            }

            var parsed = JsonUtility.FromJson<LoginResponse>(body);
            if (parsed == null || string.IsNullOrEmpty(parsed.accessToken))
            {
                done(false, null, "Login fehlgeschlagen (ungültige Serverantwort)");
                return;
            }

            done(true, parsed, null);
        });
    }

    public IEnumerator LoginWithShortcode(string code, Action<bool, LoginResponse, string> done)
    {
        var req = new ShortcodeLoginRequest { code = code };
        yield return SendJson("/auth/shortcode", "POST", req, null, (ok, body) =>
        {
            if (!ok)
            {
                done(false, null, ExtractErrorMessage(body));
                return;
            }

            var parsed = JsonUtility.FromJson<LoginResponse>(body);
            if (parsed == null || string.IsNullOrEmpty(parsed.accessToken))
            {
                done(false, null, "Shortcode-Login fehlgeschlagen (ungültige Serverantwort)");
                return;
            }

            done(true, parsed, null);
        });
    }

    /// <summary>
    /// ✅ Löscht einen User in der API.
    /// Default: DELETE /users/{id}
    /// Benötigt Bearer Token.
    /// </summary>
    public IEnumerator DeleteUser(int userId, string accessToken, Action<bool, string> done)
    {
        if (userId <= 0)
        {
            done(false, "Ungültige userId");
            yield break;
        }

        if (string.IsNullOrEmpty(accessToken))
        {
            done(false, "AccessToken fehlt");
            yield break;
        }

        string path = "/users/" + userId;

        yield return SendJson(path, "DELETE", null, accessToken, (ok, body) =>
        {
            if (!ok)
            {
                done(false, ExtractErrorMessage(body));
                return;
            }

            // Viele APIs liefern bei DELETE 204 No Content (body leer) -> das ist OK
            done(true, "User gelöscht");
        });
    }

    // -------------------------
    // Low-level helper
    // -------------------------

    /// <summary>
    /// bearerToken optional: wird als Authorization: Bearer xyz gesetzt
    /// payload optional: bei null wird kein UploadHandler gesetzt (gut für DELETE/GET)
    /// </summary>
    private IEnumerator SendJson(string path, string method, object payload, string bearerToken, Action<bool, string> done)
    {
        string url = CombineUrl(baseUrl, path);

        using (var req = new UnityWebRequest(url, method))
        {
            // Download
            req.downloadHandler = new DownloadHandlerBuffer();

            // Headers
            req.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(bearerToken))
                req.SetRequestHeader("Authorization", "Bearer " + bearerToken);

            // Upload nur, wenn payload existiert
            if (payload != null)
            {
                string json = JsonUtility.ToJson(payload);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            }

            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success;

            // NestJS liefert oft JSON body auch bei Fehlern
            string body = req.downloadHandler != null ? req.downloadHandler.text : "";

            if (!ok && string.IsNullOrEmpty(body))
            {
                body = req.error;
            }

            done(ok, body);
        }
    }

    private string CombineUrl(string baseUrl, string path)
    {
        if (string.IsNullOrEmpty(baseUrl)) return path;
        if (string.IsNullOrEmpty(path)) return baseUrl;

        if (baseUrl.EndsWith("/")) baseUrl = baseUrl.TrimEnd('/');
        if (!path.StartsWith("/")) path = "/" + path;
        return baseUrl + path;
    }

    private string ExtractErrorMessage(string body)
    {
        if (string.IsNullOrEmpty(body)) return "Unbekannter Fehler";

        // Versuch: JSON Error parsen
        try
        {
            var err = JsonUtility.FromJson<ApiError>(body);
            if (err != null && !string.IsNullOrEmpty(err.message))
                return err.message;
        }
        catch { /* ignore */ }

        // Fallback: roher Text
        return body;
    }
}
