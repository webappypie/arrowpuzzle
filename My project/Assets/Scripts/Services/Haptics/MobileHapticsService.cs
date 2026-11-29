using UnityEngine;

namespace ArrowPuzzle.Services.Haptics
{
    public interface IHapticsService
    {
        bool IsEnabled { get; set; }
        void LightTick();
        void MediumSuccess();
        void SoftError();
    }

    public sealed class MobileHapticsService : IHapticsService
    {
        public bool IsEnabled { get; set; } = true;

        public void LightTick()
        {
            if (!IsEnabled) return;
            TriggerAndroidHaptic(18, 60);
        }

        public void MediumSuccess()
        {
            if (!IsEnabled) return;
            TriggerAndroidHaptic(32, 120);
        }

        public void SoftError()
        {
            if (!IsEnabled) return;
            TriggerAndroidHaptic(45, 180);
        }

        private static void TriggerAndroidHaptic(long milliseconds, int amplitude)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null) return;

                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                int sdkInt = version.GetStatic<int>("SDK_INT");
                if (sdkInt >= 26)
                {
                    using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude);
                    vibrator.Call("vibrate", effect);
                }
                else
                {
                    vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Ignore if device lacks vibrator permission or hardware
            }
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
