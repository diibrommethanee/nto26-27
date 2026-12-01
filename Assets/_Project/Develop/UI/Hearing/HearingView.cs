using System;
using _Project.Develop.Gameplay.Abilities.Hearing;
using _Project.Develop.Gameplay.Audio;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Gameplay.Tea;
using MessagePipe;
using PrimeTween;
using TMPEffects.Components;
using TMPro;
using UnityEngine;
using VContainer;

namespace _Project.Develop.UI.Hearing
{
    public class HearingView : MonoBehaviour
    {
        private const float EnterSeconds = 0.30f;
        private const float ExitSeconds = 0.24f;
        private const float TranscriptReadSeconds = 1.2f;
        private const float FadeSeconds = 0.75f;

        [SerializeField] private GameObject panel;
        [SerializeField] private Sprite hearingIcon;
        [SerializeField] private HearingSource[] sources;
        [SerializeField] private PlayerAbility player;
        [SerializeField] private HearingWave wave;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Vector2 offsetAbovePlayer = new(0f, 3.65f);

        [SerializeField] private AudioClip tuningSound;
        [SerializeField] private AudioClip decodedSound;

        private IAudioService _audio;
        private float _nextTuningSoundAt;
        private IDisposable _subscription;
        private EvidenceService _evidence;
        private InputController _input;
        private NextDayBuffService _buffService;
        private TMPWriter _writer;
        private Canvas _canvas;
        private static readonly int HearingWeight = Shader.PropertyToID("_CarriageHearingWeight");
        private bool _hearingActive;
        private float _profileBlend;
        private float _waveBlend;

        private void LateUpdate()
        {
            _profileBlend = AdvanceBlend(_profileBlend, _hearingActive);
            Shader.SetGlobalFloat(HearingWeight, Mathf.SmoothStep(0f, 1f, _profileBlend));

            float target = _hearingActive && _canvas.enabled ? SignalStrength() : 0f;
            if (_stage == ListeningStage.ReadingTranscript)
                target = Mathf.Min(target, _visibility.alpha);

            _waveBlend = Mathf.MoveTowards(_waveBlend, target, Time.unscaledDeltaTime / 0.45f);
            wave.Draw(Mathf.SmoothStep(0f, 1f, _waveBlend));
        }

        private float SignalStrength()
        {
            if (_source != null && _stage != ListeningStage.Tuning) return 1f;

            float strongest = 0f;
            foreach (var source in sources)
            {
                if (!source.CanHear(0f, _buffService, _evidence)) continue;
                float radius = _buffService.AbilityRadius(source.radius);
                float distance = Vector2.Distance(player.transform.position, source.transform.position);
                float proximity = Mathf.InverseLerp(radius * 2.3f, radius * 0.75f, distance);
                strongest = Mathf.Max(strongest, proximity);
            }
            return strongest;
        }

        private static float AdvanceBlend(float current, bool showing)
        {
            float duration = showing ? EnterSeconds : ExitSeconds;
            return Mathf.MoveTowards(current, showing ? 1f : 0f, Time.unscaledDeltaTime / duration);
        }
        private void OnDisable()
        {
            if (_canvas == null) return;
            _profileBlend = _waveBlend = 0f;
            Shader.SetGlobalFloat(HearingWeight, 0f);
            wave.Draw(0f);
        }
        private CanvasGroup _visibility;
        private Tween _visibilityTween;
        private bool _changingSignal;
        private float _statusAlpha;
        private HearingSource _source;
        private Vector3? _lastNoSignalOrigin;
        private Vector3 _lastNoSignalPosition;
        private enum ListeningStage { Tuning, WritingTranscript, ReadingTranscript }

        private HearingTuning _tuning;
        private ListeningStage _stage;
        private float _readingElapsed;

