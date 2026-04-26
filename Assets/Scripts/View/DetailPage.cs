using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TMPro;
using ARMuseum.Model;
using ARMuseum.Service;
using ARMuseum.Controller;

namespace ARMuseum.View
{
    [ExcludeFromCodeCoverage] // UI View layer — requires Unity scene and UI components
    public class DetailPage : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text titleText;

        [Header("Images")]
        [SerializeField] private Image centerImage;
        [SerializeField] private Button centerImageButton;
        [SerializeField] private Image leftImage;
        [SerializeField] private Button leftImageButton;
        [SerializeField] private Image rightImage;
        [SerializeField] private Button rightImageButton;
        [SerializeField] private ImageViewer imageViewer;

        [Header("Content")]
        [SerializeField] private TMP_Text introductionText;

        [Header("Update")]
        [SerializeField] private UpdateDialog updateDialog;

        [Header("Settings")]
        [SerializeField] private float fadeInDuration = 0.3f;
        [SerializeField] private float autoSlideInterval = 3f;

        [Header("Slide Animation")]
        [SerializeField] private float slideDuration = 0.25f;
        [SerializeField] private float posLeft = -200f;
        [SerializeField] private float posCenter = 0f;
        [SerializeField] private float posRight = 200f;

        public event Action OnClosed;

        private CanvasGroup canvasGroup;
        private ExhibitData currentData;
        private List<Texture2D> loadedTextures = new List<Texture2D>();
        private int currentImageIndex = 0;
        private Coroutine autoSlideCoroutine;
        private Coroutine fadeCoroutine;
        private Coroutine slideCoroutine;
        private bool isVisible = false;
        private bool isSliding = false;

        // -------------------------------------------------------------------------
        // get/add CanvasGroup for fade control, starts fully invisible
        // wire up all 4 buttons: back, center image tap, left/right swipe
        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            if (backButton != null)
                backButton.onClick.AddListener(Hide);

            if (centerImageButton != null)
                centerImageButton.onClick.AddListener(OnImageClicked);

            if (leftImageButton != null)
                leftImageButton.onClick.AddListener(ShowPreviousImage);

