using System;
using UnityEngine;

namespace CyberBlockBlast.Audio
{
    /// <summary>
    /// Procedural Synthwave audio synthesizer & playback manager (100% WebGL-compatible, zero external audio assets).
    /// Implements the craft-game-floors audio floor: crisp pickup/place/UI blips, pitch-escalating Combo clear chimes,
    /// milestone fanfares, Cyber Bomb detonation, seamless 8-second Synthwave ambient bed, 5ms fade envelopes,
    /// and persistent Mute control via <see cref="PlayerPrefs"/>.
    /// </summary>
    public sealed class CyberAudioManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const string MutePrefKey = "CyberBlockBlast_AudioMuted";

        [Header("Gain Layer")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.72f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.16f;

        private AudioSource _sfxSource;
        private AudioSource _sfxPitchSource;
        private AudioSource _musicSource;

        private AudioClip _uiClickClip;
        private AudioClip _pickupClip;
        private AudioClip _placeClip;
        private AudioClip _invalidClip;
        private AudioClip _lineClearClip;
        private AudioClip _milestoneClip;
        private AudioClip _rotateClip;
        private AudioClip _rerollClip;
        private AudioClip _bombClip;
        private AudioClip _gameOverClip;
        private AudioClip _musicLoopClip;

        private bool _isMuted;
        private bool _initialized;

        public bool IsMuted => _isMuted;
        public event Action<bool> OnMuteChanged;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _isMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;

            _sfxSource = Create2DSource("SFX_Base", loop: false);
            _sfxPitchSource = Create2DSource("SFX_Pitch", loop: false);
            _musicSource = Create2DSource("BGM_Synthwave", loop: true);

            SynthesizeAllClips();

            _musicSource.clip = _musicLoopClip;
            ApplyGainSettings();

            if (!_isMuted && _musicLoopClip != null)
            {
                _musicSource.Play();
            }

            _initialized = true;
        }

        public void ToggleMute()
        {
            SetMuted(!_isMuted);
        }

        public void SetMuted(bool muted)
        {
            EnsureInitialized();
            _isMuted = muted;
            PlayerPrefs.SetInt(MutePrefKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();

            ApplyGainSettings();

            if (!_isMuted && _musicSource != null && !_musicSource.isPlaying && _musicLoopClip != null)
            {
                _musicSource.Play();
            }

            OnMuteChanged?.Invoke(_isMuted);
        }

        public void PlayUiClick()
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            PlayPitched(_uiClickClip, 0.55f, UnityEngine.Random.Range(0.96f, 1.04f));
        }

