using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class AuthController : MonoBehaviour
{
    [Serializable]
    private class LoginRequest
    {
        public string email;
        public string password;
    }

    [Serializable]
    private class LoginResponse
    {
        public string accessToken;
        public string refreshToken;
    }

    public IEnumerator TryLoginAndCheckMe(string baseUrl, string email, string password, Action<bool> onResult)
    {
        // 1) Base URL normalisieren
        string normalizedBaseUrl = NormalizeBaseUrl(baseUrl);
        if (string.IsNullOrWhiteSpace(normalizedBaseUrl))
        {
            onResult?.Invoke(false);
            yield break;
        }

        // 2) Login
        string loginUrl = normalizedBaseUrl + "/auth/login";
        var loginBody = new LoginRequest { email = email, password = password };
        string loginJson = JsonUtility.ToJson(loginBody);

        using (var req = new UnityWebRequest(loginUrl, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(loginJson);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[AuthController] Login request failed: {req.error} | URL={loginUrl} | Body={req.downloadHandler.text}");
                onResult?.Invoke(false);
                yield break;
            }

            // HTTP Status prüfen
            if (req.responseCode < 200 || req.responseCode >= 300)
            {
                Debug.LogWarning($"[AuthController] Login bad status: {req.responseCode} | Body={req.downloadHandler.text}");
                onResult?.Invoke(false);
                yield break;
            }

            // Token auslesen
            LoginResponse token;
            try
            {
                token = JsonUtility.FromJson<LoginResponse>(req.downloadHandler.text);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AuthController] Could not parse login response: {e.Message} | Raw={req.downloadHandler.text}");
                onResult?.Invoke(false);
                yield break;
            }

            if (token == null || string.IsNullOrWhiteSpace(token.accessToken))
            {
                Debug.LogWarning($"[AuthController] accessToken missing in response. Raw={req.downloadHandler.text}");
                onResult?.Invoke(false);
                yield break;
            }

            // 3) /auth/me (zusätzlicher “Existiert + Token gültig + Verbindung ok”-Check)
            string meUrl = normalizedBaseUrl + "/auth/me";
            using (var meReq = UnityWebRequest.Get(meUrl))
            {
                meReq.downloadHandler = new DownloadHandlerBuffer();
                meReq.SetRequestHeader("Authorization", $"Bearer {token.accessToken}");

                yield return meReq.SendWebRequest();

                if (meReq.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[AuthController] /auth/me failed: {meReq.error} | URL={meUrl}");
                    onResult?.Invoke(false);
                    yield break;
                }

                if (meReq.responseCode < 200 || meReq.responseCode >= 300)
                {
                    Debug.LogWarning($"[AuthController] /auth/me bad status: {meReq.responseCode} | Body={meReq.downloadHandler.text}");
                    onResult?.Invoke(false);
                    yield break;
                }

                // Wenn /me 2xx liefert, ist Verbindung + User ok
                onResult?.Invoke(true);
            }
        }
    }

    /// <summary>
    /// Erwartet Eingabe wie "http://localhost" oder "http://localhost:8080".
    /// - entfernt trailing slash
    /// - wenn kein Port angegeben ist: optional defaultPort anhängen
    /// </summary>
    private string NormalizeBaseUrl(string input, int defaultPort = 8080)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        string url = input.Trim();

        // Optional: wenn jemand nur "localhost" eintippt
        if (!url.StartsWith("http://") && !url.StartsWith("https://"))
            url = "http://" + url;

        // Trailing slash entfernen
        if (url.EndsWith("/"))
            url = url.TrimEnd('/');

        // Wenn kein Port drin ist, defaultPort anhängen (typischer Fall bei "http://localhost")
        // Achtung: Bei echten Domains ohne Port ist das evtl. unerwünscht – bei dir aber praktisch.
        try
        {
            var uri = new Uri(url);
            bool hasExplicitPort = !(uri.IsDefaultPort); // defaultPort (80/443) zählt als default

            // Wenn user "http://localhost" (Port 80 default) eingibt → wir wollen 8080
            if (uri.Port == 80 && uri.Scheme == "http")
            {
                url = $"{uri.Scheme}://{uri.Host}:{defaultPort}";
            }
            else if (uri.Port == 443 && uri.Scheme == "https")
            {
                // lässt du meistens so, außer du willst auch für https auf 8080 mappen (normalerweise nicht)
            }
        }
        catch
        {
            // Wenn Uri parse schiefgeht → fail
            return "";
        }

        return url;
    }
}
