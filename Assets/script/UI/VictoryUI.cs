using RFCatacombs.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RFCatacombs.UI
{
    /// <summary>
    /// Displays the Victory / Win screen when the boss monster in Gameplay3 is defeated,
    /// offering Replay (from Level 1 or Main Menu) controls.
    /// </summary>
    public class VictoryUI : MonoBehaviour
    {
        private static VictoryUI instance;

        [Header("Victory Sprites")]
        [SerializeField] private Sprite youWinBannerSprite = null;
        [SerializeField] private Sprite playAgainSprite = null;
        [SerializeField] private Sprite mainMenuSprite = null;

        private GameObject panelRoot;
        private Text subtitleText;

        public static bool IsShowing =>
            instance != null && instance.panelRoot != null && instance.panelRoot.activeSelf;

        public void SetVictorySprites(Sprite banner, Sprite playAgain, Sprite mainMenu)
        {
            youWinBannerSprite = banner;
            playAgainSprite = playAgain;
            mainMenuSprite = mainMenu;
        }

        public void SetButtonSprites(Sprite playAgain, Sprite mainMenu)
        {
            playAgainSprite = playAgain;
            mainMenuSprite = mainMenu;
        }

        public static void Show(string subtitle = "Kamu berhasil mengalahkan monster!")
        {
            VictoryUI ui = GetOrCreateInstance();
            ui.ShowInternal(subtitle);
        }

        private static VictoryUI GetOrCreateInstance()
        {
            if (instance != null)
                return instance;

            instance = FindFirstObjectByType<VictoryUI>();
            if (instance != null)
                return instance;

            var go = new GameObject("VictoryCanvas");
            instance = go.AddComponent<VictoryUI>();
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
            if (panelRoot == null)
                BuildOverlay(gameObject);
            panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void ShowInternal(string subtitle)
        {
            if (panelRoot == null)
                BuildOverlay(gameObject);

            if (subtitleText != null && !string.IsNullOrEmpty(subtitle))
                subtitleText.text = subtitle;

            DisablePlayerControls();
            panelRoot.SetActive(true);
        }

        private static void DisablePlayerControls()
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null)
            {
                movement.enabled = false;
                var rb = movement.GetComponent<Rigidbody2D>();
                if (rb != null)
                    rb.linearVelocity = Vector2.zero;
                var anim = movement.GetComponent<Animator>();
                if (anim != null && anim.isActiveAndEnabled && anim.isInitialized && anim.runtimeAnimatorController != null)
                    anim.SetFloat("Speed", 0f);
            }

            var attack = FindFirstObjectByType<PlayerAttack>();
            if (attack != null)
                attack.enabled = false;
        }

        private void BuildOverlay(GameObject rootGo)
        {
            var canvas = rootGo.GetComponent<Canvas>();
            if (canvas == null)
                canvas = rootGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;

            var scaler = rootGo.GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = rootGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (rootGo.GetComponent<GraphicRaycaster>() == null)
                rootGo.AddComponent<GraphicRaycaster>();

            panelRoot = new GameObject("VictoryPanel", typeof(RectTransform));
            panelRoot.transform.SetParent(rootGo.transform, false);
            StretchFull(panelRoot);

            var backdrop = panelRoot.AddComponent<Image>();
            backdrop.color = new Color(0.015f, 0.015f, 0.025f, 0.74f);

            var cardGo = new GameObject("VictoryCard", typeof(RectTransform));
            cardGo.transform.SetParent(panelRoot.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(500f, 380f);

            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0.085f, 0.068f, 0.115f, 0.98f);

            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.88f, 0.68f, 0.30f, 0.95f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            // Inner beveled border frame
            var innerFrameGo = new GameObject("InnerFrame", typeof(RectTransform));
            innerFrameGo.transform.SetParent(cardGo.transform, false);
            var innerRt = innerFrameGo.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(10f, 10f);
            innerRt.offsetMax = new Vector2(-10f, -10f);
            var innerImg = innerFrameGo.AddComponent<Image>();
            innerImg.color = new Color(0.11f, 0.09f, 0.14f, 0.85f);
            innerImg.raycastTarget = false;
            var innerOutline = innerFrameGo.AddComponent<Outline>();
            innerOutline.effectColor = new Color(0.58f, 0.45f, 0.22f, 0.65f);
            innerOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Recessed header plaque holding the Victory image
            var headerBandGo = new GameObject("VictoryHeaderBand", typeof(RectTransform));
            headerBandGo.transform.SetParent(cardGo.transform, false);
            var bandRt = headerBandGo.GetComponent<RectTransform>();
            bandRt.anchorMin = new Vector2(0f, 1f);
            bandRt.anchorMax = new Vector2(1f, 1f);
            bandRt.pivot = new Vector2(0.5f, 1f);
            bandRt.anchoredPosition = new Vector2(0f, -12f);
            bandRt.sizeDelta = new Vector2(-24f, 98f);
            var bandImg = headerBandGo.AddComponent<Image>();
            bandImg.color = new Color(0.045f, 0.04f, 0.06f, 0.96f);
            bandImg.raycastTarget = false;

            // 4 corner gold studs
            Color goldStud = new Color(0.92f, 0.72f, 0.32f, 0.95f);
            CreateCornerStud(cardGo.transform, new Vector2(0f, 1f), new Vector2(14f, -14f), goldStud);
            CreateCornerStud(cardGo.transform, new Vector2(1f, 1f), new Vector2(-14f, -14f), goldStud);
            CreateCornerStud(cardGo.transform, new Vector2(0f, 0f), new Vector2(14f, 14f), goldStud);
            CreateCornerStud(cardGo.transform, new Vector2(1f, 0f), new Vector2(-14f, 14f), goldStud);

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var titleGo = new GameObject("VictoryTitle", typeof(RectTransform));
            titleGo.transform.SetParent(headerBandGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 0.5f);
            titleRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleRt.pivot = new Vector2(0.5f, 0.5f);
            titleRt.anchoredPosition = Vector2.zero;
            titleRt.sizeDelta = new Vector2(330f, 64f);

            if (youWinBannerSprite != null)
            {
                var titleImg = titleGo.AddComponent<Image>();
                titleImg.sprite = youWinBannerSprite;
                titleImg.preserveAspect = true;
                titleImg.color = Color.white;
                titleImg.raycastTarget = false;
                var shadow = titleGo.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            else
            {
                var titleTxt = titleGo.AddComponent<Text>();
                titleTxt.font = uiFont;
                titleTxt.text = "YOU WIN!";
                titleTxt.fontSize = 52;
                titleTxt.fontStyle = FontStyle.Bold;
                titleTxt.color = new Color(0.96f, 0.84f, 0.42f, 1f);
                titleTxt.alignment = TextAnchor.MiddleCenter;
                titleTxt.raycastTarget = false;
                AddTextOutline(titleGo);
            }

            // Gold divider below header
            var dividerGo = new GameObject("HeaderDivider", typeof(RectTransform));
            dividerGo.transform.SetParent(cardGo.transform, false);
            var divRt = dividerGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.5f, 1f);
            divRt.anchorMax = new Vector2(0.5f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.anchoredPosition = new Vector2(0f, -112f);
            divRt.sizeDelta = new Vector2(440f, 2f);
            var divImg = dividerGo.AddComponent<Image>();
            divImg.color = new Color(0.88f, 0.68f, 0.30f, 0.85f);
            divImg.raycastTarget = false;

            var subGo = new GameObject("VictorySubtitle", typeof(RectTransform));
            subGo.transform.SetParent(cardGo.transform, false);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -124f);
            subRt.sizeDelta = new Vector2(-48f, 38f);

            subtitleText = subGo.AddComponent<Text>();
            subtitleText.font = uiFont;
            subtitleText.text = "Kamu berhasil mengalahkan monster!";
            subtitleText.fontSize = 20;
            subtitleText.color = new Color(0.90f, 0.88f, 0.84f, 1f);
            subtitleText.alignment = TextAnchor.MiddleCenter;
            subtitleText.raycastTarget = false;

            if (playAgainSprite != null)
            {
                CreateSpriteButton("PlayAgainButton", cardGo.transform, playAgainSprite,
                    new Vector2(0f, -26f), new Vector2(250f, 75f), RestartFromBeginning);
            }
            else
            {
                CreateButton("PlayAgainButton", cardGo.transform, uiFont, "PLAY AGAIN",
                    new Vector2(0f, -26f), new Color(0.42f, 0.12f, 0.12f, 1f), new Color(0.88f, 0.68f, 0.34f, 1f),
                    RestartFromBeginning);
            }

            if (mainMenuSprite != null)
            {
                CreateSpriteButton("MainMenuButton", cardGo.transform, mainMenuSprite,
                    new Vector2(0f, -114f), new Vector2(250f, 75f), ReturnToMainMenu);
            }
            else
            {
                CreateButton("MainMenuButton", cardGo.transform, uiFont, "MAIN MENU",
                    new Vector2(0f, -114f), new Color(0.14f, 0.12f, 0.20f, 1f), new Color(0.62f, 0.52f, 0.32f, 1f),
                    ReturnToMainMenu);
            }
        }

        private static void RestartFromBeginning()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Gameplay");
        }

        private static void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }

        private static void CreateSpriteButton(
            string name,
            Transform parent,
            Sprite sprite,
            Vector2 anchoredPos,
            Vector2 size,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = Color.white;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.94f, 0.94f, 0.94f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
        }

        private static void CreateButton(
            string name,
            Transform parent,
            Font font,
            string label,
            Vector2 anchoredPos,
            Color normalBg,
            Color borderColor,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(280f, 52f);

            var img = go.AddComponent<Image>();
            img.color = Color.white;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = normalBg;
            colors.highlightedColor = normalBg * 1.25f;
            colors.selectedColor = normalBg * 1.25f;
            colors.pressedColor = normalBg * 0.7f;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(go.transform, false);
            StretchFull(txtGo);
            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = 23;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.97f, 0.92f, 0.78f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            AddTextOutline(txtGo);
        }

        private static void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void CreateCornerStud(Transform parent, Vector2 anchor, Vector2 offset, Color color)
        {
            var go = new GameObject("CornerStud", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(8f, 8f);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static void AddTextOutline(GameObject go)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
