using UnityEngine;

namespace ArrowPuzzle.Services.Audio
{
    public interface IAudioService
    {
        bool IsEnabled { get; set; }
        bool IsMusicEnabled { get; set; }
        float SfxVolume { get; set; }
        float MusicVolume { get; set; }
        void SetWorldAtmosphere(int worldIndex);
        void PlayTap();
        void PlayExit(int comboIndex);
        void PlayBlocked();
        void PlaySwitchToggle();
        void PlayLevelComplete();
        void PlayThemeUnlock();
        void PlayUiClick();
    }

    /// <summary>
    /// Zero-asset synthesiser tuned for a calm, tactile soundscape:
    ///  • release  = airy band-passed whoosh + soft mallet note (pentatonic, rises with quick streaks)
    ///  • mistake  = muted wooden "tok" — informative, never harsh
    ///  • complete = bell arpeggio with a short room tail
    ///  • music    = 32 s generative ambient loops per theme (pad + sparse mallets + echo)
    /// All clips are rendered once at startup (music lazily per theme).
    /// </summary>
    public sealed class ProceduralAudioService : IAudioService
    {
        private const int Rate = 44100;
        private readonly AudioSource _sfx;
        private readonly AudioSource _bgm;
        private readonly AudioClip _whoosh, _whooshLong, _blocked, _click, _hint, _complete, _unlock;
        private readonly AudioClip[] _notes;
        private readonly AudioClip[] _music = new AudioClip[5];
        private bool _musicEnabled = true;
        private float _musicVolume = 0.6f, _sfxVolume = 0.85f;
        private int _world = -1;
        private int _whooshToggle;

        // C major pentatonic across two octaves (warm, never dissonant).
        private static readonly float[] Scale = { 523.25f, 587.33f, 659.25f, 783.99f, 880.00f, 1046.50f, 1174.66f, 1318.51f };

        public bool IsEnabled { get; set; } = true;

