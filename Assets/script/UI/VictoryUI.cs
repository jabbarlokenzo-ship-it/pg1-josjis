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
                if (anim != null)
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
            backdrop.color = new Color(0.01f, 0.01f, 0.02f, 0.72f);

            var cardGo = new GameObject("VictoryCard", typeof(RectTransform));
            cardGo.transform.SetParent(panelRoot.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(480f, 340f);

            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0f, 0f, 0f, 0.96f);

            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.88f, 0.68f, 0.30f, 0.95f);
            cardOutline.effectDistance = new Vector2(2.5f, -2.5f);

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var titleGo = new GameObject("VictoryTitle", typeof(RectTransform));
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -18f);
            titleRt.sizeDelta = new Vector2(340f, 68f);

            if (youWinBannerSprite != null)
            {
                var titleImg = titleGo.AddComponent<Image>();
                titleImg.sprite = youWinBannerSprite;
                titleImg.preserveAspect = true;
                titleImg.color = Color.white;
                titleImg.raycastTarget = false;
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

            var subGo = new GameObject("VictorySubtitle", typeof(RectTransform));
            subGo.transform.SetParent(cardGo.transform, false);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -94f);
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
                    new Vector2(0f, -20f), new Vector2(250f, 75f), RestartFromBeginning);
            }
            else
            {
                CreateButton("PlayAgainButton", cardGo.transform, uiFont, "PLAY AGAIN",
                    new Vector2(0f, -20f), new Color(0.42f, 0.12f, 0.12f, 1f), new Color(0.88f, 0.68f, 0.34f, 1f),
                    RestartFromBeginning);
            }

            if (mainMenuSprite != null)
            {
                CreateSpriteButton("MainMenuButton", cardGo.transform, mainMenuSprite,
                    new Vector2(0f, -104f), new Vector2(250f, 75f), ReturnToMainMenu);
            }
            else
            {
                CreateButton("MainMenuButton", cardGo.transform, uiFont, "MAIN MENU",
                    new Vector2(0f, -104f), new Color(0.14f, 0.12f, 0.20f, 1f), new Color(0.62f, 0.52f, 0.32f, 1f),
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

        private static void AddTextOutline(GameObject go)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
