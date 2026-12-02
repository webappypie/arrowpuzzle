using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ArrowPuzzle.Services.Persistence
{
    [Serializable]
    public sealed class GameSettingsData
    {
        public bool sfxEnabled = true;
        public bool musicEnabled = true;
        public float musicVolume = 0.70f;
        public float sfxVolume = 0.85f;
        public bool hapticsEnabled = true;
        public bool darkTheme = false;
        public int themeMode = 1; // Legacy field kept for compatibility; 1 = Classic
        public int selectedThemeId = 0; // 0 = Porcelain (light). 11 = Night (dark). Both always free.
        public int lastLightThemeId = 0; // restored when Dark mode is switched off
        public bool colorblindMode = false;
        public bool highContrastMode = false;
        public bool reducedMotion = false;
        public bool relaxedMode = false;
        public bool leftHandedMode = false;
        public bool analyticsOptIn = false;
        public bool showGrid = false; // Show subtle dot grid on puzzle board
    }

    [Serializable]
    public sealed class LevelProgressRecord
    {
        public int levelId;
        public int bestMoves;
        public int stars;
        public float bestTime;   // seconds; 0 = not recorded
        public bool flawless;    // cleared at least once without losing a heart
    }

    [Serializable]
    public sealed class PlayerProgressData
    {
        public int schemaVersion = 4;
        public int highestUnlockedLevel = 1;
        public int currentLevelId = 1;
        public int hintBalance = 5;
        public int currentWinStreak = 0;
        public int bestWinStreak = 0;
        public int totalMovesAllTime = 0;
        public int dailyChallengesCompleted = 0;
        public string lastDailyCompletedDate = string.Empty;
        public bool adsRemoved = false;
        /// <summary>Permanent maximum hearts. Only ever grows (see <see cref="MaxHearts"/>).</summary>
        public int maxHeartsUnlocked = 3;
        public int flawlessCount = 0;
        public List<int> celebratedMilestones = new List<int>();
        public GameSettingsData settings = new GameSettingsData();
        public List<int> unlockedThemeIds = new List<int> { 0 };
        public List<int> celebratedThemeIds = new List<int> { 0 };
        public List<string> unlockedAchievements = new List<string>();
        public List<LevelProgressRecord> completedLevels = new List<LevelProgressRecord>();

        public void EnsureDefaults()
        {
            if (settings == null) settings = new GameSettingsData();
            if (unlockedThemeIds == null) unlockedThemeIds = new List<int>();
            if (!unlockedThemeIds.Contains(0)) unlockedThemeIds.Add(0);
            if (celebratedThemeIds == null) celebratedThemeIds = new List<int>();
            if (!celebratedThemeIds.Contains(0)) celebratedThemeIds.Add(0);
            if (unlockedAchievements == null) unlockedAchievements = new List<string>();
            if (celebratedMilestones == null) celebratedMilestones = new List<int>();
            if (maxHeartsUnlocked < BaseHearts) maxHeartsUnlocked = BaseHearts;
            if (completedLevels == null) completedLevels = new List<LevelProgressRecord>();

            if (schemaVersion < 2)
            {
                settings.musicVolume = settings.musicEnabled ? 0.70f : 0f;
                settings.sfxVolume = settings.sfxEnabled ? 0.85f : 0f;
                settings.selectedThemeId = 0;
                schemaVersion = 2;
            }

            if (schemaVersion < 4 && schemaVersion >= 3)
            {
                // v4: 500-level campaign redesigned for difficulty; records keep ids but boards changed.
                // Keep stars/progress (player effort is respected) and re-derive rewards from them.
                // Theme ids were re-ordered into a milestone ladder, so unlocks are re-derived too.
                unlockedThemeIds = new List<int> { 0 };
                celebratedThemeIds = new List<int> { 0 };
                schemaVersion = 4;
            }

            if (schemaVersion < 3)
            {
                // v3: new dense campaign + art-directed themes. Old level records no longer map.
                completedLevels.Clear();
                highestUnlockedLevel = 1;
                currentLevelId = 1;
                unlockedThemeIds = new List<int> { 0 };
                celebratedThemeIds = new List<int> { 0 };
                settings.selectedThemeId = 0;
                schemaVersion = 4;
            }

            SyncThemeUnlocksWithProgress();
        }

        public const int MilestoneInterval = 50;
        public const int BaseHearts = 3;
        public const int HeartCap = 13;

        /// <summary>
        /// Theme id -> milestone level whose completion unlocks it. Porcelain (0) is always available;
        /// every 50-level milestone unlocks the next theme.
        /// </summary>
        public static readonly int[] ThemeUnlockLevels = { 0, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 0 };

        /// <summary>Light (Porcelain) and Dark (Night) are standard themes, never locked.</summary>
        public static bool IsFreeTheme(int themeId) => themeId == 0 || themeId == 11;

        /// <summary>Number of 50-level milestone boards the player has actually completed.</summary>
        public int MilestonesReached()
        {
            int n = 0;
            for (int m = MilestoneInterval; m <= 1000; m += MilestoneInterval)
            {
                if (IsLevelCompleted(m)) n++;
            }
            return n;
        }

        /// <summary>
        /// 3 hearts, +1 for every milestone completed, capped at 13. Persisted as a high-water mark so the
        /// reward can never be lost by replaying, changing themes, or editing level data.
        /// </summary>
        public int MaxHearts
        {
            get
            {
                int derived = Math.Min(HeartCap, BaseHearts + MilestonesReached());
                if (derived > maxHeartsUnlocked) maxHeartsUnlocked = derived;
                return Math.Max(BaseHearts, Math.Min(HeartCap, maxHeartsUnlocked));
            }
        }

        public void SyncThemeUnlocksWithProgress()
        {
            if (unlockedThemeIds == null) unlockedThemeIds = new List<int>();
            if (!unlockedThemeIds.Contains(0)) unlockedThemeIds.Add(0);
            for (int id = 1; id < ThemeUnlockLevels.Length; id++)
            {
                if (IsFreeTheme(id)) { if (!unlockedThemeIds.Contains(id)) unlockedThemeIds.Add(id); continue; }
                if (IsLevelCompleted(ThemeUnlockLevels[id]) && !unlockedThemeIds.Contains(id)) unlockedThemeIds.Add(id);
            }
        }

        /// <summary>Records a time / flawless result for personal bests. Returns true if it is a new best time.</summary>
        public bool RecordPersonalBest(int levelId, float seconds, bool wasFlawless)
        {
            var rec = GetLevelRecord(levelId);
            if (rec == null) return false;
            bool newBest = rec.bestTime <= 0f || seconds < rec.bestTime;
            if (newBest) rec.bestTime = seconds;
            if (wasFlawless && !rec.flawless)
            {
                rec.flawless = true;
                flawlessCount++;
            }
            return newBest;
        }

        public bool IsThemeUnlocked(int themeId)
        {
            return IsFreeTheme(themeId) || (unlockedThemeIds != null && unlockedThemeIds.Contains(themeId));
        }

        public bool UnlockTheme(int themeId)
        {
            if (unlockedThemeIds == null) unlockedThemeIds = new List<int> { 0 };
            if (unlockedThemeIds.Contains(themeId)) return false;
            unlockedThemeIds.Add(themeId);
            return true;
        }

        public bool IsLevelCompleted(int levelId)
        {
            for (int i = 0; i < completedLevels.Count; i++)
            {
                if (completedLevels[i].levelId == levelId) return true;
            }
            return false;
        }

        public LevelProgressRecord GetLevelRecord(int levelId)
        {
            for (int i = 0; i < completedLevels.Count; i++)
            {
                if (completedLevels[i].levelId == levelId) return completedLevels[i];
            }
            return null;
        }

        public int GetTotalStars()
        {
            int sum = 0;
            for (int i = 0; i < completedLevels.Count; i++)
            {
                sum += completedLevels[i].stars;
            }
            return sum;
        }

        public int GetThreeStarCount()
        {
            int count = 0;
            for (int i = 0; i < completedLevels.Count; i++)
            {
                if (completedLevels[i].stars >= 3) count++;
            }
            return count;
        }

        /// <summary>Stores a result where stars are earned by hearts kept (3 = flawless).</summary>
        public void RecordResult(int levelId, int stars, int moves)
        {
            totalMovesAllTime += moves;
            currentWinStreak++;
            if (currentWinStreak > bestWinStreak) bestWinStreak = currentWinStreak;
            var rec = GetLevelRecord(levelId);
            if (rec == null)
            {
                completedLevels.Add(new LevelProgressRecord { levelId = levelId, bestMoves = moves, stars = stars });
                return;
            }
            if (stars > rec.stars) rec.stars = stars;
            if (moves < rec.bestMoves) rec.bestMoves = moves;
        }

        public void RecordCompletion(int levelId, int moves, int parMoves)
        {
            int stars = moves <= parMoves ? 3 : (moves <= parMoves + 2 ? 2 : 1);
            totalMovesAllTime += moves;
            currentWinStreak++;
            if (currentWinStreak > bestWinStreak) bestWinStreak = currentWinStreak;

            for (int i = 0; i < completedLevels.Count; i++)
            {
                if (completedLevels[i].levelId == levelId)
                {
                    if (moves < completedLevels[i].bestMoves)
                        completedLevels[i].bestMoves = moves;
                    if (stars > completedLevels[i].stars)
                        completedLevels[i].stars = stars;
                    return;
                }
            }

            completedLevels.Add(new LevelProgressRecord
            {
                levelId = levelId,
                bestMoves = moves,
                stars = stars
            });
        }
    }

    public interface ISaveService
    {
        PlayerProgressData Load();
        void Save(PlayerProgressData data);
        void ResetAll();
    }

    /// <summary>
    /// Offline-first atomic JSON persistence with .bak fallback recovery.
    /// </summary>
    public sealed class JsonSaveService : ISaveService
    {
        private readonly string _primaryPath;
        private readonly string _backupPath;
        private readonly string _tempPath;

        public JsonSaveService(string baseDirectory = null)
        {
            string dir = string.IsNullOrEmpty(baseDirectory) ? Application.persistentDataPath : baseDirectory;
            Directory.CreateDirectory(dir);
            _primaryPath = Path.Combine(dir, "progress.json");
            _backupPath = Path.Combine(dir, "progress.json.bak");
            _tempPath = Path.Combine(dir, "progress.json.tmp");
        }

        public PlayerProgressData Load()
        {
            if (TryRead(_primaryPath, out var data))
            {
                data.EnsureDefaults();
                return data;
            }
            if (TryRead(_backupPath, out data))
            {
                data.EnsureDefaults();
                return data;
            }
            var fresh = new PlayerProgressData();
            fresh.EnsureDefaults();
            return fresh;
        }

        public void Save(PlayerProgressData data)
        {
            if (data == null) return;
            string json = JsonUtility.ToJson(data, prettyPrint: false);
            File.WriteAllText(_tempPath, json);

            if (File.Exists(_primaryPath))
            {
                File.Copy(_primaryPath, _backupPath, overwrite: true);
                File.Delete(_primaryPath);
            }

            File.Move(_tempPath, _primaryPath);
        }

        public void ResetAll()
        {
            if (File.Exists(_primaryPath)) File.Delete(_primaryPath);
            if (File.Exists(_backupPath)) File.Delete(_backupPath);
            if (File.Exists(_tempPath)) File.Delete(_tempPath);
        }

        private static bool TryRead(string path, out PlayerProgressData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;
                data = JsonUtility.FromJson<PlayerProgressData>(json);
                data?.EnsureDefaults();
                return data != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
