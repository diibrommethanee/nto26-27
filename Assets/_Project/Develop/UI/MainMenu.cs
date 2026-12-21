using _Project.Develop.UI.Timeline;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private Button play;
        [SerializeField] private Button settings;
        [SerializeField] private PauseMenuView pauseMenuView;
        [SerializeField] private Image background;
        [SerializeField] private Image scenery;
        [SerializeField] private RectTransform candle;
        [SerializeField, Range(0f, 1f)] private float candleIntensity = .65f;
        [SerializeField] private Shader backdropShader;
        [SerializeField] private Sprite starSprite;
        [SerializeField, Range(0f, 2f)] private float starIntensity = .85f;
        private static readonly int Clock = Shader.PropertyToID("_Clock");
        private static readonly int StarIntensity = Shader.PropertyToID("_StarIntensity");
        private static readonly int StarTex = Shader.PropertyToID("_StarTex");
        private static readonly int StarUV = Shader.PropertyToID("_StarUV");
        private static readonly int StarAspect = Shader.PropertyToID("_StarAspect");
        private static readonly int CandleLight = Shader.PropertyToID("_CandleLight");
        private static readonly int Scenery = Shader.PropertyToID("_Scenery");
        private Material backdrop;
        private Material sceneryMaterial;
        private CanvasGroup menuCanvas;
        private Canvas canvas;
        private bool opening;
        private Tween backdropFade;
        private Sequence openingSequence;
        private CanvasGroup gameReveal;
        private Texture2D vignetteTexture;
        private Tween revealFade;
        private static MainMenu activeMenu;

        internal static bool CoversGame => activeMenu != null;

        private void Awake()
        {
            if (play == null || settings == null || pauseMenuView == null || background == null
                || scenery == null || candle == null || backdropShader == null || starSprite == null)
                throw new System.InvalidOperationException(
                    $"Main menu references are not assigned on {name}.");

            activeMenu = this;
            DontDestroyOnLoad(gameObject);
            background.gameObject.SetActive(true);
            DontDestroyOnLoad(pauseMenuView.gameObject);
            backdrop = new Material(backdropShader);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(starSprite);
            backdrop.SetTexture(StarTex, starSprite.texture);
            backdrop.SetVector(StarUV, uv);
            backdrop.SetFloat(StarAspect, starSprite.rect.width / starSprite.rect.height);
            background.material = backdrop;
            sceneryMaterial = new Material(backdrop);
            sceneryMaterial.SetFloat(Scenery, 1f);
            scenery.material = sceneryMaterial;
            canvas = GetComponent<Canvas>();
            menuCanvas = GetComponent<CanvasGroup>();
            menuCanvas.alpha = 0f;
            backdropFade = Tween.Alpha(menuCanvas, 1f, .45f, Ease.OutCubic, useUnscaledTime: true);
            play.onClick.AddListener(Open);
            settings.onClick.AddListener(OpenSettings);
        }

        public void QuitGame()
        {
            Application.Quit();
            print("Quit Game");
        }

        private void LateUpdate()
        {
            backdrop.SetFloat(Clock, Time.unscaledTime);
            backdrop.SetFloat(StarIntensity, starIntensity);
            sceneryMaterial.SetFloat(Clock, Time.unscaledTime);

            var rect = candle.rect;
            var wick = candle.TransformPoint(new Vector3(rect.center.x, Mathf.Lerp(rect.yMin, rect.yMax, .87f)));
            var screen = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, wick);
            var light = new Vector4(screen.x / Screen.width, screen.y / Screen.height, candleIntensity, 0f);
            backdrop.SetVector(CandleLight, light);
            sceneryMaterial.SetVector(CandleLight, light);
        }

        private void Open()
        {
            if (opening || pauseMenuView.SettingsOverlayVisible
                || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Game")
                return;

            opening = true;
            menuCanvas.interactable = false;
            backdropFade.Stop();
            CreateGameReveal();
            openingSequence = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(menuCanvas, 0f, .7f, Ease.InOutSine))
                .Group(Tween.Alpha(gameReveal, .45f, .3f, Ease.OutSine))
                .ChainCallback(RevealGame);
        }

        private void RevealGame()
        {
            activeMenu = null;
            Time.timeScale = 1f;
            var header = FindAnyObjectByType<DayHeaderView>();
            if (header == null || !header.TryShowOpeningHeader(FadeOutVignette))
                FadeOutVignette(.45f);
        }

        private void FadeOutVignette(float duration)
        {
            revealFade = Tween.Alpha(gameReveal, 0f, duration, Ease.OutSine, useUnscaledTime: true);
            revealFade.OnComplete(this, menu => Destroy(menu.gameObject));
        }

        private void CreateGameReveal()
        {
            var overlay = new GameObject("Game Reveal", typeof(Canvas), typeof(CanvasGroup));
            DontDestroyOnLoad(overlay);
            var overlayCanvas = overlay.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 30002;
            gameReveal = overlay.GetComponent<CanvasGroup>();
            gameReveal.alpha = 0f;

            const int size = 64;
            vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var offset = new Vector2(x, y) / (size - 1) * 2f - Vector2.one;
                    float edge = Mathf.InverseLerp(.4f, 1.15f, offset.magnitude);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, edge) * 255f);
                    pixels[y * size + x] = new Color32(0, 0, 0, alpha);
                }
            }

            vignetteTexture.SetPixels32(pixels);
            vignetteTexture.Apply(false, true);

            var image = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage))
                .GetComponent<RawImage>();
            var rect = image.rectTransform;
            rect.SetParent(overlay.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image.texture = vignetteTexture;
            image.raycastTarget = false;
        }

        private void OpenSettings()
        {
            if (opening || pauseMenuView.SettingsOverlayVisible)
                return;

            pauseMenuView.gameObject.SetActive(true);
            pauseMenuView.OpenSettingsFromMainMenu();
        }

        private void OnDestroy()
        {
            if (play != null)
                play.onClick.RemoveListener(Open);
            if (settings != null)
                settings.onClick.RemoveListener(OpenSettings);
            backdropFade.Stop();
            if (activeMenu == this)
                activeMenu = null;
            openingSequence.Stop();
            revealFade.Stop();
            if (gameReveal != null)
                Destroy(gameReveal.gameObject);
            Destroy(vignetteTexture);
            Destroy(backdrop);
            Destroy(sceneryMaterial);
            if (pauseMenuView != null)
                Destroy(pauseMenuView.gameObject);
        }
    }
}
