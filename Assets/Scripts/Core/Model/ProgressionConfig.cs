namespace ArrowPuzzle.Core.Model
{
    public enum ProgressionMode
    {
        Development = 0,
        Production = 1
    }

    /// <summary>
    /// Configurable development vs. production progression setting.
    /// Set DefaultMode to Production before final store release.
    /// </summary>
    public static class ProgressionConfig
    {
        public static ProgressionMode DefaultMode { get; set; } = ProgressionMode.Development;
    }
}
