using _Project.Develop.Gameplay.Timeline;
using _Project.Develop.UI.Tea;
using _Project.Develop.Data.Tea;
using System;
using System.Collections.Generic;
using _Project.Develop.Data.Npc;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Audio;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Tea;
using MessagePipe;
using System.Linq;
using System.Text;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Quests;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using _Project.Develop.Gameplay.Camera;
using UnityEngine.UI;
using VContainer;

using _Project.Develop.Data.Questing.Rewards;
using _Project.Develop.Data.Questing.Quests;

namespace _Project.Develop.UI.Timeline
{
    [RequireComponent(typeof(PlayableDirector))]
    public class DayEndingCutscene : MonoBehaviour
    {
        [Header("Day ending")]
        [SerializeField] private GameObject teaStage;
        [SerializeField] private GameObject notebookGroup;
        [SerializeField] private GameObject teaCeremonyGroup;
        [SerializeField] private TeaBrewingView teaMiniGame;
        [SerializeField] private Canvas hud;
        [SerializeField] private TMP_Text notebookSummary;
        [SerializeField] private Button newDayButton;

        [SerializeField] private CameraController trainCamera;
        [SerializeField] private Transform teaWindow;
        [SerializeField, Min(0.1f)] private float teaWindowZoom = 1.65f;

        [Header("NPC tea (optional separate canvas)")]
        [SerializeField] private GameObject npcTeaStage;
        [SerializeField] private GameObject npcTeaCeremonyGroup;
        [SerializeField] private NpcTeaBrewingView npcTeaMiniGame;

        [SerializeField] private AudioClip reportActionSound;

        private InputController _input;
        private IAudioService _audio;
        private DialogueRunner _dialogueRunner;
        private NextDayTransition _nextDay;
        private NpcTeaService _npcTea;
        private NextDayBuffService _buffService;
        private IPublisher<DayEndingCutsceneFinished> _finished;
        private IPublisher<QuestEventType> _questActions;
        private IDisposable _subscription;
        private PlayableDirector _director;
        private DayService _day;
        private EvidenceService _evidence;
        private QuestService _quests;
        private CanvasGroup _summaryFade;
        private CanvasGroup _notebookFade;
        private CanvasGroup _teaFade;
        private CanvasGroup _actionFade;
        private RectTransform _actionRect;
        private Vector2 _actionPosition;
        private Tween _summaryTween;
        private Sequence _transition;
        private Image _windowCurtain;

        private const float FadeIn = .65f;
        private const float FadeOut = .45f;

        private enum EndingStage
        {
            Idle,
            PlayingTimeline,
            WaitingForTea,
            BrewingTea,
            Finished
        }

        private EndingStage _stage;
        private bool _hudWasEnabled;
        private bool _teaForNpc;

        private void Awake()
        {
            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.Stop();

            newDayButton.gameObject.SetActive(false);
            newDayButton.onClick.AddListener(OnNewDayButtonClicked);
            _summaryFade = GetFadeGroup(notebookSummary.gameObject);
            _notebookFade = GetFadeGroup(notebookGroup);
            _teaFade = GetFadeGroup(teaCeremonyGroup);
            _actionFade = GetFadeGroup(newDayButton.gameObject);
            _actionRect = (RectTransform)newDayButton.transform;
            _actionPosition = _actionRect.anchoredPosition;

            var curtain = new GameObject("Tea window fade", typeof(RectTransform), typeof(Image));
            var curtainRect = (RectTransform)curtain.transform;
            curtainRect.SetParent(teaStage.transform, false);
            curtainRect.anchorMin = Vector2.zero;
            curtainRect.anchorMax = Vector2.one;
            curtainRect.offsetMin = Vector2.zero;
            curtainRect.offsetMax = Vector2.zero;
            _windowCurtain = curtain.GetComponent<Image>();
            _windowCurtain.color = Color.black;
            curtain.SetActive(false);

            if (teaMiniGame != null)
                teaMiniGame.Completed += OnTeaCompleted;

            if (npcTeaMiniGame != null)
            {
                npcTeaMiniGame.NpcCompleted += OnNpcTeaCompleted;
            }
        }

