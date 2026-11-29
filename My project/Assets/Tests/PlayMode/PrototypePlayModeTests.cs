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
            // Remove any pre-existing cameras or GameRoot from the test scene
            foreach (var existingCam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(existingCam.gameObject);
            }
            foreach (var existingRoot in Object.FindObjectsByType<GameRootController>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(existingRoot.gameObject);
            }

            var rt = new RenderTexture(1080, 1920, 24);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.targetTexture = rt;

            var rootGo = new GameObject("GameRoot");
            var root = rootGo.AddComponent<GameRootController>();

            yield return null;
            yield return null;

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts"));
            Directory.CreateDirectory(outDir);

            // 1. Capture Home Screen
            Assert.AreEqual(AppScreen.Home, root.CurrentScreen);
            CaptureCamera(cam, rt, Path.Combine(outDir, "phase2_home.png"));

            // 2. Start Level 10 (6x6 with TurnCW + Lock + Key + multiple arrows)
            root.StartLevel(10);
            yield return null;
            yield return null;
            Assert.AreEqual(AppScreen.Gameplay, root.CurrentScreen);
            Assert.IsNotNull(GameObject.Find("PuzzleBoard"));
            CaptureCamera(cam, rt, Path.Combine(outDir, "phase2_gameplay.png"));

            // 3. Navigate to Level Select
            root.ShowScreen(AppScreen.LevelSelect);
            yield return null;
            yield return null;
            Assert.AreEqual(AppScreen.LevelSelect, root.CurrentScreen);
            CaptureCamera(cam, rt, Path.Combine(outDir, "phase2_levelselect.png"));

            cam.targetTexture = null;
            Object.Destroy(rt);
            Object.Destroy(rootGo);
            Object.Destroy(camGo);
        }

        private static void CaptureCamera(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            Assert.IsTrue(File.Exists(path), $"Expected screenshot at {path}");
        }
    }
}
