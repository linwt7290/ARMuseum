using System;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using ARMuseum.Model;
using ARMuseum.Service;

namespace ARMuseum.Controller
{
    // Singleton that manages exhibit data updates
    // Flow: compare updatedAt → download to pending → user confirms → move pending to exhibits
    public class ExhibitUpdateController : MonoBehaviour
    {
        public static ExhibitUpdateController Instance { get; private set; }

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

        // check if the cloud version is newer than our local copy
        // if yes, download the new data into the pending folder so the user can confirm before applying
        [ExcludeFromCodeCoverage] // Requires live APIManager HTTP calls — covered in integration tests
        public void CheckAndPrepareUpdate(
            string targetId,
            string localUpdatedAt,
            Action onUpdateReady,
            Action onUpToDate,
            Action<string> onError = null)
        {
            if (APIManager.Instance == null)
            {
                onError?.Invoke("APIManager not found");
                return;
            }

            APIManager.Instance.CheckUpdatedAt(targetId,
                cloudUpdatedAt =>
                {
                    // same version — nothing to do
                    if (cloudUpdatedAt == localUpdatedAt)
                    {
                        Debug.Log($"[ExhibitUpdateController] Up to date: {targetId}");
                        onUpToDate?.Invoke();
                        return;
                    }

                    Debug.Log($"[ExhibitUpdateController] Update available: {targetId} (local={localUpdatedAt}, cloud={cloudUpdatedAt})");

                    // download the new data into the pending folder
                    APIManager.Instance.GetExhibitData(targetId,
                        newData =>
                        {
                            LocalDatabase.Instance.SaveToPending(targetId, newData);
                            Debug.Log($"[ExhibitUpdateController] Pending saved: {targetId}");
                            onUpdateReady?.Invoke();
                        },
                        err =>
                        {
                            Debug.LogError($"[ExhibitUpdateController] Download failed: {err}");
                            onError?.Invoke(err);
                        });
                },
                err =>
                {
                    Debug.LogWarning($"[ExhibitUpdateController] Check failed: {err}");
                    onError?.Invoke(err);
                });
        }

        // apply a pending update immediately: delete old data, move pending → exhibits
        // returns the new ExhibitData on success, or null on failure
        public bool ApplyUpdate(string targetId, out ExhibitData newData)
        {
            if (LocalDatabase.Instance == null)
            {
                newData = null;
                return false;
            }

            if (!LocalDatabase.Instance.HasPending(targetId))
            {
                Debug.LogWarning($"[ExhibitUpdateController] No pending data to apply: {targetId}");
                newData = null;
                return false;
            }

            // read the new data before moving the file
            if (!LocalDatabase.Instance.TryGetPending(targetId, out newData))
            {
                Debug.LogError($"[ExhibitUpdateController] Failed to read pending: {targetId}");
                return false;
            }

            // delete old JSON + images, then move pending file into exhibits
            LocalDatabase.Instance.DeleteExhibit(targetId);
            LocalDatabase.Instance.MovePendingToExhibits(targetId);

            Debug.Log($"[ExhibitUpdateController] Update applied: {targetId}");
            return true;
        }

        // silently apply a pending update in the background (used when returning from DetailPage)
        public void ApplyPendingIfExists(string targetId)
        {
            if (string.IsNullOrEmpty(targetId)) return;
            if (LocalDatabase.Instance == null) return;
            if (!LocalDatabase.Instance.HasPending(targetId)) return;

            ApplyUpdate(targetId, out _);
            Debug.Log($"[ExhibitUpdateController] Background update applied: {targetId}");
        }
    }
}
