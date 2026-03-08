using System;
using UnityEngine;

namespace ARMuseum.Model
{
    // Hotspot can be in one of these states
    public enum HotspotState
    {
        Gray,        // first visit, nothing downloaded yet
        Green,       // data is cached locally, ready to open
        Red,         // download failed
        Downloading, // download in progress
        Hidden       // not visible
    }

    // Holds all the data and config for a single hotspot (MVC - Model)
    [Serializable]
    public class HotspotModel
    {
        // State data

        public string MarkerId { get; private set; }
        public HotspotState State { get; private set; }
        public float DownloadProgress { get; private set; } // 0 to 1
        public bool HasLocalCache { get; private set; }

        // Color config

        public static readonly Color GrayColor  = new Color(200f/255f, 200f/255f, 200f/255f, 196f/255f);
        public static readonly Color GreenColor = new Color(74f/255f,  222f/255f, 128f/255f, 196f/255f);
        public static readonly Color RedColor   = new Color(239f/255f, 68f/255f,  68f/255f,  196f/255f);

        // Animation config

        public const float BreathCycleDuration = 2f;   // seconds per breath cycle
        public const float BreathScaleMin = 1.0f;
        public const float BreathScaleMax = 1.15f;

        // Events

        public event Action<HotspotState> OnStateChanged;   // fires when state changes so the view can react
        public event Action<float>        OnProgressChanged; // fires when download progress updates

        // Constructor

        // set up a new hotspot — green if it already has cache, gray if not
        public HotspotModel(string markerId, bool hasLocalCache = false)
        {
            MarkerId = markerId;
            HasLocalCache = hasLocalCache;
            DownloadProgress = 0f;
            State = hasLocalCache ? HotspotState.Green : HotspotState.Gray;
        }

        // State management

        // change the state and notify listeners
        public void SetState(HotspotState newState)
        {
            if (State != newState)
            {
                State = newState;
                OnStateChanged?.Invoke(newState);
            }
        }

        // update how far along the download is (clamped 0–1)
        public void SetDownloadProgress(float progress)
        {
            DownloadProgress = Mathf.Clamp01(progress);
            OnProgressChanged?.Invoke(DownloadProgress);
        }

        // mark that we now have local data; if we were gray, auto-flip to green
        public void SetHasLocalCache(bool value)
        {
            HasLocalCache = value;
            if (value && State == HotspotState.Gray)
                SetState(HotspotState.Green);
        }

        // returns the matching color for the current state
        public Color GetCurrentColor()
        {
            return State switch
            {
                HotspotState.Gray        => GrayColor,
                HotspotState.Green       => GreenColor,
                HotspotState.Red         => RedColor,
                HotspotState.Downloading => GrayColor,
                _                        => GrayColor
            };
        }
    }
}
