using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace ARMuseum.View
{
    // Full-screen image viewer — tap the exhibit image to open, tap close to dismiss
    // CanvasGroup.blocksRaycasts automatically blocks interaction with the DetailPage behind it
    [ExcludeFromCodeCoverage] // UI View layer — requires Unity scene and UI components
    public class ImageViewer : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private Image fullscreenImage;
        [SerializeField] private Button closeButton;

        [Header("Settings")]
        [SerializeField] private float fadeDuration = 0.2f;

        // fired when the viewer finishes closing, so callers can react
        public event Action OnClosed;

        private CanvasGroup canvasGroup;
        private AspectRatioFitter aspectFitter;
        private Coroutine fadeCoroutine;

        // set up CanvasGroup so we can fade it, and wire up the close button
        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            canvasGroup.alpha          = 0f;
            canvasGroup.interactable   = false;
            canvasGroup.blocksRaycasts = false;
            gameObject.SetActive(false);

            if (fullscreenImage != null)
                aspectFitter = fullscreenImage.GetComponent<AspectRatioFitter>();

            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);
        }

        // display a texture full-screen with a fade-in; also updates the aspect ratio fitter
        public void Show(Texture2D texture)
        {
            if (texture == null) return;

            fullscreenImage.sprite = Sprite.Create(
                texture,
                new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f)
            );

            if (aspectFitter != null)
                aspectFitter.aspectRatio = (float)texture.width / texture.height;

            gameObject.SetActive(true);
            Fade(0f, 1f, fadeDuration, () =>
            {
                canvasGroup.interactable   = true;
                canvasGroup.blocksRaycasts = true;
            });

            Debug.Log("[ImageViewer] Showing image");
        }

        // fade out and fire OnClosed when done
        public void Hide()
        {
            canvasGroup.interactable   = false;
            canvasGroup.blocksRaycasts = false;

            Fade(1f, 0f, fadeDuration, () =>
            {
                gameObject.SetActive(false);
                OnClosed?.Invoke();
            });

            Debug.Log("[ImageViewer] Hiding");
        }

        // stop any running fade and start a new one
        private void Fade(float from, float to, float duration, Action onComplete)
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(from, to, duration, onComplete));
        }

        // lerp the CanvasGroup alpha over time, then call the callback
        private IEnumerator FadeCoroutine(float from, float to, float duration, Action onComplete)
        {
            float elapsed = 0f;
            canvasGroup.alpha = from;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }

            canvasGroup.alpha = to;
            onComplete?.Invoke();
        }
    }
}