        [Inject]
        private void Construct(IBufferedSubscriber<DayPhaseChanged> phases, InputController input, DialogueRunner dialogueRunner,
            IPublisher<DayEndingCutsceneFinished> finished, NextDayBuffService buffService,
            NpcTeaService npcTea, NextDayTransition nextDay, IPublisher<QuestEventType> questActions,
            DayService day, EvidenceService evidence, QuestService quests, IAudioService audio)
        {
            _day = day;
            _evidence = evidence;
            _quests = quests;
            _audio = audio;
            teaMiniGame?.SetAudioService(audio);
            npcTeaMiniGame?.SetAudioService(audio);
            _nextDay = nextDay;
            _npcTea = npcTea;
            _input = input;
            _dialogueRunner = dialogueRunner;
            _finished = finished;
            _questActions = questActions;
            _buffService = buffService;
            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.stopped += OnStopped;
            ResetToIdleState();
            _subscription = phases.Subscribe(OnPhaseChanged);
        }

        private void OnPhaseChanged(DayPhaseChanged message)
        {
            if (message.Phase != DayPhase.Ending)
            {
                if (_stage != EndingStage.Idle)
                    ResetToIdleState();
                return;
            }

            if (_stage != EndingStage.Idle)
                return;

            _stage = EndingStage.PlayingTimeline;
            _hudWasEnabled = hud.enabled;
            hud.enabled = false;
            _input.SetCutsceneActive(true);

            if (teaStage != null) teaStage.SetActive(true);
            _notebookFade.alpha = 0f;
            _summaryFade.alpha = 0f;
            PopulateNotebook();
            notebookSummary.gameObject.SetActive(true);
            SetNotebookGroupActive(true);
            _summaryTween = Tween.Alpha(_summaryFade, 1f, .65f, Ease.OutCubic,
                startDelay: .25f, useUnscaledTime: true);
            SetTeaCeremonyGroupActive(false);
            if (teaMiniGame != null) teaMiniGame.HideImmediate();

            _director.time = 0;
            _director.Play();
        }

        private void ResetToIdleState()
        {
            _stage = EndingStage.Idle;
            _transition.Stop();
            _summaryTween.Stop();
            if (_director != null && _director.state == PlayState.Playing)
                _director.Stop();

            _teaForNpc = false;
            if (_windowCurtain != null) _windowCurtain.gameObject.SetActive(false);
            trainCamera.ReleaseTeaWindow();

            if (_input != null)
                _input.SetCutsceneActive(false);

            if (teaStage != null) teaStage.SetActive(false);
            SetNotebookGroupActive(false);
            SetTeaCeremonyGroupActive(false);
            if (teaMiniGame != null) teaMiniGame.HideImmediate();

            HideNpcTeaCanvas();

            if (newDayButton != null) newDayButton.gameObject.SetActive(false);

            if (hud != null && _hudWasEnabled)
                hud.enabled = _hudWasEnabled;
        }

        public bool CanServeTea(NpcData npc)
        {
            return _input.Progress.IsOpen(UnlockTarget.Tea) && npcTeaMiniGame != null && _stage == EndingStage.Idle && !_teaForNpc && _npcTea.CanServe(npc);
        }

        public void BeginNpcTea(NpcData npc)
        {
            if (!CanServeTea(npc))
                return;

            _teaForNpc = true;
            _hudWasEnabled = hud != null && hud.enabled;
            if (_dialogueRunner != null && _dialogueRunner.IsRunning)
                _dialogueRunner.Stop();

            _input.SetCutsceneActive(true);
            if (hud != null)
                hud.enabled = false;

            GetNpcTeaStage()?.SetActive(true);
            SetNpcTeaCeremonyGroupActive(true);
            npcTeaMiniGame.BeginForNpc(npc);
            var fade = GetFadeGroup(GetNpcTeaCeremonyGroup());
            fade.alpha = 0f;
            fade.interactable = false;
            _transition = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(fade, 1f, FadeIn, Ease.InOutSine))
                .OnComplete(() => fade.interactable = true);
        }

