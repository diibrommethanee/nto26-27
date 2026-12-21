using _Project.Develop.Data.Player;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.Player.Abilities;
using _Project.Develop.Gameplay.Timeline;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityCamera = UnityEngine.Camera;

namespace _Project.Develop.Gameplay.Player
{
    internal class PlayerLasso : IDisposable
    {
        private readonly PlayerStats _settings;
        private readonly DayService _dayService;
        private readonly InputController _input;
        private readonly EvidenceService _evidence;
        private readonly UnityCamera _camera;
        private readonly PlayerAbility _ability;
        private readonly PlayerController _player;
        private readonly CancellationToken _destroyToken;
        private readonly LassoContour _contour = new();
        private readonly LassoStrokeRenderer _renderer;
        private Vector2 _startPosition;
        private float _ropeLength;
        private bool _held;
        private bool _drawing;

        public PlayerLasso(InputController input, EvidenceService evidence, UnityCamera camera,
            PlayerAbility ability, PlayerController player, GameObject owner, PlayerStats settings, DayService dayService)
        {
            _settings = settings;
            _dayService = dayService;
            _input = input;
            _evidence = evidence;
            _camera = camera;
            _ability = ability;
            _player = player;
            _destroyToken = owner.GetCancellationTokenOnDestroy();

            _renderer = new LassoStrokeRenderer(owner, settings, _destroyToken);
        }

        public void Tick()
        {
            if (Mouse.current == null) return;
            var button = Mouse.current.leftButton;
            var position = Mouse.current.position.ReadValue();
            if (button.wasPressedThisFrame) BeginPressAsync(position).Forget();
            if (_held && (button.isPressed || button.wasReleasedThisFrame))
                ExtendStroke(position, button.wasReleasedThisFrame);

            if (button.wasReleasedThisFrame) FinishPressAsync().Forget();
        }

        private void ExtendStroke(Vector2 position, bool released)
        {
            if (!CanDrawAt(position))
            {
                Cancel();
                return;
            }

            var point = ToWorld(position);

            _drawing |= Vector2.Distance(_startPosition, position) >= _settings.startMovePixels;
            var previous = _contour.Points[^1];
            var segmentLength = Vector2.Distance(previous, point);
            if (segmentLength <= (released ? 0f : _settings.pointSpacing)) return;

            var remainingLength = _settings.maxRopeLength - _ropeLength;
            if (segmentLength > remainingLength)
            {
                if (remainingLength > 0f)
                    _contour.Add(Vector2.Lerp(previous, point, remainingLength / segmentLength));

                FadeAndCancel();
                return;
            }

            _ropeLength += segmentLength;
            _contour.Add(point);
            if (_drawing) _renderer.Draw(_contour.Points);
        }

        private async UniTask BeginPressAsync(Vector2 position)
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, _destroyToken);

            if (_input.IsPointerOverUI)
                return;

            var point = ToWorld(position);
            if (!CanDrawAt(position))
                return;

            _held = true;
            _drawing = false;
            _startPosition = position;
            _ropeLength = 0f;
            _contour.Begin(point);
        }

        private async UniTask FinishPressAsync()
        {
            await UniTask.Yield(PlayerLoopTiming.LastUpdate, _destroyToken);

            if (!_held)
                return;

            if (_drawing && !_input.CutsceneActive && !_input.IsZoomMode)
                CollectEnclosedClue();

            Cancel();
        }

        public void Cancel()
        {
            _held = false;
            _drawing = false;
            _contour.Clear();
            _renderer.Hide();
        }

        private void CollectEnclosedClue()
        {
            if (_contour.Points.Count < 3) return;

            float tolerance = _settings.edgeTolerance;
            bool allowPadding = _contour.ExceedsArea(tolerance * tolerance * .5f, _settings.areaSampleSpacing);
            var padding = Vector2.one * tolerance;
            foreach (var hit in Physics2D.OverlapAreaAll(_contour.Min - padding, _contour.Max + padding))
            {
                if (!hit || !_input.Progress.Accessible(_ability.transform.position.x, hit.bounds.center.x)) continue;
                var clue = hit.GetComponentInParent<WorldClue>();
                if (clue == null || clue.IsPickup || !clue.CanCollect(_ability.ActiveSkill))
                    continue;

                var position = (Vector2)hit.bounds.center;
                if (!_contour.Contains(position, allowPadding ? tolerance : 0f))
                    continue;

                if (clue.Collect(_evidence, _dayService) && clue.AutoDialogueNpc != null)
                    _player.ApproachNpc(clue.AutoDialogueNpc);
                return;
            }
        }

        private bool CanDrawAt(Vector2 screenPosition)
        {
            return !_input.CutsceneActive && !_input.IsZoomMode &&
                   _camera.pixelRect.Contains(screenPosition);
        }

        private void FadeAndCancel()
        {
            if (_drawing && _contour.Points.Count >= 2)
                _renderer.FadeAsync(_contour.Points).Forget();

            Cancel();
        }

        private Vector2 ToWorld(Vector2 position)
        {
            return _camera.ScreenToWorldPoint(new Vector3(position.x, position.y, -_camera.transform.position.z));
        }

        public void Dispose()
        {
            Cancel();
            _renderer.Dispose();
        }
    }
}
