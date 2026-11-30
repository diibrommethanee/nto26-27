namespace _Project.Develop.Data.Settings
{
    public readonly struct DisplayResolution
    {
        public int Width { get; }
        public int Height { get; }
        public string Label => $"{Width} x {Height}";

        public DisplayResolution(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }
}
