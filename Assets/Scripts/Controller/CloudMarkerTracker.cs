using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Vuforia;
using ARMuseum.Model;
using ARMuseum.View;
using ARMuseum.Service;

namespace ARMuseum.Controller
{
    [ExcludeFromCodeCoverage] // Requires physical AR hardware (Vuforia camera tracking)
    // Main AR controller — listens to Vuforia Cloud Recognition events and drives the whole UI flow
    public class CloudMarkerTracker : MonoBehaviour
    {
        [Header("Template config")]
        [Tooltip("ImageTarget template (no Hotspot needed as a child)")]
        [SerializeField] private GameObject imageTargetTemplate;

        [Header("Screen space Hotspot config")]
        [Tooltip("Screen Space Canvas (Overlay or Camera mode)")]
        [SerializeField] private Canvas screenSpaceCanvas;

        [Tooltip("Hotspot Prefab (UI element placed under the Canvas)")]
        [SerializeField] private GameObject screenSpaceHotspotPrefab;

        [Header("Preview Card config")]
        [Tooltip("Preview Card Prefab (UI element placed under the Canvas)")]
        [SerializeField] private GameObject previewCardPrefab;

        [Header("Detail Page config")]
        [Tooltip("Detail Page (already a UI element under the Canvas)")]
        [SerializeField] private DetailPage detailPage;

        private CloudRecoBehaviour cloudRecoBehaviour;

        // maps each observer to its targetId, and tracks which one is currently active
        private Dictionary<ObserverBehaviour, string> observerToTargetId = new Dictionary<ObserverBehaviour, string>();
        private ObserverBehaviour activeObserver;
        private string activeTargetId;

        private HotspotController screenHotspotController;
        private ScreenSpaceHotspotPositioner hotspotPositioner;
        private GameObject currentHotspotInstance;

        private PreviewCard previewCard;
        private GameObject previewCardInstance;
        private Coroutine showPreviewCardCoroutine;
        private ScreenSpaceHotspotPositioner previewCardPositioner;

        // delayed observer destruction — wait a few seconds before clearing the observer
        private Coroutine destroyObserverCoroutine;

        private bool isDetailPageOpen = false;
        private string lastViewedTargetId; // used to apply pending updates when DetailPage closes

        // register all Vuforia cloud recognition event handlers on startup
        void Start()
        {
            cloudRecoBehaviour = FindObjectOfType<CloudRecoBehaviour>();

            if (cloudRecoBehaviour != null)
            {
                cloudRecoBehaviour.RegisterOnInitializedEventHandler(OnInitialized);
                cloudRecoBehaviour.RegisterOnInitErrorEventHandler(OnInitError);
                cloudRecoBehaviour.RegisterOnStateChangedEventHandler(OnStateChanged);
                cloudRecoBehaviour.RegisterOnNewSearchResultEventHandler(OnNewSearchResult);

                Debug.Log("[CloudMarkerTracker] Cloud Recognition events registered");
            }
            else
            {
                Debug.LogError("[CloudMarkerTracker] CloudRecoBehaviour not found. Make sure CloudRecognition object exists in scene");
            }

            if (screenSpaceCanvas == null)
                Debug.LogError("[CloudMarkerTracker] Screen Space Canvas not assigned");

            if (screenSpaceHotspotPrefab == null)
                Debug.LogError("[CloudMarkerTracker] Screen Space Hotspot Prefab not assigned");
        }

        // Vuforia event handlers

        // cloud recognition system is ready
        private void OnInitialized(CloudRecoBehaviour cloudReco)
        {
            Debug.Log("[CloudMarkerTracker] Cloud Recognition initialized");
        }

        // cloud recognition failed to initialize
        private void OnInitError(CloudRecoBehaviour.InitError error)
        {
            Debug.LogError($"[CloudMarkerTracker] Cloud Recognition init failed: {error}");
        }

        // scanning state toggled (scanning or stopped)
        private void OnStateChanged(bool scanning)
        {
            Debug.Log($"[CloudMarkerTracker] Scan state: {(scanning ? "scanning" : "stopped")}");
        }

