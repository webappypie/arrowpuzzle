using System.IO;
using ArrowPuzzle.Core.Generation;
using ArrowPuzzle.Core.Model;
using ArrowPuzzle.Core.Solver;
using ArrowPuzzle.Services.Levels;
using UnityEditor;
using UnityEngine;

namespace ArrowPuzzle.Editor
{
    public static class LevelBatchGenerator
    {
        private const string OutputRelativePath = "Resources/Levels/levels_bundle.json";

        [MenuItem("ArrowPuzzle/Generate 520 Validated Levels")]
        public static void GenerateFromMenu()
        {
            GenerateAndSave();
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Entry point for Unity batchmode CLI: -executeMethod ArrowPuzzle.Editor.LevelBatchGenerator.GenerateFromCli
        /// </summary>
        public static void GenerateFromCli()
        {
            GenerateAndSave();
        }

        public static string GenerateAndSave()
        {
            var levels = ProceduralLevelGenerator.GenerateLibrary(seed: 20261130);
            var dto = new LevelBundleDto { levels = levels };
            string json = JsonUtility.ToJson(dto, prettyPrint: false);

            string fullPath = Path.Combine(Application.dataPath, OutputRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllText(fullPath, json);

            Debug.Log($"[LevelBatchGenerator] Generated and saved {levels.Count} validated unique levels to {fullPath} ({json.Length / 1024} KB).");
            return fullPath;
        }
    }
}
