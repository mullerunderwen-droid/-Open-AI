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

            // 4 distinct BGM loops (12s seamless) with clear mid-high harmonics for mobile speakers
            WriteBgm("Assets/Audio/BGM/BGM_CampTitle.wav", 12f, 220f, new[] { 0, 3, 7, 10, 12, 15 }, 0.55f, true, false);
            WriteBgm("Assets/Audio/BGM/BGM_Exploration.wav", 12f, 261.63f, new[] { 0, 2, 3, 7, 8, 12 }, 0.54f, true, false);
            WriteBgm("Assets/Audio/BGM/BGM_Combat.wav", 12f, 293.66f, new[] { 0, 3, 5, 7, 10, 12 }, 0.60f, true, true);
            WriteBgm("Assets/Audio/BGM/BGM_Boss.wav", 12f, 196f, new[] { 0, 1, 4, 7, 8, 11, 12 }, 0.65f, true, true);

            // 10 distinct SFX
            WriteSfx("Assets/Audio/SFX/SFX_Jump.wav", 0.16f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 540f, t / 0.16f) * t) * (1f - t / 0.16f) * 0.45f);
            WriteSfx("Assets/Audio/SFX/SFX_Dash.wav", 0.18f, t => (Noise(t * 9000f) * 0.4f + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.3f) * (1f - t / 0.18f));
            WriteSfx("Assets/Audio/SFX/SFX_SlashLight.wav", 0.14f, t => (Noise(t * 11000f) * 0.35f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(620f, 220f, t / 0.14f) * t) * 0.35f) * (1f - t / 0.14f));
            WriteSfx("Assets/Audio/SFX/SFX_SlashHeavy.wav", 0.26f, t => (Noise(t * 7000f) * 0.35f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 95f, t / 0.26f) * t) * 0.5f) * (1f - t / 0.26f));
            WriteSfx("Assets/Audio/SFX/SFX_HitEnemy.wav", 0.13f, t => (Noise(t * 5000f) * 0.3f + Mathf.Sin(2f * Mathf.PI * 145f * t) * 0.55f) * Mathf.Exp(-t * 18f));
            WriteSfx("Assets/Audio/SFX/SFX_ParryClang.wav", 0.35f, t => (Mathf.Sin(2f * Mathf.PI * 1046f * t) * 0.4f + Mathf.Sin(2f * Mathf.PI * 1568f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 2217f * t) * 0.2f) * Mathf.Exp(-t * 8f));
            WriteSfx("Assets/Audio/SFX/SFX_PlayerHurt.wav", 0.22f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 85f, t / 0.22f) * t) * 0.55f + Noise(t * 4000f) * 0.25f) * (1f - t / 0.22f));
            WriteSfx("Assets/Audio/SFX/SFX_ProjectileCast.wav", 0.20f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 880f, t / 0.20f) * t) * 0.35f * Mathf.Exp(-t * 9f));
            WriteSfx("Assets/Audio/SFX/SFX_LevelUp.wav", 0.50f, t =>
            {
                float f = t < 0.16f ? 523.25f : (t < 0.32f ? 659.25f : 783.99f);
                return Mathf.Sin(2f * Mathf.PI * f * t) * 0.45f * (1f - t / 0.55f);
            });
            WriteSfx("Assets/Audio/SFX/SFX_ChestOpen.wav", 0.38f, t =>
            {
                float f = t < 0.18f ? 440f : 659.25f;
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(4f * Mathf.PI * f * t)) * 0.3f * (1f - t / 0.40f);
            });
            WriteSfx("Assets/Audio/SFX/SFX_ParrySuccess.wav", 0.52f, t =>
            {
                float ring = Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.38f
                           + Mathf.Sin(2f * Mathf.PI * 1975.5f * t) * 0.28f
                           + Mathf.Sin(2f * Mathf.PI * 2637.0f * t) * 0.18f;
                float chime = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(240f, 110f, Mathf.Min(1f, t / 0.14f)) * t) * 0.42f * Mathf.Exp(-t * 14f);
                return ring * Mathf.Exp(-t * 5.2f) + chime;
            });
            WriteSfx("Assets/Audio/SFX/SFX_TrapTrigger.wav", 0.24f, t =>
                (Noise(t * 6500f) * 0.35f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(380f, 120f, t / 0.24f) * t) * 0.45f) * Mathf.Exp(-t * 10f));

            AssetDatabase.Refresh();
            OpusAssetImporter.ConfigureAudioImports();
        }

        private static float Noise(float seed) => Mathf.Sin(seed * 12.9898f) * 43758.5453f % 1f;

        private static void WriteBgm(string path, float seconds, float rootHz, int[] scale, float vol, bool pulse, bool heavy)
        {
            int count = Mathf.RoundToInt(seconds * SampleRate);
            float[] samples = new float[count];
            float beatSec = heavy ? 0.375f : 0.5f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                int step = Mathf.FloorToInt(t / beatSec);
                int semi = scale[(step * 3 + (step / 4)) % scale.Length];
                float noteHz = rootHz * Mathf.Pow(2f, semi / 12f);

                // Warm cathedral organ pad + gothic harpsichord arp + bass octave
                float pad = Mathf.Sin(2f * Mathf.PI * rootHz * 0.5f * t) * 0.28f
                          + Mathf.Sin(2f * Mathf.PI * rootHz * t) * 0.24f
                          + Mathf.Sin(2f * Mathf.PI * rootHz * 1.5f * t) * 0.16f;
                float env = pulse ? Mathf.Exp(-((t % beatSec) / beatSec) * (heavy ? 4.8f : 2.8f)) : 0.75f;
                float arp = (Mathf.Sin(2f * Mathf.PI * noteHz * t)
                          + 0.45f * Mathf.Sin(2f * Mathf.PI * noteHz * 2f * t)
                          + 0.22f * Mathf.Sin(2f * Mathf.PI * noteHz * 3f * t)) * env * 0.48f;
                float kick = heavy && (t % beatSec) < 0.09f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 52f, (t % beatSec) / 0.09f) * t) * 0.45f : 0f;

                float fade = 1f;
                if (t < 0.08f) fade = t / 0.08f;
                else if (t > seconds - 0.08f) fade = (seconds - t) / 0.08f;

                samples[i] = Mathf.Clamp((pad + arp + kick) * vol * fade, -0.88f, 0.88f);
            }
            WriteWav(path, samples);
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
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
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
