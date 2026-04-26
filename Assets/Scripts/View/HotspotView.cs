using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using ARMuseum.Model;

namespace ARMuseum.View
{
    // Handles all the visual stuff for a hotspot — colors, animations, icons (MVC - View)
    public class HotspotView : MonoBehaviour
    {
        [Header("Core — pick one")]
        [Tooltip("Use SpriteRenderer for 3D world space")]
        [SerializeField] private SpriteRenderer hotspotSprite;

        [Tooltip("Use Image for World Space Canvas")]
        [SerializeField] private Image hotspotImage;

        [SerializeField] private Image progressRing;
        [SerializeField] private Canvas worldCanvas;

        [Header("Icons")]
        [SerializeField] private Image downloadIcon;
        [SerializeField] private Image clickIcon;

        [Header("Tooltip bubble")]
        [SerializeField] private GameObject tooltipBubble;
        [SerializeField] private float tooltipDuration = 2f;

        [Header("Billboard")]
        [Tooltip("Turn on only for 3D world space mode — screen space mode doesn't need it")]
        [SerializeField] private bool enableBillboard = false;

        private Coroutine breathCoroutine;
        private Coroutine tooltipCoroutine;
        private Coroutine progressCoroutine;
        private Vector3 originalScale;
        private bool isAnimating = false;
        private CanvasGroup tooltipCanvasGroup;

        // grab the starting scale, cache the tooltip CanvasGroup, and hide optional UI bits
        private void Awake()
        {
            originalScale = transform.localScale;

            if (progressRing != null)
                progressRing.gameObject.SetActive(false);

            if (tooltipBubble != null)
            {
                tooltipCanvasGroup = tooltipBubble.GetComponent<CanvasGroup>();
                if (tooltipCanvasGroup == null)
                    tooltipCanvasGroup = tooltipBubble.AddComponent<CanvasGroup>();
                tooltipBubble.SetActive(false);
            }
        }

        // restart the breath animation whenever this object gets re-enabled
        private void OnEnable()
        {
            if (isAnimating)
            {
                isAnimating = false;
                breathCoroutine = null;
            }

            if (originalScale == Vector3.zero)
                originalScale = transform.localScale;

            StartBreathAnimation();
        }

        // Show / Hide

        // turn the hotspot on and start the breath pulse
        public void Show()
        {
            gameObject.SetActive(true);
            StartBreathAnimation();
        }

        // stop animating and turn off the object
        public void Hide()
        {
            StopBreathAnimation();
            gameObject.SetActive(false);
        }

        // set color — works for both SpriteRenderer and UI Image
        public void SetColor(Color color)
        {
            if (hotspotSprite != null) hotspotSprite.color = color;
            if (hotspotImage != null)  hotspotImage.color  = color;
        }

        // State appearances

        // gray look — not downloaded yet
        public void ShowGrayState()
        {
            SetColor(HotspotModel.GrayColor);
            HideProgressRing();
            ShowDownloadIcon();
            StartBreathAnimation();
        }

        // green look — data is ready locally
        public void ShowGreenState()
        {
            SetColor(HotspotModel.GreenColor);
            HideProgressRing();
            ShowClickIcon();
            StartBreathAnimation();
        }

        // red look — something went wrong with the download
        public void ShowRedState()
        {
            SetColor(HotspotModel.RedColor);
            HideProgressRing();
            ShowDownloadIcon();
            StartBreathAnimation();
        }

        // gray + spinning ring — download is in progress
        public void ShowDownloadingState()
        {
            SetColor(HotspotModel.GrayColor);
            ShowProgressRing();
            ShowDownloadIcon();
            StartBreathAnimation();
        }

        // Icon switching

        // show the download arrow, hide the tap icon
        private void ShowDownloadIcon()
        {
            if (downloadIcon != null) downloadIcon.gameObject.SetActive(true);
            if (clickIcon != null)    clickIcon.gameObject.SetActive(false);
        }

