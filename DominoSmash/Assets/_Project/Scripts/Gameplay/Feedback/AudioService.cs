using System;
using DominoSmash.Physics;
using UnityEngine;

namespace DominoSmash.Gameplay
{
    /// <summary>
    /// Pooled 2D audio with per-sound throttling and voice stealing so a collapsing tower never produces a wall
    /// of noise. Stereo pan follows screen position; music crossfades between two sources.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        private const int VoiceCount = 20;
        private AudioSource[] _voices;
        private float[] _voiceStarted;
        private float[] _voicePriority;
        private readonly float[] _lastImpact = new float[16];
        private readonly int[] _impactBurst = new int[16];
        private AudioSource _musicA;
        private AudioSource _musicB;
        private bool _musicOnA = true;
        private float _musicFade = 1f;
        private float _musicVolume = 0.6f;
        private float _sfxVolume = 1f;
        private readonly System.Random _random = new System.Random(77);

#if SMASH_PREVIEW
        public static Action<string, float, float, float> PreviewVoice;
#endif
        public AudioLibrary Library { get; private set; }

        public float SfxVolume
        {
            get => _sfxVolume;
            set => _sfxVolume = Mathf.Clamp01(value);
        }

        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                ApplyMusicVolumes();
            }
        }

        public void Initialize(AudioLibrary library)
        {
            Library = library;
            _voices = new AudioSource[VoiceCount];
            _voiceStarted = new float[VoiceCount];
            _voicePriority = new float[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                _voices[i] = source;
            }

            _musicA = CreateMusicSource();
            _musicB = CreateMusicSource();
        }

        private AudioSource CreateMusicSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = 0f;
            return source;
        }

        private float Rand(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        /// <summary>Plays a clip on the least important voice. Priority: higher keeps the voice longer.</summary>
        public void Play(AudioClip clip, float volume = 1f, float pitch = 1f, float pan = 0f, float priority = 0.5f)
        {
            if (clip == null || _voices == null || _sfxVolume <= 0f) return;
            int best = 0;
            float bestScore = float.MaxValue;
            float now = Time.unscaledTime;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_voices[i].isPlaying)
                {
                    best = i;
                    break;
                }

                float age = now - _voiceStarted[i];
                float score = _voicePriority[i] - age * 0.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (bestScore > priority && _voices[best].isPlaying) return;
            AudioSource voice = _voices[best];
            voice.Stop();
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume) * _sfxVolume * 0.7f;
            voice.pitch = pitch;
            voice.panStereo = Mathf.Clamp(pan, -1f, 1f);
            voice.Play();
#if SMASH_PREVIEW
            PreviewVoice?.Invoke(clip.name, voice.volume, pitch, voice.panStereo);
