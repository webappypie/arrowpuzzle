using System.IO;
using ArrowPuzzle.Services.Analytics;
using ArrowPuzzle.Services.Monetization;
using ArrowPuzzle.Services.Persistence;
using NUnit.Framework;

namespace ArrowPuzzle.Core.Tests
{
    public class EconomyAndAnalyticsTests
    {
        [Test]
        public void AnalyticsService_RespectsOptInFlag()
        {
            var progress = new PlayerProgressData();
            progress.settings.analyticsOptIn = false;
            var analytics = new LocalPrivacyAnalyticsService(progress);

            analytics.LogLevelStarted(1);
            analytics.LogLevelCompleted(1, 3, 3);
            Assert.AreEqual(0, analytics.SessionEvents.Count);

            analytics.IsOptedIn = true;
            analytics.LogLevelStarted(2);
            analytics.LogHintUsed(2);
            Assert.AreEqual(2, analytics.SessionEvents.Count);
        }

        [Test]
        public void MonetizationService_RestorePurchases_ReflectsSavedState()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ArrowPuzzleMonTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var save = new JsonSaveService(tempDir);
                var progress = new PlayerProgressData { adsRemoved = true };
                var mon = new LocalMonetizationService(progress, save);

                bool restored = false;
                mon.RestorePurchases(ok => restored = ok);
                Assert.IsTrue(restored);
                Assert.IsTrue(mon.AreAdsRemoved);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
