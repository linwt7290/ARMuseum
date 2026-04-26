using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TMPro;
using ARMuseum.Model;
using ARMuseum.Service;

namespace ARMuseum.View
{
    [ExcludeFromCodeCoverage] // UI View layer — requires Unity scene and UI components
    // Small card that pops up above the hotspot showing the exhibit title and image slideshow
    public class PreviewCard : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image exhibitImage;
        [SerializeField] private Button leftButton;
        [SerializeField] private Button rightButton;

        [Header("Animation")]
        [SerializeField] private float fadeInDuration   = 0.3f;
        [SerializeField] private float autoSlideInterval = 1f;

        private CanvasGroup canvasGroup;
        private ExhibitData currentData;
        private List<Texture2D> loadedTextures = new List<Texture2D>();
        private int currentImageIndex = 0;
        private Coroutine autoSlideCoroutine;
        private Coroutine fadeCoroutine;
        private bool isVisible = false;

        // set up CanvasGroup, hide everything, wire up left/right buttons
        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            canvasGroup.alpha          = 0f;
            canvasGroup.interactable   = false;
            canvasGroup.blocksRaycasts = false;
            gameObject.SetActive(false);

            if (leftButton  != null) leftButton.onClick.AddListener(ShowPreviousImage);
            if (rightButton != null) rightButton.onClick.AddListener(ShowNextImage);
        }

        // show the card with the given exhibit data — sets the title and starts loading images
        public void Show(ExhibitData data)
        {
            if (data == null) return;

            currentData       = data;
            currentImageIndex = 0;

            if (titleText != null)
                titleText.text = data.title ?? "Unknown";

            UpdateNavigationButtons();

            gameObject.SetActive(true);
            FadeIn();

            if (data.images != null && data.images.Count > 0)
            {
                ClearTextures();
                ImageCacheService.Instance.LoadImages(
                    data.targetId,
                    data.images,
                    onEach: texture =>
                    {
                        loadedTextures.Add(texture);
                        if (loadedTextures.Count == 1)
                            ShowImageAtIndex(0);
                        UpdateNavigationButtons();
                    },
                    onComplete: () =>
                    {
                        if (loadedTextures.Count > 1)
                            StartAutoSlide();
                    }
                );
            }

            Debug.Log($"[PreviewCard] Showing card: {data.title}");
        }

        // hide the card (ignored if it's already not visible)
        public void Hide()
        {
            if (!isVisible) return;

            StopAutoSlide();

            if (!gameObject.activeInHierarchy)
            {
                // already inactive — just reset state without animating
                isVisible = false;
                if (canvasGroup != null)
                {
                    canvasGroup.alpha          = 0f;
                    canvasGroup.interactable   = false;
                    canvasGroup.blocksRaycasts = false;
                }
                return;
            }

            FadeOut();
            Debug.Log("[PreviewCard] Hiding card");
        }

        // Image switching

        // display the texture at the given index
        private void ShowImageAtIndex(int index)
        {
            if (loadedTextures.Count == 0 || exhibitImage == null) return;

            currentImageIndex = index;
            Texture2D tex = loadedTextures[currentImageIndex];
            exhibitImage.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            exhibitImage.preserveAspect = true;

            UpdateNavigationButtons();
        }

        // go to the next image (wraps around) and reset the auto-slide timer
        public void ShowNextImage()
        {
            if (loadedTextures.Count == 0) return;
            ShowImageAtIndex((currentImageIndex + 1) % loadedTextures.Count);
            RestartAutoSlide();
        }

        // go to the previous image (wraps around) and reset the auto-slide timer
        public void ShowPreviousImage()
        {
            if (loadedTextures.Count == 0) return;
            ShowImageAtIndex((currentImageIndex - 1 + loadedTextures.Count) % loadedTextures.Count);
            RestartAutoSlide();
        }

        // only show left/right buttons if there's more than one image loaded
        private void UpdateNavigationButtons()
        {
            bool show = loadedTextures.Count > 1;
            if (leftButton  != null) leftButton.gameObject.SetActive(show);
            if (rightButton != null) rightButton.gameObject.SetActive(show);
        }

        // Auto-slide

        // start the automatic image cycling coroutine
        private void StartAutoSlide()
        {
            StopAutoSlide();
            autoSlideCoroutine = StartCoroutine(AutoSlideCoroutine());
        }

        // stop the auto-slide coroutine
        private void StopAutoSlide()
        {
            if (autoSlideCoroutine != null)
            {
                StopCoroutine(autoSlideCoroutine);
                autoSlideCoroutine = null;
            }
        }

        // restart auto-slide after a manual swipe (only if multiple images and still visible)
        private void RestartAutoSlide()
        {
            if (loadedTextures.Count > 1 && isVisible)
                StartAutoSlide();
        }

        // advance one image every interval, looping forever
        private IEnumerator AutoSlideCoroutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(autoSlideInterval);
                if (loadedTextures.Count > 1)
                    ShowImageAtIndex((currentImageIndex + 1) % loadedTextures.Count);
            }
        }

        // Fade helpers

        // fade the card in
        private void FadeIn()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(0f, 1f, fadeInDuration));
        }

        // fade the card out
        private void FadeOut()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(1f, 0f, fadeInDuration));
        }

        // lerp alpha; flip interactivity and isVisible at the right moment
        private IEnumerator FadeCoroutine(float from, float to, float duration)
        {
            float elapsed = 0f;
            bool fadingIn = to > from;
            canvasGroup.alpha = from;

            if (fadingIn)
            {
                canvasGroup.interactable   = true;
                canvasGroup.blocksRaycasts = true;
                isVisible = true;
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / duration);
                yield return null;
            }

            canvasGroup.alpha = to;

            if (!fadingIn)
            {
                canvasGroup.interactable   = false;
                canvasGroup.blocksRaycasts = false;
                isVisible = false;
                gameObject.SetActive(false);
            }
        }

        // Cleanup

        // destroy all loaded texture objects to free GPU memory
        private void ClearTextures()
        {
            foreach (var tex in loadedTextures)
            {
                if (tex != null) Destroy(tex);
            }
            loadedTextures.Clear();
            currentImageIndex = 0;
        }

        // clean up coroutines and textures when the object is destroyed
        private void OnDestroy()
        {
            StopAutoSlide();
            ClearTextures();
        }
    }
}
