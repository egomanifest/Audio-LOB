using System;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("org.dok.soundswap", "DoK Sound Swap", "0.1.0")]
public sealed class SoundReplacementPlugin : BaseUnityPlugin
{
    private Harmony harmony;
    private static string targetReference;
    private static AudioClip replacementClip;

    private void Awake()
    {
        try
        {
            string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string mappingPath = Path.Combine(folder, "mapping.txt");
            if (!File.Exists(mappingPath))
                throw new FileNotFoundException("mapping.txt was not found.", mappingPath);

            string replacementName = null;
            string[] lines = File.ReadAllLines(mappingPath);
            for (int i = 0; i < lines.Length; i++)
            {
                int split = lines[i].IndexOf('=');
                if (split < 1) continue;
                string key = lines[i].Substring(0, split).Trim();
                string value = lines[i].Substring(split + 1).Trim();
                if (key == "target_reference") targetReference = value;
                if (key == "replacement_file") replacementName = value;
            }
            if (String.IsNullOrEmpty(targetReference) || String.IsNullOrEmpty(replacementName))
                throw new InvalidDataException("mapping.txt is missing a target or replacement file.");

            string replacementPath = Path.Combine(folder, replacementName);
            replacementClip = LoadPcmWave(replacementPath, Path.GetFileNameWithoutExtension(replacementName));
            Type loaderType = AccessTools.TypeByName("BBI.Unity.Game.Audio.AudioAssetBundleLoader");
            MethodInfo target = loaderType == null ? null : AccessTools.Method(loaderType, "TryLoadClip");
            MethodInfo postfix = typeof(SoundReplacementPlugin).GetMethod("TryLoadClipPostfix", BindingFlags.NonPublic | BindingFlags.Static);
            if (target == null || postfix == null)
                throw new MissingMethodException("Could not find the game's audio clip loader method.");

            harmony = new Harmony("org.dok.soundswap.patch");
            harmony.Patch(target, null, new HarmonyMethod(postfix), null, null, null);
            Logger.LogInfo("Sound replacement ready for " + targetReference);
        }
        catch (Exception ex)
        {
            Logger.LogError("Sound replacement could not start: " + ex);
        }
    }

    private static void TryLoadClipPostfix(string audioClipReference, ref AudioClip clip, ref bool __result)
    {
        if (replacementClip == null || String.IsNullOrEmpty(audioClipReference)) return;
        if (!String.Equals(audioClipReference, targetReference, StringComparison.OrdinalIgnoreCase)) return;
        clip = replacementClip;
        __result = true;
    }

    private static AudioClip LoadPcmWave(string path, string clipName)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Replacement WAV file was not found.", path);
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 44 || bytes.Length > 64 * 1024 * 1024)
            throw new InvalidDataException("WAV file is empty or larger than 512 MB.");

        int format = 0;
        int channels = 0;
        int sampleRate = 0;
        int bitsPerSample = 0;
        byte[] audioData = null;
        using (MemoryStream stream = new MemoryStream(bytes, false))
        using (BinaryReader reader = new BinaryReader(stream))
        {
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF")
                throw new InvalidDataException("Replacement must be a RIFF WAV file.");
            reader.ReadUInt32();
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE")
                throw new InvalidDataException("Replacement must be a WAVE file.");

            while (stream.Position + 8 <= stream.Length)
            {
                string chunk = Encoding.ASCII.GetString(reader.ReadBytes(4));
                uint chunkSize = reader.ReadUInt32();
                long end = stream.Position + chunkSize;
                if (end > stream.Length) throw new InvalidDataException("WAV chunk is truncated.");
                if (chunk == "fmt ")
                {
                    if (chunkSize < 16) throw new InvalidDataException("WAV format chunk is too short.");
                    format = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    sampleRate = checked((int)reader.ReadUInt32());
                    reader.ReadUInt32();
                    reader.ReadUInt16();
                    bitsPerSample = reader.ReadUInt16();
                }
                else if (chunk == "data")
                {
                    audioData = reader.ReadBytes(checked((int)chunkSize));
                }
                stream.Position = end + (chunkSize & 1);
            }
        }

        if (format != 1) throw new InvalidDataException("Use uncompressed PCM WAV audio.");
        if (channels < 1 || channels > 2) throw new InvalidDataException("Use mono or stereo WAV audio.");
        if (bitsPerSample != 8 && bitsPerSample != 16) throw new InvalidDataException("Use 8-bit or 16-bit PCM WAV audio.");
        if (sampleRate < 8000 || sampleRate > 192000) throw new InvalidDataException("WAV sample rate must be 8,000–192,000 Hz.");
        if (audioData == null || audioData.Length == 0) throw new InvalidDataException("WAV file has no audio data.");

        int bytesPerSample = bitsPerSample / 8;
        if (audioData.Length % (bytesPerSample * channels) != 0)
            throw new InvalidDataException("WAV data is not aligned to its channel/sample format.");
        float[] samples = new float[audioData.Length / bytesPerSample];
        if (bitsPerSample == 8)
        {
            for (int i = 0; i < samples.Length; i++) samples[i] = (audioData[i] - 128) / 128.0f;
        }
        else
        {
            for (int i = 0, j = 0; i < samples.Length; i++, j += 2)
                samples[i] = (short)(audioData[j] | (audioData[j + 1] << 8)) / 32768.0f;
        }

        int frameCount = samples.Length / channels;
        AudioClip clip = AudioClip.Create(clipName, frameCount, channels, sampleRate, false);
        if (clip == null || !clip.SetData(samples, 0))
            throw new InvalidOperationException("Unity could not create the replacement audio clip.");
        return clip;
    }
}

