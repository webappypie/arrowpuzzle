using UnityEngine;

namespace ArrowPuzzle.Services.Audio
{
    public interface IAudioService
    {
        bool IsEnabled { get; set; }
        bool IsMusicEnabled { get; set; }
        void PlayTap();
        void PlayExit(int comboIndex);
        void PlayBlocked();
        void PlayLevelComplete();
        void PlayUiClick();
    }

    /// <summary>
    /// Zero-dependency procedural synthesizer producing warm tactile marimba/bell chimes,
    /// muted wood bumps, harmonic completion chords, and a calm seamless ambient BGM loop.
    /// </summary>
    public sealed class ProceduralAudioService : IAudioService
    {
        private readonly AudioSource _sfxSource;
        private readonly AudioSource _bgmSource;
        private readonly AudioClip _tapClip;
        private readonly AudioClip _blockedClip;
        private readonly AudioClip _uiClickClip;
        private readonly AudioClip _completeClip;
        private readonly AudioClip[] _exitScaleClips;
        private readonly AudioClip _ambientBgmClip;

        private bool _musicEnabled = true;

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

        public bool IsMusicEnabled
        {
            get => _musicEnabled;
            set
            {
                _musicEnabled = value;
                if (_bgmSource != null)
                {
                    if (_musicEnabled && !_bgmSource.isPlaying) _bgmSource.Play();
                    else if (!_musicEnabled && _bgmSource.isPlaying) _bgmSource.Pause();
                }
            }
        }

        public ProceduralAudioService(AudioSource sfxSource, AudioSource bgmSource = null)
        {
            _sfxSource = sfxSource;
            _bgmSource = bgmSource;

            _tapClip = CreateToneClip("SFX_Tap", 340f, 0.045f, 0.16f, 22f);
            _blockedClip = CreateToneClip("SFX_Blocked", 125f, 0.12f, 0.28f, 18f);
            _uiClickClip = CreateToneClip("SFX_Click", 620f, 0.035f, 0.14f, 35f);
            _completeClip = CreateChordClip("SFX_Complete", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.55f, 0.24f);

            _exitScaleClips = new AudioClip[PentatonicHz.Length];
            for (int i = 0; i < PentatonicHz.Length; i++)
            {
                _exitScaleClips[i] = CreateToneClip($"SFX_Exit_{i}", PentatonicHz[i], 0.18f, 0.24f, 14f);
            }

            _ambientBgmClip = CreateAmbientLoopClip();
            if (_bgmSource != null)
            {
                _bgmSource.clip = _ambientBgmClip;
                _bgmSource.loop = true;
                _bgmSource.volume = 0.22f;
                if (_musicEnabled) _bgmSource.Play();
            }
        }

        public void PlayTap()
        {
            if (IsEnabled && _sfxSource != null) _sfxSource.PlayOneShot(_tapClip);
        }

        public void PlayExit(int comboIndex)
        {
            if (!IsEnabled || _sfxSource == null) return;
            int idx = Mathf.Clamp(comboIndex, 0, _exitScaleClips.Length - 1);
            _sfxSource.PlayOneShot(_exitScaleClips[idx]);
        }

        public void PlayBlocked()
        {
            if (IsEnabled && _sfxSource != null) _sfxSource.PlayOneShot(_blockedClip);
        }

        public void PlayLevelComplete()
        {
            if (IsEnabled && _sfxSource != null) _sfxSource.PlayOneShot(_completeClip);
        }

        public void PlayUiClick()
        {
            if (IsEnabled && _sfxSource != null) _sfxSource.PlayOneShot(_uiClickClip);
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

        /// <summary>
        /// Generates a warm, seamless 8-second ambient pad progression (Cmaj9 -> Am9 -> Fmaj7 -> G6)
        /// using integer-cycle frequencies so the loop boundary is click-free.
        /// </summary>
        private static AudioClip CreateAmbientLoopClip()
        {
            const int sampleRate = 22050;
            const float loopSeconds = 8.0f;
            int count = Mathf.RoundToInt(sampleRate * loopSeconds);
            var samples = new float[count];

            // 4 chords x 2 seconds each: Cmaj7, Am7, Fmaj7, G6
            float[][] chords =
            {
                new[] { 130.81f, 196.00f, 246.94f, 329.63f },
                new[] { 110.00f, 164.81f, 220.00f, 261.63f },
                new[] { 174.61f, 220.00f, 261.63f, 329.63f },
                new[] { 196.00f, 246.94f, 293.66f, 329.63f }
            };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                int chordIdx = Mathf.Min(3, (int)(t / 2.0f));
                float localT = t - chordIdx * 2.0f;

                // Soft bell-like swell per 2-second bar
                float barEnv = Mathf.Sin(Mathf.Clamp01(localT / 2.0f) * Mathf.PI);
                float pad = 0f;
                var freqs = chords[chordIdx];
                for (int n = 0; n < freqs.Length; n++)
                {
                    pad += Mathf.Sin(2f * Mathf.PI * freqs[n] * t);
                }

                // Gentle loop-boundary crossfade (first/last 50ms)
                float edgeFade = Mathf.Clamp01(Mathf.Min(t, loopSeconds - t) / 0.05f);
                samples[i] = (pad / freqs.Length) * barEnv * edgeFade * 0.25f;
            }

            var clip = AudioClip.Create("BGM_AmbientLoop", count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
