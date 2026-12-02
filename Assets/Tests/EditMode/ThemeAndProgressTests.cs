using System.IO;
using ArrowPuzzle.Presentation;
using ArrowPuzzle.Services.Persistence;
using NUnit.Framework;
using UnityEngine;

namespace ArrowPuzzle.Tests.EditMode
{
    public class ThemeAndProgressTests
    {
        [Test]
        public void Themes_OnePerMilestone_PorcelainAlways_InksReadable()
        {
            Assert.AreEqual(12, ThemePalette.ThemeCount);
            for (int i = 0; i < ThemePalette.ThemeCount; i++)
            {
                var p = ThemePalette.CreateForWorld((WorldThemeId)i);
                Assert.AreEqual(6, p.Inks.Length);
                Assert.AreEqual(PlayerProgressData.ThemeUnlockLevels[i], p.UnlockLevel, p.WorldName);
                Assert.AreEqual(i == (int)WorldThemeId.Night ? 0 : i * 50, p.UnlockLevel, p.WorldName);
                Assert.Greater(p.Glows.Length, 0);
                foreach (var ink in p.Inks)
                {
                    Assert.Greater(Contrast(ink, p.Background), 3.0f, $"{p.WorldName} ink contrast too low");
                }
            }
        }

        [Test]
        public void LightAndDark_AreStandardThemes_NeverLocked()
        {
            var data = new PlayerProgressData();
            data.EnsureDefaults();
            Assert.IsTrue(data.IsThemeUnlocked((int)WorldThemeId.Porcelain), "Light (Porcelain) must be free.");
            Assert.IsTrue(data.IsThemeUnlocked((int)WorldThemeId.Night), "Dark (Night) must be free.");
            Assert.IsFalse(ThemePalette.CreateForWorld(WorldThemeId.Porcelain).IsDark);
            Assert.IsTrue(ThemePalette.CreateForWorld(WorldThemeId.Night).IsDark);
            Assert.AreEqual(0, ThemePalette.CreateForWorld(WorldThemeId.Night).UnlockLevel);
        }

        [Test]
        public void Milestones_UnlockThemeAndHeart_NeverForceSwitch()
        {
            var data = new PlayerProgressData();
            data.EnsureDefaults();
            Assert.AreEqual(3, data.MaxHearts);
            Assert.IsTrue(data.IsThemeUnlocked(0));
            Assert.IsFalse(data.IsThemeUnlocked(1));

            for (int l = 1; l <= 49; l++) data.RecordResult(l, 3, 10);
            data.SyncThemeUnlocksWithProgress();
            Assert.AreEqual(3, data.MaxHearts, "No heart before the milestone board itself is cleared.");
            Assert.IsFalse(data.IsThemeUnlocked(1));

            data.RecordResult(50, 2, 10);
            data.SyncThemeUnlocksWithProgress();
            Assert.AreEqual(4, data.MaxHearts);
            Assert.IsTrue(data.IsThemeUnlocked(1));
            Assert.AreEqual(0, data.settings.selectedThemeId, "Unlocking must never switch the theme.");
        }

        [Test]
        public void Hearts_FollowTheTable_AndCapAt13()
        {
            var data = new PlayerProgressData();
            data.EnsureDefaults();
            int[] expected = { 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 };
            for (int i = 0; i < expected.Length; i++)
            {
                data.RecordResult((i + 1) * 50, 3, 10);
                Assert.AreEqual(expected[i], data.MaxHearts, $"after milestone {(i + 1) * 50}");
            }
            data.RecordResult(550, 3, 10);
            Assert.AreEqual(13, data.MaxHearts);
        }

        [Test]
        public void Hearts_SurviveSaveLoad_AndCannotShrink()
        {
            string dir = Path.Combine(Path.GetTempPath(), "arrowpuzzle_hearts_test");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var save = new JsonSaveService(dir);
            var data = save.Load();
            data.EnsureDefaults();
            data.RecordResult(50, 3, 10);
            data.RecordResult(100, 3, 10);
            Assert.AreEqual(5, data.MaxHearts);
            data.settings.selectedThemeId = 2;
            save.Save(data);

            var loaded = save.Load();
            loaded.EnsureDefaults();
            Assert.AreEqual(5, loaded.MaxHearts);
            // Even if a record vanished (e.g. level data replaced), the earned maximum stays.
            loaded.completedLevels.Clear();
            Assert.AreEqual(5, loaded.MaxHearts);
            Assert.AreEqual(2, loaded.settings.selectedThemeId);
            Directory.Delete(dir, true);
        }

        [Test]
        public void PersonalBest_TracksTimeAndFlawless()
        {
            var data = new PlayerProgressData();
            data.RecordResult(7, 2, 10);
            Assert.IsTrue(data.RecordPersonalBest(7, 60f, false));
            Assert.IsFalse(data.RecordPersonalBest(7, 75f, true));
            Assert.IsTrue(data.RecordPersonalBest(7, 40f, false));
            Assert.AreEqual(40f, data.GetLevelRecord(7).bestTime, 0.01f);
            Assert.AreEqual(1, data.flawlessCount);
        }

        [Test]
        public void RecordResult_KeepsBestStars()
        {
            var data = new PlayerProgressData();
            data.RecordResult(4, 2, 10);
            data.RecordResult(4, 1, 10);
            data.RecordResult(4, 3, 10);
            Assert.AreEqual(3, data.GetLevelRecord(4).stars);
        }

        [Test]
        public void StyleProgression_GetsFinerButStaysReadable()
        {
            var early = BoardView.StyleFor(1, 8);
            var late = BoardView.StyleFor(500, 20);
            Assert.Greater(early.HalfWidth, late.HalfWidth);
            Assert.GreaterOrEqual(late.HalfWidth, 0.075f);
        }

        private static float Lum(Color c)
        {
            float F(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * F(c.r) + 0.7152f * F(c.g) + 0.0722f * F(c.b);
        }

        private static float Contrast(Color a, Color b)
        {
            float la = Lum(a), lb = Lum(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }
    }
}
