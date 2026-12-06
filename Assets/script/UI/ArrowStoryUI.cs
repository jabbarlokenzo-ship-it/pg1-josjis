using System;
using System.Collections.Generic;
using RFCatacombs.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RFCatacombs.UI
{
    /// <summary>
    /// Displays a full-screen black narrative overlay with centered story text when
    /// the player obtains the Golden Arrow from the winning chest.
    /// </summary>
    public class ArrowStoryUI : MonoBehaviour
    {
        private const string DefaultStoryText =
            "Dia menusuk dan membunuh dia sendiri tapi aneh nya dia hidup kembali lagi";

        private static ArrowStoryUI instance;

        private const float BackdropFadeDuration = 0.95f;
        private const float TextFadeDelay = 0.45f;
        private const float TextFadeDuration = 1.15f;
        private const float HintFadeDuration = 0.55f;

        private GameObject overlayRoot;
        private CanvasGroup panelCanvasGroup;
        private CanvasGroup textCanvasGroup;
        private CanvasGroup hintCanvasGroup;
        private Text storyText;
        private Text hintText;
        private readonly Queue<string> pendingMessages = new Queue<string>();
        private Action onSequenceCompleted;
        private float fadeElapsed;
        private float slideTextElapsed;
        private float dismissReadyTimer;
        private bool isShowing;
        private int lastClosedFrame = -1;
        private PlayerMovement pausedMovement;
        private bool movementWasEnabled;

        public static bool IsShowingOrClosedThisFrame =>
            instance != null && (instance.isShowing || Time.frameCount == instance.lastClosedFrame);

        public static void Show(string message = DefaultStoryText)
        {
            ShowSequence((Action)null, string.IsNullOrEmpty(message) ? DefaultStoryText : message);
        }

        public static void ShowSequence(params string[] messages)
        {
            ShowSequence((Action)null, messages);
        }

        public static void ShowSequence(Action onCompleted, params string[] messages)
        {
            ArrowStoryUI ui = GetOrCreateInstance();
            ui.ShowSequenceInternal(onCompleted, messages);
        }

        private static ArrowStoryUI GetOrCreateInstance()
        {
            if (instance != null)
                return instance;

            instance = FindFirstObjectByType<ArrowStoryUI>();
            if (instance != null)
                return instance;

            var go = new GameObject("ArrowStoryCanvas");
            instance = go.AddComponent<ArrowStoryUI>();
            instance.BuildOverlay(go);
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            if (overlayRoot == null)
                BuildOverlay(gameObject);
            overlayRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            RestorePlayerMovement();
        }

        private void Update()
        {
            if (!isShowing)
                return;

            float dt = Time.unscaledDeltaTime;
            fadeElapsed += dt;
            slideTextElapsed += dt;

            if (panelCanvasGroup != null)
                panelCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fadeElapsed / BackdropFadeDuration));

            if (textCanvasGroup != null)
            {
                float textProgress = Mathf.Clamp01((slideTextElapsed - TextFadeDelay) / TextFadeDuration);
                textCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, textProgress);
            }

            if (hintCanvasGroup != null)
            {
                float hintStart = TextFadeDelay + TextFadeDuration * 0.75f;
                float hintProgress = Mathf.Clamp01((slideTextElapsed - hintStart) / HintFadeDuration);
                hintCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, hintProgress);
            }

            if (dismissReadyTimer > 0f)
            {
                dismissReadyTimer -= dt;
                return;
            }

            bool mouseClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool keyPressed = Keyboard.current != null && (
                Keyboard.current.spaceKey.wasPressedThisFrame
                || Keyboard.current.enterKey.wasPressedThisFrame
                || Keyboard.current.numpadEnterKey.wasPressedThisFrame
                || Keyboard.current.eKey.wasPressedThisFrame
                || Keyboard.current.escapeKey.wasPressedThisFrame);

            if (mouseClicked || keyPressed)
                AdvanceOrHide();
        }

        private void ShowSequenceInternal(Action onCompleted, string[] messages)
        {
            if (overlayRoot == null)
                BuildOverlay(gameObject);

            pendingMessages.Clear();
            onSequenceCompleted = onCompleted;
            if (messages != null)
            {
                foreach (string msg in messages)
                {
                    if (!string.IsNullOrEmpty(msg))
                        pendingMessages.Enqueue(msg);
                }
            }

            if (pendingMessages.Count == 0)
                pendingMessages.Enqueue(DefaultStoryText);

            if (panelCanvasGroup != null)
                panelCanvasGroup.alpha = 0f;

            fadeElapsed = 0f;
            DisplayNextMessage(fromSlideAdvance: false);
            PausePlayerMovement();
            isShowing = true;
            dismissReadyTimer = TextFadeDelay + TextFadeDuration * 0.65f;
            overlayRoot.SetActive(true);
        }

        private void AdvanceOrHide()
        {
            if (pendingMessages.Count > 0)
            {
                DisplayNextMessage(fromSlideAdvance: true);
                dismissReadyTimer = 0.75f;
                return;
            }

            Hide();
        }

        private void DisplayNextMessage(bool fromSlideAdvance)
        {
            if (storyText != null && pendingMessages.Count > 0)
                storyText.text = pendingMessages.Dequeue();

            if (hintText != null)
            {
                hintText.text = pendingMessages.Count > 0
                    ? "Klik layar atau tekan Spasi / E untuk teks berikutnya..."
                    : "Klik layar atau tekan Spasi / E untuk melanjutkan";
            }

            slideTextElapsed = fromSlideAdvance ? TextFadeDelay : 0f;
            if (textCanvasGroup != null)
                textCanvasGroup.alpha = 0f;
            if (hintCanvasGroup != null)
                hintCanvasGroup.alpha = 0f;
        }

        public void Hide()
        {
            isShowing = false;
            lastClosedFrame = Time.frameCount;
            pendingMessages.Clear();
            if (overlayRoot != null)
                overlayRoot.SetActive(false);
            RestorePlayerMovement();

            Action completed = onSequenceCompleted;
            onSequenceCompleted = null;
            completed?.Invoke();
        }

        private void PausePlayerMovement()
        {
            if (pausedMovement == null)
                pausedMovement = FindFirstObjectByType<PlayerMovement>();

            if (pausedMovement != null)
            {
                movementWasEnabled = pausedMovement.enabled;
                pausedMovement.enabled = false;

                var rb = pausedMovement.GetComponent<Rigidbody2D>();
                if (rb != null)
                    rb.linearVelocity = Vector2.zero;

                var anim = pausedMovement.GetComponent<Animator>();
                if (anim != null && anim.isActiveAndEnabled && anim.isInitialized && anim.runtimeAnimatorController != null)
                    anim.SetFloat("Speed", 0f);
            }
        }

        private void RestorePlayerMovement()
        {
            if (pausedMovement != null && movementWasEnabled)
                pausedMovement.enabled = true;
            movementWasEnabled = false;
        }

        private void BuildOverlay(GameObject rootGo)
        {
            var canvas = rootGo.GetComponent<Canvas>();
            if (canvas == null)
                canvas = rootGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = rootGo.GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = rootGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (rootGo.GetComponent<GraphicRaycaster>() == null)
                rootGo.AddComponent<GraphicRaycaster>();

            overlayRoot = new GameObject("StoryBlackPanel", typeof(RectTransform));
            overlayRoot.transform.SetParent(rootGo.transform, false);
            var panelRt = overlayRoot.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;

            var bg = overlayRoot.AddComponent<Image>();
            bg.color = Color.black;
            panelCanvasGroup = overlayRoot.AddComponent<CanvasGroup>();
            panelCanvasGroup.alpha = 0f;

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var textGo = new GameObject("StoryText", typeof(RectTransform));
            textGo.transform.SetParent(overlayRoot.transform, false);
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(180f, 140f);
            textRt.offsetMax = new Vector2(-180f, -140f);
            textCanvasGroup = textGo.AddComponent<CanvasGroup>();
            textCanvasGroup.alpha = 0f;

            storyText = textGo.AddComponent<Text>();
            storyText.font = uiFont;
            storyText.text = DefaultStoryText;
            storyText.fontSize = 42;
            storyText.fontStyle = FontStyle.Normal;
            storyText.lineSpacing = 1.25f;
            storyText.color = new Color(0.95f, 0.93f, 0.88f, 1f);
            storyText.alignment = TextAnchor.MiddleCenter;
            storyText.raycastTarget = false;

            var hintGo = new GameObject("ContinueHint", typeof(RectTransform));
            hintGo.transform.SetParent(overlayRoot.transform, false);
            var hintRt = hintGo.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 44f);
            hintRt.sizeDelta = new Vector2(0f, 40f);
            hintCanvasGroup = hintGo.AddComponent<CanvasGroup>();
            hintCanvasGroup.alpha = 0f;

            hintText = hintGo.AddComponent<Text>();
            hintText.font = uiFont;
            hintText.text = "Klik layar atau tekan Spasi / E untuk melanjutkan";
            hintText.fontSize = 20;
            hintText.fontStyle = FontStyle.Italic;
            hintText.color = new Color(0.58f, 0.56f, 0.52f, 1f);
            hintText.alignment = TextAnchor.MiddleCenter;
            hintText.raycastTarget = false;
        }
    }
}