            if (rightImageButton != null)
                rightImageButton.onClick.AddListener(ShowNextImage);
        }




        // called by HotspotController when user taps a hotspot card
        // fills in title + intro from ExhibitData (loaded from LocalDatabase)
        // then kicks off image loading and update check in background
        public void Show(ExhibitData data)
        {
            if (data == null) return;

            currentData = data;
            currentImageIndex = 0;

            if (titleText != null)
                titleText.text = data.title ?? "";

            if (introductionText != null)
                introductionText.text = data.introduction ?? "";

            gameObject.SetActive(true);
            FadeIn();

            if (data.images != null && data.images.Count > 0)
                StartLoadingImages(data.targetId, data.images);

            TriggerUpdateCheck(data.targetId, data.updatedAt);

            Debug.Log($"[DetailPage] Showing: {data.title}");
        }




        // back button triggers this
        // stops all coroutines first so nothing runs after the page hides
        // if GameObject is already inactive, just reset state and fire OnClosed directly
        public void Hide()
        {
            if (!isVisible) return;

            StopAutoSlide();
            StopSlide();

            if (!gameObject.activeInHierarchy)
            {
                isVisible = false;
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                OnClosed?.Invoke();
                return;
            }

            FadeOut();
            Debug.Log("[DetailPage] Hiding");
        }




        // ------ update check
        // compare local updatedAt vs cloud version via ExhibitUpdateController
        // if there's something new, it downloads to pending/ and then shows UpdateDialog
        // unsub+resub the events to avoid duplicates when the same exhibit is opened multiple times
        private void TriggerUpdateCheck(string targetId, string localUpdatedAt)
        {
            if (ExhibitUpdateController.Instance == null) return;

            ExhibitUpdateController.Instance.CheckAndPrepareUpdate(
                targetId,
                localUpdatedAt,
                onUpdateReady: () =>
                {
                    if (updateDialog == null) return;
                    updateDialog.OnUpdateNow -= OnUpdateNowClicked;
                    updateDialog.OnUpdateLater -= OnUpdateLaterClicked;
                    updateDialog.OnUpdateNow += OnUpdateNowClicked;
                    updateDialog.OnUpdateLater += OnUpdateLaterClicked;
                    updateDialog.Show();
                },
                onUpToDate: () => { }
            );
        }



        // "update now" button in UpdateDialog
        // unsubscribe first to prevent double-firing
        // ApplyUpdate moves pending/ data into exhibits/ then we refresh the page
        private void OnUpdateNowClicked()
        {
            if (updateDialog != null)
            {
                updateDialog.OnUpdateNow -= OnUpdateNowClicked;
                updateDialog.OnUpdateLater -= OnUpdateLaterClicked;
            }

            if (ExhibitUpdateController.Instance.ApplyUpdate(currentData.targetId, out ExhibitData newData))
            {
                Refresh(newData);
            }
        }



        // "later" button - just unsub and do nothing
        // the pending data stays on disk, will be applied silently when user exits the detail page
        // (ExhibitUpdateController.ApplyPendingIfExists handles that)
        private void OnUpdateLaterClicked()
        {
            if (updateDialog != null)
            {
                updateDialog.OnUpdateNow -= OnUpdateNowClicked;
                updateDialog.OnUpdateLater -= OnUpdateLaterClicked;
            }
        }



        // reload the page with new data, no close/reopen needed
        // called right after OnUpdateNowClicked applies the update
        private void Refresh(ExhibitData newData)
        {
            if (newData == null) return;

            currentData = newData;
            currentImageIndex = 0;

            if (titleText != null)
                titleText.text = newData.title ?? "";

            if (introductionText != null)
                introductionText.text = newData.introduction ?? "";

            if (newData.images != null && newData.images.Count > 0)
            {
                StopAutoSlide();
                StartLoadingImages(newData.targetId, newData.images);
            }

            if (updateDialog != null)
                updateDialog.Hide();

            Debug.Log($"[DetailPage] Refreshed with new data: {newData.title}");
        }




        // ------ image loading (delegates to ImageCacheService)
        // clears existing textures, then loads one by one via the service
        // shows the first image as soon as it arrives; refreshes all panels and starts auto-slide when done
        private void StartLoadingImages(string targetId, List<string> imageUrls)
        {
            ClearTextures();

            ImageCacheService.Instance.LoadImages(
                targetId,
                imageUrls,
                onEach: texture =>
                {
                    loadedTextures.Add(texture);
                    if (loadedTextures.Count == 1)
                        ShowImageAtIndex(0);
                },
                onComplete: () =>
                {
                    if (loadedTextures.Count > 0)
                        ShowImageAtIndex(0);
                    if (loadedTextures.Count > 1)
                        StartAutoSlide();
                }
            );
        }




        // ------ image switching
        // set sprites for left/center/right panels based on index
        // center = index, left = index-1, right = index+1
        // hide left/right if there's no image in that direction
        private void ShowImageAtIndex(int index)
        {
            if (loadedTextures.Count == 0) return;

            currentImageIndex = index;

            // center
            if (centerImage != null)
                SetImageTexture(centerImage, loadedTextures[index]);
            // left - hide if we're already at the first one
            bool hasLeft = index > 0;
            if (leftImage != null)
            {
                leftImage.gameObject.SetActive(hasLeft);
                if (hasLeft)
                    SetImageTexture(leftImage, loadedTextures[index - 1]);
            }
            // right - hide if we're at the last one
            bool hasRight = index < loadedTextures.Count - 1;
            if (rightImage != null)
            {
                rightImage.gameObject.SetActive(hasRight);
                if (hasRight)
                    SetImageTexture(rightImage, loadedTextures[index + 1]);
            }
        }
        private Sprite TextureToSprite(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        private void SetImageTexture(Image img, Texture2D tex)
        {
            img.sprite = TextureToSprite(tex);
            img.preserveAspect = true;
        }



        // tap the center image to open ImageViewer fullscreen
        // pause auto-slide while viewing; ImageViewer's blocksRaycasts covers DetailPage
        // unsub+resub to avoid stacking if the image is tapped multiple times
        private void OnImageClicked()
        {
            if (loadedTextures.Count == 0 || imageViewer == null) return;

            StopAutoSlide();

            imageViewer.OnClosed -= OnImageViewerClosed;
            imageViewer.OnClosed += OnImageViewerClosed;

            imageViewer.Show(loadedTextures[currentImageIndex]);
        }

        // called when ImageViewer finishes closing
        // unsubscribe first, then restart the auto-slide timer from zero
        private void OnImageViewerClosed()
        {
            imageViewer.OnClosed -= OnImageViewerClosed;
            RestartAutoSlide();
        }



        // ------ next image
        // called by right button or auto-slide
        // slides everything left, loops back to first image when reaching the end
        // when looping back: hide left panel, slide center in from right side
        // reset auto-slide timer after manual swipe so it doesn't fire right away
        private void ShowNextImage()
        {
            if (isSliding || loadedTextures.Count <= 1) return;

            int nextIndex = (currentImageIndex + 1) % loadedTextures.Count;
            bool isLoopingBack = nextIndex == 0;
            int newRightIndex = nextIndex + 1;
            bool hasNewRight = newRightIndex < loadedTextures.Count;

            if (isLoopingBack)
            {
                // jumping back to first: no left panel, center slides in from right
                leftImage.gameObject.SetActive(false);

                SetImageTexture(centerImage, loadedTextures[0]);
                SetX(centerImage, posRight);

                rightImage.gameObject.SetActive(hasNewRight);
                if (hasNewRight)
                {
                    SetImageTexture(rightImage, loadedTextures[1]);
                    SetX(rightImage, posRight * 2f);
                }
            }
            else
            {
                // normal forward swipe, all 3 panels move together
                leftImage.gameObject.SetActive(true);
                SetImageTexture(leftImage, loadedTextures[currentImageIndex]);
                SetX(leftImage, posCenter);

                SetImageTexture(centerImage, loadedTextures[nextIndex]);
                SetX(centerImage, posRight);

                rightImage.gameObject.SetActive(hasNewRight);
                if (hasNewRight)
                {
                    SetImageTexture(rightImage, loadedTextures[newRightIndex]);
                    SetX(rightImage, posRight * 2f);
                }
            }

            currentImageIndex = nextIndex;

            StopSlide();
            slideCoroutine = StartCoroutine(SlideCoroutine(
                isLoopingBack ? null : leftImage,   posLeft,
                centerImage,                        posCenter,
                hasNewRight ? rightImage : null,    posRight
            ));

            RestartAutoSlide();
        }



        // ------ previous image
        // called by left button, stops at the first image (no looping)
        // current center slides out to the right, previous one slides in from the left
        // if there's one more before that, it slides in from off-screen left as the new left preview
        private void ShowPreviousImage()
        {
            if (isSliding || currentImageIndex <= 0) return;

            int prevIndex = currentImageIndex - 1;
            int newLeftIndex = prevIndex - 1;
            bool hasNewLeft = newLeftIndex >= 0;

            // right panel: current center image, starts at center and slides right
            rightImage.gameObject.SetActive(true);
            SetImageTexture(rightImage, loadedTextures[currentImageIndex]);
            SetX(rightImage, posCenter);

            // center panel: previous image, starts from left and slides to center
            SetImageTexture(centerImage, loadedTextures[prevIndex]);
            SetX(centerImage, posLeft);

            // left panel: one more before that, slides in from off-screen (hidden if none)
            leftImage.gameObject.SetActive(hasNewLeft);
            if (hasNewLeft)
            {
                SetImageTexture(leftImage, loadedTextures[newLeftIndex]);
                SetX(leftImage, posLeft * 2f);
            }

            currentImageIndex = prevIndex;

            StopSlide();
            slideCoroutine = StartCoroutine(SlideCoroutine(
                rightImage,                         posRight,
                centerImage,                        posCenter,
                hasNewLeft ? leftImage : null,      posLeft
            ));

            RestartAutoSlide();
        }




        // ------ auto-slide
        // start a fresh auto-slide coroutine (kills the old one first)
        // called after all images are loaded, only makes sense when there are 2+ images
        private void StartAutoSlide()
        {
            StopAutoSlide();
            autoSlideCoroutine = StartCoroutine(AutoSlideCoroutine());
        }
        // kill the auto-slide coroutine
        private void StopAutoSlide()
        {
            if (autoSlideCoroutine != null)
            {
                StopCoroutine(autoSlideCoroutine);
                autoSlideCoroutine = null;
            }
        }
        // reset the timer after a manual swipe so the auto-slide doesn't fire immediately after
        // only restarts if there are multiple images and the page is still visible
        private void RestartAutoSlide()
        {
            if (loadedTextures.Count > 1 && isVisible)
                StartAutoSlide();
        }
        // waits autoSlideInterval seconds then calls ShowNextImage
        // ShowNextImage loops back to the first image after the last one
        // last image is shown for the full interval before looping back
        private IEnumerator AutoSlideCoroutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(autoSlideInterval);
                if (!isSliding)
                    ShowNextImage();
            }
        }





        // ------ fade in/out
        // fade in: alpha 0 -> 1, called in Show()
        private void FadeIn()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(0f, 1f, fadeInDuration, null));
        }
        // fade out: alpha 1 -> 0, called in Hide()
        // disables the GameObject and fires OnClosed when animation finishes
        // HotspotController listens to OnClosed to restore the scan view
        private void FadeOut()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeCoroutine(1f, 0f, fadeInDuration, () =>
            {
                gameObject.SetActive(false);
                OnClosed?.Invoke();
            }));
        }
        // generic fade coroutine, lerps CanvasGroup.alpha from -> to
        // on fade in: enable interaction immediately so buttons work as soon as page appears
        // on fade out: disable interaction after animation, then run onComplete callback
        private IEnumerator FadeCoroutine(float from, float to, float duration, Action onComplete)
        {
            float elapsed = 0f;
            canvasGroup.alpha = from;

            bool fadingIn = to > from;
            if (fadingIn)
            {
                canvasGroup.interactable = true;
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
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                isVisible = false;
            }

            onComplete?.Invoke();
        }




        // ------ slide animation helpers
        // get anchoredPosition.x of an image panel, used by SlideCoroutine every frame
        private float GetX(Image img)
        {
            return img.rectTransform.anchoredPosition.x;
        }
        // set anchoredPosition.x only, Y stays the same
        // used to snap panels to start positions before the slide animation begins
        private void SetX(Image img, float x)
        {
            if (img == null) return;
            var pos = img.rectTransform.anchoredPosition;
            pos.x = x;
            img.rectTransform.anchoredPosition = pos;
        }
        // kill the running slide coroutine and reset isSliding
        // called before starting a new slide to prevent stacking coroutines
        private void StopSlide()
        {
            if (slideCoroutine != null)
            {
                StopCoroutine(slideCoroutine);
                slideCoroutine = null;
            }
            isSliding = false;
        }
        // move all 3 panels to their target positions at the same time using SmoothDamp
        // panel3 can be null (skip it if there's no new image coming in from that side)
        private IEnumerator SlideCoroutine(
            Image panel1, float target1,
            Image panel2, float target2,
            Image panel3, float target3)
        {
            isSliding = true;

            float velocity1 = 0f, velocity2 = 0f, velocity3 = 0f;

            while (true)
            {
                bool done = true;

                if (panel1 != null && panel1.gameObject.activeSelf)
                {
                    float newX = Mathf.SmoothDamp(GetX(panel1), target1, ref velocity1, slideDuration);
                    SetX(panel1, newX);
                    if (Mathf.Abs(newX - target1) > 0.1f) done = false;
                }

                if (panel2 != null)
                {
                    float newX = Mathf.SmoothDamp(GetX(panel2), target2, ref velocity2, slideDuration);
                    SetX(panel2, newX);
                    if (Mathf.Abs(newX - target2) > 0.1f) done = false;
                }

                if (panel3 != null && panel3.gameObject.activeSelf)
                {
                    float newX = Mathf.SmoothDamp(GetX(panel3), target3, ref velocity3, slideDuration);
                    SetX(panel3, newX);
                    if (Mathf.Abs(newX - target3) > 0.1f) done = false;
                }

                if (done) break;

                yield return null;
            }

            isSliding = false;
            slideCoroutine = null;
        }




        // ------------------------------------------------------------------------
        // destroy all loaded Texture2D to free GPU memory, reset image index to 0
        // stop slide coroutine first so it doesn't access destroyed textures
        // called before reloading images and in OnDestroy
        private void ClearTextures()
        {
            StopSlide();
            foreach (var tex in loadedTextures)
            {
                if (tex != null) Destroy(tex);
            }
            loadedTextures.Clear();
            currentImageIndex = 0;
        }
        // cleanup when the object gets destroyed
        private void OnDestroy()
        {
            StopAutoSlide();
            ClearTextures();
        }
    }
}
