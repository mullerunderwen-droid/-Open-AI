using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GothicRunner.EditorTools
{
    public static class ProceduralAudioGenerator
    {
        private const int SampleRate = 22050;

        public static void GenerateAll()
        {
            Directory.CreateDirectory("Assets/Audio/BGM");
            Directory.CreateDirectory("Assets/Audio/SFX");

            // 4 Non-Electronic Acoustic/Orchestral Gothic BGM Loops (12s seamless)
            WriteOrchestralBgm("Assets/Audio/BGM/BGM_CampTitle.wav", 12f, 220.00f, new[] { 0, 3, 7, 10, 12, 7, 3, 5 }, 0.50f, false, false, 1);
            WriteOrchestralBgm("Assets/Audio/BGM/BGM_Exploration.wav", 12f, 146.83f, new[] { 0, 2, 3, 7, 9, 12, 10, 7 }, 0.428f, true, false, 2);
            WriteOrchestralBgm("Assets/Audio/BGM/BGM_Combat.wav", 12f, 164.81f, new[] { 0, 1, 5, 7, 8, 12, 10, 7 }, 0.300f, true, true, 3);
            WriteOrchestralBgm("Assets/Audio/BGM/BGM_Boss.wav", 12f, 196.00f, new[] { 0, 1, 4, 7, 8, 11, 12, 7 }, 0.2727f, true, true, 4);

            // Acoustic / Physical-Modeled SFX
            WriteSfx("Assets/Audio/SFX/SFX_Jump.wav", 0.16f, t =>
                (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 380f, t / 0.16f) * t) * 0.32f + FilteredNoise(t, 1200f) * 0.25f) * Mathf.Exp(-t * 14f));

            // Realistic cloth-whoosh + leather step Dash SFX (zero synth beep)
            WriteDashSfx("Assets/Audio/SFX/SFX_Dash.wav", 0.24f);

            WriteSfx("Assets/Audio/SFX/SFX_SlashLight.wav", 0.16f, t =>
            {
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.04f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 16f);
                return (FilteredNoise(t * 1.4f, 2200f) * 0.55f + FilteredNoise(t * 0.7f, 650f) * 0.35f) * env;
            });

            WriteSfx("Assets/Audio/SFX/SFX_SlashHeavy.wav", 0.28f, t =>
            {
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.05f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 10f);
                float air = FilteredNoise(t, 950f) * 0.50f;
                float weight = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 58f, t / 0.28f) * t) * 0.45f;
                return (air + weight) * env;
            });

            WriteSfx("Assets/Audio/SFX/SFX_HitEnemy.wav", 0.15f, t =>
            {
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(175f, 62f, t / 0.12f) * t) * 0.58f;
                float crunch = FilteredNoise(t, 1600f) * 0.38f;
                return (thud + crunch) * Mathf.Exp(-t * 20f);
            });

            // Steel shield clang (modal steel partials)
            WriteModalSteelSfx("Assets/Audio/SFX/SFX_ParryClang.wav", 0.38f, 587.33f, false);

            // Rich multi-layered Parry Success (steel-on-steel spark + singing blade + cathedral bell + sub-boom)
            WriteModalSteelSfx("Assets/Audio/SFX/SFX_ParrySuccess.wav", 0.58f, 880.00f, true);

            WriteSfx("Assets/Audio/SFX/SFX_PlayerHurt.wav", 0.24f, t =>
                (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(165f, 70f, t / 0.24f) * t) * 0.55f + FilteredNoise(t, 700f) * 0.35f) * Mathf.Exp(-t * 9f));

            WriteSfx("Assets/Audio/SFX/SFX_ProjectileCast.wav", 0.22f, t =>
                (FilteredNoise(t, 1800f) * 0.38f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 640f, t / 0.22f) * t) * 0.28f) * Mathf.Exp(-t * 11f));

            WriteSfx("Assets/Audio/SFX/SFX_LevelUp.wav", 0.60f, t =>
            {
                float f = t < 0.18f ? 440f : (t < 0.36f ? 554.37f : 659.25f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.12f) * Mathf.Exp(-t * 3.5f);
            });

            WriteSfx("Assets/Audio/SFX/SFX_ChestOpen.wav", 0.42f, t =>
            {
                float f = t < 0.20f ? 392f : 587.33f;
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * 0.28f * Mathf.Exp(-t * 4.5f);
            });

            WriteSfx("Assets/Audio/SFX/SFX_TrapTrigger.wav", 0.26f, t =>
                (FilteredNoise(t, 1400f) * 0.45f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 85f, t / 0.26f) * t) * 0.48f) * Mathf.Exp(-t * 12f));

            AssetDatabase.Refresh();
            OpusAssetImporter.ConfigureAudioImports();
        }

        private static float PseudoRand(int idx)
        {
            uint x = (uint)(idx * 747796405 + 2891336453);
            x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x / (float)uint.MaxValue) * 2f - 1f;
        }

        private static float FilteredNoise(float t, float approxCutoffHz)
        {
            int idx = Mathf.FloorToInt(t * approxCutoffHz * 2f);
            float frac = (t * approxCutoffHz * 2f) - idx;
            return Mathf.Lerp(PseudoRand(idx), PseudoRand(idx + 1), frac);
        }

        private static void WriteDashSfx(string path, float seconds)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            float[] buf = new float[count];
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float raw = PseudoRand(i * 3 + 17);
                float alpha = Mathf.Clamp(Mathf.Lerp(0.32f, 0.08f, t / seconds), 0.05f, 0.4f);
                lp1 += alpha * (raw - lp1);
                lp2 += alpha * (lp1 - lp2);
                float bp = lp1 - lp2 * 0.55f;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.035f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 11f);
                float bootThump = t < 0.09f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 48f, t / 0.09f) * t) * 0.34f * Mathf.Exp(-t * 28f) : 0f;
                buf[i] = Mathf.Clamp(bp * 1.45f * env + bootThump, -0.92f, 0.92f);
            }
            WriteWav(path, buf);
        }

        private static void WriteModalSteelSfx(string path, float seconds, float baseHz, bool isParrySuccess)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            float[] buf = new float[count];
            float[] ratios = { 1.0f, 2.756f, 5.404f, 8.933f };
            float[] amps = { 0.42f, 0.28f, 0.16f, 0.08f };
            float[] decays = { 6.2f, 9.5f, 14.0f, 19.0f };

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float strike = t < 0.025f ? PseudoRand(i + 91) * 0.55f * Mathf.Exp(-t * 95f) : 0f;
                float steel = 0f;
                for (int m = 0; m < ratios.Length; m++)
                    steel += Mathf.Sin(2f * Mathf.PI * (baseHz * ratios[m]) * t) * amps[m] * Mathf.Exp(-t * decays[m]);

                float bell = 0f;
                if (isParrySuccess)
                {
                    bell = (Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.24f
                          + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.18f
                          + Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.14f) * Mathf.Exp(-t * 4.2f);
                    float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 68f, Mathf.Min(1f, t / 0.14f)) * t) * 0.40f * Mathf.Exp(-t * 14f);
                    bell += sub;
                }
                float tailFade = t > seconds - 0.05f ? (seconds - t) / 0.05f : 1f;
                buf[i] = Mathf.Clamp((strike + steel + bell) * tailFade, -0.94f, 0.94f);
            }
            ApplyCathedralReverb(buf, isParrySuccess ? 0.34f : 0.22f);
            WriteWav(path, buf);
        }

        private static void WriteOrchestralBgm(string path, float seconds, float rootHz, int[] scale, float beatSec, bool hasDrums, bool intense, int style)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            float[] mix = new float[count];

            // 1. Warm Bowed Cello / String Pad (3-voice detuned + 2-pole warm LPF, zero electronic beep)
            int[] chordRoots = { 0, -2, -4, -5 };
            float lpA = 0f, lpB = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                int bar = Mathf.FloorToInt(t / (seconds / 4f)) % 4;
                float bassHz = rootHz * 0.5f * Mathf.Pow(2f, chordRoots[bar] / 12f);
                float fifthHz = bassHz * 1.498f;
                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 4.6f * t) * 0.0025f;

                float saw1 = SoftTriSaw(bassHz * vib * 0.996f, t);
                float saw2 = SoftTriSaw(bassHz * vib * 1.004f, t);
                float saw3 = SoftTriSaw(fifthHz * vib, t) * 0.65f;
                float rawStr = (saw1 + saw2 + saw3) * 0.22f;

                // Warm wooden body low-pass filter (~650Hz)
                float c = intense ? 0.19f : 0.13f;
                lpA += c * (rawStr - lpA);
                lpB += c * (lpA - lpB);
                mix[i] += lpB;

                // Cathedral Pipe Organ fifths for Boss theme
                if (style == 4)
                {
                    float organ = (Mathf.Sin(2f * Mathf.PI * bassHz * t) * 0.35f
                                 + Mathf.Sin(2f * Mathf.PI * bassHz * 2f * t) * 0.22f
                                 + Mathf.Sin(2f * Mathf.PI * fifthHz * 2f * t) * 0.14f) * 0.32f;
                    mix[i] += organ;
                }
            }

            // 2. Karplus-Strong Plucked Gothic Lute / Harp Notes
            int totalBeats = Mathf.FloorToInt(seconds / beatSec);
            for (int b = 0; b < totalBeats; b++)
            {
                float startSec = b * beatSec;
                int startSample = Mathf.RoundToInt(startSec * SampleRate);
                int semi = scale[(b * 3 + (b / 4)) % scale.Length];
                float noteHz = rootHz * Mathf.Pow(2f, semi / 12f);
                float dur = Mathf.Min(seconds - startSec, beatSec * (intense ? 1.8f : 2.6f));
                AddKarplusPluck(mix, startSample, noteHz, dur, intense ? 0.36f : 0.30f, style == 1 ? 0.994f : 0.991f);

                // Acoustic Frame Drum / Timpani
                if (hasDrums && (b % 2 == 0 || intense))
                {
                    bool accent = (b % 4 == 0);
                    AddAcousticDrum(mix, startSample, accent ? 0.42f : 0.22f, accent ? 95f : 128f, accent);
                }
            }

            ApplyCathedralReverb(mix, 0.36f);

            // Seamless loop cross-fade edges
            int fadeSamples = Mathf.RoundToInt(0.08f * SampleRate);
            for (int i = 0; i < count; i++)
            {
                float f = 1f;
                if (i < fadeSamples) f = (float)i / fadeSamples;
                else if (i > count - fadeSamples) f = (float)(count - i) / fadeSamples;
                mix[i] = Mathf.Clamp(mix[i] * f, -0.88f, 0.88f);
            }
            WriteWav(path, mix);
        }

        private static float SoftTriSaw(float hz, float t)
        {
            float p = (t * hz) % 1f;
            float tri = 1f - 4f * Mathf.Abs(Mathf.Round(p - 0.25f) - (p - 0.25f));
            float saw = 2f * p - 1f;
            return tri * 0.65f + saw * 0.35f;
        }

        private static void AddKarplusPluck(float[] mix, int startSample, float hz, float durSec, float amp, float damping)
        {
            int delayLen = Mathf.Clamp(Mathf.RoundToInt(SampleRate / Mathf.Max(50f, hz)), 16, 1024);
            float[] ring = new float[delayLen];
            float lp = 0f;
            for (int k = 0; k < delayLen; k++)
            {
                lp = lp * 0.55f + PseudoRand(k * 7 + startSample) * 0.45f;
                ring[k] = lp;
            }
            int len = Mathf.Min(mix.Length - startSample, Mathf.RoundToInt(durSec * SampleRate));
            int idx = 0;
            for (int i = 0; i < len; i++)
            {
                int prev = (idx - 1 + delayLen) % delayLen;
                float sample = 0.5f * (ring[idx] + ring[prev]) * damping;
                ring[idx] = sample;
                mix[startSample + i] += sample * amp;
                idx = (idx + 1) % delayLen;
            }
        }

        private static void AddAcousticDrum(float[] mix, int startSample, float amp, float startHz, bool isDeepTimpani)
        {
            int len = Mathf.Min(mix.Length - startSample, Mathf.RoundToInt(0.28f * SampleRate));
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(startHz, 44f, Mathf.Min(1f, t / 0.14f));
                float skin = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * (isDeepTimpani ? 11f : 18f));
                float brush = !isDeepTimpani ? FilteredNoise(t, 1100f) * 0.32f * Mathf.Exp(-t * 24f) : 0f;
                mix[startSample + i] += (skin + brush) * amp;
            }
        }

        private static void ApplyCathedralReverb(float[] buf, float wet)
        {
            int[] taps = { 811, 1171, 1567, 2141 };
            float[] reverb = new float[buf.Length];
            for (int tIdx = 0; tIdx < taps.Length; tIdx++)
            {
                int d = taps[tIdx];
                float g = 0.34f - tIdx * 0.04f;
                for (int i = d; i < buf.Length; i++)
                    reverb[i] += (buf[i - d] + reverb[i - d] * 0.35f) * g;
            }
            for (int i = 0; i < buf.Length; i++)
                buf[i] = buf[i] * (1f - wet * 0.4f) + reverb[i] * wet * 0.45f;
        }

        private static void WriteSfx(string path, float seconds, Func<float, float> fn)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
                samples[i] = Mathf.Clamp(fn((float)i / SampleRate), -0.95f, 0.95f);
            WriteWav(path, samples);
        }

        private static void WriteWav(string path, float[] samples)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int byteLen = samples.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + byteLen);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(SampleRate);
                bw.Write(SampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(byteLen);
                for (int i = 0; i < samples.Length; i++)
                    bw.Write((short)Mathf.RoundToInt(samples[i] * 32767f));
            }
        }
    }
}
