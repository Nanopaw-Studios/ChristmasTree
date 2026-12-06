using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ChristmasTree.Editor
{
    public class SFXLibrarySync : AssetPostprocessor
    {
        private const string SfxFolder = "Assets/Audio/SFX";
        private const string ResourcesFolder = "Assets/Resources";
        private const string LibraryAssetPath = "Assets/Resources/SFXLibrary.asset";
        private const int SampleRate = 44100;

        private static readonly string[] AudioExtensions = { ".wav", ".ogg", ".mp3", ".aiff", ".aif" };
        private static bool _syncQueued;

        [MenuItem("Tools/Christmas Tree/SFX/Export Placeholder WAVs & Sync Library")]
        public static void ExportPlaceholderWavsAndSync()
        {
            Directory.CreateDirectory(SfxFolder);
            Directory.CreateDirectory(ResourcesFolder);

            ExportAllPlaceholders();
            AssetDatabase.Refresh();
            SyncLibraryFromFolder();
        }

        [MenuItem("Tools/Christmas Tree/SFX/Sync Library From Audio/SFX")]
        public static void SyncLibraryFromFolder()
        {
            Directory.CreateDirectory(SfxFolder);
            Directory.CreateDirectory(ResourcesFolder);

            SFXLibrary lib = AssetDatabase.LoadAssetAtPath<SFXLibrary>(LibraryAssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<SFXLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryAssetPath);
            }

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder });
            var clipByStem = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                    continue;
                string stem = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrEmpty(stem))
                    clipByStem[stem] = clip;
            }

            FieldInfo[] fields = typeof(SFXLibrary).GetFields(BindingFlags.Public | BindingFlags.Instance);
            int assigned = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.FieldType != typeof(AudioClip))
                    continue;

                clipByStem.TryGetValue(f.Name, out AudioClip matched);
                f.SetValue(lib, matched);
                if (matched != null)
                    assigned++;
            }

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SFXLibrarySync] Synced {assigned}/{fields.Length} SFX clips from {SfxFolder} into {LibraryAssetPath}.");
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (TouchesSfxFolder(importedAssets) || TouchesSfxFolder(deletedAssets) || TouchesSfxFolder(movedAssets) || TouchesSfxFolder(movedFromAssetPaths))
            {
                if (!_syncQueued)
                {
                    _syncQueued = true;
                    EditorApplication.delayCall += () =>
                    {
                        _syncQueued = false;
                        SyncLibraryFromFolder();
                    };
                }
            }
        }

        private static bool TouchesSfxFolder(string[] paths)
        {
            if (paths == null)
                return false;
            for (int i = 0; i < paths.Length; i++)
            {
                if (paths[i] != null && paths[i].StartsWith(SfxFolder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool HasExistingAudioFile(string stem)
        {
            for (int i = 0; i < AudioExtensions.Length; i++)
            {
                if (File.Exists(Path.Combine(SfxFolder, stem + AudioExtensions[i])))
                    return true;
            }
            return false;
        }

        private static void ExportAllPlaceholders()
        {
            // Core / Interaction
            WriteToneIfMissing("SFX_Pickup", 0.11f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(360f, 540f, t) * t) * (1f - t) * 0.35f);
            WriteToneIfMissing("SFX_Drop", 0.14f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 95f, t) * t) * Mathf.Exp(-14f * t) * 0.4f);
            WriteToneIfMissing("SFX_Throw", 0.18f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 120f, t) * t) * 0.25f + Mathf.Sin(t * 9700f) * 0.15f) * Mathf.Sin(Mathf.PI * t));
            WriteToneIfMissing("SFX_AttachBranch", 0.18f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 220f, t * 4f) * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 330f * t)) * Mathf.Exp(-11f * t) * 0.42f);
            WriteToneIfMissing("SFX_AttachBauble", 0.28f, t => (Mathf.Sin(2f * Mathf.PI * 1180f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2360f * t)) * Mathf.Exp(-9f * t) * 0.3f);
            WriteToneIfMissing("SFX_AttachLights", 0.26f, t => (Mathf.Sin(2f * Mathf.PI * 784f * t) + Mathf.Sin(2f * Mathf.PI * 1046f * t)) * 0.5f * Mathf.Exp(-8f * t) * 0.3f);
            WriteToneIfMissing("SFX_AttachStar", 0.55f, t => (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.25f) * Mathf.Exp(-4f * t) * 0.32f);
            WriteToneIfMissing("SFX_Detach", 0.12f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 220f, t * 3f) * t) * Mathf.Exp(-14f * t) * 0.35f);
            WriteToneIfMissing("SFX_LogCreak", 0.22f, t => Mathf.Sin(2f * Mathf.PI * (110f + 25f * Mathf.Sin(t * 42f)) * t) * Mathf.Sin(Mathf.PI * t) * 0.28f);
            WriteToneIfMissing("SFX_LogThud", 0.42f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 45f, Mathf.Clamp01(t * 4f)) * t) * Mathf.Exp(-7f * t) * 0.65f);
            WriteToneIfMissing("SFX_BoostBoing", 0.35f, t => Mathf.Sin(2f * Mathf.PI * (Mathf.Lerp(210f, 680f, t) + 35f * Mathf.Sin(t * 70f)) * t) * Mathf.Exp(-5.5f * t) * 0.4f);
            WriteToneIfMissing("SFX_SwitchClunk", 0.20f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 90f, Mathf.Clamp01(t * 5f)) * t) * Mathf.Exp(-13f * t) * 0.55f);
            WriteToneIfMissing("SFX_SwitchLocked", 0.18f, t => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 150f * t)) * Mathf.Exp(-14f * t) * 0.22f);
            WriteToneIfMissing("SFX_RippleChime", 0.32f, t => (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 1760f * t)) * Mathf.Exp(-8f * t) * 0.26f);
            ExportFinaleMusicIfMissing();

            // Shifts & Player
            WriteToneIfMissing("SFX_BedtimeWarning", 0.65f, t => Mathf.Sin(2f * Mathf.PI * (t < 0.30f ? 523.25f : 392.0f) * t) * Mathf.Exp(-3.5f * (t % 0.32f)) * 0.35f);
            WriteToneIfMissing("SFX_CountdownTick", 0.08f, t => Mathf.Sin(2f * Mathf.PI * 980f * t) * Mathf.Exp(-24f * t) * 0.30f);
            WriteToneIfMissing("SFX_QuartersLocked", 0.35f, t => Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-9f * t) * 0.45f);
            WriteToneIfMissing("SFX_WakeUpChime", 0.70f, t => Mathf.Sin(2f * Mathf.PI * (t < 0.22f ? 523.25f : (t < 0.44f ? 659.25f : 783.99f)) * t) * Mathf.Exp(-4.0f * (t % 0.23f)) * 0.32f);
            WriteToneIfMissing("SFX_TiredBreath", 0.55f, t => (Mathf.Sin(t * 1730f) * 0.25f + Mathf.Sin(t * 2910f) * 0.15f) * Mathf.Sin(Mathf.PI * (t / 0.55f)) * 0.14f);
            WriteToneIfMissing("SFX_Footstep", 0.09f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 55f, t / 0.09f) * t) * 0.55f + Mathf.Sin(t * 3100f) * 0.12f * Mathf.Exp(-35f * t)) * Mathf.Exp(-26f * t));
            WriteToneIfMissing("SFX_Jump", 0.13f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 320f, t / 0.13f) * t) * Mathf.Sin(Mathf.PI * (t / 0.13f)) * 0.30f);
            WriteToneIfMissing("SFX_Land", 0.16f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 48f, Mathf.Clamp01(t / 0.12f)) * t) * Mathf.Exp(-18f * t) * 0.60f);

            // Nursery & Tools
            WriteToneIfMissing("SFX_PlantSapling", 0.20f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 70f, t * 5f) * t) * Mathf.Exp(-14f * t) * 0.45f + Mathf.Sin(t * 6200f) * Mathf.Sin(Mathf.PI * t / 0.20f) * 0.12f);
            WriteToneIfMissing("SFX_WaterPour", 0.48f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.48f));
                float n1 = Mathf.Sin(t * 4800f + Mathf.Sin(t * 95f) * 3f);
                float n2 = Mathf.Sin(t * 7300f + Mathf.Cos(t * 140f) * 2f);
                float drip = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 920f, (t * 4f) % 1f) * t) * 0.22f;
                return ((n1 + n2) * 0.14f + drip) * env;
            });
            WriteToneIfMissing("SFX_TreeGrown", 0.55f, t =>
            {
                float f = t < 0.16f ? 523.25f : (t < 0.32f ? 659.25f : 783.99f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.10f) * Mathf.Exp(-3.8f * (t % 0.17f));
            });
            WriteToneIfMissing("SFX_AxeSwing", 0.16f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 110f, t / 0.16f) * t) * 0.22f + Mathf.Sin(t * 5400f) * 0.12f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.16f)));
            WriteToneIfMissing("SFX_AxeChop", 0.24f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 68f, Mathf.Clamp01(t * 9f)) * t) * Mathf.Exp(-14f * t) * 0.65f + Mathf.Sin(t * 8900f) * Mathf.Exp(-26f * t) * 0.35f);
            WriteToneIfMissing("SFX_AxeCleave", 0.32f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(230f, 52f, Mathf.Clamp01(t * 7f)) * t) * Mathf.Exp(-10f * t) * 0.72f + Mathf.Sin(t * 10500f) * Mathf.Exp(-20f * t) * 0.40f);
            WriteToneIfMissing("SFX_KnifeScrape", 0.10f, t => (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1600f, 2300f, t / 0.10f) * t) * 0.18f + Mathf.Sin(t * 9600f) * 0.22f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.10f)));
            WriteToneIfMissing("SFX_KnifeSlip", 0.22f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(980f, 420f, t / 0.22f) * t) * Mathf.Exp(-12f * t) * 0.38f);
            WriteToneIfMissing("SFX_ShearsSnap", 0.14f, t => Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-34f * t) * 0.45f + Mathf.Sin(t * 11200f) * Mathf.Exp(-28f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-18f * t) * 0.25f);
            WriteToneIfMissing("SFX_SawStroke", 0.18f, t => (Mathf.Sin(2f * Mathf.PI * 360f * t + Mathf.Sin(t * 280f) * 2.5f) * 0.22f + Mathf.Sin(t * 7800f) * 0.24f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)));
            WriteToneIfMissing("SFX_StumpClear", 0.28f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(280f, 140f, t / 0.28f) * t) * Mathf.Exp(-8f * t) * 0.35f);
            WriteToneIfMissing("SFX_ToolUnlocked", 0.65f, t =>
            {
                float f = t < 0.13f ? 523.25f : (t < 0.26f ? 659.25f : (t < 0.39f ? 783.99f : 1046.50f));
                float seg = t < 0.39f ? (t % 0.13f) : (t - 0.39f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.10f) * Mathf.Exp(-5.0f * seg);
            });

            // Warehouse Door
            WriteToneIfMissing("SFX_DoorLatch", 0.34f, t => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 1450f * t)) * Mathf.Exp(-46f * t) * 0.30f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 54f, Mathf.Clamp01(t * 6f)) * t) * Mathf.Exp(-9f * t) * 0.55f + Mathf.Sin(t * 9400f) * Mathf.Exp(-30f * t) * 0.18f);
            WriteToneIfMissing("SFX_DoorGroan", 1.25f, t =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.25f));
                float f = Mathf.Lerp(62f, 41f, t) + Mathf.Sin(t * 9.4f) * 3.5f;
                float body = Mathf.Sin(2f * Mathf.PI * f * t) * 0.34f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.14f + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.07f;
                float scrape = Mathf.Sin(t * 3100f + Mathf.Sin(t * 210f) * 4f) * 0.10f;
                return (body + scrape) * env;
            });
            WriteToneIfMissing("SFX_DoorRumble", 2.0f, t =>
            {
                float low = Mathf.Sin(2f * Mathf.PI * 30f * t) * 0.34f + Mathf.Sin(2f * Mathf.PI * 45f * t) * 0.22f + Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.14f;
                float grain = Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Sin(2f * Mathf.PI * 2f * t) * 0.06f + Mathf.Sin(2f * Mathf.PI * 331f * t) * Mathf.Sin(2f * Mathf.PI * 4f * t) * 0.04f;
                float wobble = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 1f * t);
                return (low + grain) * wobble;
            });
            WriteToneIfMissing("SFX_DoorSlam", 1.6f, t =>
            {
                float drop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(96f, 28f, Mathf.Clamp01(t * 5f)) * t) * Mathf.Exp(-5.5f * t) * 0.78f;
                float ring1 = Mathf.Sin(2f * Mathf.PI * 138f * t) * Mathf.Exp(-4.2f * t) * 0.22f;
                float ring2 = Mathf.Sin(2f * Mathf.PI * 287f * t) * Mathf.Exp(-6.0f * t) * 0.13f;
                float ring3 = Mathf.Sin(2f * Mathf.PI * 611f * t) * Mathf.Exp(-9.5f * t) * 0.07f;
                float crack = Mathf.Sin(t * 12500f) * Mathf.Exp(-38f * t) * 0.30f;
                return drop + ring1 + ring2 + ring3 + crack;
            });
        }

        private static void ExportFinaleMusicIfMissing()
        {
            if (HasExistingAudioFile("SFX_FinaleMusic"))
                return;

            const float duration = 14f;
            int totalSamples = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[totalSamples];

            float[] notes =
            {
                523.25f, 659.25f, 783.99f, 1046.50f,
                987.77f, 783.99f, 659.25f, 523.25f,
                587.33f, 698.46f, 880.00f, 1174.66f,
                1046.50f, 783.99f, 659.25f, 523.25f,
                523.25f, 659.25f, 783.99f, 880.00f,
                783.99f, 698.46f, 659.25f, 587.33f,
                523.25f, 659.25f, 783.99f, 1046.50f
            };
            float[] bass = { 130.81f, 130.81f, 174.61f, 130.81f, 146.83f, 196.00f, 130.81f };

            float stepDur = 0.45f;
            for (int n = 0; n < notes.Length; n++)
            {
                int startIdx = Mathf.RoundToInt(n * stepDur * SampleRate);
                int len = Mathf.RoundToInt(0.95f * SampleRate);
                float freq = notes[n];
                float bassFreq = bass[Mathf.Min(n / 4, bass.Length - 1)];

                for (int j = 0; j < len && startIdx + j < totalSamples; j++)
                {
                    float lt = (float)j / SampleRate;
                    float env = Mathf.Min(1f, lt * 60f) * Mathf.Exp(-3.4f * lt);
                    float chime = Mathf.Sin(2f * Mathf.PI * freq * lt) * 0.24f + Mathf.Sin(2f * Mathf.PI * freq * 2f * lt) * 0.08f;
                    float pad = Mathf.Sin(2f * Mathf.PI * bassFreq * lt) * 0.14f;
                    data[startIdx + j] = Mathf.Clamp(data[startIdx + j] + (chime + pad) * env, -0.9f, 0.9f);
                }
            }

            WriteWavFile(Path.Combine(SfxFolder, "SFX_FinaleMusic.wav"), data);
        }

        private static void WriteToneIfMissing(string stem, float duration, Func<float, float> sampleFunc)
        {
            if (HasExistingAudioFile(stem))
                return;

            int count = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t), -0.95f, 0.95f);
            }
            WriteWavFile(Path.Combine(SfxFolder, stem + ".wav"), data);
        }

        private static void WriteWavFile(string filePath, float[] samples)
        {
            int sampleCount = samples.Length;
            int dataBytes = sampleCount * 2;
            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < sampleCount; i++)
                bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
        }
    }
}