        // a new marker was recognized — set up tracking for it
        private void OnNewSearchResult(CloudRecoBehaviour.CloudRecoSearchResult result)
        {
            string targetName = result.TargetName;
            string targetId   = result.UniqueTargetId;

            Debug.Log("========================================");
            Debug.Log($"[CloudMarkerTracker] Cloud recognition successful");
            Debug.Log($"TargetId: {targetId}");
            Debug.Log($"TargetName: {targetName}");
            Debug.Log("========================================");

            // skip if this target is already active to avoid rebuilding the observer
            if (targetId == activeTargetId)
            {
                Debug.Log($"[CloudMarkerTracker] Same target already active, skipping EnableTracking");
            }
            else
            {
                EnableTracking(result, targetId);
            }

            // keep cloud scanning running so we can recognize the next marker
            if (!cloudRecoBehaviour.enabled)
                cloudRecoBehaviour.enabled = true;
        }

        // clear old observers and create a new one for this cloud recognition result
        private void EnableTracking(CloudRecoBehaviour.CloudRecoSearchResult result, string targetId)
        {
            Debug.Log($"[CloudMarkerTracker] EnableTracking called: targetId={targetId}, activeTargetId={activeTargetId}, observerCount={observerToTargetId.Count}");

            foreach (var kvp in observerToTargetId)
            {
                if (kvp.Key != null)
                    kvp.Key.OnTargetStatusChanged -= OnTargetStatusChanged;
            }
            observerToTargetId.Clear();
            cloudRecoBehaviour.ClearObservers(true);

            ObserverBehaviour observer = null;

            if (imageTargetTemplate != null)
            {
                observer = cloudRecoBehaviour.EnableObservers(result, imageTargetTemplate);
                Debug.Log($"[CloudMarkerTracker] Observer created with template: {targetId}");
            }
            else
            {
                observer = cloudRecoBehaviour.EnableObservers(result, $"CloudTarget_{targetId}");
                Debug.Log($"[CloudMarkerTracker] Observer created dynamically: {targetId}");
            }

            if (observer != null)
            {
                observerToTargetId[observer] = targetId;
                observer.OnTargetStatusChanged += OnTargetStatusChanged;
                Debug.Log($"[CloudMarkerTracker] Observer registered, waiting for TRACKED...");
            }
            else
            {
                Debug.LogError("[CloudMarkerTracker] Failed to enable tracking");
            }
        }

        // called by Vuforia whenever an observer's tracking status changes
        // TRACKED → show UI; anything else → hide UI and start delayed cleanup
        private void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
        {
            if (status.Status == Status.TRACKED)
            {
                if (!observerToTargetId.TryGetValue(behaviour, out string targetId))
                {
                    Debug.LogWarning("[CloudMarkerTracker] TRACKED but no targetId mapping, ignoring");
                    return;
                }

                Debug.Log($"[CloudMarkerTracker] TRACKED: targetId={targetId}, isNewActive={behaviour != activeObserver}, prevActive={activeTargetId ?? "none"}");

                // cancel any pending delayed destruction since we're tracking again
                if (destroyObserverCoroutine != null)
                {
                    StopCoroutine(destroyObserverCoroutine);
                    destroyObserverCoroutine = null;
                    Debug.Log($"[CloudMarkerTracker] Cancelled delayed observer destruction");
                }

                if (behaviour != activeObserver)
                {
                    // new exhibit — switch active target and rebuild the UI
                    activeObserver = behaviour;
                    activeTargetId = targetId;
                    CheckLocalDatabase(targetId, behaviour.transform);
                }
                else
                {
                    // same exhibit came back into view — just resume positioning and display
                    Debug.Log($"[CloudMarkerTracker] Same active, resuming display for {targetId}");

                    if (hotspotPositioner != null)
                    {
                        hotspotPositioner.SetTarget(behaviour.transform);
                        hotspotPositioner.StartTracking();
                    }

                    if (previewCardPositioner != null)
                    {
                        previewCardPositioner.SetTarget(behaviour.transform);
                        previewCardPositioner.StartTracking();
                    }

                    if (screenHotspotController != null)
                        screenHotspotController.Show();

                    // re-show the preview card if we have cached data
                    if (previewCard != null && LocalDatabase.Instance != null
                        && LocalDatabase.Instance.TryGetExhibit(targetId, out ExhibitData data))
                    {
                        if (showPreviewCardCoroutine != null)
                            StopCoroutine(showPreviewCardCoroutine);

                        showPreviewCardCoroutine = StartCoroutine(ShowPreviewCardDelayed(data, 0.5f));
                    }
                }
            }
            else
            {
                // only care about the active observer going non-tracked
                if (behaviour != activeObserver) return;

                Debug.Log($"[CloudMarkerTracker] Active target status change: {behaviour.TargetName}, Status: {status.Status}");

                if (hotspotPositioner != null)
                    hotspotPositioner.StopTracking();

                if (screenHotspotController != null)
                    screenHotspotController.Hide();

                // cancel any pending preview card coroutine and hide the card
                if (showPreviewCardCoroutine != null)
                {
                    StopCoroutine(showPreviewCardCoroutine);
                    showPreviewCardCoroutine = null;
                }

                if (previewCardPositioner != null)
                    previewCardPositioner.StopTracking();

                if (previewCard != null)
                    previewCard.Hide();

                // don't clear activeObserver/activeTargetId here — if the same target comes back
                // to TRACKED we want to resume rather than re-initialize everything
                // they only get cleared in EnableTracking (new cloud recognition result)

                // start delayed destruction so the cloud scanner can resume if the target stays lost
                if (destroyObserverCoroutine == null)
                {
                    float delay = (status.Status == Status.NO_POSE) ? 0f : 3f;
                    destroyObserverCoroutine = StartCoroutine(DestroyObserverDelayed(behaviour, delay));
                    Debug.Log($"[CloudMarkerTracker] Started delayed observer destruction ({delay}s)");
                }
            }
        }

