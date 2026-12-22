// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Killionaire;

// Badges and voice lines are read from files next to the plugin rather than built in, so they can be left out of a release
internal static class MedalLibrary
{
    // Badges ship at 1000px, which costs ~4MB of VRAM each. They are drawn at ~100px, so this is plenty
    private const int BadgeTextureSize = 256;

    private static readonly Dictionary<string, Texture2D> Badges = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, AudioClip> Voices = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<AudioClip> Stings = new();

    internal static Texture2D Badge(string name)
    {
        return name != null && Badges.TryGetValue(name, out Texture2D texture) ? texture : null;
    }

    internal static AudioClip Voice(string name)
    {
        return name != null && Voices.TryGetValue(name, out AudioClip clip) && clip != null ? clip : null;
    }

    // Any clip in the sfx folder; with several, each medal picks one at random
    internal static AudioClip Sting()
    {
        Stings.RemoveAll(clip => clip == null);
        return Stings.Count == 0 ? null : Stings[UnityEngine.Random.Range(0, Stings.Count)];
    }

    // Once at startup, one badge per frame so the main menu doesn't hitch
    internal static IEnumerator LoadBadges(string folder)
    {
        if (!Directory.Exists(folder))
        {
            Plugin.Log.LogWarning($"No badges folder at {folder}. Medals will be voice-only");
            yield break;
        }

        foreach (string path in Directory.GetFiles(folder, "*.png", SearchOption.AllDirectories))
        {
            try
            {
                Texture2D texture = LoadBadge(path);
                texture.name = Path.GetFileNameWithoutExtension(path);
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset; // Nothing in a scene uses them until shown, so the game's cleanup would take them
                Badges[texture.name] = texture;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Could not load badge {path}: {e.Message}");
            }
            yield return null;
        }
        Plugin.Log.LogInfo($"Loaded {Badges.Count} badge(s) from {folder}");
    }

    private static Texture2D LoadBadge(string path)
    {
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!source.LoadImage(File.ReadAllBytes(path)))
        {
            UnityEngine.Object.Destroy(source);
            throw new InvalidDataException("not a readable PNG");
        }

        // Halve with bilinear filtering until close, so each step averages pixels instead of skipping them
        RenderTexture current = null;
        Texture from = source;
        int width = source.width;
        int height = source.height;
        while (width / 2 >= BadgeTextureSize && height / 2 >= BadgeTextureSize)
        {
            width /= 2;
            height /= 2;
            current = Blit(from, width, height, current);
            from = current;
        }
        float scale = (float)BadgeTextureSize / Mathf.Max(width, height);
        width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
        height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
        current = Blit(from, width, height, current);

        var badge = new Texture2D(width, height, TextureFormat.RGBA32, true);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = current;
        badge.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = previous;
        badge.wrapMode = TextureWrapMode.Clamp;
        badge.filterMode = FilterMode.Trilinear;
        badge.Apply(true, true);

        RenderTexture.ReleaseTemporary(current);
        UnityEngine.Object.Destroy(source);
        return badge;
    }

    private static RenderTexture Blit(Texture from, int width, int height, RenderTexture release)
    {
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        target.filterMode = FilterMode.Bilinear;
        Graphics.Blit(from, target);
        if (release != null)
        {
            RenderTexture.ReleaseTemporary(release);
        }
        return target;
    }

    // Every raid: the game resets Unity's audio while a raid loads, and clips loaded before that can end up silent
    internal static IEnumerator LoadAudio(string voiceFolder, string sfxFolder)
    {
        foreach (AudioClip old in Voices.Values)
        {
            Unload(old);
        }
        Voices.Clear();
        foreach (AudioClip old in Stings)
        {
            Unload(old);
        }
        Stings.Clear();

        if (Directory.Exists(voiceFolder))
        {
            IEnumerator voices = LoadClips(voiceFolder, clip => Voices[clip.name] = clip);
            while (voices.MoveNext())
            {
                yield return voices.Current;
            }
            Plugin.Log.LogInfo($"Loaded {Voices.Count} voice line(s) from {voiceFolder}");
        }
        else
        {
            Plugin.Log.LogWarning($"No voice folder at {voiceFolder}. The announcer will be silent");
        }

        if (Directory.Exists(sfxFolder))
        {
            IEnumerator stings = LoadClips(sfxFolder, Stings.Add);
            while (stings.MoveNext())
            {
                yield return stings.Current;
            }
            Plugin.Log.LogInfo($"Loaded {Stings.Count} medal sound(s) from {sfxFolder}");
        }
    }

    private static void Unload(AudioClip clip)
    {
        if (clip != null)
        {
            UnityEngine.Object.Destroy(clip);
        }
    }

    // One file per frame, as decoding them all at once would hitch
    private static IEnumerator LoadClips(string folder, Action<AudioClip> add)
    {
        foreach (string path in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is ".ogg" or ".mp3")
            {
                Plugin.Log.LogWarning($"Skipped {path}: on SPT 5.0 sounds have to be .wav");
                continue;
            }
            if (extension != ".wav")
            {
                continue;
            }

            try
            {
                add(LoadClip(path));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Could not load sound {path}: {e.Message}");
            }
            yield return null;
        }
    }

    private static AudioClip LoadClip(string path)
    {
        WavFile wav = WavFile.Read(File.ReadAllBytes(path));
        AudioClip clip = AudioClip.Create(Path.GetFileNameWithoutExtension(path), wav.Samples.Length / wav.Channels, wav.Channels, wav.Frequency, false);
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
        if (!clip.SetData(wav.Samples, 0))
        {
            UnityEngine.Object.Destroy(clip);
            throw new InvalidDataException("Unity didn't take the samples");
        }
        return clip;
    }
}
