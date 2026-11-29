using System.Collections;
using System.IO;
using ArrowPuzzle.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowPuzzle.PlayMode.Tests
{
    public class PrototypePlayModeTests
    {
        [UnityTest]
        public IEnumerator PrototypeBoard_SpawnsAndRendersLevel1_WithoutErrors()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -10f);

            var controllerGo = new GameObject("PrototypeBoardController");
            var controller = controllerGo.AddComponent<PrototypeBoardController>();

            yield return null;
            yield return null;

            var boardRoot = GameObject.Find("PrototypeBoard");
            Assert.IsNotNull(boardRoot, "PrototypeBoard should be spawned by PrototypeBoardController.");
            Assert.Greater(boardRoot.transform.childCount, 10, "Board should contain well, grid cells, and arrows.");

            // Render camera to RenderTexture and save PNG for visual inspection
            var rt = new RenderTexture(720, 1280, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(720, 1280, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 720, 1280), 0, 0);
            tex.Apply();

            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.Destroy(rt);

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts"));
            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, "phase1_prototype.png");
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.Destroy(tex);

            Assert.IsTrue(File.Exists(outPath), $"Screenshot should exist at {outPath}");

            Object.Destroy(controllerGo);
            Object.Destroy(camGo);
        }
    }
}
