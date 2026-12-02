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

    /// <summary>
    /// Crisp, low-latency haptics. On Android 10+ it uses the system's predefined effects (TICK, CLICK,
    /// HEAVY_CLICK), which are tuned per device. Older devices fall back to short amplitude one-shots.
    /// JNI handles are cached once, so a tap allocates nothing on the managed side.
    /// </summary>
    public sealed class MobileHapticsService : IHapticsService
    {
        public bool IsEnabled { get; set; } = true;

        // Referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the Android manifest.
        private static bool _neverTrue;
        public static void EnsurePermissionReference()
        {
            if (_neverTrue) Handheld.Vibrate();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private AndroidJavaClass _effectClass;
        private int _sdk;
        private bool _init, _failed;
        private AndroidJavaObject _tick, _click, _heavy;

        private void Init()
        {
            _init = true;
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                _sdk = version.GetStatic<int>("SDK_INT");
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (_sdk >= 26) _effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                if (_sdk >= 29)
                {
                    _tick = _effectClass.CallStatic<AndroidJavaObject>("createPredefined", 2);  // EFFECT_TICK
                    _click = _effectClass.CallStatic<AndroidJavaObject>("createPredefined", 0); // EFFECT_CLICK
                    _heavy = _effectClass.CallStatic<AndroidJavaObject>("createPredefined", 5); // EFFECT_HEAVY_CLICK
                }
                _failed = _vibrator == null;
            }
            catch
            {
                _failed = true;
            }
        }

        private void Fire(AndroidJavaObject predefined, long ms, int amplitude)
        {
            if (!_init) Init();
            if (_failed) return;
            try
            {
                if (predefined != null) _vibrator.Call("vibrate", predefined);
                else if (_sdk >= 26)
                {
                    using var e = _effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude);
                    _vibrator.Call("vibrate", e);
                }
                else _vibrator.Call("vibrate", ms);
            }
            catch
            {
                _failed = true;
            }
        }

        public void LightTick() { if (IsEnabled) { if (!_init) Init(); Fire(_tick, 12, 50); } }
        public void MediumSuccess() { if (IsEnabled) { if (!_init) Init(); Fire(_heavy, 30, 140); } }
        public void SoftError() { if (IsEnabled) { if (!_init) Init(); Fire(_click, 40, 170); } }
#else
        public void LightTick() { }
        public void MediumSuccess() { }
        public void SoftError()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (IsEnabled) Handheld.Vibrate();
#endif
        }
#endif
    }
}