        [Inject]
        private void Construct(IBufferedSubscriber<HearingChanged> hearing, EvidenceService evidence,
            InputController input, NextDayBuffService buffService, IAudioService audio)
        {
            _audio = audio;
            _evidence = evidence;
            _input = input;
            _buffService = buffService;
            _writer = status.GetComponent<TMPWriter>();
            _writer.OnFinishWriter.AddListener(OnTranscriptFinished);
            _canvas = GetComponent<Canvas>();
            if (!panel.TryGetComponent(out _visibility))
                _visibility = panel.AddComponent<CanvasGroup>();
            _visibility.alpha = 0f;
            _statusAlpha = status.alpha;
            wave.CreateWindowSurfaces();
            _subscription = hearing.Subscribe(OnHearingChanged);
        }

        private void OnHearingChanged(HearingChanged message)
        {
            _hearingActive = message.IsActive;

            if (!message.IsActive)
            {
                _visibilityTween.Stop();
                _changingSignal = false;
                _source = null;
                _tuning = null;
                FadeOut();
                return;
            }

            var playerPosition = player.transform.position;
            ShowSignal(FindNearestSource(playerPosition), playerPosition);
        }

        private void ShowSignal(HearingSource source, Vector3 playerPosition)
        {
            _visibilityTween.Stop();
            _changingSignal = false;
            if (_writer.isActiveAndEnabled) _writer.StopWriter();
            _writer.enabled = false;
            _source = source;
            _tuning = null;
            _stage = ListeningStage.Tuning;

            bool repeatNoSignal = false;
            transform.position = _source != null
                ? _source.transform.position
                : GetNoSignalPosition(playerPosition, out repeatNoSignal);

            _canvas.enabled = !_input.IsZoomMode;
            status.text = string.Empty;
            status.alpha = _statusAlpha;
            panel.SetActive(true);
            if (_source == null)
            {
                ShowNoSignal(repeatNoSignal);
                return;
            }

            FadeIn();
            wave.ResetSignal();
            wave.FacePlayer(playerPosition - _source.transform.position);
            _tuning = new HearingTuning(_source);
            RefreshTuningHint();
        }

        private void ShowNoSignal(bool repeated)
        {
            const string messageText = "Поблизости ничего не слышно";
            if (repeated)
                status.text = messageText;
            else
                StartWriting(messageText);

            FadeIn();
        }

        private HearingSource FindNearestSource(Vector3 playerPosition)
        {
            HearingSource nearestSource = null;
            float nearest = float.PositiveInfinity;
            foreach (var source in sources)
            {
                float distance = Vector2.Distance(playerPosition, source.transform.position);
                if (distance >= nearest || !source.CanHear(distance, _buffService, _evidence)) continue;
                nearestSource = source;
                nearest = distance;
            }

            return nearestSource;
        }

        private void FadeOut()
        {
            if (!panel.activeSelf || _visibility.alpha <= 0f)
            {
                HidePanel();
                return;
            }

            if (_writer.isActiveAndEnabled) _writer.StopWriter();
            _visibilityTween = Tween.Alpha(_visibility, 0f, ExitSeconds, Ease.InOutSine, useUnscaledTime: true);
            _visibilityTween.OnComplete(this, view => view.HidePanel());
        }

        private void FadeIn()
        {
            _visibilityTween = Tween.Alpha(_visibility, 1f, EnterSeconds,
                Ease.InOutSine, useUnscaledTime: true);
        }

        private Vector3 GetNoSignalPosition(Vector3 playerPosition, out bool repeat)
        {
            repeat = _lastNoSignalOrigin is Vector3 origin
                && ((Vector2)(playerPosition - origin)).sqrMagnitude < 0.0025f;
            if (repeat)
                return _lastNoSignalPosition;

            _lastNoSignalOrigin = playerPosition;
            _lastNoSignalPosition = playerPosition + (Vector3)offsetAbovePlayer
                + new Vector3(UnityEngine.Random.Range(-0.9f, 0.9f), UnityEngine.Random.Range(0f, 0.35f), 0f);
            return _lastNoSignalPosition;
        }