#endif
            _voiceStarted[best] = now;
            _voicePriority[best] = priority;
        }

        public void PlayRandom(AudioClip[] clips, float volume, float pitch, float pan, float priority = 0.4f)
        {
            if (clips == null || clips.Length == 0) return;
            Play(clips[_random.Next(clips.Length)], volume, pitch, pan, priority);
        }

        /// <summary>Impact sound scaled by speed; at most a few per material per 60 ms.</summary>
        private float _rumbleAt;
        private float _burstStart;
        private int _hits;

        public void PlayContact(ImpactEvent e, float pan)
        {
            if (Library == null || e.Body == null || e.Impulse < 0.07f) return;
            float mass = e.Body.Mass;
            float strength = Mathf.Sqrt(e.Speed * Mathf.Clamp(e.Impulse / Mathf.Sqrt(Mathf.Max(mass, 0.1f)), 0.3f, 24f));
            float size = Mathf.Lerp(e.Size, Mathf.Pow(mass / 4f, 0.333f), 0.45f);
            PlayImpact(e.Sound, strength, size, pan, e.Body.Role == BodyRole.Debris ? 0.36f : 0.75f);
            // The floor has no SmashBody. Add a low board resonance to a landing.
            if (e.Other == null && e.Impulse > 1.2f && e.Normal.y > 0.5f)
                PlayImpact(ImpactSound.Wood, strength, size * 1.8f, pan, 0.32f);
            if (e.Body.Kind == "domino" && e.Speed > 1.2f)
                PlayImpact(ImpactSound.Wood, e.Speed * 1.5f, 0.32f, pan, 0.48f);
            float now = Time.unscaledTime;
            if (now - _burstStart > 0.38f) { _burstStart = now; _hits = 0; }
            if (e.Impulse > 2 && ++_hits >= 6 && now > _rumbleAt)
            {
                _rumbleAt = now + 0.75f;
                PlayRandom(Library.Stone, 0.35f, Rand(0.48f, 0.62f), pan, 0.65f);
                Play(Library.Creak, 0.2f, 0.72f, pan, 0.55f);
            }
        }

        public void PlayImpact(ImpactSound sound, float speed, float size, float pan, float gain = 1f)
        {
            if (Library == null || sound == ImpactSound.None) return;
            int key = (int)sound;
            float now = Time.unscaledTime;
            if (now - _lastImpact[key] < 0.06f)
            {
                if (_impactBurst[key] >= 3) return;
                _impactBurst[key]++;
            }
            else
            {
                _impactBurst[key] = 0;
            }

            _lastImpact[key] = now;
            float loudness = Mathf.InverseLerp(0.9f, 12f, speed);
            float volume = Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(loudness));
            // Bigger objects sound lower.
            float pitch = Mathf.Clamp(1.25f - Mathf.Log(1f + size) * 0.35f, 0.6f, 1.35f) * Rand(0.92f, 1.08f) * TimePitch();
            PlayRandom(Library.ForImpact(sound), volume * gain, pitch, pan, 0.3f + loudness * 0.4f);
        }

        public void PlayShatter(float strength, float pan)
        {
            if (Library == null) return;
            PlayRandom(Library.Shatter, Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(strength / 10f)), Rand(0.9f, 1.1f) * TimePitch(), pan, 0.75f);
        }

        /// <summary>Slow motion lowers pitch slightly for a weighty feel.</summary>
        private static float TimePitch()
        {
            return Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(Time.timeScale));
        }

        public void PlayMusic(AudioClip clip, float fadeSeconds = 1.2f)
        {
            if (_musicA == null) return;
            AudioSource current = _musicOnA ? _musicA : _musicB;
            if (current.clip == clip && current.isPlaying) return;
            AudioSource next = _musicOnA ? _musicB : _musicA;
            next.clip = clip;
            next.volume = 0f;
            if (clip != null) next.Play();
            _musicOnA = !_musicOnA;
            _musicFade = 0f;
            _fadeSpeed = fadeSeconds > 0f ? 1f / fadeSeconds : 100f;
        }

        private float _fadeSpeed = 1f;

        private void Update()
        {
            if (_musicA == null || _musicFade >= 1f) return;
            _musicFade = Mathf.Min(1f, _musicFade + Time.unscaledDeltaTime * _fadeSpeed);
            ApplyMusicVolumes();
            if (_musicFade >= 1f)
            {
                AudioSource old = _musicOnA ? _musicB : _musicA;
                old.Stop();
            }
        }

        private void ApplyMusicVolumes()
        {
            if (_musicA == null) return;
            AudioSource current = _musicOnA ? _musicA : _musicB;
            AudioSource old = _musicOnA ? _musicB : _musicA;
            current.volume = _musicVolume * _musicFade;
            old.volume = _musicVolume * (1f - _musicFade);
        }

        /// <summary>Ducks music while paused/in menus.</summary>
        public void SetMusicDuck(bool ducked)
        {
            if (_musicA == null) return;
            float pitch = ducked ? 0.97f : 1f;
            _musicA.pitch = pitch;
            _musicB.pitch = pitch;
        }
    }
}