        public void PlayPickup()
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            PlayPitched(_pickupClip, 0.65f, UnityEngine.Random.Range(0.94f, 1.06f));
        }

        public void PlayPlace(int cellCount)
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            float pitch = Mathf.Clamp(1.08f - cellCount * 0.025f, 0.85f, 1.12f);
            PlayPitched(_placeClip, 0.78f, pitch);
        }

        public void PlayInvalidDrop()
        {
            EnsureInitialized();
            PlayPitched(_invalidClip, 0.55f, 1f);
        }

        public void PlayLineClear(int linesCleared, int comboStreak, bool isCrossClear, bool isAllClear)
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            if (_isMuted)
            {
                return;
            }

            // Climb musically up semitones with Combo streak for unmistakable arcade progression.
            int semitoneStep = Mathf.Clamp((comboStreak - 1) * 2 + Mathf.Max(0, linesCleared - 1), 0, 14);
            float comboPitch = Mathf.Pow(1.059463f, semitoneStep);
            PlayPitched(_lineClearClip, 0.85f, comboPitch);

            if (isCrossClear || isAllClear || linesCleared >= 2 || comboStreak >= 3)
            {
                _sfxSource.PlayOneShot(_milestoneClip, sfxVolume * (isAllClear ? 1.0f : 0.78f));
            }
        }

        public void PlayRotateSkill()
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            PlayPitched(_rotateClip, 0.75f, 1f);
        }

        public void PlayRerollSkill()
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            PlayPitched(_rerollClip, 0.78f, 1f);
        }

        public void PlayBombDetonate()
        {
            EnsureInitialized();
            EnsureMusicRunningIfUnmuted();
            if (_isMuted) return;
            _sfxSource.PlayOneShot(_bombClip, sfxVolume * 0.95f);
            _sfxSource.PlayOneShot(_milestoneClip, sfxVolume * 0.45f);
        }

        public void PlayGameOver()
        {
            EnsureInitialized();
            if (_isMuted) return;
            _sfxSource.PlayOneShot(_gameOverClip, sfxVolume * 0.85f);
        }

        private void PlayPitched(AudioClip clip, float scale, float pitch)
        {
            if (_isMuted || clip == null || _sfxPitchSource == null)
            {
                return;
            }

            _sfxPitchSource.pitch = pitch;
            _sfxPitchSource.PlayOneShot(clip, sfxVolume * scale);
        }

        private void EnsureMusicRunningIfUnmuted()
        {
            // Browser WebGL blocks AudioContext until first user gesture; safely resume here.
            if (!_isMuted && _musicSource != null && !_musicSource.isPlaying && _musicLoopClip != null)
            {
                _musicSource.Play();
            }
        }

        private void ApplyGainSettings()
        {
            if (_musicSource != null)
            {
                _musicSource.volume = _isMuted ? 0f : musicVolume;
            }

            if (_sfxSource != null)
            {
                _sfxSource.volume = _isMuted ? 0f : 1f;
            }

            if (_sfxPitchSource != null)
            {
                _sfxPitchSource.volume = _isMuted ? 0f : 1f;
            }
        }

        private AudioSource Create2DSource(string childName, bool loop)
        {
            var obj = new GameObject(childName);
            obj.transform.SetParent(transform, false);
            var src = obj.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // Pure 2D UI/gameplay audio.
            return src;
        }

        private void SynthesizeAllClips()
        {
            _uiClickClip = CreateToneSweep("SFX_Click", 0.032f, 1380f, 880f, 0.35f, addNoise: 0.18f);
            _pickupClip = CreateToneSweep("SFX_Pickup", 0.085f, 520f, 820f, 0.45f, addNoise: 0f);
            _placeClip = CreatePlaceThump("SFX_Place");
            _invalidClip = CreateToneSweep("SFX_Invalid", 0.11f, 195f, 135f, 0.42f, addNoise: 0.08f);
            _lineClearClip = CreateChordArpeggio("SFX_LineClear", new[] { 523.25f, 659.25f, 783.99f }, 0.34f, 0.045f);
            _milestoneClip = CreateChordArpeggio("SFX_Milestone", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.46f, 0.065f);
            _rotateClip = CreateToneSweep("SFX_Rotate", 0.14f, 420f, 960f, 0.45f, addNoise: 0.04f);
            _rerollClip = CreateChordArpeggio("SFX_Reroll", new[] { 659.25f, 880f, 1174.66f }, 0.24f, 0.045f);
            _bombClip = CreateCyberBomb("SFX_Bomb");
            _gameOverClip = CreateChordArpeggio("SFX_GameOver", new[] { 440f, 349.23f, 293.66f }, 0.56f, 0.13f);
            _musicLoopClip = CreateSynthwaveAmbientLoop("BGM_SynthwaveLoop");
        }

        private static AudioClip CreateToneSweep(string clipName, float duration, float fStart, float fEnd, float amp, float addNoise)
        {
            int samples = Mathf.Max(256, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;
            var rng = new System.Random(clipName.GetHashCode());

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float env = Mathf.Pow(1f - t, 1.5f) * FadeEnvelope(i, samples);
                float tone = Mathf.Sin(phase) * 0.78f + Mathf.Sin(phase * 2f) * 0.22f;
                float noise = addNoise > 0f ? ((float)rng.NextDouble() * 2f - 1f) * addNoise : 0f;
                data[i] = Mathf.Clamp((tone + noise) * amp * env, -1f, 1f);
            }

            return BuildClip(clipName, data);
        }

        private static AudioClip CreatePlaceThump(string clipName)
        {
            const float duration = 0.10f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float pLow = 0f, pHigh = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                pLow += 2f * Mathf.PI * Mathf.Lerp(140f, 62f, t) / SampleRate;
                pHigh += 2f * Mathf.PI * Mathf.Lerp(360f, 520f, t) / SampleRate;

                float envLow = Mathf.Exp(-t * 16f);
                float envHigh = Mathf.Exp(-t * 11f);
                float sample = (Mathf.Sin(pLow) * 0.55f * envLow + Mathf.Sin(pHigh) * 0.35f * envHigh) * FadeEnvelope(i, samples);
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            return BuildClip(clipName, data);
        }

        private static AudioClip CreateChordArpeggio(string clipName, float[] notes, float totalDuration, float noteOffset)
        {
            int samples = Mathf.RoundToInt(SampleRate * totalDuration);
            float[] data = new float[samples];

            for (int n = 0; n < notes.Length; n++)
            {
                int startSample = Mathf.RoundToInt(n * noteOffset * SampleRate);
                float freq = notes[n];
                float phase = 0f;
                int noteLen = Mathf.Max(1, samples - startSample);

                for (int i = startSample; i < samples; i++)
                {
                    float localT = (float)(i - startSample) / noteLen;
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    float env = Mathf.Exp(-localT * 4.2f) * FadeEnvelope(i - startSample, noteLen);
                    float wave = Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 2f) * 0.20f + Mathf.Sin(phase * 3f) * 0.08f;
                    data[i] += wave * 0.28f * env;
                }
            }

            for (int i = 0; i < samples; i++)
            {
                data[i] = Mathf.Clamp(data[i] * FadeEnvelope(i, samples), -1f, 1f);
            }

            return BuildClip(clipName, data);
        }

        private static AudioClip CreateCyberBomb(string clipName)
        {
            const float duration = 0.42f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            float lpNoise = 0f;
            var rng = new System.Random(9911);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float subFreq = Mathf.Lerp(175f, 34f, Mathf.Pow(t, 0.55f));
                phase += 2f * Mathf.PI * subFreq / SampleRate;

                float rawNoise = (float)rng.NextDouble() * 2f - 1f;
                lpNoise = Mathf.Lerp(lpNoise, rawNoise, 0.14f);

                float sub = Mathf.Sin(phase) * Mathf.Exp(-t * 5.2f) * 0.72f;
                float blast = lpNoise * Mathf.Exp(-t * 7.5f) * 0.65f;
                data[i] = Mathf.Clamp((sub + blast) * FadeEnvelope(i, samples), -1f, 1f);
            }

            return BuildClip(clipName, data);
        }

        private static AudioClip CreateSynthwaveAmbientLoop(string clipName)
        {
            // Seamless 8-second chill Synthwave bed (4 chords x 2 seconds: Am -> F -> C -> G).
            const float duration = 8.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            float[][] chords =
            {
                new[] { 110.00f, 220.00f, 261.63f, 329.63f }, // Am
                new[] {  87.31f, 174.61f, 220.00f, 261.63f }, // F
                new[] { 130.81f, 261.63f, 329.63f, 392.00f }, // C
                new[] {  98.00f, 196.00f, 246.94f, 293.66f }  // G
            };

            int samplesPerChord = samples / 4;
            for (int c = 0; c < 4; c++)
            {
                int start = c * samplesPerChord;
                float[] freqs = chords[c];

                for (int i = 0; i < samplesPerChord; i++)
                {
                    int idx = start + i;
                    float sec = (float)idx / SampleRate;
                    float chordT = (float)i / samplesPerChord;

                    // Soft chord crossfade so transitions never click.
                    float chordEnv = Mathf.Clamp01(chordT / 0.06f) * Mathf.Clamp01((1f - chordT) / 0.06f);

                    // Gentle 120 BPM pulsing bass envelope (4 beats per 2s chord).
                    float beatPhase = (sec * 2f) % 1f;
                    float bassPulse = 0.55f + 0.45f * Mathf.Exp(-beatPhase * 4.5f);

                    float bass = Mathf.Sin(2f * Mathf.PI * freqs[0] * sec) * 0.26f * bassPulse;
                    float pad =
                        Mathf.Sin(2f * Mathf.PI * freqs[1] * sec) * 0.14f +
                        Mathf.Sin(2f * Mathf.PI * freqs[2] * sec) * 0.12f +
                        Mathf.Sin(2f * Mathf.PI * freqs[3] * sec) * 0.10f;

                    data[idx] = Mathf.Clamp((bass + pad) * chordEnv, -1f, 1f);
                }
            }

            // Smooth 5ms loop boundary safety.
            for (int i = 0; i < samples; i++)
            {
                data[i] *= FadeEnvelope(i, samples);
            }

            return BuildClip(clipName, data);
        }

        // 5 ms fade-in & fade-out envelope (game-audio.md requirement: raw edges never click).
        private static float FadeEnvelope(int sampleIndex, int totalSamples)
        {
            int fadeSamples = Mathf.Min(totalSamples / 4, Mathf.RoundToInt(SampleRate * 0.005f));
            if (fadeSamples <= 1) return 1f;
            if (sampleIndex < fadeSamples) return (float)sampleIndex / fadeSamples;
            int tail = totalSamples - 1 - sampleIndex;
            if (tail < fadeSamples) return (float)tail / fadeSamples;
            return 1f;
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
