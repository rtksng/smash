using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DominoSmash.EditorTools
{
    /// <summary>
    /// Small offline synthesizer for every sound in the game: modal impacts per material, shatters, mechanism
    /// sounds, UI blips, jingles and seamless music loops. Everything is generated here, so the project ships no
    /// third-party audio. Output: 16-bit mono WAV, imported with mobile-friendly settings.
    /// </summary>
    public static class SoundSynth
    {
        public const int Rate = 22050;
        private const float TwoPi = Mathf.PI * 2f;

        // ------------------------------------------------------------------ output

        public static AudioClip Write(string path, float[] data, bool music)
        {
            Normalize(data, music ? 0.82f : 0.9f);
            if (!music) FadeTail(data, 0.012f);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                int bytes = data.Length * 2;
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + bytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(Rate);
                writer.Write(Rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(bytes);
                for (int i = 0; i < data.Length; i++) writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767));
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            importer.loadInBackground = music;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = music ? 0.45f : 1f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // ------------------------------------------------------------------ building blocks

        public static float[] Buffer(float seconds)
        {
            return new float[Mathf.Max(1, Mathf.RoundToInt(seconds * Rate))];
        }

        /// <summary>Exponentially decaying sine (one vibrating mode of a struck object).</summary>
        public static void Partial(float[] buffer, float start, float frequency, float amplitude, float decay, float attack = 0.002f)
        {
            int s0 = Mathf.RoundToInt(start * Rate);
            float phase = 0f;
            float step = TwoPi * frequency / Rate;
            for (int i = s0; i < buffer.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                float env = Mathf.Exp(-decay * t) * Mathf.Clamp01(t / attack);
                if (env < 0.0005f && t > attack) break;
                buffer[i] += Mathf.Sin(phase) * amplitude * env;
                phase += step;
            }
        }

        /// <summary>Low-passed noise burst.</summary>
        public static void Noise(float[] buffer, System.Random random, float start, float duration, float amplitude, float decay, float cutoff, float attack = 0.001f)
        {
            int s0 = Mathf.RoundToInt(start * Rate);
            int s1 = Mathf.Min(buffer.Length, s0 + Mathf.RoundToInt(duration * Rate));
            float alpha = Mathf.Clamp01(1f - Mathf.Exp(-TwoPi * cutoff / Rate));
            float lp = 0f;
            for (int i = s0; i < s1; i++)
            {
                float t = (i - s0) / (float)Rate;
                float white = (float)random.NextDouble() * 2f - 1f;
                lp += (white - lp) * alpha;
                buffer[i] += lp * amplitude * Mathf.Exp(-decay * t) * Mathf.Clamp01(t / attack);
            }
        }

        /// <summary>Sine whose frequency glides exponentially from f0 to f1 over <paramref name="glide"/> seconds.</summary>
        public static void Sweep(float[] buffer, float start, float f0, float f1, float glide, float amplitude, float decay)
        {
            int s0 = Mathf.RoundToInt(start * Rate);
            float phase = 0f;
            for (int i = s0; i < buffer.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                float env = Mathf.Exp(-decay * t) * Mathf.Clamp01(t / 0.002f);
                if (env < 0.0005f && t > 0.01f) break;
                float k = Mathf.Clamp01(t / glide);
                float f = f0 * Mathf.Pow(f1 / f0, k);
                phase += TwoPi * f / Rate;
                buffer[i] += Mathf.Sin(phase) * amplitude * env;
            }
        }

        /// <summary>Soft triangle-ish tone with a plucked envelope (used for jingles and melodies).</summary>
        public static void Tone(float[] buffer, int startSample, float frequency, float amplitude, float decay, float attack, float length, bool wrap, float brightness = 0.3f)
        {
            int count = Mathf.RoundToInt(length * Rate);
            float phase = 0f;
            float step = TwoPi * frequency / Rate;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-decay * t) * Mathf.Clamp01(t / attack);
                float release = Mathf.Clamp01((count - i) / (0.02f * Rate));
                float v = Mathf.Sin(phase) + brightness * Mathf.Sin(phase * 2f) * 0.5f + brightness * Mathf.Sin(phase * 3f) * 0.25f;
                int index = startSample + i;
                if (wrap) index %= buffer.Length;
                else if (index >= buffer.Length) break;
                buffer[index] += v * amplitude * env * release;
                phase += step;
            }
        }

        public static void Normalize(float[] buffer, float peak)
        {
            float max = 0f;
            for (int i = 0; i < buffer.Length; i++) max = Mathf.Max(max, Mathf.Abs(buffer[i]));
            if (max < 1e-6f) return;
            float scale = peak / max;
            for (int i = 0; i < buffer.Length; i++) buffer[i] *= scale;
        }

        public static void FadeTail(float[] buffer, float seconds)
        {
            int n = Mathf.Min(buffer.Length, Mathf.RoundToInt(seconds * Rate));
            for (int i = 0; i < n; i++) buffer[buffer.Length - 1 - i] *= i / (float)n;
        }

        public static float Note(int midi)
        {
            return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        }

        // ------------------------------------------------------------------ sound designs

        public static float[] Impact(string material, int variant)
        {
            var random = new System.Random(1000 + variant * 31 + material.Length * 131 + material[0]);
            float v = 1f + (variant - 1) * 0.07f;
            float[] b;
            switch (material)
            {
                case "glass":
                    b = Buffer(0.6f);
                    Partial(b, 0f, 2300f * v, 1f, 9f);
                    Partial(b, 0f, 3570f * v, 0.7f, 12f);
                    Partial(b, 0f, 5100f * v, 0.5f, 15f);
                    Partial(b, 0f, 6900f * v, 0.3f, 22f);
                    Noise(b, random, 0f, 0.02f, 0.5f, 150f, 9000f);
                    break;
                case "ceramic":
                case "porcelain":
                    b = Buffer(0.4f);
                    Partial(b, 0f, 1350f * v, 1f, 14f);
                    Partial(b, 0f, 2480f * v, 0.6f, 18f);
                    Partial(b, 0f, 3900f * v, 0.35f, 26f);
                    Noise(b, random, 0f, 0.03f, 0.5f, 90f, 5000f);
                    break;
                case "stone":
                    b = Buffer(0.35f);
                    Partial(b, 0f, 95f * v, 1f, 22f);
                    Partial(b, 0f, 180f * v, 0.6f, 28f);
                    Partial(b, 0f, 310f * v, 0.35f, 36f);
                    Noise(b, random, 0f, 0.2f, 0.9f, 32f, 1200f);
                    break;
                case "metal":
                    b = Buffer(1.0f);
                    Partial(b, 0f, 520f * v, 1f, 4f);
                    Partial(b, 0f, 1370f * v, 0.55f, 5f);
                    Partial(b, 0f, 2210f * v, 0.35f, 7f);
                    Partial(b, 0f, 3110f * v, 0.2f, 9f);
                    Noise(b, random, 0f, 0.015f, 0.6f, 200f, 7000f);
                    break;
                case "crystal":
                    b = Buffer(0.8f);
                    Partial(b, 0f, 3100f * v, 0.9f, 6f);
                    Partial(b, 0f, 4650f * v, 0.6f, 8f);
                    Partial(b, 0f, 6200f * v, 0.4f, 10f);
                    for (int i = 0; i < 6; i++) Partial(b, 0.02f + (float)random.NextDouble() * 0.2f, 5000f + (float)random.NextDouble() * 3500f, 0.15f, 30f);
                    break;
                case "ice":
                    b = Buffer(0.35f);
                    Noise(b, random, 0f, 0.15f, 0.7f, 40f, 6000f);
                    Partial(b, 0f, 1800f * v, 0.6f, 25f);
                    Partial(b, 0f, 2900f * v, 0.4f, 30f);
                    break;
                case "rubber":
                    b = Buffer(0.3f);
                    Sweep(b, 0f, 170f * v, 95f * v, 0.18f, 1f, 12f);
                    Noise(b, random, 0f, 0.02f, 0.2f, 120f, 1500f);
                    break;
                default: // wood
                    b = Buffer(0.25f);
                    Partial(b, 0f, 210f * v, 1f, 18f);
                    Partial(b, 0f, 441f * v, 0.5f, 24f);
                    Partial(b, 0f, 714f * v, 0.25f, 30f);
                    Noise(b, random, 0f, 0.08f, 0.6f, 60f, 3000f);
                    break;
            }

            return b;
        }

        public static float[] Shatter(int variant)
        {
            var random = new System.Random(77 + variant * 13);
            float[] b = Buffer(1.0f);
            Noise(b, random, 0f, 0.5f, 0.8f, 9f, 7000f);
            for (int i = 0; i < 26; i++)
            {
                float t = -Mathf.Log(1f - (float)random.NextDouble() * 0.95f) * 0.12f;
                Partial(b, t, 2500f + (float)random.NextDouble() * 5500f, 0.15f + (float)random.NextDouble() * 0.2f, 25f + (float)random.NextDouble() * 15f);
            }

            return b;
        }

        public static float[] Cannon()
        {
            var random = new System.Random(5);
            float[] b = Buffer(0.9f);
            Sweep(b, 0f, 110f, 38f, 0.35f, 1f, 6f);
            Noise(b, random, 0f, 0.5f, 0.8f, 14f, 900f);
            Noise(b, random, 0f, 0.01f, 0.6f, 300f, 8000f);
            return b;
        }

        public static float[] Whoosh()
        {
            var random = new System.Random(9);
            float[] b = Buffer(0.45f);
            float lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float cutoff = Mathf.Lerp(500f, 3000f, Mathf.Sin(t * Mathf.PI));
                float alpha = 1f - Mathf.Exp(-TwoPi * cutoff / Rate);
                lp += ((float)random.NextDouble() * 2f - 1f - lp) * alpha;
                b[i] = lp * Mathf.Sin(t * Mathf.PI);
            }

            return b;
        }

        public static float[] Pop()
        {
            var random = new System.Random(21);
            float[] b = Buffer(0.6f);
            Noise(b, random, 0f, 0.25f, 0.9f, 22f, 4000f);
            Sweep(b, 0f, 280f, 1100f, 0.06f, 0.7f, 20f);
            for (int i = 0; i < 14; i++) Noise(b, random, 0.05f + (float)random.NextDouble() * 0.4f, 0.01f, 0.25f, 300f, 9000f);
            return b;
        }

        public static float[] Spring()
        {
            float[] b = Buffer(0.6f);
            float phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 180f + 140f * Mathf.Sin(TwoPi * 11f * t) * Mathf.Exp(-6f * t);
                phase += TwoPi * f / Rate;
                b[i] = Mathf.Sin(phase) * Mathf.Exp(-5f * t);
            }

            return b;
        }

        public static float[] Plate()
        {
            var random = new System.Random(3);
            float[] b = Buffer(0.25f);
            Noise(b, random, 0f, 0.004f, 0.8f, 400f, 9000f);
            Partial(b, 0f, 140f, 0.8f, 25f);
            Partial(b, 0f, 620f, 0.4f, 40f);
            return b;
        }

        public static float[] RopeSnap()
        {
            var random = new System.Random(4);
            float[] b = Buffer(0.7f);
            Noise(b, random, 0f, 0.05f, 1f, 60f, 8000f);
            float phase = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                phase += TwoPi * (196f + 6f * Mathf.Sin(TwoPi * 7f * t)) / Rate;
                b[i] += Mathf.Sin(phase) * 0.5f * Mathf.Exp(-6f * t);
            }

            return b;
        }

        public static float[] Creak()
        {
            var random = new System.Random(8);
            float[] b = Buffer(0.6f);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 78f + 10f * Mathf.Sin(TwoPi * 3f * t) + (float)random.NextDouble() * 6f;
                phase = Mathf.Repeat(phase + f / Rate, 1f);
                float saw = phase * 2f - 1f;
                lp += (saw - lp) * 0.25f;
                float env = Mathf.Clamp01(t / 0.1f) * Mathf.Exp(-3f * t);
                b[i] = lp * env;
            }

            return b;
        }

        public static float[] Bell(float frequency, float seconds)
        {
            float[] b = Buffer(seconds);
            Partial(b, 0f, frequency, 1f, 3f);
            Partial(b, 0f, frequency * 2f, 0.5f, 4f);
            Partial(b, 0f, frequency * 2.76f, 0.35f, 6f);
            Partial(b, 0f, frequency * 5.4f, 0.15f, 9f);
            return b;
        }

        public static float[] Arpeggio(int[] notes, float spacing, float decay, float seconds, float brightness = 0.25f)
        {
            float[] b = Buffer(seconds);
            for (int i = 0; i < notes.Length; i++) Tone(b, Mathf.RoundToInt(i * spacing * Rate), Note(notes[i]), 0.5f, decay, 0.004f, seconds - i * spacing, false, brightness);
            return b;
        }

        public static float[] Victory()
        {
            float[] b = Buffer(1.9f);
            int[] run = { 72, 76, 79, 84 };
            for (int i = 0; i < run.Length; i++) Tone(b, Mathf.RoundToInt(i * 0.12f * Rate), Note(run[i]), 0.45f, 7f, 0.004f, 0.5f, false, 0.4f);
            int[] chord = { 72, 76, 79, 84, 60 };
            for (int i = 0; i < chord.Length; i++) Tone(b, Mathf.RoundToInt(0.55f * Rate), Note(chord[i]), 0.3f, 2.2f, 0.01f, 1.3f, false, 0.35f);
            var random = new System.Random(12);
            for (int i = 0; i < 10; i++) Partial(b, 0.55f + (float)random.NextDouble() * 0.8f, 3000f + (float)random.NextDouble() * 4000f, 0.08f, 12f);
            return b;
        }

        public static float[] Failure()
        {
            float[] b = Buffer(1.5f);
            int[] notes = { 67, 66, 65, 64 };
            float t = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float length = n == notes.Length - 1 ? 0.8f : 0.24f;
                int s0 = Mathf.RoundToInt(t * Rate);
                int count = Mathf.RoundToInt(length * Rate);
                float phase = 0f;
                for (int i = 0; i < count && s0 + i < b.Length; i++)
                {
                    float tt = i / (float)Rate;
                    float vibrato = n == notes.Length - 1 ? Mathf.Sin(TwoPi * 6f * tt) * 0.015f : 0f;
                    phase += TwoPi * Note(notes[n]) * (1f + vibrato) / Rate;
                    float tri = Mathf.Asin(Mathf.Sin(phase)) * (2f / Mathf.PI);
                    float env = Mathf.Clamp01(tt / 0.02f) * Mathf.Clamp01((count - i) / (0.05f * Rate));
                    b[s0 + i] += tri * 0.5f * env;
                }

                t += length;
            }

            return b;
        }

        public static float[] Blip(float frequency, float seconds, float decay)
        {
            float[] b = Buffer(seconds);
            Partial(b, 0f, frequency, 1f, decay, 0.001f);
            Partial(b, 0f, frequency * 2f, 0.25f, decay * 1.5f, 0.001f);
            return b;
        }

        public static float[] Coin()
        {
            float[] b = Buffer(0.38f);
            Tone(b, 0, Note(83), 0.5f, 4f, 0.002f, 0.07f, false, 0.8f);
            Tone(b, Mathf.RoundToInt(0.07f * Rate), Note(88), 0.5f, 9f, 0.002f, 0.3f, false, 0.8f);
            return b;
        }

        // ------------------------------------------------------------------ music

        /// <summary>Seamless loop: 8 bars of 4/4 with pad, bass, plucked melody, bells and light drums.</summary>
        public static float[] MusicLoop(int seed, int bpm, int rootMidi, int[][] chords)
        {
            var random = new System.Random(seed);
            int bars = 8;
            float beat = 60f / bpm;
            int length = Mathf.RoundToInt(bars * 4 * beat * Rate);
            var b = new float[length];
            int[] pentatonic = { 0, 2, 4, 7, 9 };

            for (int bar = 0; bar < bars; bar++)
            {
                int[] chord = chords[bar % chords.Length];
                float barStart = bar * 4 * beat;
                for (int k = 0; k < chord.Length; k++)
                {
                    Tone(b, Mathf.RoundToInt(barStart * Rate), Note(rootMidi + chord[k]), 0.07f, 0.35f, 0.35f, 4 * beat, true, 0.12f);
                }

                int bassRoot = rootMidi - 12 + chord[0];
                float[] bassBeats = { 0f, 1.5f, 2f, 3.5f };
                for (int k = 0; k < bassBeats.Length; k++)
                {
                    int midi = k == 3 ? bassRoot + 7 : bassRoot;
                    Tone(b, Mathf.RoundToInt((barStart + bassBeats[k] * beat) * Rate), Note(midi), 0.22f, 5f, 0.005f, beat * 0.9f, true, 0.5f);
                }

                int degree = random.Next(0, pentatonic.Length);
                for (int step = 0; step < 8; step++)
                {
                    if (random.NextDouble() < 0.32) continue;
                    degree = Mathf.Clamp(degree + random.Next(-2, 3), 0, pentatonic.Length * 2 - 1);
                    int midi = rootMidi + 12 + pentatonic[degree % pentatonic.Length] + 12 * (degree / pentatonic.Length);
                    Tone(b, Mathf.RoundToInt((barStart + step * 0.5f * beat) * Rate), Note(midi), 0.1f, 7f, 0.003f, beat * 0.8f, true, 0.35f);
                }

                if (bar % 2 == 1)
                {
                    for (int k = 0; k < chord.Length; k++)
                    {
                        Tone(b, Mathf.RoundToInt((barStart + (2f + k * 0.25f) * beat) * Rate), Note(rootMidi + 24 + chord[k]), 0.05f, 5f, 0.002f, beat, true, 0.1f);
                    }
                }

                for (int q = 0; q < 4; q++)
                {
                    int s = Mathf.RoundToInt((barStart + q * beat) * Rate);
                    if (q == 0 || q == 2) Kick(b, s);
                    else Snare(b, s, random);
                    Hat(b, s, random, 0.045f);
                    Hat(b, s + Mathf.RoundToInt(beat * 0.5f * Rate), random, 0.03f);
                }
            }

            for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * 1.4f);
            return b;
        }

        private static void Kick(float[] b, int start)
        {
            float phase = 0f;
            int count = Mathf.RoundToInt(0.25f * Rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                phase += TwoPi * (45f + 75f * Mathf.Exp(-30f * t)) / Rate;
                b[(start + i) % b.Length] += Mathf.Sin(phase) * 0.45f * Mathf.Exp(-14f * t);
            }
        }

        private static void Snare(float[] b, int start, System.Random random)
        {
            int count = Mathf.RoundToInt(0.18f * Rate);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                lp += ((float)random.NextDouble() * 2f - 1f - lp) * 0.55f;
                b[(start + i) % b.Length] += lp * 0.16f * Mathf.Exp(-24f * t);
            }
        }

        private static void Hat(float[] b, int start, System.Random random, float amplitude)
        {
            int count = Mathf.RoundToInt(0.04f * Rate);
            float previous = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float white = (float)random.NextDouble() * 2f - 1f;
                float high = white - previous;
                previous = white;
                b[(start + i) % b.Length] += high * amplitude * Mathf.Exp(-90f * t);
            }
        }
    }
}
