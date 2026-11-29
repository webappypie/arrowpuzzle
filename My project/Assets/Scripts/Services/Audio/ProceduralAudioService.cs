using UnityEngine;

namespace ArrowPuzzle.Services.Audio
{
    public interface IAudioService
    {
        bool IsEnabled { get; set; }
        void PlayTap();
        void PlayExit(int comboIndex);
        void PlayBlocked();
        void PlayLevelComplete();
        void PlayUiClick();
    }

    /// <summary>
    /// Zero-dependency procedural synthesizer producing warm tactile marimba/bell chimes,
    /// muted wood bumps, and harmonic completion chords.
    /// </summary>
    public sealed class ProceduralAudioService : IAudioService
    {
        private readonly AudioSource _source;
        private readonly AudioClip _tapClip;
        private readonly AudioClip _blockedClip;
        private readonly AudioClip _uiClickClip;
        private readonly AudioClip _completeClip;
        private readonly AudioClip[] _exitScaleClips;

        private static readonly float[] PentatonicHz =
        {
            523.25f, // C5
            587.33f, // D5
            659.25f, // E5
            783.99f, // G5
            880.00f, // A5
            1046.50f // C6
        };

        public bool IsEnabled { get; set; } = true;

        public ProceduralAudioService(AudioSource source)
        {
            _source = source;
            _tapClip = CreateToneClip("SFX_Tap", 340f, 0.045f, 0.16f, 22f);
            _blockedClip = CreateToneClip("SFX_Blocked", 125f, 0.12f, 0.28f, 18f);
            _uiClickClip = CreateToneClip("SFX_Click", 620f, 0.035f, 0.14f, 35f);
            _completeClip = CreateChordClip("SFX_Complete", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.55f, 0.24f);

            _exitScaleClips = new AudioClip[PentatonicHz.Length];
            for (int i = 0; i < PentatonicHz.Length; i++)
            {
                _exitScaleClips[i] = CreateToneClip($"SFX_Exit_{i}", PentatonicHz[i], 0.18f, 0.24f, 14f);
            }
        }

        public void PlayTap()
        {
            if (IsEnabled && _source != null) _source.PlayOneShot(_tapClip);
        }

        public void PlayExit(int comboIndex)
        {
            if (!IsEnabled || _source == null) return;
            int idx = Mathf.Clamp(comboIndex, 0, _exitScaleClips.Length - 1);
            _source.PlayOneShot(_exitScaleClips[idx]);
        }

        public void PlayBlocked()
        {
            if (IsEnabled && _source != null) _source.PlayOneShot(_blockedClip);
        }

        public void PlayLevelComplete()
        {
            if (IsEnabled && _source != null) _source.PlayOneShot(_completeClip);
        }

        public void PlayUiClick()
        {
            if (IsEnabled && _source != null) _source.PlayOneShot(_uiClickClip);
        }

        private static AudioClip CreateToneClip(string name, float freqHz, float durationSec, float volume, float decay)
        {
            const int sampleRate = 44100;
            int count = Mathf.CeilToInt(sampleRate * durationSec);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-decay * t) * Mathf.Clamp01(t / 0.004f);
                float wave = Mathf.Sin(2f * Mathf.PI * freqHz * t) * 0.8f
                           + Mathf.Sin(4f * Mathf.PI * freqHz * t) * 0.2f;
                samples[i] = wave * env * volume;
            }

            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateChordClip(string name, float[] freqs, float durationSec, float volume)
        {
            const int sampleRate = 44100;
            int count = Mathf.CeilToInt(sampleRate * durationSec);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float stagger = f * 0.045f;
                    if (t >= stagger)
                    {
                        float lt = t - stagger;
                        float env = Mathf.Exp(-6.5f * lt) * Mathf.Clamp01(lt / 0.008f);
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * lt) * env;
                    }
                }
                samples[i] = (sum / freqs.Length) * volume;
            }

            var clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
