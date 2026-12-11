using System;
using System.IO;

namespace VRRange.EditorTools
{
    /// <summary>
    /// Простой синтезатор звуков-заглушек (шум, фильтры, неганрмоничные металлические партиалы).
    /// Используется, пока не положены настоящие записи (см. Audio/SOUNDS_NEEDED.md).
    /// </summary>
    public sealed class AudioSynth
    {
        public const int Rate = 44100;
        readonly Random _rng;

        public AudioSynth(int seed) { _rng = new Random(seed); }

        public float Rnd() => (float)_rng.NextDouble();
        public float Rnd(float a, float b) => a + (b - a) * Rnd();
        public float Noise() => Rnd() * 2f - 1f;

        public static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];

        /// <summary>Добавить шум с экспоненциальным спадом, отфильтрованный однополюсными ФНЧ/ФВЧ.</summary>
        public void NoiseBurst(float[] b, float start, float attack, float decay, float gain, float lowpassHz, float highpassHz = 0f, float length = -1f)
        {
            int s0 = (int)(start * Rate);
            int n = length > 0 ? (int)(length * Rate) : b.Length - s0;
            float lpA = OnePole(lowpassHz), hpA = highpassHz > 0 ? OnePole(highpassHz) : 0f;
            float lp = 0f, hpLp = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float env = (attack > 0 && t < attack ? t / attack : 1f) * (float)Math.Exp(-Math.Max(0, t - attack) / Math.Max(1e-4f, decay));
                if (env < 1e-4f && t > attack) break;
                float x = Noise();
                lp += lpA * (x - lp);
                float y = lp;
                if (highpassHz > 0)
                {
                    hpLp += hpA * (y - hpLp);
                    y -= hpLp;
                }
                b[s0 + i] += y * env * gain;
            }
        }

        /// <summary>Затухающая синусоида (партиал металлического звона) со сдвигом высоты.</summary>
        public void Tone(float[] b, float start, float freq, float decay, float gain, float pitchDrop = 0f, float attack = 0.0005f)
        {
            int s0 = (int)(start * Rate);
            double phase = Rnd() * Math.PI * 2;
            for (int i = 0; s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float env = (t < attack ? t / attack : 1f) * (float)Math.Exp(-t / decay);
                if (env < 1e-4f && t > attack) break;
                float f = freq * (1f + pitchDrop * (float)Math.Exp(-t / 0.03f));
                phase += 2 * Math.PI * f / Rate;
                b[s0 + i] += (float)Math.Sin(phase) * env * gain;
            }
        }

        /// <summary>Металлический удар: набор неганрмоничных партиалов + короткий шумовой транзиент.</summary>
        public void Metal(float[] b, float start, float baseFreq, float decay, float gain, int partials = 5, float bright = 1f)
        {
            float[] ratios = { 1f, 2.32f, 3.86f, 5.41f, 6.93f, 8.6f, 10.2f };
            for (int i = 0; i < partials && i < ratios.Length; i++)
            {
                float f = baseFreq * ratios[i] * Rnd(0.97f, 1.03f);
                float g = gain * (float)Math.Pow(0.62f, i) * (i == 0 ? 1f : bright) * Rnd(0.7f, 1.1f);
                Tone(b, start, f, decay * Rnd(0.6f, 1.1f) / (1f + i * 0.35f), g);
            }
            NoiseBurst(b, start, 0.0003f, 0.004f, gain * 0.6f, 9000f, 1500f, 0.03f);
        }

        public static float OnePole(float hz)
        {
            float x = (float)Math.Exp(-2.0 * Math.PI * hz / Rate);
            return 1f - x;
        }

        /// <summary>Глобальный ФНЧ по всему буферу.</summary>
        public static void Lowpass(float[] b, float hz)
        {
            float a = OnePole(hz), y = 0f;
            for (int i = 0; i < b.Length; i++) { y += a * (b[i] - y); b[i] = y; }
        }

        public static void Normalize(float[] b, float peak)
        {
            float m = 0f;
            foreach (var x in b) m = Math.Max(m, Math.Abs(x));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= k;
        }

        /// <summary>Мягкие края (без щелчков).</summary>
        public static void Fade(float[] b, float fadeIn, float fadeOut)
        {
            int a = (int)(fadeIn * Rate), c = (int)(fadeOut * Rate);
            for (int i = 0; i < a && i < b.Length; i++) b[i] *= i / (float)a;
            for (int i = 0; i < c && i < b.Length; i++) b[b.Length - 1 - i] *= i / (float)c;
        }

        /// <summary>Мягкое ограничение (сатурация) — делает выстрел плотнее.</summary>
        public static void SoftClip(float[] b, float drive)
        {
            for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * drive) / (float)Math.Tanh(drive);
        }

        /// <summary>Запись 16-бит PCM WAV (моно или чередующееся стерео).</summary>
        public static void WriteWav(string path, float[] samples, int channels = 1)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int dataLen = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataLen);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(Rate);
                w.Write(Rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataLen);
                foreach (var s in samples)
                {
                    float c = Math.Max(-1f, Math.Min(1f, s));
                    w.Write((short)(c * 32767));
                }
            }
        }
    }
}
