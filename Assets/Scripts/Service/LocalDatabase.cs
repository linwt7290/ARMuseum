using System.IO;
using UnityEngine;
using ARMuseum.Model;

namespace ARMuseum.Service
{
    // Singleton that reads and writes exhibit data to the device's persistent storage
    // Folder layout:
    //   exhibits/exhibit_{targetId}.json  — confirmed/active data
    //   pending/exhibit_{targetId}.json   — downloaded but not yet applied
    //   images/{targetId}_image{n}.jpg    — cached image files
    public class LocalDatabase : MonoBehaviour
    {
        public static LocalDatabase Instance { get; private set; }

        private string ExhibitsFolder => Path.Combine(Application.persistentDataPath, "exhibits");
        private string PendingFolder  => Path.Combine(Application.persistentDataPath, "pending");
        private string ImagesFolder   => Path.Combine(Application.persistentDataPath, "images");

        // standard singleton setup — survives scene loads and creates storage folders
        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                InitializeFolders();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        // make sure all three folders exist before we try to use them
        private void InitializeFolders()
        {
            if (!Directory.Exists(ExhibitsFolder)) Directory.CreateDirectory(ExhibitsFolder);
            if (!Directory.Exists(PendingFolder))  Directory.CreateDirectory(PendingFolder);
            if (!Directory.Exists(ImagesFolder))   Directory.CreateDirectory(ImagesFolder);

            Debug.Log($"[LocalDatabase] Initialized");
            Debug.Log($"   exhibits: {ExhibitsFolder}");
            Debug.Log($"   pending:  {PendingFolder}");
            Debug.Log($"   images:   {ImagesFolder}");
        }

        // File path helpers

        private string GetExhibitFilePath(string targetId) =>
            Path.Combine(ExhibitsFolder, $"exhibit_{targetId}.json");

        private string GetPendingFilePath(string targetId) =>
            Path.Combine(PendingFolder, $"exhibit_{targetId}.json");

        // exhibits/ operations

        // check if we already have data saved for this exhibit
        public bool HasExhibit(string targetId) =>
            File.Exists(GetExhibitFilePath(targetId));

        // try to load and deserialize an exhibit from disk; returns false if not found or corrupt
        public bool TryGetExhibit(string targetId, out ExhibitData data)
        {
            string path = GetExhibitFilePath(targetId);

            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    data = JsonUtility.FromJson<ExhibitData>(json);
                    Debug.Log($"[LocalDatabase] Found: {targetId}");
                    return true;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[LocalDatabase] Read failed: {e.Message}");
                }
            }

            Debug.Log($"[LocalDatabase] Not found: {targetId}");
            data = null;
            return false;
        }

        // serialize and save exhibit data to the exhibits folder
        public void SaveExhibit(string targetId, ExhibitData data)
        {
            try
            {
                string path = GetExhibitFilePath(targetId);
                File.WriteAllText(path, JsonUtility.ToJson(data, true));
                Debug.Log($"[LocalDatabase] Saved to exhibits: {targetId}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[LocalDatabase] Save failed: {e.Message}");
            }
        }

        // delete the exhibit's JSON and all its cached images
        // (does not touch pending — manage that separately)
        public void DeleteExhibit(string targetId)
        {
            string exhibitPath = GetExhibitFilePath(targetId);
            if (File.Exists(exhibitPath))
            {
                File.Delete(exhibitPath);
                Debug.Log($"[LocalDatabase] Deleted from exhibits: {targetId}");
            }

            if (Directory.Exists(ImagesFolder))
            {
                foreach (var file in Directory.GetFiles(ImagesFolder, $"{targetId}_image*.jpg"))
                {
                    File.Delete(file);
                    Debug.Log($"[LocalDatabase] Deleted image: {file}");
                }
            }
        }

        // pending/ operations

        // save new data to the pending folder (won't overwrite exhibits until the user confirms)
        public void SaveToPending(string targetId, ExhibitData data)
        {
            try
            {
                File.WriteAllText(GetPendingFilePath(targetId), JsonUtility.ToJson(data, true));
                Debug.Log($"[LocalDatabase] Saved to pending: {targetId}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[LocalDatabase] Save to pending failed: {e.Message}");
            }
        }

        // check if there's a pending update waiting for this exhibit
        public bool HasPending(string targetId) =>
            File.Exists(GetPendingFilePath(targetId));

        // try to load and deserialize the pending update; returns false if missing or corrupt
        public bool TryGetPending(string targetId, out ExhibitData data)
        {
            string path = GetPendingFilePath(targetId);

            if (File.Exists(path))
            {
                try
                {
                    data = JsonUtility.FromJson<ExhibitData>(File.ReadAllText(path));
                    return true;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[LocalDatabase] Read pending failed: {e.Message}");
                }
            }

            data = null;
            return false;
        }

        // move the pending file into exhibits (called after the user approves an update)
        public void MovePendingToExhibits(string targetId)
        {
            string pendingPath = GetPendingFilePath(targetId);
            string exhibitPath = GetExhibitFilePath(targetId);

            if (File.Exists(pendingPath))
            {
                if (File.Exists(exhibitPath))
                    File.Delete(exhibitPath);

                File.Move(pendingPath, exhibitPath);
                Debug.Log($"[LocalDatabase] Moved from pending to exhibits: {targetId}");
            }
        }

        // delete the pending file (e.g. if the user cancels an update)
        public void DeletePending(string targetId)
        {
            string path = GetPendingFilePath(targetId);
            if (File.Exists(path))
            {
                File.Delete(path);
                Debug.Log($"[LocalDatabase] Deleted from pending: {targetId}");
            }
        }

        // Image cache

        // build the local file path for a cached image (e.g. marker1_image0.jpg)
        public string GetImageCachePath(string targetId, int index) =>
            Path.Combine(ImagesFolder, $"{targetId}_image{index}.jpg");

        // check if a specific image is already cached on disk
        public bool HasCachedImage(string targetId, int index) =>
            File.Exists(GetImageCachePath(targetId, index));

        // write raw image bytes to the cache folder
        public void SaveImageCache(string targetId, int index, byte[] imageData)
        {
            try
            {
                File.WriteAllBytes(GetImageCachePath(targetId, index), imageData);
                Debug.Log($"[LocalDatabase] Image cached: {GetImageCachePath(targetId, index)}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[LocalDatabase] Image cache failed: {e.Message}");
            }
        }
    }
}