        // show the tap icon, hide the download arrow
        private void ShowClickIcon()
        {
            if (downloadIcon != null) downloadIcon.gameObject.SetActive(false);
            if (clickIcon != null)    clickIcon.gameObject.SetActive(true);
        }

        // Progress ring

        // show the ring and reset it to zero fill
        public void ShowProgressRing()
        {
            if (progressRing != null)
            {
                progressRing.gameObject.SetActive(true);
                progressRing.fillAmount = 0f;
            }

            if (progressCoroutine != null) StopCoroutine(progressCoroutine);
            progressCoroutine = StartCoroutine(ProgressLoopCoroutine());
        }

        // hide the progress ring
        public void HideProgressRing()
        {
            if (progressCoroutine != null)
            {
                StopCoroutine(progressCoroutine);
                progressCoroutine = null;
            }

            if (progressRing != null)
                progressRing.gameObject.SetActive(false);
        }

        // fill the ring to show download progress (0 to 1)
        public void SetProgress(float progress)
        {
            if (progressRing != null)
                progressRing.fillAmount = Mathf.Clamp01(progress);
        }

        private IEnumerator ProgressLoopCoroutine()
        {
            float duration = 1.5f;
            WaitForSeconds pause = new(0.2f);
            while (true)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    if (progressRing != null)
                        progressRing.fillAmount = Mathf.Clamp01(elapsed / duration);
                    yield return null;
                }
                yield return pause;
                if (progressRing != null) progressRing.fillAmount = 0f;
            }
        }

        // Breath animation

        // kick off the pulsing animation if it's not already running
        public void StartBreathAnimation()
        {
            if (isAnimating) return;
            if (!gameObject.activeInHierarchy) return;

            StopBreathAnimation();
            breathCoroutine = StartCoroutine(BreathAnimationCoroutine());
        }

        // stop the pulse and snap back to the original size
        public void StopBreathAnimation()
        {
            if (breathCoroutine != null)
            {
                StopCoroutine(breathCoroutine);
                breathCoroutine = null;
            }
            isAnimating = false;
            transform.localScale = originalScale;
        }

        // the actual loop — sine wave makes it smoothly scale up and down forever
        private IEnumerator BreathAnimationCoroutine()
        {
            isAnimating = true;
            float elapsed = 0f;

            while (true)
            {
                elapsed += Time.deltaTime;
                float t = (Mathf.Sin(elapsed * Mathf.PI * 2f / HotspotModel.BreathCycleDuration) + 1f) / 2f;
                float scale = Mathf.Lerp(HotspotModel.BreathScaleMin, HotspotModel.BreathScaleMax, t);
                transform.localScale = originalScale * scale;
                yield return null;
            }
        }

        // Tooltip bubble

        // pop up the tooltip, then auto-hide after a few seconds
        public void ShowTooltip()
        {
            if (tooltipBubble == null) return;

            if (tooltipCoroutine != null)
                StopCoroutine(tooltipCoroutine);

            tooltipCoroutine = StartCoroutine(ShowTooltipCoroutine());
        }

        // fade in → wait → fade out
        private IEnumerator ShowTooltipCoroutine()
        {
            tooltipBubble.SetActive(true);
            yield return StartCoroutine(FadeTooltip(0f, 1f, 0.3f));
            yield return new WaitForSeconds(tooltipDuration);
            yield return StartCoroutine(FadeTooltip(1f, 0f, 0.3f));
            tooltipBubble.SetActive(false);
        }

        // smoothly change the tooltip's alpha from one value to another
        private IEnumerator FadeTooltip(float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                tooltipCanvasGroup.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }
            tooltipCanvasGroup.alpha = to;
        }

        // Billboard (3D world space only)

        // make the hotspot always face the camera — skip in screen space mode
        private void LateUpdate()
        {
            if (!enableBillboard) return;

            if (Camera.main != null)
            {
                Vector3 dir = Camera.main.transform.position - transform.position;
                transform.rotation = Quaternion.LookRotation(-dir);
            }
        }
    }
}
