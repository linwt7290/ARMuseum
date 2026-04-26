using UnityEngine;
using UnityEngine.UI;
using System;
using ARMuseum.Model;
using ARMuseum.View;

namespace ARMuseum.Controller
{
    // Sits between the Model and View — handles click logic and keeps them in sync (MVC - Controller)
    public class HotspotController : MonoBehaviour
    {
        [Header("View ref")]
        [SerializeField] private HotspotView view;

        private HotspotModel model;
        private bool isFirstTimeShown = true; // track whether we've shown the tooltip yet

        // fires when the user taps the hotspot
        public event Action<string> OnHotspotClicked;
        // fires when the hotspot needs to kick off a download
        public event Action<string> OnRequestDownload;

        public string MarkerId       => model?.MarkerId;
        public HotspotState CurrentState => model?.State ?? HotspotState.Hidden;
        public bool HasLocalCache    => model?.HasLocalCache ?? false;

        // auto-find the view and wire up the button click
        private void Awake()
        {
            if (view == null)
                view = GetComponent<HotspotView>();

            Button btn = GetComponent<Button>();
            if (btn == null)
                btn = GetComponentInChildren<Button>();
            if (btn != null)
                btn.onClick.AddListener(HandleClick);
        }

        // set up the model for this hotspot and refresh the view
        public void Initialize(string markerId, bool hasLocalCache = false)
        {
            // unsubscribe from the old model before replacing it
            if (model != null)
            {
                model.OnStateChanged  -= HandleStateChanged;
                model.OnProgressChanged -= HandleProgressChanged;
            }

            model = new HotspotModel(markerId, hasLocalCache);
            model.OnStateChanged    += HandleStateChanged;
            model.OnProgressChanged += HandleProgressChanged;

            UpdateView();
            Debug.Log($"[HotspotController] Initialized - MarkerId: {markerId}, HasCache: {hasLocalCache}");
        }

        // State management

        // call this when the marker gets recognized — makes the hotspot visible
        public void Show()
        {
            if (model == null)
            {
                Debug.LogWarning("[HotspotController] Model not initialized");
                return;
            }

            if (model.State == HotspotState.Hidden)
                model.SetState(model.HasLocalCache ? HotspotState.Green : HotspotState.Gray);

            view.Show();
            UpdateView();

            // show the tooltip bubble the very first time (gray state only)
            if (isFirstTimeShown && model.State == HotspotState.Gray)
            {
                view.ShowTooltip();
                isFirstTimeShown = false;
            }

            Debug.Log($"[HotspotController] Showing hotspot - State: {model.State}");
        }

        // call this when the marker is lost — hides the hotspot
        public void Hide()
        {
            view.Hide();
            Debug.Log("[HotspotController] Hiding hotspot");
        }

        // switch to the spinning download state
        public void SetDownloading()
        {
            model?.SetState(HotspotState.Downloading);
            UpdateView();
        }

        // push a new download progress value to the model (0–1)
        public void UpdateProgress(float progress)
        {
            model?.SetDownloadProgress(progress);
        }

        // mark download as done, flip to green
        public void SetDownloadComplete()
        {
            if (model != null)
            {
                model.SetHasLocalCache(true);
                model.SetState(HotspotState.Green);
                model.SetDownloadProgress(1f);
            }
            UpdateView();
        }

        // mark download as failed, flip to red
        public void SetDownloadFailed()
        {
            model?.SetState(HotspotState.Red);
            UpdateView();
        }

        // reset back to gray/green based on cache — used for retry after failure
        public void ResetToInitialState()
        {
            if (model != null)
            {
                model.SetDownloadProgress(0f);
                model.SetState(model.HasLocalCache ? HotspotState.Green : HotspotState.Gray);
            }
            UpdateView();
        }

        // Click handling

        // what to do when the user taps — behaviour depends on the current state
        public void HandleClick()
        {
            if (model == null) return;

            Debug.Log($"[HotspotController] Hotspot clicked - State: {model.State}");

            switch (model.State)
            {
                case HotspotState.Gray:
                    // first visit — request a download then notify
                    OnRequestDownload?.Invoke(model.MarkerId);
                    OnHotspotClicked?.Invoke(model.MarkerId);
                    break;

                case HotspotState.Green:
                    // data is ready — just open it
                    OnHotspotClicked?.Invoke(model.MarkerId);
                    break;

                case HotspotState.Red:
                    // failed before — reset and retry
                    ResetToInitialState();
                    OnRequestDownload?.Invoke(model.MarkerId);
                    break;

                case HotspotState.Downloading:
                    Debug.Log("[HotspotController] Download in progress...");
                    break;
            }
        }

        // Event handlers

        // model told us the state changed — sync the view
        private void HandleStateChanged(HotspotState newState)
        {
            Debug.Log($"[HotspotController] State changed: {newState}");
            UpdateView();
        }

        // model told us progress changed — update the ring fill
        private void HandleProgressChanged(float progress)
        {
            view?.SetProgress(progress);
        }

        // look at the current model state and tell the view what to show
        private void UpdateView()
        {
            if (view == null || model == null) return;

            switch (model.State)
            {
                // No local exhibit data is available
                case HotspotState.Gray:        view.ShowGrayState();        break;
                //ready for access
                case HotspotState.Green:       view.ShowGreenState();       break;
                // Download failed
                case HotspotState.Red:         view.ShowRedState();         break;
                // In progress
                case HotspotState.Downloading: view.ShowDownloadingState(); break;
                // Marker is not currently visible
                case HotspotState.Hidden:      view.Hide();                 break;
            }
        }

        // Cleanup

        // unsubscribe from model events so we don't get ghost callbacks
        private void OnDestroy()
        {
            if (model != null)
            {
                model.OnStateChanged    -= HandleStateChanged;
                model.OnProgressChanged -= HandleProgressChanged;
            }
        }
    }
}