        private void OnStopped(PlayableDirector director)
        {
            if (_stage != EndingStage.PlayingTimeline)
                return;

            notebookSummary.gameObject.SetActive(true);
            _notebookFade.alpha = 1f;
            notebookSummary.ForceMeshUpdate();
            if (_input.Progress.IsOpen(UnlockTarget.Tea) && teaMiniGame != null)
                _stage = EndingStage.WaitingForTea;
            else
            {
                _stage = EndingStage.Finished;
                _finished.Publish(new DayEndingCutsceneFinished());
            }

            ShowDayAction(NotebookActionLabel());
        }

        private void OnTeaCompleted(IReadOnlyList<TeaIngredientType> ingredients)
        {
            if (_stage != EndingStage.BrewingTea)
                return;

            _stage = EndingStage.Finished;
            _buffService.SetPendingIngredients(ingredients);
            _questActions.Publish(QuestEventType.TeaDrunk);
            _finished.Publish(new DayEndingCutsceneFinished());
            ShowDayAction("Следующий день");
        }

        private void OnNpcTeaCompleted(NpcData npc, IReadOnlyList<TeaIngredientType> ingredients)
        {
            if (!_teaForNpc)
                return;

            bool served = _npcTea.TryServe(npc, ingredients);

            var fade = GetFadeGroup(GetNpcTeaCeremonyGroup());
            fade.interactable = false;
            _transition = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(fade, 0f, FadeOut, Ease.InOutSine))
                .OnComplete(() =>
                {
                    _teaForNpc = false;
                    hud.enabled = _hudWasEnabled;
                    _input.SetCutsceneActive(false);
                    HideNpcTeaCanvas();
                    if (served) _questActions.Publish(QuestEventType.TeaServed);
                });
        }

        private GameObject GetNpcTeaStage() => npcTeaStage != null ? npcTeaStage : teaStage;
        private GameObject GetNpcTeaCeremonyGroup() => npcTeaCeremonyGroup != null ? npcTeaCeremonyGroup : teaCeremonyGroup;

        private void SetNpcTeaCeremonyGroupActive(bool active)
        {
            var group = GetNpcTeaCeremonyGroup();
            if (group != null)
                group.SetActive(active);
        }

        private void HideNpcTeaCanvas()
        {
            npcTeaMiniGame?.HideImmediate();
            SetNpcTeaCeremonyGroupActive(false);
            GetNpcTeaStage()?.SetActive(false);
        }

        private void PopulateNotebook()
        {
            var text = new StringBuilder($"<size=70%><color=#765744>ДЕНЬ {_day.DayNumber}</color></size>\n");
            text.Append("<size=145%><b>Итоги дня</b></size>\n\n");
            AppendSection(text, "Завершённые дела", _quests.CompletedToday.Select(quest => quest.Data.questName),
                "Сегодня дел не завершено.");
            text.AppendLine();
            AppendSection(text, "Новые улики", _evidence.CollectedToday.Select(clue => clue.title),
                "Сегодня новых улик нет.");

            notebookSummary.fontStyle &= ~FontStyles.Italic;
            notebookSummary.alignment = TextAlignmentOptions.TopLeft;
            notebookSummary.color = new Color32(58, 41, 32, 255);
            notebookSummary.overflowMode = TextOverflowModes.Page;
            notebookSummary.pageToDisplay = 1;
            notebookSummary.text = text.ToString();
        }

        private static void AppendSection(StringBuilder report, string heading, IEnumerable<string> titles, string empty)
        {
            var entries = titles.ToArray();
            report.AppendLine($"<b><color=#765744>{heading} · {entries.Length}</color></b>");
            if (entries.Length == 0)
                report.AppendLine(empty);

            foreach (var title in entries)
                report.AppendLine($"— <noparse>{title}</noparse>");
        }

        private static CanvasGroup GetFadeGroup(GameObject target) =>
            target.TryGetComponent<CanvasGroup>(out var group) ? group : target.AddComponent<CanvasGroup>();

        private bool HasMorePages => notebookSummary.pageToDisplay < notebookSummary.textInfo.pageCount;

        private string NotebookActionLabel() => HasMorePages ? "Дальше" :
            _stage == EndingStage.WaitingForTea ? "К чаепитию" : "Следующий день";

        private void ShowDayAction(string label)
        {
            newDayButton.interactable = false;
            const float actionFadeIn = .22f;
            _actionFade.alpha = 0f;
            _actionRect.anchoredPosition = _actionPosition - Vector2.up * 18f;
            SetButtonLabel(newDayButton, label);
            newDayButton.gameObject.SetActive(true);

            _transition = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(_actionFade, 1f, actionFadeIn, Ease.OutCubic))
                .Group(Tween.UIAnchoredPosition(_actionRect, _actionPosition, actionFadeIn, Ease.OutCubic))
                .OnComplete(() => newDayButton.interactable = true);
        }

        private void OnNewDayButtonClicked()
        {
            if (!newDayButton.interactable)
                return;

            newDayButton.interactable = false;
            _audio.PlaySFX(reportActionSound);

            if (notebookGroup.activeSelf && HasMorePages)
            {
                FadeDayAction(_summaryFade, ShowNextPage);
                return;
            }

            if (_stage == EndingStage.WaitingForTea)
            {
                FadeToTeaWindow();
                return;
            }

            FadeDayAction(notebookGroup.activeSelf ? _notebookFade : _teaFade, StartNewDay);
        }

        private void FadeDayAction(CanvasGroup content, Action onComplete)
        {
            _transition = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(_actionFade, 0f, FadeOut, Ease.InCubic))
                .Group(Tween.Alpha(content, 0f, FadeOut, Ease.InCubic))
                .OnComplete(() =>
                {
                    newDayButton.gameObject.SetActive(false);
                    onComplete();
                });
        }

        private void ShowNextPage()
        {
            notebookSummary.pageToDisplay++;
            _summaryTween = Tween.Alpha(_summaryFade, 1f, FadeIn, Ease.OutCubic, useUnscaledTime: true);
            ShowDayAction(NotebookActionLabel());
        }

        private void FadeToTeaWindow()
        {
            _windowCurtain.color = new Color(0f, 0f, 0f, 0f);
            _windowCurtain.transform.SetAsLastSibling();
            _windowCurtain.gameObject.SetActive(true);
            _transition = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(_windowCurtain, 1f, FadeOut, Ease.InOutSine))
                .ChainCallback(() =>
                {
                    newDayButton.gameObject.SetActive(false);
                    SetNotebookGroupActive(false);
                    trainCamera.FrameTeaWindow(teaWindow, teaWindowZoom);
                })
                .ChainDelay(1.2f)
                .Chain(Tween.Alpha(_windowCurtain, 0f, FadeIn, Ease.InOutSine))
                .OnComplete(() =>
                {
                    _windowCurtain.gameObject.SetActive(false);
                    BeginEveningTea();
                });
        }

        private void BeginEveningTea()
        {
            _stage = EndingStage.BrewingTea;
            SetNotebookGroupActive(false);
            _teaFade.alpha = 0f;
            _teaFade.interactable = false;
            SetTeaCeremonyGroupActive(true);
            teaMiniGame.Begin();
            _transition = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(_teaFade, 1f, FadeIn, Ease.InOutSine))
                .OnComplete(() => _teaFade.interactable = true);
        }

        private void SetNotebookGroupActive(bool active)
        {
            if (notebookGroup != null)
                notebookGroup.SetActive(active);
        }

        private void SetTeaCeremonyGroupActive(bool active)
        {
            if (teaCeremonyGroup != null)
                teaCeremonyGroup.SetActive(active);
        }

        private static void SetButtonLabel(Button button, string text)
        {
            var tmp = button.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = text;
                return;
            }

            var uiText = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
            if (uiText != null)
                uiText.text = text;
        }

        private async void StartNewDay()
        {
            try
            {
                await _nextDay.StartAsync();
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
            }
        }

        private void OnDestroy()
        {
            _subscription?.Dispose();
            if (teaMiniGame != null)
                teaMiniGame.Completed -= OnTeaCompleted;

            if (npcTeaMiniGame != null)
                npcTeaMiniGame.NpcCompleted -= OnNpcTeaCompleted;

            _transition.Stop();
            _summaryTween.Stop();
            if (newDayButton != null) newDayButton.onClick.RemoveListener(OnNewDayButtonClicked);
            if (_director != null) _director.stopped -= OnStopped;
        }
    }
}
