using System;
using _Project.Develop.UI;
using VContainer.Unity;

namespace _Project.Develop.Infrastructure.EntryPoints
{
    public class GameEntryPoint : IStartable, IDisposable
    {
        private readonly RestaurantIntro _intro;
        private readonly CheckpointService _checkpoints;
        private readonly CheckpointIndicator _indicator;

        public GameEntryPoint(CheckpointService checkpoints, CheckpointIndicator indicator, RestaurantIntro intro)
        {
            _intro = intro;
            _checkpoints = checkpoints;
            _indicator = indicator;
        }

        public void Start()
        {
            _checkpoints.SavingChanged += _indicator.SetSaving;
            if (System.IO.File.Exists(CheckpointService.SavePath))
                _checkpoints.Restore();
            else
                _intro.Play();
        }

        public void Dispose()
        {
            _checkpoints.SavingChanged -= _indicator.SetSaving;
        }
    }
}
