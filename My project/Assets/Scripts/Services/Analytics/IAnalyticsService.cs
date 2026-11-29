using System.Collections.Generic;
using ArrowPuzzle.Services.Persistence;

namespace ArrowPuzzle.Services.Analytics
{
    public interface IAnalyticsService
    {
        bool IsOptedIn { get; set; }
        void LogLevelStarted(int levelId);
        void LogLevelCompleted(int levelId, int moves, int parMoves);
        void LogHintUsed(int levelId);
    }

    /// <summary>
    /// Privacy-first, offline-safe analytics buffer. Records zero events unless explicitly opted in.
    /// </summary>
    public sealed class LocalPrivacyAnalyticsService : IAnalyticsService
    {
        private readonly PlayerProgressData _progress;
        public List<string> SessionEvents { get; } = new List<string>();

        public bool IsOptedIn
        {
            get => _progress.settings.analyticsOptIn;
            set => _progress.settings.analyticsOptIn = value;
        }

        public LocalPrivacyAnalyticsService(PlayerProgressData progress)
        {
            _progress = progress;
        }

        public void LogLevelStarted(int levelId)
        {
            if (!IsOptedIn) return;
            SessionEvents.Add($"level_start:{levelId}");
        }

        public void LogLevelCompleted(int levelId, int moves, int parMoves)
        {
            if (!IsOptedIn) return;
            SessionEvents.Add($"level_complete:{levelId}:{moves}/{parMoves}");
        }

        public void LogHintUsed(int levelId)
        {
            if (!IsOptedIn) return;
            SessionEvents.Add($"hint_used:{levelId}");
        }
    }
}
