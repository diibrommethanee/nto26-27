using System;
using _Project.Develop.UI;
using VContainer.Unity;

using _Project.Develop.Gameplay.Quests;

namespace _Project.Develop.Infrastructure.EntryPoints
{
    public class GameEntryPoint : IStartable, IDisposable
    {
        private readonly RestaurantIntro _intro;
        private readonly CheckpointService _checkpoints;
        private readonly CheckpointIndicator _indicator;

        private readonly Progression _progress;

        public GameEntryPoint(CheckpointService checkpoints, CheckpointIndicator indicator, Progression progress, RestaurantIntro intro = null)
        {
            _progress = progress;
            _intro = intro;
            _checkpoints = checkpoints;
            _indicator = indicator;
        }

        public void Start()
        {
            _checkpoints.SavingChanged += _indicator.SetSaving;
            if (_progress.SkipTutorial)
            {
                _intro?.Skip();
                return;
            }

            if (System.IO.File.Exists(CheckpointService.SavePath))
                _checkpoints.Restore();
            else
                _intro?.Play();
        }

        public void Dispose()
        {
            _checkpoints.SavingChanged -= _indicator.SetSaving;
        }
    }
}
