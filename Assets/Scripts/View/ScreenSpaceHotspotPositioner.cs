using UnityEngine;
using System.Diagnostics.CodeAnalysis;

namespace ARMuseum.View
{
    // Keeps a screen-space UI element locked on top of a 3D marker every frame
    // The element stays the same pixel size regardless of how far away the marker is
    [ExcludeFromCodeCoverage] // Requires AR camera and 3D scene to function
    public class ScreenSpaceHotspotPositioner : MonoBehaviour
    {
        [Header("Refs")]
        [Tooltip("The 3D marker / ImageTarget to follow")]
        [SerializeField] private Transform targetMarker;

        [Tooltip("The RectTransform of the UI element to reposition")]
        [SerializeField] private RectTransform hotspotRect;

        [Tooltip("The screen-space Canvas this UI lives in")]
        [SerializeField] private Canvas screenCanvas;

        [Header("Settings")]
        [Tooltip("Offset in world space applied before projecting to screen")]
        [SerializeField] private Vector3 worldOffset = Vector3.zero;

        [Tooltip("Pixel offset applied after projection")]
        [SerializeField] private Vector2 screenOffset = Vector2.zero;

        [Tooltip("Hide the UI element when the marker goes off screen")]
        [SerializeField] private bool hideWhenOffScreen = true;

        private Camera mainCamera;
        private bool isTracking = false;

        // grab the main camera once on startup
        private void Awake()
        {
            mainCamera = Camera.main;
        }

        // point the positioner at a new marker; pass null to stop tracking
        public void SetTarget(Transform target)
        {
            targetMarker = target;
            isTracking   = target != null;

            if (hotspotRect != null)
                hotspotRect.gameObject.SetActive(isTracking);
        }

        // swap in a different RectTransform to reposition
        public void SetHotspotRect(RectTransform rect)
        {
            hotspotRect = rect;
        }

        // swap in a different canvas (needed for coordinate conversion)
        public void SetCanvas(Canvas canvas)
        {
            screenCanvas = canvas;
        }

        // allow position updates each frame
        public void StartTracking()
        {
            isTracking = true;
        }

        // stop moving and hide the UI element
        public void StopTracking()
        {
            isTracking = false;

            if (hotspotRect != null)
                hotspotRect.gameObject.SetActive(false);
        }

        // every frame: project the marker's world position onto the screen, then move the UI there
        private void LateUpdate()
        {
            if (!isTracking || targetMarker == null || hotspotRect == null || mainCamera == null)
                return;

            Vector3 worldPos  = targetMarker.position + worldOffset;
            Vector3 screenPos = mainCamera.WorldToScreenPoint(worldPos);

            // negative z means the marker is behind the camera
            bool isInFront  = screenPos.z > 0;
            bool isOnScreen = isInFront
                && screenPos.x >= 0 && screenPos.x <= Screen.width
                && screenPos.y >= 0 && screenPos.y <= Screen.height;

            if (hideWhenOffScreen && !isOnScreen)
            {
                hotspotRect.gameObject.SetActive(false);
                return;
            }

            hotspotRect.gameObject.SetActive(true);

            // convert to canvas local coords depending on the canvas render mode
            if (screenCanvas != null && screenCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // overlay mode: screen coords map directly
                hotspotRect.position = new Vector3(
                    screenPos.x + screenOffset.x,
                    screenPos.y + screenOffset.y,
                    0
                );
            }
            else if (screenCanvas != null && screenCanvas.renderMode == RenderMode.ScreenSpaceCamera)
            {
                // camera mode: need an extra conversion step
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    screenCanvas.transform as RectTransform,
                    new Vector2(screenPos.x + screenOffset.x, screenPos.y + screenOffset.y),
                    screenCanvas.worldCamera,
                    out Vector2 localPoint
                );
                hotspotRect.anchoredPosition = localPoint;
            }
        }
    }
}
