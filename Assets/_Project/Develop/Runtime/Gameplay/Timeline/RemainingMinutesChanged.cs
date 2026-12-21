namespace _Project.Develop.Gameplay.Timeline
{
    public readonly struct RemainingMinutesChanged
    {
        public int RemainingMinutes { get; }

        public RemainingMinutesChanged(int remainingMinutes)
        {
            RemainingMinutes = remainingMinutes;
        }
    }
}