        // wait a bit, then destroy the observer and restart cloud scanning
        // this lets us recognize the same target again in a new scan session
        private IEnumerator DestroyObserverDelayed(ObserverBehaviour behaviour, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            Debug.Log($"[CloudMarkerTracker] Destroying observer after delay, resetting cloud reco");

            if (behaviour != null)
            {
                behaviour.OnTargetStatusChanged -= OnTargetStatusChanged;
                observerToTargetId.Remove(behaviour);
            }
            cloudRecoBehaviour.ClearObservers(true);

            activeObserver = null;
            activeTargetId = null;
            destroyObserverCoroutine = null;

            // toggle CloudRecoBehaviour off then on so Vuforia resets the "already seen" list
            // otherwise OnNewSearchResult won't fire again for the same target
            cloudRecoBehaviour.enabled = false;
            yield return null;
            if (!isDetailPageOpen)
                cloudRecoBehaviour.enabled = true;

            Debug.Log($"[CloudMarkerTracker] Cloud reco restarted, ready to recognize all targets");
        }

        // Scene routing

        // look up the local database and decide which scene to enter (A = first visit, B = return visit)
        private void CheckLocalDatabase(string targetId, Transform markerTransform)
        {
            if (LocalDatabase.Instance == null)
            {
                Debug.LogError("LocalDatabase not initialized");
                return;
            }

            if (LocalDatabase.Instance.TryGetExhibit(targetId, out ExhibitData data))
                EnterSceneB(targetId, markerTransform, data);
            else
                EnterSceneA(targetId, markerTransform);
        }

        // Hotspot creation

        // instantiate the hotspot prefab under the canvas and hook up its events
        private void CreateScreenSpaceHotspot()
        {
            if (screenSpaceCanvas == null || screenSpaceHotspotPrefab == null)
            {
                Debug.LogError("[CloudMarkerTracker] Screen space hotspot configuration incomplete");
                return;
            }

            if (currentHotspotInstance != null)
                Destroy(currentHotspotInstance);

            currentHotspotInstance = Instantiate(screenSpaceHotspotPrefab, screenSpaceCanvas.transform);
            currentHotspotInstance.name = "ScreenSpaceHotspot";

            screenHotspotController = currentHotspotInstance.GetComponent<HotspotController>();
            if (screenHotspotController == null)
                screenHotspotController = currentHotspotInstance.GetComponentInChildren<HotspotController>();

            hotspotPositioner = currentHotspotInstance.GetComponent<ScreenSpaceHotspotPositioner>();
            if (hotspotPositioner == null)
                hotspotPositioner = currentHotspotInstance.AddComponent<ScreenSpaceHotspotPositioner>();

            RectTransform hotspotRect = currentHotspotInstance.GetComponent<RectTransform>();
            hotspotPositioner.SetHotspotRect(hotspotRect);
            hotspotPositioner.SetCanvas(screenSpaceCanvas);

            if (screenHotspotController != null)
            {
                screenHotspotController.OnHotspotClicked  += OnHotspotClicked;
                screenHotspotController.OnRequestDownload += OnRequestDownload;
            }

            currentHotspotInstance.SetActive(false);

            // create the preview card at the same time
            CreatePreviewCard();

            Debug.Log("[CloudMarkerTracker] Screen space hotspot created");
        }

