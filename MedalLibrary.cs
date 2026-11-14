// Killionaire - Copyright (C) 2026 P_moT
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Killionaire;

// Badges and voice lines are read from files next to the plugin rather than built in, so they can be left out of a release
internal static class MedalLibrary
{
    // Badges ship at 1000px, which costs ~4MB of VRAM each. They are drawn at ~100px, so this is plenty
    private const int BadgeTextureSize = 256;

    private static readonly (string Extension, AudioType Type)[] VoiceFormats =
    {
        (".wav", AudioType.WAV),
        (".ogg", AudioType.OGGVORBIS),
        (".mp3", AudioType.MPEG),
    };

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
            yield return LoadClips(voiceFolder, clip => Voices[clip.name] = clip);
            Plugin.Log.LogInfo($"Loaded {Voices.Count} voice line(s) from {voiceFolder}");
        }
        else
        {
            Plugin.Log.LogWarning($"No voice folder at {voiceFolder}. The announcer will be silent");
        }

        if (Directory.Exists(sfxFolder))
        {
            yield return LoadClips(sfxFolder, Stings.Add);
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

    private static IEnumerator LoadClips(string folder, Action<AudioClip> add)
    {
        foreach (string path in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
        {
            string extension = Path.GetExtension(path);
            AudioType? type = null;
            foreach ((string ext, AudioType audioType) in VoiceFormats)
            {
                if (string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase))
                {
                    type = audioType;
                }
            }
            if (type == null)
            {
                continue;
            }

            using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(FileUri(path), type.Value);
            ((DownloadHandlerAudioClip)request.downloadHandler).compressed = false; // Short clips: decoded up front so they play without delay
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Plugin.Log.LogError($"Could not load sound {path}: {request.error}");
                continue;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
            clip.name = Path.GetFileNameWithoutExtension(path);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            add(clip);
        }
    }

    // Escapes every part of the path itself, so a file named with '#' or '%' isn't read as a URL fragment or escape
    private static string FileUri(string path)
    {
        string[] parts = Path.GetFullPath(path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 1; i < parts.Length; i++)
        {
            parts[i] = Uri.EscapeDataString(parts[i]);
        }
        return "file:///" + string.Join("/", parts);
    }
}
