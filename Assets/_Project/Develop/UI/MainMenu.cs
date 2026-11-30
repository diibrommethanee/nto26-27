using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.UI
{
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private Button play;
        [SerializeField] private Button settings;
        [SerializeField] private PauseMenuView pauseMenuView;
        [SerializeField] private Image background;
        [SerializeField] private Shader backdropShader;
        [SerializeField] private Sprite starSprite;
        [SerializeField, Range(0f, 2f)] private float starIntensity = .85f;
        private static readonly int Clock = Shader.PropertyToID("_Clock");
        private static readonly int StarIntensity = Shader.PropertyToID("_StarIntensity");
        private static readonly int StarTex = Shader.PropertyToID("_StarTex");
        private static readonly int StarUV = Shader.PropertyToID("_StarUV");
        private static readonly int StarAspect = Shader.PropertyToID("_StarAspect");
        private Material backdrop;
        private bool opening;
        private Tween backdropFade;

        private void Awake()
        {
            if (play == null || settings == null || pauseMenuView == null || background == null
                || backdropShader == null || starSprite == null)
                throw new System.InvalidOperationException(
                    $"Main menu references are not assigned on {name}.");

            ConfigureButtonAnimations(play);
            ConfigureButtonAnimations(settings);
            DontDestroyOnLoad(gameObject);
            background.gameObject.SetActive(true);
            DontDestroyOnLoad(pauseMenuView.gameObject);
            backdrop = new Material(backdropShader);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(starSprite);
            backdrop.SetTexture(StarTex, starSprite.texture);
            backdrop.SetVector(StarUV, uv);
            backdrop.SetFloat(StarAspect, starSprite.rect.width / starSprite.rect.height);
            background.material = backdrop;
            play.onClick.AddListener(Open);
            settings.onClick.AddListener(OpenSettings);
        }

        private static void ConfigureButtonAnimations(Button button)
        {
            var effects = button.GetComponent<UIEffects>();
            if (effects == null)
                effects = button.gameObject.AddComponent<UIEffects>();

            effects.SetUnscaledTime(true);
            effects.SetEffect(UIEffectType.HoverScale, true);
            effects.SetEffect(UIEffectType.PressScale, true);
        }

        private void Update()
        {
            backdrop.SetFloat(Clock, Time.unscaledTime);
            backdrop.SetFloat(StarIntensity, starIntensity);
        }

        private void Open()
        {
            if (opening) return;
            opening = true;
            background.gameObject.SetActive(false);
            Time.timeScale = 1f;
            Destroy(gameObject);
        }

        private void OpenSettings()
        {
            if (opening)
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
            Destroy(backdrop);
            if (pauseMenuView != null)
                Destroy(pauseMenuView.gameObject);
            if (backdrop != null)
            {
                if (background != null)
                    background.material = null;
                Destroy(backdrop);
            }
        }
    }
}