        private void RefreshTuningHint()
        {
            float difference = _tuning.FrequencyDifference;
            float distance = Mathf.Abs(difference);
            wave.Tune(distance, _source.tolerance);
            if (_tuning.IsInTune) return;

            status.alpha = _statusAlpha;
            wave.SetProgress(0f);
            status.text = difference > 0 ? "Крути колёсико вверх" : "Крути колёсико вниз";
        }

        private void Update()
        {
            if (player.ActiveSkill != SkillType.Hearing) return;

            bool zooming = _input.IsZoomMode;
            _canvas.enabled = !zooming;
            if (zooming) return;

            var playerPosition = player.transform.position;
            if (_stage == ListeningStage.Tuning)
            {
                var nearest = FindNearestSource(playerPosition);
                if (_changingSignal) return;
                if (_source != nearest)
                {
                    _changingSignal = true;
                    _visibilityTween.Stop();
                    _visibilityTween = Tween.Alpha(_visibility, 0f, ExitSeconds,
                        Ease.InOutSine, useUnscaledTime: true);
                    _visibilityTween.OnComplete(this, view =>
                    {
                        var position = view.player.transform.position;
                        view.ShowSignal(view.FindNearestSource(position), position);
                    });
                    return;
                }
            }

            if (_source == null) return;

            Vector2 directionToPlayer = playerPosition - _source.transform.position;
            wave.FacePlayer(directionToPlayer);
            if (_stage == ListeningStage.ReadingTranscript)
                UpdateTranscriptFade();
            else if (_stage == ListeningStage.Tuning)
                UpdateTuning();
        }

        private void UpdateTuning()
        {
            float scroll = _input.Actions.UI.ScrollWheel.ReadValue<Vector2>().y;
            if (!_input.IsAbilityPanHeld && scroll != 0f)
            {
                _tuning.Adjust(scroll);
                if (Time.unscaledTime >= _nextTuningSoundAt)
                {
                    _audio.PlaySFX(tuningSound);
                    _nextTuningSoundAt = Time.unscaledTime + 0.12f;
                }
                RefreshTuningHint();
            }

            if (!_tuning.IsInTune) return;

            float progress = _tuning.AdvanceHold(Time.unscaledDeltaTime);
            wave.SetProgress(progress);
            status.alpha = _statusAlpha * (1f - Mathf.SmoothStep(0f, 1f, progress));
            if (!_tuning.IsDecoded) return;

            _stage = ListeningStage.WritingTranscript;
            _audio.PlaySFX(decodedSound);
            wave.Flash();
            wave.SetProgress(1f);
            StartWriting(_source.transcript);
        }

        private void StartWriting(string text)
        {
            _writer.enabled = true;
            _writer.SetText(text);
            status.alpha = _statusAlpha;
            _writer.StartWriter();
        }

        private void OnTranscriptFinished(TMPWriter writer)
        {
            if (_stage != ListeningStage.WritingTranscript || _source == null) return;

            _stage = ListeningStage.ReadingTranscript;
            _readingElapsed = 0f;
            _evidence.Collect(_source.clue, _source.transform.position, sourceSprite: hearingIcon);
        }

        private void UpdateTranscriptFade()
        {
            _readingElapsed += Time.unscaledDeltaTime;
            if (_readingElapsed < TranscriptReadSeconds) return;

            float fade = (_readingElapsed - TranscriptReadSeconds) / FadeSeconds;
            _visibility.alpha = 1f - Mathf.SmoothStep(0f, 1f, fade);
            if (fade >= 1f)
                ShowSignal(FindNearestSource(player.transform.position), player.transform.position);
        }

        private void HidePanel()
        {
            _visibility.alpha = 0f;
            panel.SetActive(false);
            _writer.enabled = false;
        }

        private void OnDestroy()
        {
            _visibilityTween.Stop();
            _writer?.OnFinishWriter.RemoveListener(OnTranscriptFinished);
            _subscription?.Dispose();
        }
    }
}