        // Scene A — first visit (no local data yet)
        // show a gray hotspot; user taps it to start the download
        private void EnterSceneA(string targetId, Transform markerTransform)
        {
            Debug.Log($"[CloudMarkerTracker] Entering Scene A (first visit): {targetId}");

            if (currentHotspotInstance == null)
                CreateScreenSpaceHotspot();

            if (screenHotspotController != null)
            {
                screenHotspotController.Initialize(targetId, false); // no cache = gray

                if (hotspotPositioner != null)
                {
                    hotspotPositioner.SetTarget(markerTransform);
                    hotspotPositioner.StartTracking();
                }

                currentHotspotInstance.SetActive(true);
                screenHotspotController.Show();
                Debug.Log("[CloudMarkerTracker] Screen space hotspot shown (gray)");
            }
            else
            {
                Debug.LogError("[CloudMarkerTracker] Unable to show hotspot");
            }

            // pre-set the preview card target so it's ready when the download finishes
            if (previewCardPositioner != null)
                previewCardPositioner.SetTarget(markerTransform);
        }

        // hotspot download button tapped — fetch data from API and save to local DB
        private void OnRequestDownload(string targetId)
        {
            Debug.Log($"[CloudMarkerTracker] Download requested: {targetId}");

            screenHotspotController?.SetDownloading();

            if (APIManager.Instance != null)
            {
                APIManager.Instance.GetExhibitData(targetId,
                    data =>
                    {
                        Debug.Log($"[CloudMarkerTracker] Download complete: {data.title}");
                        LocalDatabase.Instance.SaveExhibit(targetId, data);
                        screenHotspotController?.SetDownloadComplete();

                        // show the preview card shortly after download finishes
                        if (previewCard != null)
                        {
                            if (showPreviewCardCoroutine != null)
                                StopCoroutine(showPreviewCardCoroutine);
                            showPreviewCardCoroutine = StartCoroutine(ShowPreviewCardDelayed(data, 1f));
                        }
                    },
                    error =>
                    {
                        Debug.LogError($"[CloudMarkerTracker] Download failed: {error}");
                        screenHotspotController?.SetDownloadFailed();
                    }
                );
            }
            else
            {
                Debug.LogError("[CloudMarkerTracker] APIManager not found");
                screenHotspotController?.SetDownloadFailed();
            }
        }

        // Scene B — return visit (local data exists)
        // show a green hotspot and auto-pop the preview card after 1 second
        private void EnterSceneB(string targetId, Transform markerTransform, ExhibitData data)
        {
            Debug.Log($"[CloudMarkerTracker] Entering Scene B (return visit): {targetId}");
            Debug.Log($"   Local data: {data.title}");

            if (currentHotspotInstance == null)
                CreateScreenSpaceHotspot();

            if (screenHotspotController != null)
            {
                screenHotspotController.Initialize(targetId, true); // has cache = green

                if (hotspotPositioner != null)
                {
                    hotspotPositioner.SetTarget(markerTransform);
                    hotspotPositioner.StartTracking();
                }

                currentHotspotInstance.SetActive(true);
                screenHotspotController.Show();
                Debug.Log("[CloudMarkerTracker] Screen space hotspot shown (green)");
            }
            else
            {
                Debug.LogError("[CloudMarkerTracker] Unable to show hotspot");
            }

            if (previewCardPositioner != null)
            {
                previewCardPositioner.SetTarget(markerTransform);
                previewCardPositioner.StartTracking();
            }

            if (previewCard != null)
            {
                if (showPreviewCardCoroutine != null)
                    StopCoroutine(showPreviewCardCoroutine);
                showPreviewCardCoroutine = StartCoroutine(ShowPreviewCardDelayed(data, 1f));
            }
        }

