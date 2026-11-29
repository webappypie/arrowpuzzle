using System.Collections;
using System.IO;
using ArrowPuzzle.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowPuzzle.PlayMode.Tests
{
    public class PrototypePlayModeTests
    {
        [UnityTest]
        public IEnumerator VerticalSlice_NavigatesScreensAndRendersWithoutErrors()
        {
            CleanScene();

            var rt = new RenderTexture(1080, 1920, 24);
            var cam = CreateTestCamera(rt);

            var rootGo = new GameObject("GameRoot");
            var root = rootGo.AddComponent<GameRootController>();

            yield return null;
            yield return null;

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts"));
            Directory.CreateDirectory(outDir);

            // 1. Home Screen
            Assert.AreEqual(AppScreen.Home, root.CurrentScreen);
            CaptureCamera(cam, rt, 1080, 1920, Path.Combine(outDir, "phase2_home.png"));

            // 2. Gameplay Screen (Level 10)
            root.StartLevel(10);
            yield return null;
            yield return null;
            Assert.AreEqual(AppScreen.Gameplay, root.CurrentScreen);
            Assert.IsNotNull(GameObject.Find("PuzzleBoard"));
            CaptureCamera(cam, rt, 1080, 1920, Path.Combine(outDir, "phase2_gameplay.png"));

            // 3. Level Select Screen (40 levels per chapter)
            root.ShowScreen(AppScreen.LevelSelect);
            yield return null;
            yield return null;
            Assert.AreEqual(AppScreen.LevelSelect, root.CurrentScreen);
            CaptureCamera(cam, rt, 1080, 1920, Path.Combine(outDir, "phase2_levelselect.png"));

            // 4. Multi-Aspect QA: Tall 9:20 phone (1080x2400) on Level 520 (Chapter 13 Grandmaster)
            root.StartLevel(520);
            var rtTall = new RenderTexture(1080, 2400, 24);
            cam.targetTexture = rtTall;
            yield return null;
            yield return null;
            CaptureCamera(cam, rtTall, 1080, 2400, Path.Combine(outDir, "phase5_tall_gameplay.png"));

            // 5. Multi-Aspect QA: Tablet 3:4 (1536x2048) on Level 250
            root.StartLevel(250);
            var rtTab = new RenderTexture(1536, 2048, 24);
            cam.targetTexture = rtTab;
            yield return null;
            yield return null;
            CaptureCamera(cam, rtTab, 1536, 2048, Path.Combine(outDir, "phase5_tablet_gameplay.png"));

            // 6. Dark Theme QA: Obsidian Slate (1080x1920) on Level 520
            root.ApplyTheme(true);
            root.StartLevel(520);
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            CaptureCamera(cam, rt, 1080, 1920, Path.Combine(outDir, "phase5_dark_gameplay.png"));
            root.ApplyTheme(false);

            cam.targetTexture = null;
            Object.Destroy(rt);
            Object.Destroy(rtTall);
            Object.Destroy(rtTab);
            Object.Destroy(rootGo);
            Object.Destroy(cam.gameObject);
        }

        private static void CleanScene()
        {
            foreach (var existingCam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(existingCam.gameObject);
            }
            foreach (var existingRoot in Object.FindObjectsByType<GameRootController>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(existingRoot.gameObject);
            }
        }

        private static Camera CreateTestCamera(RenderTexture rt)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.targetTexture = rt;
            return cam;
        }

        private static void CaptureCamera(Camera cam, RenderTexture rt, int w, int h, string path)
        {
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            Assert.IsTrue(File.Exists(path), $"Expected screenshot at {path}");
        }
    }
}
