using System;
using ArrowPuzzle.Services.Persistence;
using UnityEngine;

namespace ArrowPuzzle.Services.Monetization
{
    public interface IMonetizationService
    {
        bool AreAdsRemoved { get; }
        bool IsRewardedAdReady { get; }
        void ShowRewardedForHint(Action<bool> onComplete);
        void PurchaseRemoveAds(Action<bool> onComplete);
        void RestorePurchases(Action<bool> onComplete);
    }

    /// <summary>
    /// Offline-safe monetization adapter. Checks Application.internetReachability before
    /// claiming rewarded-ad availability, and cleanly wraps future Unity IAP / LevelPlay SDKs.
    /// </summary>
    public sealed class LocalMonetizationService : IMonetizationService
    {
        private readonly PlayerProgressData _progress;
        private readonly ISaveService _save;

        public bool AreAdsRemoved => _progress.adsRemoved;

        public bool IsRewardedAdReady =>
            Application.internetReachability != NetworkReachability.NotReachable;

        public LocalMonetizationService(PlayerProgressData progress, ISaveService save)
        {
            _progress = progress;
            _save = save;
        }

        public void ShowRewardedForHint(Action<bool> onComplete)
        {
            if (!IsRewardedAdReady)
            {
                onComplete?.Invoke(false);
                return;
            }

            // SDK adapter hook: award +2 hints on verified ad completion
            _progress.hintBalance += 2;
            _save.Save(_progress);
            onComplete?.Invoke(true);
        }

        public void PurchaseRemoveAds(Action<bool> onComplete)
        {
            if (!IsRewardedAdReady)
            {
                onComplete?.Invoke(false);
                return;
            }

            _progress.adsRemoved = true;
            _save.Save(_progress);
            onComplete?.Invoke(true);
        }

        public void RestorePurchases(Action<bool> onComplete)
        {
            onComplete?.Invoke(_progress.adsRemoved);
        }
    }
}
