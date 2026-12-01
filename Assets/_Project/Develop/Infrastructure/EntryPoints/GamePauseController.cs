using System;
using _Project.Develop.Data.Settings;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace _Project.Develop.Infrastructure.EntryPoints
{
    public sealed class GamePauseController : IStartable, IDisposable
    {
        private readonly InputController _input;
        private readonly CheckpointService _checkpoints;
        private readonly PauseMenuView _view;
        private readonly IGameSettings _settings;
        private bool _paused;
        private bool _transitioning;
        private float _previousTimeScale;

        public GamePauseController(
            InputController input,
            CheckpointService checkpoints,
            PauseMenuView view,
            IGameSettings settings)
        {
            _input = input;
            _checkpoints = checkpoints;
            _view = view;
            _settings = settings;
        }

        public void Start()
        {
            _view.ResumeRequested += Resume;
            _view.ReturnRequested += ReturnToMenu;
            _input.PauseRequested += TogglePause;
        }

        private void TogglePause()
        {
            if (_transitioning || UnityEngine.Object.FindFirstObjectByType<MainMenu>() != null)
                return;

            if (!_paused)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                _input.SetPaused(true);
                _paused = true;
                _view.ShowPause(playOpenSound: true);
                _view.SetVisible(true);
                return;
            }

            if (_view.IsPauseRootVisible)
                Resume();
            else
                _view.ShowPause();
        }

        private void Resume()
        {
            if (!_paused || _transitioning)
                return;

            _view.PlayPauseCloseSound();
            _input.SetPaused(false);
            Time.timeScale = _previousTimeScale;
            _paused = false;
            _view.SetVisible(false);
        }

        private async void ReturnToMenu()
        {
            if (_transitioning)
                return;

            _transitioning = true;
            try
            {
                await _checkpoints.SaveAsync();
                var loading = SceneManager.LoadSceneAsync("Bootstrap");
                if (loading == null)
                    throw new InvalidOperationException("The Bootstrap scene is not included in Build Settings.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                _transitioning = false;
            }
        }

        public void Dispose()
        {
            _input.PauseRequested -= TogglePause;
            if (_view != null)
            {
                _view.ResumeRequested -= Resume;
                _view.ReturnRequested -= ReturnToMenu;
                _view.SetVisible(false);
            }
            _settings.SaveNow();

            if (_paused)
            {
                _input.SetPaused(false);
                Time.timeScale = _previousTimeScale;
            }
        }
    }
}