        public float SfxVolume
        {
            get => _sfxVolume;
            set
            {
                _sfxVolume = Mathf.Clamp01(value);
                IsEnabled = _sfxVolume > 0.005f;
            }
        }

        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                if (_bgm != null) _bgm.volume = _musicVolume * 0.32f;
                IsMusicEnabled = _musicVolume > 0.005f;
            }
        }

        public bool IsMusicEnabled
        {
            get => _musicEnabled;
            set
            {
                _musicEnabled = value;
                if (_bgm == null) return;
                if (_musicEnabled && _musicVolume > 0.005f && !_bgm.isPlaying && _bgm.clip != null) _bgm.Play();
                else if ((!_musicEnabled || _musicVolume <= 0.005f) && _bgm.isPlaying) _bgm.Pause();
            }
        }

        public ProceduralAudioService(AudioSource sfxSource, AudioSource bgmSource = null)
        {
            _sfx = sfxSource;
            _bgm = bgmSource;
            if (_bgm != null)
            {
                _bgm.loop = true;
                _bgm.volume = _musicVolume * 0.32f;
            }

            var rng = new System.Random(7);
            _whoosh = Whoosh("Whoosh", 0.30f, 900f, 2600f, rng);
            _whooshLong = Whoosh("WhooshB", 0.34f, 750f, 2200f, rng);
            _blocked = Tok("Tok");
            _click = Click("Click", rng);
            _hint = Bells("Hint", new[] { 1318.51f, 1567.98f }, 0.05f, 0.7f, 0.22f);
            _complete = Bells("Complete", new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }, 0.085f, 1.9f, 0.30f);
            _unlock = Bells("Unlock", new[] { 659.25f, 783.99f, 987.77f, 1318.51f, 1567.98f }, 0.07f, 1.8f, 0.28f);
            _notes = new AudioClip[Scale.Length];
            for (int i = 0; i < Scale.Length; i++) _notes[i] = Mallet($"Note{i}", Scale[i], 0.55f, 0.20f);
        }

        public void SetWorldAtmosphere(int worldIndex)
        {
            int idx = Mathf.Clamp(worldIndex, 0, _music.Length - 1);
            if (idx == _world && _bgm != null && _bgm.clip != null) return;
            _world = idx;
            if (_music[idx] == null) _music[idx] = Ambient(idx);
            if (_bgm == null) return;
            _bgm.clip = _music[idx];
            _bgm.volume = _musicVolume * 0.32f;
            if (_musicEnabled && _musicVolume > 0.005f) _bgm.Play();
        }

        private void Play(AudioClip clip, float gain, float pitch = 1f)
        {
            if (!IsEnabled || _sfx == null || clip == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, _sfxVolume * gain);
        }

        public void PlayTap() => Play(_click, 0.5f);
        public void PlayUiClick() => Play(_click, 0.6f);
        public void PlaySwitchToggle() => Play(_hint, 0.8f);
        public void PlayBlocked() => Play(_blocked, 0.9f);
        public void PlayLevelComplete() => Play(_complete, 0.9f);
        public void PlayThemeUnlock() => Play(_unlock, 0.85f);

        public void PlayExit(int comboIndex)
        {
            if (!IsEnabled || _sfx == null) return;
            _whooshToggle ^= 1;
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(_whooshToggle == 0 ? _whoosh : _whooshLong, _sfxVolume * 0.75f);
            int idx = Mathf.Clamp(comboIndex - 1, 0, _notes.Length - 1);
            _sfx.PlayOneShot(_notes[idx], _sfxVolume * 0.45f);
        }

        // ── Synthesis ────────────────────────────────────────────────────────────────
        private static AudioClip Make(string name, float[] data, int rate = Rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Band-passed noise whose centre frequency sweeps upward: the sound of air parting.</summary>
        private static AudioClip Whoosh(string name, float dur, float f0, float f1, System.Random rng)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            float bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float fc = Mathf.Lerp(f0, f1, t * t);
                float q = 0.9f;
                float w = 2f * Mathf.Sin(Mathf.PI * fc / Rate);
                float x = (float)(rng.NextDouble() * 2 - 1);
                // State-variable filter (band-pass output).
                float hp = x - lp - q * bp;
                bp += w * hp;
                lp += w * bp;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.55f)); // quick swell, long fade
                env *= env;
                d[i] = bp * env * 0.55f;
            }
            return Make(name, d);
        }

        /// <summary>Soft mallet: sine + octave + slightly inharmonic overtone, fast attack, warm decay.</summary>
        private static AudioClip Mallet(string name, float f, float dur, float vol)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float a = Mathf.Clamp01(t / 0.003f);
                float body = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-7f * t);
                float oct = 0.28f * Mathf.Sin(2 * Mathf.PI * f * 2f * t) * Mathf.Exp(-14f * t);
                float inh = 0.10f * Mathf.Sin(2 * Mathf.PI * f * 3.93f * t) * Mathf.Exp(-30f * t);
                d[i] = (body + oct + inh) * a * vol;
            }
            return Make(name, d);
        }

        /// <summary>Muted wooden knock with a short pitch drop.</summary>
        private static AudioClip Tok(string name)
        {
            int n = (int)(Rate * 0.18f);
            var d = new float[n];
            var rng = new System.Random(3);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = 240f * Mathf.Exp(-9f * t) + 120f;
                phase += 2 * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase) * Mathf.Exp(-26f * t);
                float noise = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-160f * t);
                lp += 0.25f * (noise - lp);
                d[i] = (tone * 0.42f + lp * 0.35f) * Mathf.Clamp01(t / 0.0015f);
            }
            return Make(name, d);
        }

        private static AudioClip Click(string name, System.Random rng)
        {
            int n = (int)(Rate * 0.03f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rng.NextDouble() * 2 - 1);
                lp += 0.35f * (x - lp);
                d[i] = (lp * 0.5f + Mathf.Sin(2 * Mathf.PI * 1900f * t) * 0.18f) * Mathf.Exp(-140f * t);
            }
            return Make(name, d);
        }

        /// <summary>Staggered bell partials with a simple feedback echo for a sense of space.</summary>
        private static AudioClip Bells(string name, float[] freqs, float stagger, float dur, float vol)
        {
            int n = (int)(Rate * dur);
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                int start = (int)(k * stagger * Rate);
                float f = freqs[k];
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-3.2f * t);
                    float s = Mathf.Sin(2 * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-6f * t)
                              + 0.18f * Mathf.Sin(2 * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-12f * t);
                    d[i] += s * env * vol / freqs.Length * 1.8f;
                }
            }
            Echo(d, (int)(Rate * 0.11f), 0.28f);
            Echo(d, (int)(Rate * 0.173f), 0.18f);
            return Make(name, d);
        }

        private static void Echo(float[] d, int delay, float fb)
        {
            for (int i = delay; i < d.Length; i++) d[i] += d[i - delay] * fb;
        }

        /// <summary>
        /// Generative ambient bed: four-chord pad with slow breathing, sparse pentatonic mallets placed
        /// by a seeded pattern, and a long echo. 32 s per loop keeps repetition below conscious notice.
        /// </summary>
        private static AudioClip Ambient(int world)
        {
            const int rate = 22050;
            const float seconds = 32f;
            int n = (int)(rate * seconds);
            var d = new float[n];

            float[][] chords = world switch
            {
                1 => new[] { new[] { 146.83f, 220.00f, 293.66f, 369.99f }, new[] { 123.47f, 185.00f, 246.94f, 329.63f }, new[] { 130.81f, 196.00f, 261.63f, 329.63f }, new[] { 110.00f, 164.81f, 220.00f, 293.66f } },
                2 => new[] { new[] { 130.81f, 196.00f, 246.94f, 329.63f }, new[] { 110.00f, 164.81f, 220.00f, 261.63f }, new[] { 116.54f, 174.61f, 233.08f, 293.66f }, new[] { 98.00f, 146.83f, 196.00f, 246.94f } },
                3 => new[] { new[] { 164.81f, 246.94f, 311.13f, 392.00f }, new[] { 138.59f, 207.65f, 277.18f, 329.63f }, new[] { 146.83f, 220.00f, 277.18f, 369.99f }, new[] { 123.47f, 185.00f, 246.94f, 311.13f } },
                4 => new[] { new[] { 98.00f, 146.83f, 233.08f, 293.66f }, new[] { 87.31f, 130.81f, 207.65f, 261.63f }, new[] { 103.83f, 155.56f, 233.08f, 311.13f }, new[] { 92.50f, 138.59f, 207.65f, 277.18f } },
                _ => new[] { new[] { 130.81f, 196.00f, 246.94f, 329.63f }, new[] { 110.00f, 164.81f, 220.00f, 293.66f }, new[] { 87.31f, 130.81f, 220.00f, 261.63f }, new[] { 98.00f, 146.83f, 196.00f, 293.66f } }
            };

            float chordLen = seconds / 8f; // each chord twice per loop
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                int ci = (int)(t / chordLen) % chords.Length;
                float lt = t % chordLen;
                float xf = Mathf.Clamp01(lt / 1.2f) * Mathf.Clamp01((chordLen - lt) / 1.2f);
                float breathe = 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * t / 8f);
                float v = 0f;
                var ch = chords[ci];
                for (int k = 0; k < ch.Length; k++)
                {
                    float f = ch[k];
                    v += Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 1.003f * t) * 0.4f;
                }
                d[i] = v / ch.Length * xf * breathe * 0.16f;
            }

            // Sparse mallet melody from the current chord's upper octave.
            var rng = new System.Random(101 + world * 17);
            float step = 0.5f;
            for (float t = 1f; t < seconds - 2f; t += step)
            {
                if (rng.NextDouble() > 0.32) continue;
                int ci = (int)(t / chordLen) % chords.Length;
                float f = chords[ci][rng.Next(chords[ci].Length)] * (rng.NextDouble() < 0.5 ? 2f : 4f);
                int start = (int)(t * rate);
                int len = (int)(rate * 2.2f);
                float vol = 0.05f + (float)rng.NextDouble() * 0.04f;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float lt = i / (float)rate;
                    float env = Mathf.Clamp01(lt / 0.006f) * Mathf.Exp(-2.2f * lt);
                    d[start + i] += (Mathf.Sin(2 * Mathf.PI * f * lt) + 0.2f * Mathf.Sin(2 * Mathf.PI * f * 2f * lt) * Mathf.Exp(-4f * lt)) * env * vol;
                }
            }

            Echo(d, (int)(rate * 0.375f), 0.35f);
            // Seamless loop: crossfade the tail into the head.
            int fade = (int)(rate * 1.5f);
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                d[i] = d[i] * a + d[n - fade + i] * (1f - a);
            }
            System.Array.Resize(ref d, n - fade);
            return Make($"Ambient{world}", d, rate);
        }
    }
}
