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
        public bool hapticsEnabled = true;
        public bool darkTheme = false;
        public bool colorblindMode = false;
        public bool reducedMotion = false;
        public bool analyticsOptIn = false;
    }

    [Serializable]
    public sealed class LevelProgressRecord
    {
        public int levelId;
        public int bestMoves;
        public int stars;
    }

    [Serializable]
    public sealed class PlayerProgressData
    {
        public int schemaVersion = 1;
        public int highestUnlockedLevel = 1;
        public int currentLevelId = 1;
        public int hintBalance = 5;
        public bool adsRemoved = false;
        public GameSettingsData settings = new GameSettingsData();
        public List<LevelProgressRecord> completedLevels = new List<LevelProgressRecord>();

        public bool IsLevelCompleted(int levelId)
        {
            for (int i = 0; i < completedLevels.Count; i++)
            {
                if (completedLevels[i].levelId == levelId) return true;
            }
            return false;
        }

        public void RecordCompletion(int levelId, int moves, int parMoves)
        {
            int stars = moves <= parMoves ? 3 : (moves <= parMoves + 2 ? 2 : 1);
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
            if (TryRead(_primaryPath, out var data)) return data;
            if (TryRead(_backupPath, out data)) return data;
            return new PlayerProgressData();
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
                if (data != null && data.settings == null)
                {
                    data.settings = new GameSettingsData();
                }
                return data != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
