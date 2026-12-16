using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NumberLink.UI.Editor
{
    /// <summary>
    /// Deterministically synthesizes short, soft 44.1 kHz 16-bit mono WAV SFX clips
    /// into Assets/UI/Audio/ without external assets or packages.
    /// </summary>
    public static class SfxGenerator
    {
        public const string AudioFolder = "Assets/UI/Audio";
        public const string CellCompletePath = AudioFolder + "/cell_complete.wav";
        public const string BridgeAddPath = AudioFolder + "/bridge_add.wav";
        public const string BridgeRemovePath = AudioFolder + "/bridge_remove.wav";
        public const string PuzzleSolvedPath = AudioFolder + "/puzzle_solved.wav";
        public const string RecordBrokenPath = AudioFolder + "/record_broken.wav";
        public const string DragSnapPath = AudioFolder + "/drag_snap.wav";
        public const string BridgeRejectPath = AudioFolder + "/bridge_reject.wav";

        private const int SampleRate = 44100;
        private const int Channels = 1;
        private const int BitsPerSample = 16;

        [MenuItem("Tools/NumberLink/UI/Sesleri Uret")]
        public static void GenerateAll()
        {
            EnsureOutputDirectory();

            WriteWav(BridgeAddPath, SynthesizeBridgeAdd());
            WriteWav(BridgeRemovePath, SynthesizeBridgeRemove());
            WriteWav(CellCompletePath, SynthesizeCellComplete());
            WriteWav(PuzzleSolvedPath, SynthesizePuzzleSolved());
            WriteWav(RecordBrokenPath, SynthesizeRecordBroken());
            WriteWav(DragSnapPath, SynthesizeDragSnap());
            WriteWav(BridgeRejectPath, SynthesizeBridgeReject());

            AssetDatabase.Refresh();
            Debug.Log("[SfxGenerator] 7 WAV ses dosyasi uretildi ve yenilendi: Assets/UI/Audio/ (cell_complete, bridge_add, bridge_remove, puzzle_solved, record_broken, drag_snap, bridge_reject)");
        }

        public static bool GenerateAllIfMissing()
        {
            if (AllClipsExistOnDisk())
            {
                return false;
            }

            GenerateAll();
            return true;
        }

        public static bool AllClipsExistOnDisk()
        {
            return File.Exists(GetFullPath(CellCompletePath)) &&
                   File.Exists(GetFullPath(BridgeAddPath)) &&
                   File.Exists(GetFullPath(BridgeRemovePath)) &&
                   File.Exists(GetFullPath(PuzzleSolvedPath)) &&
                   File.Exists(GetFullPath(RecordBrokenPath)) &&
                   File.Exists(GetFullPath(DragSnapPath)) &&
                   File.Exists(GetFullPath(BridgeRejectPath));
        }

        // ~85 ms: soft warm marimba tap with slight upward lift
        private static float[] SynthesizeBridgeAdd()
        {
            float duration = 0.085f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            double phase1 = 0.0;
            double phase2 = 0.0;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(470f, 540f, 1f - (1f - u) * (1f - u));

                phase1 += 2.0 * Math.PI * freq / SampleRate;
                phase2 += 2.0 * Math.PI * (freq * 2.0f) / SampleRate;

                float env = SoftEnvelope(t, duration, attack: 0.004f, release: 0.028f, decayRate: 26f);
                float tone = (float)(Math.Sin(phase1) + 0.24 * Math.Sin(phase2));
                samples[i] = tone * env;
            }

            NormalizeAndDeclick(samples, targetPeak: 0.65f);
            return samples;
        }

        // ~80 ms: gentle muted downward pluck
        private static float[] SynthesizeBridgeRemove()
        {
            float duration = 0.080f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            double phase1 = 0.0;
            double phase2 = 0.0;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(415f, 305f, u);

                phase1 += 2.0 * Math.PI * freq / SampleRate;
                phase2 += 2.0 * Math.PI * (freq * 2.0f) / SampleRate;

                float env = SoftEnvelope(t, duration, attack: 0.004f, release: 0.026f, decayRate: 28f);
                float tone = (float)(Math.Sin(phase1) + 0.16 * Math.Sin(phase2));
                samples[i] = tone * env;
            }

            NormalizeAndDeclick(samples, targetPeak: 0.58f);
            return samples;
        }

        // ~180 ms: calm warm chime (E5 + gentle delayed B5 shimmer)
        private static float[] SynthesizeCellComplete()
        {
            float duration = 0.180f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            AddSoftNote(samples, startTime: 0.000f, noteDuration: 0.180f, frequency: 659.25f, gain: 0.85f, harmonic2: 0.20f, harmonic3: 0.05f, attack: 0.006f, release: 0.050f, decayRate: 14f);
            AddSoftNote(samples, startTime: 0.028f, noteDuration: 0.152f, frequency: 987.77f, gain: 0.42f, harmonic2: 0.12f, harmonic3: 0.0f, attack: 0.006f, release: 0.045f, decayRate: 16f);

            NormalizeAndDeclick(samples, targetPeak: 0.68f);
            return samples;
        }

        // ~360 ms: warm ascending 3-note arpeggio (C5 -> E5 -> G5)
        private static float[] SynthesizePuzzleSolved()
        {
            float duration = 0.360f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            AddSoftNote(samples, startTime: 0.000f, noteDuration: 0.220f, frequency: 523.25f, gain: 0.65f, harmonic2: 0.18f, harmonic3: 0.04f, attack: 0.008f, release: 0.060f, decayRate: 9f);
            AddSoftNote(samples, startTime: 0.075f, noteDuration: 0.230f, frequency: 659.25f, gain: 0.72f, harmonic2: 0.18f, harmonic3: 0.04f, attack: 0.008f, release: 0.065f, decayRate: 8.5f);
            AddSoftNote(samples, startTime: 0.150f, noteDuration: 0.210f, frequency: 783.99f, gain: 0.82f, harmonic2: 0.22f, harmonic3: 0.05f, attack: 0.008f, release: 0.075f, decayRate: 8f);

            NormalizeAndDeclick(samples, targetPeak: 0.72f);
            return samples;
        }

        // ~390 ms: joyful yet gentle celebratory sparkle (G5 -> C6 -> E6)
        private static float[] SynthesizeRecordBroken()
        {
            float duration = 0.390f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            AddSoftNote(samples, startTime: 0.000f, noteDuration: 0.220f, frequency: 783.99f, gain: 0.60f, harmonic2: 0.16f, harmonic3: 0.05f, attack: 0.007f, release: 0.055f, decayRate: 9f);
            AddSoftNote(samples, startTime: 0.080f, noteDuration: 0.240f, frequency: 1046.50f, gain: 0.70f, harmonic2: 0.18f, harmonic3: 0.05f, attack: 0.007f, release: 0.065f, decayRate: 8.5f);
            AddSoftNote(samples, startTime: 0.160f, noteDuration: 0.230f, frequency: 1318.51f, gain: 0.78f, harmonic2: 0.14f, harmonic3: 0.04f, attack: 0.008f, release: 0.085f, decayRate: 7.5f);

            NormalizeAndDeclick(samples, targetPeak: 0.74f);
            return samples;
        }

        // ~26 ms: short, solid, soft wooden "tik" (~ -9 dBFS)
        private static float[] SynthesizeDragSnap()
        {
            float duration = 0.026f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            double phaseBody = 0.0;
            double phaseWood = 0.0;
            double phaseTap = 0.0;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float pitchSettle = Mathf.Exp(-320f * t);
                float bodyFreq = 760f + 220f * pitchSettle;
                float woodFreq = bodyFreq * 2.12f;
                float tapFreq = 2650f;

                phaseBody += 2.0 * Math.PI * bodyFreq / SampleRate;
                phaseWood += 2.0 * Math.PI * woodFreq / SampleRate;
                phaseTap += 2.0 * Math.PI * tapFreq / SampleRate;

                float envBody = SoftEnvelope(t, duration, attack: 0.0012f, release: 0.006f, decayRate: 115f);
                float envWood = SoftEnvelope(t, duration, attack: 0.0010f, release: 0.005f, decayRate: 190f);
                float envTap = SoftEnvelope(t, duration, attack: 0.0006f, release: 0.003f, decayRate: 420f);

                double wave = Math.Sin(phaseBody) * envBody
                    + 0.28 * Math.Sin(phaseWood) * envWood
                    + 0.14 * Math.Sin(phaseTap) * envTap;

                samples[i] = (float)wave;
            }

            // -9 dBFS ≈ 0.355
            NormalizeAndDeclick(samples, targetPeak: 0.355f, edgeFadeSeconds: 0.001f);
            return samples;
        }

        // ~68 ms: soft, muffled low-frequency "tok" (150-180 Hz, ~ -10 dBFS)
        private static float[] SynthesizeBridgeReject()
        {
            float duration = 0.068f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            float[] samples = new float[count];

            double phase1 = 0.0;
            double phase2 = 0.0;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(176f, 152f, u);

                phase1 += 2.0 * Math.PI * freq / SampleRate;
                phase2 += 2.0 * Math.PI * (freq * 2.0f) / SampleRate;

                float env1 = SoftEnvelope(t, duration, attack: 0.004f, release: 0.022f, decayRate: 24f);
                float env2 = SoftEnvelope(t, duration, attack: 0.003f, release: 0.016f, decayRate: 52f);

                double wave = Math.Sin(phase1) * env1 + 0.14 * Math.Sin(phase2) * env2;
                samples[i] = (float)wave;
            }

            // -10 dBFS ≈ 0.316
            NormalizeAndDeclick(samples, targetPeak: 0.316f);
            return samples;
        }

        private static void AddSoftNote(
            float[] buffer,
            float startTime,
            float noteDuration,
            float frequency,
            float gain,
            float harmonic2,
            float harmonic3,
            float attack,
            float release,
            float decayRate)
        {
            int startSample = Mathf.Max(0, Mathf.RoundToInt(startTime * SampleRate));
            int noteSamples = Mathf.RoundToInt(noteDuration * SampleRate);
            int endSample = Mathf.Min(buffer.Length, startSample + noteSamples);

            double twoPiOverRate = 2.0 * Math.PI / SampleRate;

            for (int i = startSample; i < endSample; i++)
            {
                float localTime = (i - startSample) / (float)SampleRate;
                float env = SoftEnvelope(localTime, noteDuration, attack, release, decayRate);

                double basePhase = twoPiOverRate * frequency * (i - startSample);
                double wave = Math.Sin(basePhase)
                    + harmonic2 * Math.Sin(basePhase * 2.0)
                    + harmonic3 * Math.Sin(basePhase * 3.0);

                buffer[i] += (float)(wave * env * gain);
            }
        }

        private static float SoftEnvelope(float t, float duration, float attack, float release, float decayRate)
        {
            if (t < 0f || t > duration || duration <= 0f)
            {
                return 0f;
            }

            float attackEnv = 1f;
            if (attack > 0f && t < attack)
            {
                attackEnv = 0.5f * (1f - Mathf.Cos(Mathf.PI * (t / attack)));
            }

            float releaseEnv = 1f;
            float releaseStart = duration - release;
            if (release > 0f && t > releaseStart)
            {
                float rt = Mathf.Clamp01((t - releaseStart) / release);
                releaseEnv = 0.5f * (1f + Mathf.Cos(Mathf.PI * rt));
            }

            float decayEnv = Mathf.Exp(-decayRate * t);
            return attackEnv * releaseEnv * decayEnv;
        }

        private static void NormalizeAndDeclick(float[] samples, float targetPeak, float edgeFadeSeconds = 0.002f)
        {
            if (samples == null || samples.Length == 0)
            {
                return;
            }

            float maxAbs = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float abs = Mathf.Abs(samples[i]);
                if (abs > maxAbs)
                {
                    maxAbs = abs;
                }
            }

            if (maxAbs > 1e-6f)
            {
                float scale = Mathf.Clamp01(targetPeak) / maxAbs;
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] *= scale;
                }
            }

            // Guarantee smooth zero edges at buffer boundaries
            int edgeSamples = Mathf.Min(samples.Length / 4, Mathf.RoundToInt(Mathf.Max(0.0005f, edgeFadeSeconds) * SampleRate));
            for (int i = 0; i < edgeSamples; i++)
            {
                float fade = 0.5f * (1f - Mathf.Cos(Mathf.PI * i / (float)edgeSamples));
                samples[i] *= fade;
                samples[samples.Length - 1 - i] *= fade;
            }

            samples[0] = 0f;
            samples[samples.Length - 1] = 0f;
        }

        private static void WriteWav(string assetPath, float[] samples)
        {
            string fullPath = GetFullPath(assetPath);
            int dataSize = samples.Length * Channels * (BitsPerSample / 8);
            int byteRate = SampleRate * Channels * (BitsPerSample / 8);
            short blockAlign = (short)(Channels * (BitsPerSample / 8));

            using (FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter writer = new BinaryWriter(fs, Encoding.ASCII))
            {
                // RIFF header
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));

                // fmt subchunk
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)Channels);
                writer.Write(SampleRate);
                writer.Write(byteRate);
                writer.Write(blockAlign);
                writer.Write((short)BitsPerSample);

                // data subchunk
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);

                for (int i = 0; i < samples.Length; i++)
                {
                    float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                    short pcm = (short)Mathf.RoundToInt(clamped * short.MaxValue);
                    writer.Write(pcm);
                }
            }
        }

        private static void EnsureOutputDirectory()
        {
            string fullFolder = GetFullPath(AudioFolder);
            if (!Directory.Exists(fullFolder))
            {
                Directory.CreateDirectory(fullFolder);
            }
        }

        private static string GetFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        }
    }
}