        // hotspot tapped when data is ready — open the DetailPage
        private void OnHotspotClicked(string targetId)
        {
            Debug.Log($"[CloudMarkerTracker] Hotspot clicked: {targetId}");

            if (LocalDatabase.Instance.TryGetExhibit(targetId, out ExhibitData data))
            {
                // hide hotspot and preview card immediately
                if (screenHotspotController != null) screenHotspotController.Hide();
                if (hotspotPositioner != null)        hotspotPositioner.StopTracking();
                if (previewCard != null)              previewCard.Hide();
                if (previewCardPositioner != null)    previewCardPositioner.StopTracking();
                if (showPreviewCardCoroutine != null)
                {
                    StopCoroutine(showPreviewCardCoroutine);
                    showPreviewCardCoroutine = null;
                }

                // cancel delayed destruction and clear the observer right away
                if (destroyObserverCoroutine != null)
                {
                    StopCoroutine(destroyObserverCoroutine);
                    destroyObserverCoroutine = null;
                }
                foreach (var kvp in observerToTargetId)
                {
                    if (kvp.Key != null)
                        kvp.Key.OnTargetStatusChanged -= OnTargetStatusChanged;
                }
                observerToTargetId.Clear();
                cloudRecoBehaviour.ClearObservers(true);
                activeObserver = null;
                activeTargetId = null;

                // pause cloud scanning and open the detail view
                if (detailPage != null)
                {
                    lastViewedTargetId = targetId;
                    detailPage.OnClosed -= OnDetailPageClosed;
                    detailPage.OnClosed += OnDetailPageClosed;
                    isDetailPageOpen = true;
                    cloudRecoBehaviour.enabled = false;
                    detailPage.Show(data);
                    Debug.Log("[CloudMarkerTracker] Cloud reco paused (DetailPage open)");
                }
            }
        }

        // DetailPage was closed — apply any pending update silently and resume cloud scanning
        private void OnDetailPageClosed()
        {
            detailPage.OnClosed -= OnDetailPageClosed;
            isDetailPageOpen = false;

            if (!string.IsNullOrEmpty(lastViewedTargetId) && ExhibitUpdateController.Instance != null)
            {
                ExhibitUpdateController.Instance.ApplyPendingIfExists(lastViewedTargetId);
                lastViewedTargetId = null;
            }

            cloudRecoBehaviour.enabled = true;
            Debug.Log("[CloudMarkerTracker] Cloud reco resumed (DetailPage closed)");
        }

        // Preview Card

        // instantiate the preview card prefab under the canvas
        private void CreatePreviewCard()
        {
            if (previewCardPrefab == null || screenSpaceCanvas == null) return;

            if (previewCardInstance != null)
                Destroy(previewCardInstance);

            previewCardInstance = Instantiate(previewCardPrefab, screenSpaceCanvas.transform);
            previewCardInstance.name = "PreviewCard";

            previewCard = previewCardInstance.GetComponent<PreviewCard>();

            // add a positioner so the card follows the marker
            previewCardPositioner = previewCardInstance.GetComponent<ScreenSpaceHotspotPositioner>();
            if (previewCardPositioner == null)
                previewCardPositioner = previewCardInstance.AddComponent<ScreenSpaceHotspotPositioner>();

            RectTransform previewRect = previewCardInstance.GetComponent<RectTransform>();
            previewCardPositioner.SetHotspotRect(previewRect);
            previewCardPositioner.SetCanvas(screenSpaceCanvas);

            previewCardInstance.SetActive(false);
        }

        // wait a short delay, then show the preview card (gives the hotspot time to settle)
        private IEnumerator ShowPreviewCardDelayed(ExhibitData data, float delay)
        {
            yield return new WaitForSeconds(delay);

            if (previewCard != null)
            {
                previewCardInstance.SetActive(true);
                previewCard.Show(data);
            }
        }

        // Cleanup

        // unregister all Vuforia events and destroy spawned UI objects
        void OnDestroy()
        {
            if (cloudRecoBehaviour != null)
            {
                cloudRecoBehaviour.UnregisterOnInitializedEventHandler(OnInitialized);
                cloudRecoBehaviour.UnregisterOnInitErrorEventHandler(OnInitError);
                cloudRecoBehaviour.UnregisterOnStateChangedEventHandler(OnStateChanged);
                cloudRecoBehaviour.UnregisterOnNewSearchResultEventHandler(OnNewSearchResult);
            }

            foreach (var observer in observerToTargetId.Keys)
            {
                if (observer != null)
                    observer.OnTargetStatusChanged -= OnTargetStatusChanged;
            }
            observerToTargetId.Clear();
            activeObserver = null;
            activeTargetId = null;

            if (currentHotspotInstance != null)
                Destroy(currentHotspotInstance);

            if (previewCardInstance != null)
                Destroy(previewCardInstance);
        }
    }
}
