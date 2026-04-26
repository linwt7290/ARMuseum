using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace ARMuseum.Service
{
    // Singleton service that handles image loading with a cache-first strategy.
    [ExcludeFromCodeCoverage] // Requires live network for image downloads
    // Checks LocalDatabase for cached images first; falls back to network download.
    // Callers receive each texture as soon as it's ready, plus a final completion callback.
    public class ImageCacheService : MonoBehaviour
    {
        public static ImageCacheService Instance { get; private set; }

        private void Awake()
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

        // Load all images for a given exhibit.
        // onEach:     called once per successfully loaded texture, in order
        // onComplete: called after all URLs have been processed (success or failure)
        public void LoadImages(string targetId, List<string> imageUrls,
            Action<Texture2D> onEach, Action onComplete)
        {
            StartCoroutine(LoadImagesCoroutine(targetId, imageUrls, onEach, onComplete));
        }

        private IEnumerator LoadImagesCoroutine(string targetId, List<string> imageUrls,
            Action<Texture2D> onEach, Action onComplete)
        {
            var db = LocalDatabase.Instance;

            for (int i = 0; i < imageUrls.Count; i++)
            {
                string url = imageUrls[i];
                if (string.IsNullOrEmpty(url)) continue;

                Texture2D texture = null;

                // cache hit: read from disk
                if (db != null && db.HasCachedImage(targetId, i))
                {
                    string cachePath = db.GetImageCachePath(targetId, i);
                    byte[] fileData = File.ReadAllBytes(cachePath);
                    texture = new Texture2D(2, 2);
                    if (!texture.LoadImage(fileData))
                    {
                        Destroy(texture);
                        texture = null;
                    }
                    else
                    {
                        Debug.Log($"ImageCacheService {i + 1}/{imageUrls.Count} loaded from cache");
                    }
                }

                // cache miss: download and save
                if (texture == null)
                {
                    using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
                    {
                        request.timeout = 10;
                        yield return request.SendWebRequest();

                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            texture = DownloadHandlerTexture.GetContent(request);
                            db?.SaveImageCache(targetId, i, request.downloadHandler.data);
                            Debug.Log($"ImageCacheService {i + 1}/{imageUrls.Count} downloaded & cached");
                        }
                        else
                        {
                            Debug.LogWarning($"Failed to load image: {url}");
                        }
                    }
                }

                if (texture != null)
                    onEach?.Invoke(texture);
            }

            onComplete?.Invoke();
        }
    }
}
