using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.Networking;
using ARMuseum.Model;

namespace ARMuseum.Service
{
    // Singleton that handles all HTTP calls to the backend
    [ExcludeFromCodeCoverage] // Requires live network and backend server
    public class APIManager : MonoBehaviour
    {
        public static APIManager Instance { get; private set; }

        [Header("API Config")]
        [SerializeField] private string baseURL = "http://localhost:5000";

        // standard singleton setup — survives scene loads
        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        // lightweight check — only fetches the updatedAt timestamp so we can compare versions
        // backend endpoint: GET /check?targetId={id}  →  { "updatedAt": "..." }
        public void CheckUpdatedAt(string targetId, Action<string> onSuccess, Action<string> onError)
        {
            StartCoroutine(CheckUpdatedAtCoroutine(targetId, onSuccess, onError));
        }

        // sends the check request and parses the updatedAt field from the response
        private IEnumerator CheckUpdatedAtCoroutine(string targetId, Action<string> onSuccess, Action<string> onError)
        {
            string url = $"{baseURL}/check?targetId={targetId}";

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    onError?.Invoke(request.error);
                    yield break;
                }

                try
                {
                    ExhibitData partial = JsonUtility.FromJson<ExhibitData>(request.downloadHandler.text);
                    onSuccess?.Invoke(partial.updatedAt);
                }
                catch (System.Exception e)
                {
                    onError?.Invoke(e.Message);
                }
            }
        }

        // fetch the full exhibit data (title, introduction, image URLs, etc.)
        public void GetExhibitData(string targetId, Action<ExhibitData> onSuccess, Action<string> onError)
        {
            StartCoroutine(GetExhibitDataCoroutine(targetId, onSuccess, onError));
        }

        // sends the request and parses the full ExhibitData object from JSON
        private IEnumerator GetExhibitDataCoroutine(string targetId, Action<ExhibitData> onSuccess, Action<string> onError)
        {
            string url = $"{baseURL}/get?targetId={targetId}";
            Debug.Log($"[APIManager] Request: {url}");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[APIManager] Request failed: {request.error}");
                    onError?.Invoke(request.error);
                    yield break;
                }

                string json = request.downloadHandler.text;
                Debug.Log($"[APIManager] Response received: {json}");

                if (json == "{}" || string.IsNullOrEmpty(json))
                {
                    Debug.LogWarning("[APIManager] No exhibit data found");
                    onError?.Invoke("Data not found");
                    yield break;
                }

                try
                {
                    ExhibitData data = JsonUtility.FromJson<ExhibitData>(json);
                    Debug.Log($"[APIManager] Parse successful");
                    Debug.Log($"   Target ID: {data.targetId}");
                    Debug.Log($"   Title: {data.title}");
                    Debug.Log($"   Introduction: {data.introduction}");
                    onSuccess?.Invoke(data);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[APIManager] Parse failed: {e.Message}");
                    onError?.Invoke(e.Message);
                }
            }
        }
    }
}
