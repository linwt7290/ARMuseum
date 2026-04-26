using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ARMuseum.View
{
    // A small dialog that tells the user new content is available
    [ExcludeFromCodeCoverage] // UI View layer — requires Unity scene and UI components
    // Two options: "Update Now" or "Later" — mounted as a child under the DetailPage Canvas
    public class UpdateDialog : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button updateNowButton;
        [SerializeField] private Button laterButton;

        [Header("Animation")]
        [SerializeField] private float fadeDuration = 0.25f;

        [Header("Copy")]
        [SerializeField] private string defaultMessage = "展品有新内容，是否立即更新？";

        // fires when the user taps "Update Now"
        public event Action OnUpdateNow;
        // fires when the user taps "Later"
        public event Action OnUpdateLater;

        private CanvasGroup canvasGroup;
        private Coroutine fadeCoroutine;

        // set up CanvasGroup and wire up both buttons
        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            canvasGroup.alpha          = 0f;
            canvasGroup.interactable   = false;
            canvasGroup.blocksRaycasts = false;
            gameObject.SetActive(false);

            if (updateNowButton != null) updateNowButton.onClick.AddListener(HandleUpdateNow);
            if (laterButton     != null) laterButton.onClick.AddListener(HandleLater);
        }

        // show the dialog with an optional custom message (falls back to the Inspector default)
        public void Show(string message = null)
        {
            if (messageText != null)
                messageText.text = message ?? defaultMessage;

            gameObject.SetActive(true);
            FadeIn();
        }

        // hide the dialog with a fade-out
        public void Hide()
        {
            FadeOut();
        }

        // user chose to update right now
        private void HandleUpdateNow()
        {
            OnUpdateNow?.Invoke();
        }

        // user chose to update later — hide the dialog and notify
        private void HandleLater()
        {
            Hide();
            OnUpdateLater?.Invoke();
        }

        // fade in and make interactive when done
        private void FadeIn()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(0f, 1f, fadeDuration, () =>
            {
                canvasGroup.interactable   = true;
                canvasGroup.blocksRaycasts = true;
            }));
        }

        // disable interaction immediately, then fade out
        private void FadeOut()
        {
            canvasGroup.interactable   = false;
            canvasGroup.blocksRaycasts = false;

            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(1f, 0f, fadeDuration, () =>
            {
                gameObject.SetActive(false);
            }));
        }

        // lerp the CanvasGroup alpha and call a callback when done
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
