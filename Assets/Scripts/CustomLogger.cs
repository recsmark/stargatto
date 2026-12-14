using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Networking;

public static class CustomLogger
{
    [Conditional("UNITY_EDITOR")]
    public static void Log(object message)
    {
        UnityEngine.Debug.Log(message);
    }

    [Conditional("UNITY_EDITOR")]
    public static void LogWarning(object message)
    {
        UnityEngine.Debug.LogWarning(message);
    }

    [Conditional("UNITY_EDITOR")]
    public static void LogError(object message)
    {
        UnityEngine.Debug.LogError(message);
    }

    // Run this coroutine via StartCoroutine(...) on a MonoBehaviour instance
    public static IEnumerator SendLogToServer(string message, string serverUrl)
    {
        string url = serverUrl + "?msg=" + UnityWebRequest.EscapeURL(message);
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
        }
    }
}