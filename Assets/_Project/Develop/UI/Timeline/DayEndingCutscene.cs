using _Project.Develop.Gameplay.Timeline;
using _Project.Develop.UI.Tea;
using _Project.Develop.Data.Tea;
using System;
using System.Collections.Generic;
using _Project.Develop.Data.Npc;
using _Project.Develop.Gameplay.Dialogue;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Tea;
using MessagePipe;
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


        private InputController _input;
        private NextDayTransition _nextDay;
        private NpcTeaSession _guestTea;
        private NextDayBuffService _buffService;
        private IPublisher<DayEndingCutsceneFinished> _finished;
        private IPublisher<QuestEventType> _questActions;
        private IDisposable _subscription;
        private PlayableDirector _director;
        private DayReport _report;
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

        private void InitializeView()
        {
            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.Stop();
            _director.stopped += OnStopped;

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
        }

        [Inject]
        private void Construct(IBufferedSubscriber<DayPhaseChanged> phases, InputController input, DialogueRunner dialogueRunner,
            IPublisher<DayEndingCutsceneFinished> finished, NextDayBuffService buffService,
            NpcTeaService npcTea, NextDayTransition nextDay, IPublisher<QuestEventType> questActions,
            DayService day, EvidenceService evidence, QuestService quests)
        {
            _report = new DayReport(day, quests, evidence);
            _nextDay = nextDay;
            _input = input;
            if (npcTeaMiniGame != null)
            {
                var stage = npcTeaStage != null ? npcTeaStage : teaStage;
                var group = npcTeaCeremonyGroup != null ? npcTeaCeremonyGroup : teaCeremonyGroup;
                _guestTea = new NpcTeaSession(npcTeaMiniGame, stage, GetFadeGroup(group), hud,
                    input, dialogueRunner, npcTea, questActions);
            }
            _finished = finished;
            _questActions = questActions;
            _buffService = buffService;
            InitializeView();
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

            if (_guestTea?.Active == true) _guestTea.Hide();
            _stage = EndingStage.PlayingTimeline;
            _hudWasEnabled = hud.enabled;
            hud.enabled = false;
            _input.SetCutsceneActive(true);

            teaStage.SetActive(true);
            _notebookFade.alpha = 0f;
            _summaryFade.alpha = 0f;
            _report.Populate(notebookSummary);
            notebookSummary.gameObject.SetActive(true);
            notebookGroup.SetActive(true);
            _summaryTween = Tween.Alpha(_summaryFade, 1f, .65f, Ease.OutCubic,
                startDelay: .25f, useUnscaledTime: true);
            teaCeremonyGroup.SetActive(false);
            if (teaMiniGame != null) teaMiniGame.HideImmediate();

            _director.time = 0;
            _director.Play();
        }

        private void ResetToIdleState()
        {
            _stage = EndingStage.Idle;
            _transition.Stop();
            _summaryTween.Stop();
            if (_director.state == PlayState.Playing)
                _director.Stop();

            _windowCurtain.gameObject.SetActive(false);
            trainCamera.ReleaseTeaWindow();

            _input.SetCutsceneActive(false);

            teaStage.SetActive(false);
            notebookGroup.SetActive(false);
            teaCeremonyGroup.SetActive(false);
            if (teaMiniGame != null) teaMiniGame.HideImmediate();

            _guestTea?.Hide();

            newDayButton.gameObject.SetActive(false);

            if (_hudWasEnabled) hud.enabled = true;
        }

        public bool CanServeTea(NpcData npc) =>
            _stage == EndingStage.Idle && _guestTea != null && _guestTea.CanServe(npc);

        public void BeginNpcTea(NpcData npc)
        {
            if (CanServeTea(npc)) _guestTea.Begin(npc);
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
            ButtonLabel.Set(newDayButton, label);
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
                    notebookGroup.SetActive(false);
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
            _teaFade.alpha = 0f;
            _teaFade.interactable = false;
            teaCeremonyGroup.SetActive(true);
            teaMiniGame.Begin();
            _transition = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Alpha(_teaFade, 1f, FadeIn, Ease.InOutSine))
                .OnComplete(() => _teaFade.interactable = true);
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

            _guestTea?.Dispose();

            _transition.Stop();
            _summaryTween.Stop();
            if (newDayButton != null) newDayButton.onClick.RemoveListener(OnNewDayButtonClicked);
            if (_director != null) _director.stopped -= OnStopped;
        }
    }
}
